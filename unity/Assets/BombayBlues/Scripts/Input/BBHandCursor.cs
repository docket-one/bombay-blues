using CardboardXR.Hands;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using UnityEngine;

namespace BombayBlues.Input
{
    // The hand is the cursor (founder rule, design.md section 6). While the camera sees a hand, the
    // pointer that hovers and clicks (GazePointer) aims where the hand points instead of where the head
    // looks, and a cursor dot shows it on the windows. When no hand has been seen for k_LostSeconds,
    // the pointer goes back to the head and the reticle at the view's centre, with a tap or the
    // headset button to click; the hand takes over again by itself as soon as it's seen.
    //
    // How it points: the direction from the eyes to the point between the thumb and index fingertips
    // (in 6DoF from HandTracker's 3D joints, in 3DoF from PinchSensor's image through the camera's
    // field of view), turned into yaw and pitch around the zero frame, scaled by k_Gain so a small hand
    // movement covers a whole window, then smoothed with a One Euro filter (steady when slow, quick
    // when fast). Within k_StickyDegrees of a control the cursor settles on it, and it lets go only
    // past k_StickyReleaseDegrees. As a pinch closes (PinchRouter.Beginning) the click is aimed with
    // the cursor from k_LockSeconds before, since closing the fingers moves the point between them;
    // the cursor stays there while the pinch is held. Values from design/tokens.json interaction.*.
    // Runs before HandInteractorRig (-110), which routes 6DoF pinches. Logs [Cursor].
    [DefaultExecutionOrder(-120)]
    public class BBHandCursor : MonoBehaviour
    {
        // tokens: interaction.cursorGain, the gain's knee, and where a resting hand points.
        const float k_Gain = 1.6f;
        const float k_GainKneeDegrees = 30f;
        // A hand held comfortably in the camera's view points about this far below the eyes' level;
        // it maps to the home windows' centre (space3d.windowPitchDeg).
        const float k_RestPitchDegrees = -15f;
        const float k_WindowPitchDegrees = -5f;
        // tokens: interaction.oneEuro, in degrees.
        const float k_MinCutoff = 1f;
        const float k_Beta = 0.02f;
        const float k_DerivativeCutoff = 1f;
        // tokens: interaction.stickyDeg, stickyReleaseDeg, lostHandMs.
        const float k_StickyDegrees = 2f;
        const float k_StickyReleaseDegrees = 3f;
        const float k_LostSeconds = 0.5f;
        // How far back a click aims from: before the fingers started closing. CardboardXR measured a
        // median 5.6 degree swing of the fingertip point as a pinch closes (HandInteractorRig).
        const float k_LockSeconds = 0.2f;
        const float k_HistorySeconds = 0.5f;
        // How quickly the cursor eases back onto the hand after a pinch, as a time constant.
        const float k_ReturnSeconds = 0.08f;
        // The 3DoF pinch sensor's 4:3 camera view, in degrees (as SettingsSummoner uses it).
        const float k_CameraHorizontal = 64f;
        const float k_CameraVertical = 50f;

        static readonly Vector2[] k_StickyRing =
        {
            new(1f, 0f), new(0.707f, 0.707f), new(0f, 1f), new(-0.707f, 0.707f),
            new(-1f, 0f), new(-0.707f, -0.707f), new(0f, -1f), new(0.707f, -0.707f),
        };

        [SerializeField] HeadPoseFusion m_Fusion;
        [SerializeField] HandTracker m_Tracker;
        [SerializeField] PinchSensor m_Sensor;
        [SerializeField] HandSubsystemFeed m_Feed;
        [SerializeField] GazePointer m_Gaze;
        [Tooltip("The cursor dot: a GazeReticle on a quad, child of this object's pivot.")]
        [SerializeField] GazeReticle m_Cursor;

        readonly OneEuroFilter m_Filter = new(k_MinCutoff, k_Beta, k_DerivativeCutoff);
        readonly AimHistory m_History = new(k_HistorySeconds);
        float m_LastSeen = float.NegativeInfinity;
        bool m_Active;
        bool m_Pinched;
        Ray m_Ray;
        Ray m_LockedRay;
        float m_Return = 1f;
        GameObject m_Sticky;
        float m_LastYaw;

        // The zero frame's heading, in degrees: the countdown sets it (BBShell), and the gain works
        // around it, where the home windows are.
        public static float ZeroYaw { get; set; }

        // Whether the 3DoF camera image is upside down, as the palm menu learns from a raised palm.
        public static bool ImageUpsideDown { get; set; }

        // Whether the hand is the pointer right now (false: the head and a tap are).
        public bool IsActive => m_Active;

