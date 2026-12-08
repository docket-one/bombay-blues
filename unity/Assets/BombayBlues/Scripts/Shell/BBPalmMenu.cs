using BombayBlues.Input;
using BombayBlues.UI;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.UI;

namespace BombayBlues.Shell
{
    // The palm menu (plan M1 28-29), replacing CardboardXR's gear toolbar. Turn your palm toward you and
    // a round menu button appears between your thumb and index finger, following the hand:
    //   - pinch while it shows: quick settings open in front of you (Home, Recenter, switches);
    //   - keep the palm up for k_HoldSeconds: a ring fills around the button and you recenter.
    // Which hand pipeline is used follows the mode: in 6DoF HandTracker's 3D joints place the button;
    // in 3DoF PinchSensor only sees the hand in the image, so the button goes in that direction at
    // k_ButtonDistance. The palm test is PalmGesture's, on the image (ported from CardboardXR's
    // SettingsSummoner, with the image's upright vote). Logs [Palm].
    [DefaultExecutionOrder(-115)]
    public class BBPalmMenu : MonoBehaviour
    {
        const float k_ButtonDistance = 0.4f;
        const float k_CameraHorizontal = 64f;
        const float k_CameraVertical = 50f;
        const float k_InFront = 0.03f;
        const int k_ThumbJoint = 3;
        const int k_IndexJoint = 6;
        const int k_MiddleKnuckle = 9;
        const float k_VoteRate = 0.1f;
        // tokens: interaction.palmHoldMs, plus the moment it takes to notice the palm.
        const float k_HoldSeconds = 1.5f;
        const float k_ButtonDp = 48f;

        HeadPoseFusion m_Fusion;
        HandTracker m_Tracker;
        PinchSensor m_Sensor;
        System.Action m_OpenMenu;
        System.Action m_Recenter;

        readonly PalmFacingState m_Palm = new();
        readonly OneEuroFilter m_ButtonFilter = new(2f, 2f);
        RectTransform m_Button;
        Image m_Ring;
        bool m_ButtonShown;
        float m_ShownFor;
        float m_UprightVote;

        public void Initialize(HeadPoseFusion fusion, HandTracker tracker, PinchSensor sensor, System.Action openMenu, System.Action recenter)
        {
            m_Fusion = fusion;
            m_Tracker = tracker;
            m_Sensor = sensor;
            m_OpenMenu = openMenu;
            m_Recenter = recenter;
            // Shown by hand, not pointed at, so it has no GazeCanvas. At arm's length, sized for there.
            m_Button = BB.Canvas("Palm Menu Button", transform, new Vector2(k_ButtonDp, k_ButtonDp), k_ButtonDistance);
            m_Ring = BB.Surface("Ring", m_Button, Vector2.zero, new Vector2(k_ButtonDp, k_ButtonDp), BBTheme.AccentText, 0f);
            m_Ring.sprite = BBShapes.Round;
            m_Ring.type = Image.Type.Filled;
            m_Ring.fillMethod = Image.FillMethod.Radial360;
            m_Ring.fillOrigin = (int)Image.Origin360.Top;
            m_Ring.fillAmount = 0f;
            BB.IconButton("Menu", m_Button, "menu", BBButton.Variant.Filled, Vector2.zero, null, k_ButtonDp - 8f);
            m_Button.gameObject.SetActive(false);
            PinchRouter.PalmButtonTakesPinch = TryConsumePinch;
        }

        void OnDestroy()
        {
            if (PinchRouter.PalmButtonTakesPinch == TryConsumePinch)
                PinchRouter.PalmButtonTakesPinch = null;
        }

        // Asked by PinchRouter first for every pinch: true if the button was showing, so the pinch opened
        // the menu and does nothing more.
        bool TryConsumePinch()
        {
            if (!m_ButtonShown)
                return false;
            Debug.Log("[Palm] Pinched the menu button");
            ShowButton(false);
            m_Palm.Reset();
            m_OpenMenu?.Invoke();
            return true;
        }

