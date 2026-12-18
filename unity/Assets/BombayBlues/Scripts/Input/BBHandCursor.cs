using CardboardXR.Hands;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using UnityEngine;

namespace BombayBlues.Input
{
    // The active palm is the pointer. A single dot sits on the XR palm joint.
    // Use the same joint for hit testing and freeze the current hit on pinch.
    // HandTracker runs first, then this component, then pinch dispatch.
    [DefaultExecutionOrder(-118)]
    public class BBHandCursor : MonoBehaviour
    {
        const float k_LostSeconds = 0.5f;
        // A pinch by the other hand this recent takes the cursor.
        const float k_SwitchWindowSeconds = 0.25f;

        [SerializeField] HandTracker m_Tracker;
        [SerializeField] HandSubsystemFeed m_Feed;
        [SerializeField] GazePointer m_Gaze;
        [Tooltip("The cursor dot: a GazeReticle on a quad, child of this object's pivot.")]
        [SerializeField] GazeReticle m_Cursor;
        sealed class HandAim
        {
            public Ray Ray;
            public bool Has;
            public Vector3 Palm;
        }

        readonly HandAim[] m_Aims = { new(), new() };
        float m_LastSeen = float.NegativeInfinity;
        bool m_Active;
        bool m_Pinched;
        int m_Hand = -1;
        float m_SwitchedAt = float.NegativeInfinity;
        Ray m_Ray;
        Ray m_LockedRay;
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

        // Dragging and held props follow the same palm direction as selection.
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
            SetActive(false);
            if (m_Cursor) m_Cursor.gameObject.SetActive(false);
        }

        void Update()
        {
            LogStats();
            var now = Time.unscaledTime;
            var eyes = m_Gaze.transform;
            var tracking = m_Tracker != null && m_Tracker.isActiveAndEnabled;
            for (var i = 0; i < m_Aims.Length; i++)
                UpdateAim(i, tracking, eyes);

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
                m_Ray = m_Aims[primary].Ray;
                SetActive(true);
            }
            else if (m_Active && now - m_LastSeen > k_LostSeconds)
            {
                SetActive(false);
            }

            if (!m_Active)
                return;

            UpdatePinch();
            var shown = m_Pinched ? m_LockedRay : m_Ray;
            // The cursor keeps its place for a moment while the hand is briefly lost.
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

        void UpdateAim(int index, bool tracking, Transform eyes)
        {
            var aim = m_Aims[index];
            var hand = tracking && index < m_Tracker.Hands.Length ? m_Tracker.Hands[index] : null;
            aim.Has = hand != null && hand.IsTracking;
            if (!aim.Has) return;
            // Reuse the already filtered and predicted joints that drive the visible mesh.
            // Extra angular smoothing here would put the pointer behind the hand.
            aim.Palm = HandSkeleton.PalmPosition(hand.Joints);
            aim.Ray = new Ray(eyes.position, Aim(eyes.position, aim.Palm));
        }

        public static Vector3 Aim(Vector3 eyes, Vector3 palmCentre)
        {
            var delta = palmCentre - eyes;
            return delta.sqrMagnitude < 1e-6f ? Vector3.forward : delta.normalized;
        }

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
            m_Pinched = false;
        }

        void LateUpdate()
        {
            if (!m_Cursor) return;
            bool shown=m_Active && m_Gaze.enabled && m_Hand>=0 && m_Aims[m_Hand].Has;
            if (m_Cursor.gameObject.activeSelf!=shown) m_Cursor.gameObject.SetActive(shown);
            if (!shown) return;
            var palm=m_Aims[m_Hand].Palm;
            var eyes=m_Gaze.transform;
            var direction=Aim(eyes.position,palm);
            // Reticle has a minimum target distance. Offset its pivot so the
            // marker still lands on the hand even inside that distance.
            float depth=Mathf.Max(.3f,Vector3.Distance(eyes.position,palm));
            m_Cursor.transform.parent.SetPositionAndRotation(palm-direction*depth,
                Quaternion.LookRotation(direction,eyes.up));
            m_Cursor.SetTarget(depth,GazePointer.IsInteractive(m_Gaze.Target));
            m_Cursor.HandSeen=true;
            m_Cursor.Pressed=m_Pinched;
        }

        void UpdatePinch()
        {
            var pinched = m_Feed != null && m_Hand >= 0 && m_Feed.IsPinchingHand(m_Hand);
            if (pinched == m_Pinched)
                return;
            if (pinched)
                Lock();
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

        void Lock() => m_LockedRay = m_Ray;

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
                m_Hand = -1;
                if (m_Gaze != null)
                    m_Gaze.RayOverride = null;
            }
            Debug.Log(active ? "[Cursor] Hand seen: the hand is the pointer" : "[Cursor] Hand not seen: the head points, tap to click");
            ActiveChanged?.Invoke(active);
        }
    }
}
