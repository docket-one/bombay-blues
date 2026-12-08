using CardboardXR.Hands;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace BombayBlues.Input
{
    // The hand is the cursor (founder rule, design.md section 6). While the camera sees a hand, the
    // pointer that hovers and clicks (GazePointer) aims along the hand's ray instead of the head's, and a
    // cursor dot shows where it lands, with a thin ray from the hand to it. When no hand has been seen
    // for k_LostSeconds, the pointer goes back to the head and the reticle at the view's centre, with a
    // tap or the headset button to click; the hand takes over again by itself as soon as it's seen.
    //
    // How each hand points (design.md 6, "Follows the hand"): from a virtual shoulder through the point
    // between its thumb and index fingertips, tilted up k_LiftDegrees so a relaxed hand at chest height
    // points at the windows; no gain around a fixed direction, so the cursor stays with the hand
    // wherever the head turns. Smoothed with a One Euro filter (steady when slow, quick when fast).
    //
    // Two hands, one cursor (design.md 6): the cursor hand is HandTracker.Primary. Only it hovers and
    // clicks; the other hand shows a faint dot where it points. When the other hand pinches while the
    // cursor hand isn't pinching, it becomes the cursor hand on that pinch, and the click lands where it
    // pointed (its own aim history). A cursor hand holding a pinch is never interrupted.
    //
    // Within k_StickyDegrees of a control the cursor settles on it, and lets go past
    // k_StickyReleaseDegrees. As a pinch closes (PinchRouter.Beginning) the click is aimed from
    // k_LockSeconds before, since closing the fingers moves the point between them; the cursor stays
    // there while the pinch is held. Values from design/tokens.json interaction.*. Runs after
    // HandTracker (-120) and before HandSubsystemFeed (-115) and BBHandPinch (-110). Logs [Cursor].
    [DefaultExecutionOrder(-118)]
    public class BBHandCursor : MonoBehaviour
    {
        // tokens: interaction.shoulderDropM, shoulderSideM, rayLiftDeg, otherHandDotAlpha, rayWidthMm.
        const float k_ShoulderDrop = 0.15f;
        const float k_ShoulderSide = 0.18f;
        const float k_LiftDegrees = 10f;
        const float k_OtherAlpha = 0.4f;
        // tokens: interaction.oneEuro, in degrees.
        const float k_MinCutoff = 1f;
        const float k_Beta = 0.02f;
        const float k_DerivativeCutoff = 1f;
        // tokens: interaction.stickyDeg, stickyReleaseDeg, lostHandMs.
        const float k_StickyDegrees = 2f;
        const float k_StickyReleaseDegrees = 3f;
        const float k_LostSeconds = 0.5f;
        // How far back a click aims from: before the fingers started closing. CardboardXR measured a
        // median 5.6 degree swing of the fingertip point as a pinch closes.
        const float k_LockSeconds = 0.2f;
        const float k_HistorySeconds = 0.5f;
        // How quickly the cursor eases back onto the hand after a pinch, as a time constant.
        const float k_ReturnSeconds = 0.08f;
        // A pinch by the other hand this recent takes the cursor.
        const float k_SwitchWindowSeconds = 0.25f;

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
            public readonly OneEuroFilter Filter = new(k_MinCutoff, k_Beta, k_DerivativeCutoff);
            public readonly AimHistory History = new(k_HistorySeconds);
            public Ray Ray;
            public bool Has;
            public float LastYaw;
        }

        readonly HandAim[] m_Aims = { new(), new() };
        float m_LastSeen = float.NegativeInfinity;
        bool m_Active;
        bool m_Pinched;
        int m_Hand = -1;
        float m_SwitchedAt = float.NegativeInfinity;
        Ray m_Ray;
        Ray m_LockedRay;
        float m_Return = 1f;
        GameObject m_Sticky;

        // Whether the hand is the pointer right now (false: the head and a tap are).
        public bool IsActive => m_Active;

        // Which of HandTracker.Hands is the cursor hand, or -1 while no hand points.
        public int CursorHand => m_Active ? m_Hand : -1;

        // The hand became the pointer (true), or was lost and the head took over (false).
        public event System.Action<bool> ActiveChanged;

        // Whether a hand (HandTracker.Hands' index) is busy and doesn't point (design.md 6): holding a
        // prop (BBGrabber) for now; palm-up and near touch join it. Null: no hand is ever busy.
        public static System.Func<int, bool> IsBusy;

        void OnEnable() => PinchRouter.Beginning += OnPinchBeginning;

        void OnDisable()
        {
            PinchRouter.Beginning -= OnPinchBeginning;
            SetActive(false);
        }

        void Update()
        {
            var now = Time.unscaledTime;
            var eyes = m_Gaze.transform;
            var tracking = m_Tracker != null && m_Tracker.isActiveAndEnabled;
            for (var i = 0; i < m_Aims.Length; i++)
                UpdateAim(i, tracking, eyes, now);

            if (tracking)
                TakeCursorOnPinch(now);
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
                m_LastSeen = now;
                m_Ray = Stick(m_Aims[primary].Ray);
                SetActive(true);
            }
            else if (m_Active && now - m_LastSeen > k_LostSeconds)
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
            // The cursor keeps its place for a moment while the hand is briefly lost.
            m_Gaze.RayOverride = shown;
        }

        void UpdateAim(int index, bool tracking, Transform eyes, float now)
        {
            var aim = m_Aims[index];
            var hand = tracking && index < m_Tracker.Hands.Length ? m_Tracker.Hands[index] : null;
            if (hand == null || !hand.IsTracking)
            {
                if (aim.Has)
                {
                    aim.Has = false;
                    aim.Filter.Reset();
                    aim.History.Clear();
                }
                return;
            }
            var side = m_Feed != null ? m_Feed.SideOf(index) : Handedness.Invalid;
            var sign = side == Handedness.Right ? 1f : side == Handedness.Left ? -1f : 0f;
            var direction = Aim(eyes.position, eyes.eulerAngles.y, hand.PinchPoint, sign);
            var yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            var pitch = Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
            // Kept continuous across north for the filter.
            yaw = aim.Has ? aim.LastYaw + Mathf.DeltaAngle(aim.LastYaw, yaw) : yaw;
            aim.LastYaw = yaw;
            var filtered = aim.Filter.Filter(new Vector3(yaw, pitch, 0f), now);
            aim.Ray = new Ray(hand.PinchPoint, Direction(filtered.x, filtered.y));
            aim.History.Add(now, aim.Ray);
            aim.Has = true;
        }

        // A hand's pointing direction: from its shoulder (k_ShoulderDrop below the eyes and k_ShoulderSide
        // to its side, turning with the head's yaw; side is +1 right, -1 left, 0 unknown) through its pinch
        // point, tilted up k_LiftDegrees. Pure, for testing.
        public static Vector3 Aim(Vector3 eyes, float headYawDegrees, Vector3 pinchPoint, float side)
        {
            var shoulder = eyes + Quaternion.Euler(0f, headYawDegrees, 0f) * new Vector3(side * k_ShoulderSide, -k_ShoulderDrop, 0f);
            var toHand = pinchPoint - shoulder;
            if (toHand.sqrMagnitude < 1e-6f)
                return Quaternion.Euler(0f, headYawDegrees, 0f) * Vector3.forward;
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
            if (started <= m_SwitchedAt || now - started > k_SwitchWindowSeconds)
                return;
            m_Tracker.SetPrimary(other);
            Debug.Log($"[Cursor] The {m_Feed.SideOf(other)} hand pinched: it has the cursor");
        }

        void SwitchTo(int hand)
        {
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
            ShowCursor(shown);
            ShowOther(shown);
        }

        void ShowCursor(bool shown)
        {
            if (m_Cursor != null && m_Cursor.gameObject.activeSelf != shown)
                m_Cursor.gameObject.SetActive(shown);
            if (m_RayLine != null && m_RayLine.enabled != shown)
                m_RayLine.enabled = shown;
            if (!shown)
                return;
            var ray = m_Gaze.RayOverride.Value;
            if (m_Cursor != null)
            {
                var pivot = m_Cursor.transform.parent;
                pivot.SetPositionAndRotation(ray.origin, Quaternion.LookRotation(ray.direction, m_Gaze.transform.up));
                m_Cursor.SetTarget(m_Gaze.TargetDistance, GazePointer.IsInteractive(m_Gaze.Target));
                m_Cursor.HandSeen = true;
                m_Cursor.Pressed = m_Pinched;
            }
            if (m_RayLine != null)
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

        // The cursor hand's aim from k_LockSeconds ago, settled on a control as it was then.
        void Lock()
        {
            var history = m_Hand >= 0 ? m_Aims[m_Hand].History : null;
            m_LockedRay = history != null && history.TryGetAt(Time.unscaledTime - k_LockSeconds, out var before) ? Stick(before) : m_Ray;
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
                m_Hand = -1;
                if (m_Gaze != null)
                    m_Gaze.RayOverride = null;
            }
            Debug.Log(active ? "[Cursor] Hand seen: the hand is the pointer" : "[Cursor] Hand not seen: the head points, tap to click");
            ActiveChanged?.Invoke(active);
        }
    }
}
