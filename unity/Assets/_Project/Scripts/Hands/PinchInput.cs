using CardboardXR.Interaction;
using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Hands
{
    // Gaze and pinch are the app's main input everywhere: the head aims, a pinch clicks, and a screen
    // tap still works too. In 6DoF, hand tracking (HandTracker, through HandInteractorRig) turns a
    // pinch into a click and also picks things up. In 3DoF there's no AR session to track the hand
    // with, so PinchSensor watches a plain camera feed for pinches instead. This runs it whenever the
    // app is in 3DoF and nothing else has the camera: it lets go of the camera just before 6DoF starts
    // the AR session, and waits k_HandoffSeconds after 6DoF ends before taking it back, since the
    // camera can come up silent if reopened at once. Pinching is always on: it's the app's input, and
    // a switch for it in the settings panel got pressed by accident, leaving only a screen tap to
    // switch it back. (The detector already slows to a few checks a second with no hand in view.) The
    // "pinch 0" launch option turns it off, for measuring its heat. It's for 3DoF only: in 6DoF, hand
    // tracking is part of what each demo asks for (DemoRequirements.Hands). The reticle turns
    // light blue while a hand is in view in either mode, so it's clear a pinch will register. When no
    // hand is seen, Bombay Blues' hand cursor says so (BBHandCursor and its toast). Put it on the XR
    // Origin. Logs [Pinch].
    public class PinchInput : MonoBehaviour
    {
        const float k_HandoffSeconds = 1f;

        [SerializeField] HeadPoseFusion m_Fusion;
        [SerializeField] PinchSensor m_Sensor;
        [SerializeField] HandTracker m_Tracker;
        [SerializeField] GazePointer m_Gaze;

        bool m_On = true;
        float m_ThreeDofSince;

        // Whether pinching clicks: always, unless the "pinch 0" launch option says otherwise.
        public bool IsOn => m_On;

        // Bombay Blues' Hands switch: off frees the camera, so the display can go back to 120 Hz.
        public void SetOn(bool on)
        {
            m_On = on;
            Debug.Log($"[Pinch] Pinch to click {(m_On ? "on" : "off")}");
        }

        void Awake()
        {
            m_On = LaunchOptions.GetInt("pinch", 1) != 0;
        }

        void OnEnable()
        {
            m_Fusion.ModeChanging += OnModeChanging;
            m_ThreeDofSince = Time.unscaledTime;
            Debug.Log($"[Pinch] Pinch to click {(m_On ? "on" : "off")}");
        }

        void OnDisable()
        {
            m_Fusion.ModeChanging -= OnModeChanging;
            m_Sensor.enabled = false;
        }

        void OnModeChanging(HeadPoseFusion.Mode next)
        {
            if (next == HeadPoseFusion.Mode.SixDof)
                m_Sensor.enabled = false;
            else
                m_ThreeDofSince = Time.unscaledTime;
        }

        void Update()
        {
            var threeDof = m_Fusion.CurrentMode == HeadPoseFusion.Mode.ThreeDof;
            var wanted = m_On && threeDof && Time.unscaledTime - m_ThreeDofSince >= k_HandoffSeconds;
            if (m_Sensor.enabled != wanted)
                m_Sensor.enabled = wanted;

            var handSeen = threeDof
                ? m_Sensor.enabled && m_Sensor.SeesHand
                : m_Tracker.isActiveAndEnabled && m_Tracker.IsTracking;
            if (m_Gaze.Reticle != null)
                m_Gaze.Reticle.HandSeen = handSeen;
        }
    }
}