        void Update()
        {
            if (m_Fusion == null)
                return;
            var sixDof = m_Fusion.CurrentMode == HeadPoseFusion.Mode.SixDof;
            var seen = false;
            var facing = 0f;
            var place = Vector3.zero;
            if (sixDof && m_Tracker.isActiveAndEnabled && m_Tracker.IsTracking)
            {
                seen = TryFacing(m_Tracker.ImageLandmarks, m_Tracker.HandednessScore, out facing);
                var joints = m_Tracker.Joints;
                place = (joints[k_ThumbJoint] + joints[k_IndexJoint]) / 2f;
            }
            else if (!sixDof && m_Sensor.isActiveAndEnabled && m_Sensor.SeesHand)
            {
                seen = TryFacing(m_Sensor.ImageLandmarks, m_Sensor.RightHandScore, out facing);
                var size = m_Sensor.ImageSize;
                var landmarks = m_Sensor.ImageLandmarks;
                var between = (landmarks[k_ThumbJoint] + landmarks[k_IndexJoint]) / 2f;
                var fraction = new Vector2(between.x / size.x, between.y / size.y);
                if (seen && facing > PalmFacingState.k_Hide)
                    VoteUpright(landmarks);
                if (BBHandCursor.ImageUpsideDown)
                    fraction = Vector2.one - fraction;
                var ray = PalmGesture.Ray(fraction, k_CameraHorizontal, k_CameraVertical);
                var head = m_Fusion.transform;
                place = head.position + head.rotation * ray * k_ButtonDistance;
            }

            if (m_Palm.Update(seen, facing, Time.unscaledDeltaTime))
            {
                Debug.Log($"[Palm] Palm {(m_Palm.IsFacing ? "toward" : "away from")} the user (facing {facing:F2})");
                ShowButton(m_Palm.IsFacing);
            }

            if (!m_ButtonShown)
                return;
            if (seen)
                PlaceButton(place);
            m_ShownFor += Time.unscaledDeltaTime;
            m_Ring.fillAmount = Mathf.Clamp01(m_ShownFor / k_HoldSeconds);
            if (m_ShownFor >= k_HoldSeconds)
            {
                Debug.Log("[Palm] Held: recentering");
                ShowButton(false);
                m_Palm.Reset();
                m_Recenter?.Invoke();
            }
        }

        // A palm held up has its fingers above its wrist, so in an upright image (y down) the wrist is
        // lower than the middle knuckle. The vote settles which way up the 3DoF image is.
        void VoteUpright(System.Collections.Generic.IReadOnlyList<Vector2> landmarks)
        {
            var fingersUp = landmarks[PalmGesture.k_Wrist].y > landmarks[k_MiddleKnuckle].y ? 1f : -1f;
            m_UprightVote = Mathf.Clamp(m_UprightVote + fingersUp * k_VoteRate, -1f, 1f);
            var upsideDown = m_UprightVote <= -1f;
            if (upsideDown != BBHandCursor.ImageUpsideDown && Mathf.Abs(m_UprightVote) >= 1f)
            {
                BBHandCursor.ImageUpsideDown = upsideDown;
                Debug.Log($"[Palm] The pinch sensor's image is {(upsideDown ? "upside down" : "upright")}");
            }
        }

        static bool TryFacing(System.Collections.Generic.IReadOnlyList<Vector2> landmarks, float rightScore, out float facing)
        {
            facing = 0f;
            if (landmarks == null || landmarks.Count < 21)
                return false;
            facing = PalmGesture.Facing(landmarks[PalmGesture.k_Wrist], landmarks[PalmGesture.k_IndexKnuckle],
                landmarks[PalmGesture.k_PinkyKnuckle], rightScore >= 0.5f);
            return true;
        }

        void ShowButton(bool show)
        {
            m_ButtonShown = show;
            m_ShownFor = 0f;
            m_Ring.fillAmount = 0f;
            BBFade.SetShown(m_Button.gameObject, show);
            if (show)
                m_ButtonFilter.Reset();
        }

        void PlaceButton(Vector3 hand)
        {
            var eyes = m_Fusion.transform.position;
            var toEyes = (eyes - hand).normalized;
            var position = m_ButtonFilter.Filter(hand + toEyes * k_InFront, Time.unscaledTimeAsDouble);
            m_Button.SetPositionAndRotation(position, Quaternion.LookRotation(position - eyes, Vector3.up));
        }
    }
}
