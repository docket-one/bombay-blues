using CardboardXR.Hands;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BombayBlues.Input
{
    // One cursor, independent motion and aim history per hand. The room uses
    // the visible index fingertip. Outside passthrough the palm aims at distant
    // panels and an extended finger can directly touch a control.
    [DefaultExecutionOrder(-118)]
    public class BBHandCursor : MonoBehaviour
    {
        // tokens: interaction.rayLiftDeg, otherHandDotAlpha, rayWidthMm.
        const float k_LiftDegrees = 15f;
        const float k_OtherAlpha = 0.4f;
        // tokens: interaction.stickyDeg, stickyReleaseDeg.
        const float k_StickyDegrees = 2f;
        const float k_StickyReleaseDegrees = 3f;
        const float k_HistorySeconds = 0.5f;
        // How quickly the cursor eases back onto the hand after a pinch, as a time constant.
        const float k_ReturnSeconds = 0.08f;

        static readonly Vector2[] k_StickyRing =
        {
            new(1f, 0f), new(0.707f, 0.707f), new(0f, 1f), new(-0.707f, 0.707f),
            new(-1f, 0f), new(-0.707f, -0.707f), new(0f, -1f), new(0.707f, -0.707f),
        };

        [SerializeField] HeadPoseFusion m_Fusion;
        [SerializeField] HandTracker m_Tracker;
        [SerializeField] HandSubsystemFeed m_Feed;
        [SerializeField] GazePointer m_Gaze;
        [Tooltip("The cursor dot: a GazeReticle on a quad, child of this object's pivot.")]
        [SerializeField] GazeReticle m_Cursor;
        [Tooltip("The other hand's faint dot: a GazeReticle on a quad, child of its own pivot.")]
        [SerializeField] GazeReticle m_OtherCursor;
        [Tooltip("The thin ray from the cursor hand to the cursor (tokens: interaction.rayWidthMm).")]
        [SerializeField] LineRenderer m_RayLine;

        // One hand's aim, kept for both so either can take the cursor with its own history.
        sealed class HandAim
        {
            public readonly BBPointerMotion Filter = new();
            public readonly AimHistory History = new(k_HistorySeconds);
            public Ray Ray;
            public bool Has;
        }

        readonly HandAim[] m_Aims = { new(), new() };
        bool m_Active;
        bool m_Pinched;
        int m_Hand = -1;
        float m_SwitchedAt = float.NegativeInfinity;
        Ray m_Ray;
        Ray m_LockedRay;
        float m_Return = 1f;
        GameObject m_Sticky;
        readonly TouchPress m_Press = new();
        int lastTouchResult = -1;
        bool m_Touching;
        bool room;
        BBRoomHand foreground;
        public static bool DrawingRoomHand { get; private set; }
        public static int RoomHoverFrames { get; private set; }

        void OnDestroy()
        {
            if (foreground) Destroy(foreground.gameObject);
        }

        void HideForeground()
        {
            DrawingRoomHand = false;
            if (foreground) foreground.gameObject.SetActive(false);
        }

        // Suppress tiny camera-space tremors. Preserve deliberate motion and reset on loss.
        public static Vector3 SteadyTip(Vector3 previous, Vector3 current, float elapsed)
        {
            if (elapsed <= 0 || elapsed > .12f || previous == Vector3.zero) return current;
            float motion = Mathf.InverseLerp(.15f, 1.1f, Vector3.Angle(previous, current));
            float blend = Mathf.Lerp(1f - Mathf.Exp(-elapsed * 17f), 1f, motion);
            return Vector3.Slerp(previous, current, blend).normalized;
        }

        public static bool SameButton(GameObject a, GameObject b)
        {
            if (!a || !b) return false;
            if (a == b) return true;
            var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(a);
            return handler && handler == ExecuteEvents.GetEventHandler<IPointerClickHandler>(b);
        }

        public sealed class RoomPress
        {
            object target;
            float start, last, near, peak, previous;
            bool pressed;

            public bool Step(object button, float depth, float now)
            {
                if (button == null || !ReferenceEquals(button, target) || now - last > .2f)
                {
                    target = button;
                    start = last = now;
                    previous = near = depth;
                    pressed = false;
                    return false;
                }
                if (now <= last) return false;
                float change = depth - previous;
                previous = depth;
                float dt = now - last;
                last = now;
                if (pressed)
                {
                    peak = Mathf.Max(peak, depth);
                    if (depth > peak - .035f) return false;
                    near = depth;
                    pressed = false;
                    start = now;
                    return false;
                }
                // Let the baseline follow slow depth drift. A discontinuity
                // invalidates the stroke without activating the button.
                if (Mathf.Abs(change) > .105f)
                {
                    near = depth;
                    start = now;
                    return false;
                }
                near = Mathf.Min(depth, near + .085f * dt);
                if (now - start < .075f || depth - near < .033f || change < 0) return false;
                peak = depth;
                pressed = true;
                return true;
            }
        }
        readonly RoomPress roomPress = new();
        static readonly int RoomTip = Shader.PropertyToID("_BBRoomTip");

        public static Vector3 ContactPoint(Ray shown, float distance, Vector3 fingertip, bool onControl) =>
            shown.GetPoint(onControl && distance > 0 ? distance : Vector3.Distance(shown.origin, fingertip));

        public static Vector3 RoomDirection(Vector3 eye, Vector3 tip) => (tip - eye).normalized;
        GameObject m_VisibleControl;
        Ray m_VisibleRay;
        float m_VisibleAt;
        int m_VisibleHand;
        float m_FlashUntil;

        // Require a deliberate approach to the same button. Landing behind a panel,
        // sliding sideways or reacquiring tracking at the surface must not click.
        public sealed class TouchPress
        {
            object m_Button;
            bool m_Armed;
            float m_LastTime;

            public void Reset()
            {
                m_Button = null;
                m_Armed = false;
            }

            public bool Step(object button, float gap, float now)
            {
                if (button == null || gap < -.10f || gap > .14f)
                {
                    Reset();
                    return false;
                }
                if (!ReferenceEquals(button, m_Button) || now - m_LastTime > .2f)
                    m_Armed = false;
                m_Button = button;
                m_LastTime = now;
                if (gap >= .05f) m_Armed = true;
                if (!m_Armed || gap > .01f) return false;
                m_Armed = false;
                return true;
            }
        }

        // Project an arm-length press onto the visible panel. Its stereo depth never changes.
        public static float TouchDepth(float distance) => Mathf.Min(.48f, distance);

        bool TryFinger(Transform eyes, ref Ray ray, out GameObject button, out float gap)
        {
            button = null;
            gap = 0f;
            if (m_Pinched || !m_Gaze.isActiveAndEnabled || (m_Feed && m_Feed.IsPinchingHand(m_Hand))) return false;
            var hand = m_Tracker.Primary;
            if (!hand.ShapeFits || hand.Presence < .60f || hand.EdgeDistance < .01f ||
                m_Gaze.TrialInputBlocked || (m_Feed && m_Feed.Closing(m_Hand))) return false;
            var joints = hand.Joints;
            var tip = joints[8];
            var offset = tip - eyes.position;
            var depth = offset.magnitude;
            if (depth < .16f || depth > .8f ||
                (!room && Vector3.Dot(tip - hand.PalmCentre, offset.normalized) < .02f) ||
                Vector3.Dot((tip - joints[7]).normalized, (joints[7] - joints[5]).normalized) < .65f)
                return false;
            var probe = room ? ray : new Ray(eyes.position, offset.normalized);
            if (!m_Gaze.Peek(probe, out var hit, out var distance) || distance > 3f ||
                !GazePointer.IsInteractive(hit) || hit.GetComponentInParent<GazeCanvas>() == null)
                return false;
            gap = room ? depth : TouchDepth(distance) - depth;
            if (!room && (gap < -.10f || gap > .14f)) return false;
            button = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
            ray = probe;
            return true;
        }

        // For the [Cursor] line every k_StatsSeconds: how long the hand pointed, how often the head took
        // over, and how much the cursor shook while the hand was nearly still (under k_StillDegrees/s).
        const float k_StatsSeconds = 10f;
        const float k_StillDegrees = 4f;
        float m_StatsStart = -1f;
        float m_HandSeconds;
        int m_Handovers;
        double m_StillSquares;
        int m_StillFrames;
        Vector3 m_LastShown;

        // Whether the hand is the pointer right now (false: the head and a tap are).
        public bool IsActive => m_Active;

        // Which of HandTracker.Hands is the cursor hand, or -1 while no hand points.
        public int CursorHand => m_Active ? m_Hand : -1;

        // A hand's own filtered aim (camera through its palm centre, lifted), whether or not it holds the
        // cursor: a held prop aims with it (design.md 6, props), since the wrist's turn is too noisy.
        public bool TryGetAim(int hand, out Ray ray)
        {
            if (hand >= 0 && hand < m_Aims.Length && m_Aims[hand].Has)
            {
                ray = m_Aims[hand].Ray;
                return true;
            }
            ray = default;
            return false;
        }

        // The hand became the pointer (true), or was lost and the head took over (false).
        public event System.Action<bool> ActiveChanged;

        // Whether a hand (HandTracker.Hands' index) is busy and doesn't point (design.md 6): holding a
        // prop (BBGrabber) for now; palm-up and near touch join it. Null: no hand is ever busy.
        public static System.Func<int, bool> IsBusy;

        void OnEnable() => PinchRouter.Beginning += OnPinchBeginning;

        void OnDisable()
        {
            PinchRouter.Beginning -= OnPinchBeginning;
            HideForeground();
            room = false;
            Shader.SetGlobalVector(RoomTip, Vector4.zero);
            SetActive(false);
        }

        void Update()
        {
            LogStats();
            bool passthrough = m_Fusion && m_Fusion.EyesAtCamera;
            if (passthrough != room)
            {
                room = passthrough;
                if (!room) HideForeground();
                else if (!foreground) foreground = BBRoomHand.Create();
                SetActive(false);
                foreach (var aim in m_Aims)
                {
                    aim.Has = false;
                    aim.Filter.Reset();
                    aim.History.Clear();
                }
            }
            var now = Time.unscaledTime;
            var eyes = m_Gaze.transform;
            var tracking = m_Tracker != null && m_Tracker.isActiveAndEnabled;
            for (var i = 0; i < m_Aims.Length; i++)
                UpdateAim(i, tracking, eyes, now);

            if (m_Active && m_Hand >= 0 && !m_Aims[m_Hand].Has)
            {
                m_Gaze.CancelPress();
                SetActive(false);
            }
            if (tracking)
            {
                int first = m_Tracker.Primary.Index;
                int other = 1 - first;
                if (!m_Aims[first].Has && m_Aims[other].Has) m_Tracker.SetPrimary(other);
                TakeCursorOnPinch(now);
            }
            var primary = tracking ? m_Tracker.Primary.Index : -1;
            if (primary >= 0 && IsBusy != null && IsBusy(primary))
            {
                // The other hand points instead, if it's seen and free; else no hand does.
                var other = 1 - primary;
                if (m_Tracker.Hands.Length > 1 && m_Aims[other].Has && !IsBusy(other))
                {
                    m_Tracker.SetPrimary(other);
                    primary = other;
                }
                else
                {
                    primary = -1;
                }
            }
            if (primary >= 0 && m_Aims[primary].Has)
            {
                if (primary != m_Hand)
                    SwitchTo(primary);
                m_Ray = room ? m_Aims[primary].Ray : Stick(m_Aims[primary].Ray);
                SetActive(true);
            }
            else if (m_Active)
            {
                SetActive(false);
            }

            if (!m_Active)
                return;

            UpdatePinch();
            var shown = m_Ray;
            if (m_Pinched)
            {
                shown = m_LockedRay;
            }
            else if (m_Return < 1f)
            {
                m_Return = 1f - (1f - m_Return) * Mathf.Exp(-Time.unscaledDeltaTime / k_ReturnSeconds);
                shown = new Ray(m_Ray.origin, Vector3.Slerp(m_LockedRay.direction, m_Ray.direction, m_Return));
            }
            GameObject button = null;
            float gap = 0f;
            m_Touching = primary >= 0 && m_Aims[primary].Has && TryFinger(eyes, ref shown, out button, out gap);
            m_Gaze.RayOverride = shown;
            var sample = m_Tracker.Primary;
            bool fresh = sample.ResultCount != lastTouchResult;
            lastTouchResult = sample.ResultCount;
            if (!m_Touching)
            {
                m_Press.Reset();
                roomPress.Step(null, 0, 0);
            }
            if (fresh && m_Touching && (room ? roomPress.Step(button, gap, sample.ObservedAt)
                                             : m_Press.Step(button, gap, sample.ObservedAt)))
            {
                m_Gaze.UpdateGaze();
                if (m_Gaze.Target != null && ExecuteEvents.GetEventHandler<IPointerClickHandler>(m_Gaze.Target) == button &&
                    PinchRouter.TryTouch(m_Gaze))
                {
                    m_FlashUntil = now + .13f;
                    Debug.Log("[Touch] Fingertip press");
                }
            }
            Measure(shown.direction);
        }

        void Measure(Vector3 shown)
        {
            var dt = Time.unscaledDeltaTime;
            m_HandSeconds += dt;
            if (m_LastShown != Vector3.zero && dt > 0f)
            {
                var step = Vector3.Angle(m_LastShown, shown);
                if (step / dt < k_StillDegrees)
                {
                    m_StillSquares += step * step;
                    m_StillFrames++;
                }
            }
            m_LastShown = shown;
        }

        void LogStats()
        {
            var now = Time.unscaledTime;
            if (m_StatsStart < 0f)
                m_StatsStart = now;
            if (now - m_StatsStart < k_StatsSeconds)
                return;
            if (m_HandSeconds > 0f || m_Handovers > 0)
            {
                var shake = m_StillFrames > 0 ? System.Math.Sqrt(m_StillSquares / m_StillFrames) : 0.0;
                Debug.Log($"[Cursor] The hand pointed {m_HandSeconds / (now - m_StatsStart) * 100f:F0}% of the last " +
                          $"{now - m_StatsStart:F0} s; {m_Handovers} handovers to the head; still-hand shake " +
                          $"{shake:F3} deg per frame over {m_StillFrames} frames");
            }
            m_StatsStart = now;
            m_HandSeconds = 0f;
            m_Handovers = 0;
            m_StillSquares = 0;
            m_StillFrames = 0;
        }

        void UpdateAim(int index, bool tracking, Transform eyes, float now)
        {
            var aim = m_Aims[index];
            var hand = tracking && index < m_Tracker.Hands.Length ? m_Tracker.Hands[index] : null;
            if (hand == null || !hand.FreshAt(now) || (m_Feed && !m_Feed.Usable(index)))
            {
                if (aim.Has)
                {
                    aim.Has = false;
                    aim.Filter.Reset();
                    aim.History.Clear();
                }
                return;
            }
            var raw = room ? RoomDirection(eyes.position, hand.Joints[8]) : Aim(hand.CameraPosition, hand.PalmCentre);
            var filtered = aim.Filter.Sample(hand.ResultCount, hand.ObservedAt, raw);
            aim.Ray = new Ray(eyes.position, filtered);
            aim.History.Add(now, aim.Ray);
            aim.Has = true;
        }

        // A hand's pointing direction: from the camera through its palm centre, tilted up k_LiftDegrees.
        // The direction to a joint is its pixel's ray, so the hand's distance doesn't change it. Pure,
        // for testing.
        public static Vector3 Aim(Vector3 camera, Vector3 palmCentre)
        {
            var toHand = palmCentre - camera;
            if (toHand.sqrMagnitude < 1e-6f)
                return Vector3.forward;
            toHand.Normalize();
            var yaw = Mathf.Atan2(toHand.x, toHand.z) * Mathf.Rad2Deg;
            var pitch = Mathf.Asin(Mathf.Clamp(toHand.y, -1f, 1f)) * Mathf.Rad2Deg;
            return Direction(yaw, Mathf.Min(pitch + k_LiftDegrees, 85f));
        }

        public static Vector3 Direction(float yawDegrees, float pitchDegrees) =>
            Quaternion.Euler(-pitchDegrees, yawDegrees, 0f) * Vector3.forward;

        // The other hand takes the cursor with a fresh pinch while the cursor hand isn't pinching.
        void TakeCursorOnPinch(float now)
        {
            if (m_Feed == null || !m_Active || m_Hand < 0 || m_Tracker.Hands.Length < 2)
                return;
            var other = 1 - m_Hand;
            if (!m_Aims[other].Has || !m_Feed.IsPinchingHand(other) || m_Feed.IsPinchingHand(m_Hand))
                return;
            var started = m_Feed.PinchStartedAt(other);
            if (started <= m_SwitchedAt || started != now || m_Feed.Released(m_Hand))
                return;
            m_Tracker.SetPrimary(other);
            Debug.Log($"[Cursor] The {m_Feed.SideOf(other)} hand pinched: it has the cursor");
        }

        void SwitchTo(int hand)
        {
            m_Press.Reset();
            m_VisibleControl = null;
            roomPress.Step(null, 0, 0);
            lastTouchResult = -1;
            m_Hand = hand;
            m_SwitchedAt = Time.unscaledTime;
            m_Sticky = null;
            m_Return = 1f;
            // The new hand's pinch, if it brought one, is aimed from its own history (OnPinchBeginning).
            m_Pinched = false;
        }

        void LateUpdate()
        {
            // The head's reticle shows a hand is seen too, so it's clear a pinch will register.
            if (m_Gaze.Reticle != null)
                m_Gaze.Reticle.HandSeen = m_Active;
            var shown = m_Active && m_Gaze.RayOverride.HasValue;
            // Record exactly what the wearer saw, including a projected fingertip.
            // Raw palm history is a poor substitute as fingers curl to pinch.
            if (shown && !m_Pinched && m_Hand >= 0 && m_Aims[m_Hand].Has &&
                (!m_Feed || !m_Feed.Closing(m_Hand)))
            {
                m_VisibleControl = GazePointer.IsInteractive(m_Gaze.Target) &&
                    m_Gaze.Target.GetComponentInParent<GazeCanvas>() ? m_Gaze.Target : null;
                m_VisibleRay = m_Gaze.RayOverride.Value;
                m_VisibleHand = m_Hand;
                m_VisibleAt = Time.unscaledTime;
            }
            Vector4 contact = Vector4.zero;
            Vector3 indicator = default;
            if (room && shown && m_Hand >= 0 && m_Aims[m_Hand].Has)
            {
                var tip = m_Tracker.Hands[m_Hand].Joints[8];
                float power = m_Pinched || Time.unscaledTime < m_FlashUntil ? 1f :
                    GazePointer.IsInteractive(m_Gaze.Target) ? .8f : .25f;
                indicator = ContactPoint(m_Gaze.RayOverride.Value, m_Gaze.TargetDistance, tip,
                    GazePointer.IsInteractive(m_Gaze.Target));
                contact = new Vector4(tip.x, tip.y, tip.z, power);
            }
            Shader.SetGlobalVector(RoomTip, contact);
            if (room && foreground && m_Tracker && m_Tracker.isActiveAndEnabled && m_Tracker.TrackedCount > 0)
            {
                foreground.gameObject.SetActive(true);
                foreground.Draw(m_Tracker, m_Gaze.transform, m_Hand, contact.w, indicator);
                DrawingRoomHand = true;
                if (shown && GazePointer.IsInteractive(m_Gaze.Target)) RoomHoverFrames++;
            }
            else if (DrawingRoomHand) HideForeground();
            ShowCursor(shown && !room);
            ShowOther(shown && !room && !m_Touching);
        }

        void ShowCursor(bool shown)
        {
            if (m_Cursor != null && m_Cursor.gameObject.activeSelf != shown)
                m_Cursor.gameObject.SetActive(shown);
            if (m_RayLine != null) m_RayLine.enabled = shown && !m_Touching;
            if (!shown)
                return;
            var ray = m_Gaze.RayOverride.Value;
            if (m_Cursor != null)
            {
                var pivot = m_Cursor.transform.parent;
                pivot.SetPositionAndRotation(ray.origin, Quaternion.LookRotation(ray.direction, m_Gaze.transform.up));
                m_Cursor.SetTarget(m_Gaze.TargetDistance, GazePointer.IsInteractive(m_Gaze.Target));
                m_Cursor.HandSeen = true;
                m_Cursor.Pressed = m_Pinched || Time.unscaledTime < m_FlashUntil;
            }
            if (m_RayLine != null && !m_Touching)
            {
                // From the hand's pinch point as shown now (not the locked aim), fading out 60% of the way.
                var from = m_Tracker.Primary.IsTracking ? m_Tracker.Primary.PinchPoint : ray.origin;
                var to = ray.origin + ray.direction * m_Gaze.TargetDistance;
                m_RayLine.SetPosition(0, from);
                m_RayLine.SetPosition(1, Vector3.Lerp(from, to, 0.6f));
            }
        }

        // The other hand's faint dot where it points: no ring, no hover, nothing reacts to it.
        void ShowOther(bool cursorShown)
        {
            if (m_OtherCursor == null)
                return;
            var other = m_Hand >= 0 ? 1 - m_Hand : -1;
            var shown = cursorShown && other >= 0 && m_Aims[other].Has;
            if (m_OtherCursor.gameObject.activeSelf != shown)
                m_OtherCursor.gameObject.SetActive(shown);
            if (!shown)
                return;
            var ray = m_Aims[other].Ray;
            var distance = m_Gaze.Peek(ray, out _, out var hitDistance) ? hitDistance : 3f;
            var pivot = m_OtherCursor.transform.parent;
            pivot.SetPositionAndRotation(ray.origin, Quaternion.LookRotation(ray.direction, m_Gaze.transform.up));
            m_OtherCursor.SetTarget(distance, false);
            m_OtherCursor.HandSeen = true;
            m_OtherCursor.Alpha = k_OtherAlpha;
        }

        // Settles the ray on a control within k_StickyDegrees when it's on none, and keeps it on the one
        // it settled on until past k_StickyReleaseDegrees.
        Ray Stick(Ray ray)
        {
            if (m_Gaze.Peek(ray, out var hit, out _) && GazePointer.IsInteractive(hit))
            {
                m_Sticky = null;
                return ray;
            }
            var reach = m_Sticky != null ? k_StickyReleaseDegrees : k_StickyDegrees;
            var up = Vector3.Cross(ray.direction, Vector3.right).sqrMagnitude > 1e-4f ? Vector3.up : Vector3.forward;
            var basis = Quaternion.LookRotation(ray.direction, up);
            for (var step = 1; step <= 2; step++)
            {
                var degrees = reach * step / 2f;
                for (var i = 0; i < k_StickyRing.Length; i++)
                {
                    var offset = k_StickyRing[i] * degrees;
                    var probe = new Ray(ray.origin, basis * Quaternion.Euler(-offset.y, offset.x, 0f) * Vector3.forward);
                    if (!m_Gaze.Peek(probe, out var near, out _) || !GazePointer.IsInteractive(near))
                        continue;
                    if (m_Sticky != null && near != m_Sticky && step == 1)
                        continue;
                    m_Sticky = near;
                    return probe;
                }
            }
            m_Sticky = null;
            return ray;
        }

        void UpdatePinch()
        {
            var pinched = m_Feed != null && m_Hand >= 0 && m_Feed.IsPinchingHand(m_Hand);
            if (pinched == m_Pinched)
                return;
            if (pinched)
                Lock();
            else
                m_Return = 0f;
            m_Pinched = pinched;
        }

        // A pinch is closing: its click goes where the cursor was before the fingers moved.
        void OnPinchBeginning(PinchSource source, GazePointer gaze)
        {
            if (!m_Active || gaze != m_Gaze)
                return;
            Lock();
            m_Pinched = true;
            m_Gaze.RayOverride = m_LockedRay;
            m_Gaze.UpdateGaze();
        }

        // Prefer the control actually displayed just before closure. A new
        // cursor owner uses its own history, never the previous hand's hover.
        void Lock()
        {
            float at = m_Feed && m_Hand >= 0 && m_Feed.IsPinchingHand(m_Hand)
                ? m_Feed.AimBeforePinch(m_Hand) : Time.unscaledTime;
            if (m_VisibleControl && m_VisibleHand == m_Hand && Mathf.Abs(at - m_VisibleAt) <= .10f &&
                Time.unscaledTime - m_VisibleAt <= .17f && m_Gaze.Peek(m_VisibleRay, out var hit, out _) &&
                SameButton(hit, m_VisibleControl) && GazePointer.IsInteractive(hit))
            {
                m_LockedRay = m_VisibleRay;
                return;
            }
            var history = m_Hand >= 0 ? m_Aims[m_Hand].History : null;
            m_LockedRay = history != null && history.TryGetAt(at, out var before)
                ? (room ? before : Stick(before)) : m_Ray;
        }

        void SetActive(bool active)
        {
            if (m_Active == active)
                return;
            m_Active = active;
            m_Pinched = false;
            m_Sticky = null;
            if (!active)
            {
                m_Press.Reset();
                roomPress.Step(null, 0f, 0f);
                m_Touching = false;
                m_Handovers++;
                m_LastShown = Vector3.zero;
                m_VisibleControl = null;
                lastTouchResult = -1;
                m_Hand = -1;
                if (m_Gaze != null)
                    m_Gaze.RayOverride = null;
            }
            Debug.Log(active ? "[Cursor] Hand seen: the hand is the pointer" : "[Cursor] Hand not seen: the head points, tap to click");
            ActiveChanged?.Invoke(active);
        }
    }
}