        // The hand became the pointer (true), or was lost and the head took over (false).
        public event System.Action<bool> ActiveChanged;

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
            if (TryHandDirection(eyes, out var direction))
            {
                if (!m_Active)
                    m_Filter.Reset();
                m_LastSeen = now;
                var raw = Map(direction, ZeroYaw);
                // Kept continuous across north for the filter.
                raw.x = m_Active ? m_LastYaw + Mathf.DeltaAngle(m_LastYaw, raw.x) : raw.x;
                m_LastYaw = raw.x;
                var filtered = m_Filter.Filter(new Vector3(raw.x, raw.y, 0f), now);
                var ray = new Ray(eyes.position, Direction(filtered.x, filtered.y));
                m_History.Add(now, ray);
                m_Ray = Stick(ray);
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
            m_Gaze.RayOverride = new Ray(eyes.position, shown.direction);
        }

        void LateUpdate()
        {
            if (m_Cursor == null)
                return;
            var shown = m_Active;
            if (m_Cursor.gameObject.activeSelf != shown)
                m_Cursor.gameObject.SetActive(shown);
            if (!shown || !m_Gaze.RayOverride.HasValue)
                return;
            var ray = m_Gaze.RayOverride.Value;
            var pivot = m_Cursor.transform.parent;
            pivot.SetPositionAndRotation(ray.origin, Quaternion.LookRotation(ray.direction, m_Gaze.transform.up));
            m_Cursor.SetTarget(m_Gaze.TargetDistance, GazePointer.IsInteractive(m_Gaze.Target));
            m_Cursor.HandSeen = true;
            m_Cursor.Pressed = m_Pinched;
        }

        // Where the hand points from the eyes, in world space, if a hand is seen.
        bool TryHandDirection(Transform eyes, out Vector3 direction)
        {
            direction = default;
            var sixDof = m_Fusion.CurrentMode == HeadPoseFusion.Mode.SixDof;
            if (sixDof && m_Tracker != null && m_Tracker.isActiveAndEnabled && m_Tracker.IsTracking)
            {
                var toHand = m_Tracker.PinchPoint - eyes.position;
                if (toHand.sqrMagnitude < 1e-4f)
                    return false;
                direction = toHand.normalized;
                return true;
            }
            if (!sixDof && m_Sensor != null && m_Sensor.isActiveAndEnabled && m_Sensor.SeesHand)
            {
                var size = m_Sensor.ImageSize;
                if (size.x < 1f || size.y < 1f)
                    return false;
                var landmarks = m_Sensor.ImageLandmarks;
                var between = (landmarks[HandGeometry.ThumbTip] + landmarks[HandGeometry.IndexTip]) / 2f;
                var fraction = new Vector2(between.x / size.x, between.y / size.y);
                if (ImageUpsideDown)
                    fraction = Vector2.one - fraction;
                direction = m_Fusion.transform.rotation * PalmGesture.Ray(fraction, k_CameraHorizontal, k_CameraVertical);
                return true;
            }
            return false;
        }

        // The hand's direction as the cursor's yaw and pitch, in degrees, scaled around the zero frame
        // (ZeroYaw). Pure, for testing.
        public static Vector2 Map(Vector3 direction, float zeroYaw = 0f)
        {
            var yaw = Mathf.DeltaAngle(zeroYaw, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg);
            var pitch = Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
            return new Vector2(zeroYaw + Gain(yaw), Mathf.Clamp(k_WindowPitchDegrees + Gain(pitch - k_RestPitchDegrees), -85f, 85f));
        }

        // k_Gain near the windows, then one to one, so pointing far to the side still works.
        public static float Gain(float degrees)
        {
            var size = Mathf.Abs(degrees);
            var scaled = size <= k_GainKneeDegrees ? size * k_Gain : k_GainKneeDegrees * k_Gain + (size - k_GainKneeDegrees);
            return Mathf.Sign(degrees) * scaled;
        }

        public static Vector3 Direction(float yawDegrees, float pitchDegrees) =>
            Quaternion.Euler(-pitchDegrees, yawDegrees, 0f) * Vector3.forward;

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
            var pinched = m_Fusion.CurrentMode == HeadPoseFusion.Mode.SixDof
                ? m_Feed != null && m_Feed.IsPinching
                : m_Sensor != null && m_Sensor.IsPinched;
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
            m_Gaze.RayOverride = new Ray(m_Gaze.transform.position, m_LockedRay.direction);
            m_Gaze.UpdateGaze();
        }

        void Lock()
        {
            m_LockedRay = m_History.TryGetAt(Time.unscaledTime - k_LockSeconds, out var before) ? Stick(before) : m_Ray;
        }

        void SetActive(bool active)
        {
            if (m_Active == active)
                return;
            m_Active = active;
            m_Pinched = false;
            m_Sticky = null;
            m_History.Clear();
            if (!active && m_Gaze != null)
                m_Gaze.RayOverride = null;
            Debug.Log(active ? "[Cursor] Hand seen: the hand is the pointer" : "[Cursor] Hand not seen: the head points, tap to click");
            ActiveChanged?.Invoke(active);
        }
    }
}
