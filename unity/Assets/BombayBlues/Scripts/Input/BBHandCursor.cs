using CardboardXR.Hands;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BombayBlues.Input
{
    // The apparent midpoint between thumb and index aims. Only a pinch can activate the hand pointer.
    // Display the live contact separately from the locked target during a drag.
    [DefaultExecutionOrder(-118)]
    public class BBHandCursor : MonoBehaviour
    {
        const float k_HistorySeconds = 0.5f;
        // How quickly the cursor eases back onto the hand after a pinch, as a time constant.
        const float k_ReturnSeconds = 0.08f;

        [SerializeField] HeadPoseFusion m_Fusion;
        [SerializeField] HandTracker m_Tracker;
        [SerializeField] HandSubsystemFeed m_Feed;
        [SerializeField] GazePointer m_Gaze;
        [Tooltip("The cursor dot: a GazeReticle on a quad, child of this object's pivot.")]
        [SerializeField] GazeReticle m_Cursor;
        // One hand's aim, kept for both so either can take the cursor with its own history.
        sealed class HandAim
        {
            public readonly BBPointerMotion Filter = new();
            public readonly BBPointerMotion Thumb = new();
            public Vector3 ThumbPoint, IndexPoint;
            public float LastGood;
            public bool Fresh;
            public readonly AimHistory History = new(k_HistorySeconds);
            public Ray Ray;
            public bool Has;
        }

        readonly HandAim[] m_Aims = { new(), new() };
        bool m_Active;
        bool m_Pinched;
        int m_Hand = -1;
        Ray m_Ray;
        Ray m_LockedRay;
        float m_Return = 1f;
        bool room;
        BBRoomHand foreground;
        readonly BBHandVisibility visibility = new();
        Vector3 indexPoint, thumbPoint;
        bool thumbVisible;
        public static bool InPassthrough { get; private set; }
        public static int RoomHoverFrames { get; private set; }

        void OnDestroy()
        {
            if (foreground) Destroy(foreground.gameObject);
        }

        void HideForeground()
        {
            visibility.Reset();
            if (foreground) foreground.gameObject.SetActive(false);
        }

        public static bool SameButton(GameObject a, GameObject b)
        {
            if (!a || !b) return false;
            if (a == b) return true;
            var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(a);
            return handler && handler == ExecuteEvents.GetEventHandler<IPointerClickHandler>(b);
        }

        public static Vector3 ContactPoint(Ray shown, float distance, Vector3 fingertip, bool onControl) =>
            shown.GetPoint(onControl && distance > 0 ? distance : Vector3.Distance(shown.origin, fingertip));

        public static Vector3 RoomDirection(Vector3 eye, Vector3 tip) => (tip - eye).normalized;
        GameObject m_VisibleControl;
        Ray m_VisibleRay;
        float m_VisibleAt;
        int m_VisibleHand;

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

        // Games can read the live aim even while the window pointer is locked.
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

        // A hand holding a prop is unavailable to the window pointer.
        public static System.Func<int, bool> IsBusy;

        void OnEnable() => PinchRouter.Beginning += OnPinchBeginning;

        void OnDisable()
        {
            PinchRouter.Beginning -= OnPinchBeginning;
            foreach (var aim in m_Aims)
            {
                aim.Has = aim.Fresh = false;
                aim.History.Clear();
                aim.Filter.Reset();
                aim.Thumb.Reset();
            }
            HideForeground();
            InPassthrough = room = false;
            ShowCursor(false);
            SetActive(false);
        }

        void Update()
        {
            LogStats();
            bool passthrough = m_Fusion && m_Fusion.EyesAtCamera;
            if (passthrough != room)
            {
                InPassthrough = room = passthrough;
                if (!room) HideForeground();
                else if (!foreground) foreground = BBRoomHand.Create();
                SetActive(false);
                foreach (var aim in m_Aims)
                {
                    aim.Has = false;
                    aim.Filter.Reset();
                    aim.Thumb.Reset();
                    aim.History.Clear();
                }
            }
            var now = Time.unscaledTime;
            var eyes = m_Gaze.transform;
            var tracking = Application.isFocused && m_Tracker != null && m_Tracker.isActiveAndEnabled;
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
                m_Ray = m_Aims[primary].Ray;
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
            m_Gaze.RayOverride = shown;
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
            aim.Fresh = false;
            if (hand != null && aim.Has && !hand.FreshAt(now) && hand.CanHold(now, aim.LastGood)) return;
            // A covered thumb can disarm a pinch without losing the pointer.
            if (hand == null || !hand.FreshAt(now) || !ValidTip(eyes.position,eyes.forward,hand.Joints[8]))
            {
                if (aim.Has)
                {
                    aim.Has = false;
                    aim.Filter.Reset();
                    aim.Thumb.Reset();
                    aim.History.Clear();
                }
                return;
            }
            aim.LastGood = now;
            aim.Fresh = true;
            var indexDelta = hand.MeasuredJoint(8) - eyes.position;
            var thumb = hand.MeasuredJoint(4) - eyes.position;
            if (!ValidTip(eyes.position, eyes.forward, hand.MeasuredJoint(4)) || !hand.ShapeFits)
                thumb = indexDelta;
            if (room)
            {
                aim.ThumbPoint = eyes.position + aim.Thumb.Sample(hand.ResultCount, hand.ObservedAt,
                    thumb.normalized) * thumb.magnitude;
                aim.IndexPoint = eyes.position + aim.Filter.Sample(hand.ResultCount, hand.ObservedAt,
                    indexDelta.normalized) * indexDelta.magnitude;
            }
            var midpoint = AngularMidpoint(eyes.forward, indexDelta, thumb);
            aim.Ray = new Ray(eyes.position, aim.Has
                ? Follow(aim.Ray.direction, midpoint, Time.unscaledDeltaTime) : midpoint);
            aim.History.Add(now, aim.Ray);
            aim.Has = true;
        }

        // Eases the shown aim toward the hand every rendered frame. Within a tremor (k_Tremor) it closes
        // slowly, so the cursor rests; past k_Sweep it all but sits on the hand, so a sweep doesn't lag.
        const float k_Tremor = .25f, k_Sweep = 3f, k_RestRate = 7f, k_SweepRate = 40f;
        public static Vector3 Follow(Vector3 shown, Vector3 hand, float seconds)
        {
            float rate = Mathf.Lerp(k_RestRate, k_SweepRate,
                Mathf.InverseLerp(k_Tremor, k_Sweep, Vector3.Angle(shown, hand)));
            return Vector3.Slerp(shown, hand, 1f - Mathf.Exp(-seconds * rate));
        }

        public static Vector3 AngularMidpoint(Vector3 forward, Vector3 index, Vector3 thumb)
        {
            float a = Mathf.Max(.04f, Vector3.Dot(forward,index));
            float b = Mathf.Max(.04f, Vector3.Dot(forward,thumb));
            return (index / a + thumb / b).normalized;
        }

        public static bool ValidTip(Vector3 eye, Vector3 forward, Vector3 tip)
        {
            float depth = Vector3.Dot(tip - eye,forward);
            return depth > .04f && float.IsFinite((tip-eye).sqrMagnitude);
        }

        public static Vector3 Direction(float yawDegrees, float pitchDegrees) =>
            Quaternion.Euler(-pitchDegrees, yawDegrees, 0f) * Vector3.forward;

        // Only the indicated hand may operate panels. A second hand cannot
        // take a control by pinching outside the visible pointer.
        void SwitchTo(int hand)
        {
            m_VisibleControl = null;
            m_Hand = hand;
            m_Return = 1f;
            m_Pinched = false;
        }

        void LateUpdate()
        {
            // The head's reticle shows a hand is seen too, so it's clear a pinch will register.
            if (m_Gaze.Reticle != null)
                m_Gaze.Reticle.HandSeen = m_Active;
            var shown = m_Active && m_Gaze.RayOverride.HasValue;
            // Record exactly what the wearer saw, including a projected fingertip.
            if (shown && !m_Pinched && m_Hand >= 0 && m_Aims[m_Hand].Fresh &&
                (!m_Feed || !m_Feed.Closing(m_Hand)))
            {
                m_VisibleControl = GazePointer.IsInteractive(m_Gaze.Target) &&
                    m_Gaze.Target.GetComponentInParent<GazeCanvas>() ? m_Gaze.Target : null;
                m_VisibleRay = m_Gaze.RayOverride.Value;
                m_VisibleHand = m_Hand;
                m_VisibleAt = Time.unscaledTime;
            }
            ShowCursor(shown && (!room || !m_Pinched));
            if (!room || !foreground) return;
            if (!Application.isFocused || !m_Tracker || !m_Tracker.isActiveAndEnabled)
            {
                HideForeground();
                return;
            }
            var alpha = visibility.Update(Time.unscaledTime,shown);
            if (alpha <= 0)
            {
                HideForeground();
                return;
            }
            bool hover = shown && GazePointer.IsInteractive(m_Gaze.Target);
            Vector3 target = default;
            if (shown)
            {
                var hand = m_Tracker.Hands[m_Hand];
                var ray = m_Gaze.RayOverride.Value;
                indexPoint = m_Aims[m_Hand].IndexPoint;
                thumbPoint = m_Aims[m_Hand].ThumbPoint;
                thumbVisible = hand.ShapeFits && hand.Presence >= .6f &&
                    ValidTip(ray.origin,m_Gaze.transform.forward,thumbPoint);
                target = ContactPoint(ray,m_Gaze.TargetDistance,hand.Joints[8],m_Gaze.Target != null);
                if (hover) RoomHoverFrames++;
            }
            foreground.gameObject.SetActive(true);
            foreground.Draw(m_Gaze.transform,indexPoint,thumbPoint,target,
                shown && m_Pinched && thumbVisible,hover,thumbVisible,alpha);
        }

        void ShowCursor(bool shown)
        {
            if (m_Cursor != null && m_Cursor.gameObject.activeSelf != shown)
                m_Cursor.gameObject.SetActive(shown);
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
        }

        void UpdatePinch()
        {
            var pinched = m_Feed != null && m_Hand >= 0 && m_Feed.IsPinchingHand(m_Hand);
            if (pinched == m_Pinched)
                return;
            if (pinched)
                Lock();
            else
                m_Return = room ? 1f : 0f;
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
            if (m_VisibleControl && m_VisibleHand == m_Hand && Mathf.Abs(at - m_VisibleAt) <= .16f &&
                Vector3.Angle(m_VisibleRay.direction,m_Ray.direction) < 6f &&
                Time.unscaledTime - m_VisibleAt <= .22f && m_Gaze.Peek(m_VisibleRay, out var hit, out _) &&
                SameButton(hit, m_VisibleControl) && GazePointer.IsInteractive(hit))
            {
                m_LockedRay = m_VisibleRay;
                return;
            }
            var history = m_Hand >= 0 ? m_Aims[m_Hand].History : null;
            m_LockedRay = history != null && history.TryGetAt(at, out var before)
                ? before : m_Ray;
        }

        void SetActive(bool active)
        {
            if (m_Active == active)
                return;
            m_Active = active;
            m_Pinched = false;
            if (!active)
            {
                m_Handovers++;
                m_LastShown = Vector3.zero;
                m_VisibleControl = null;
                m_Hand = -1;
                if (m_Gaze != null)
                    m_Gaze.RayOverride = null;
            }
            Debug.Log(active ? "[Cursor] Hand seen: the hand is the pointer" : "[Cursor] Hand not seen: the head points, tap to click");
            ActiveChanged?.Invoke(active);
        }
    }
}
