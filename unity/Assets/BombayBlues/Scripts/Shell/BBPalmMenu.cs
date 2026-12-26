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
    //   - hold the palm up and still for k_HoldSeconds: a ring fills around the button and you recenter.
    //     The hold is deliberate (founder, 8 Dec: it fired twice by accident while the hand was just in
    //     use): it waits k_HoldDelay before the ring starts, and starts over if the hand moves more than
    //     k_HoldMoveMeters or the cursor is on a window.
    // HandTracker's 3D joints place the button, in 3DoF and 6DoF. The palm test is PalmGesture's, on
    // the image (ported from CardboardXR's SettingsSummoner). Logs [Palm].
    [DefaultExecutionOrder(-115)]
    public class BBPalmMenu : MonoBehaviour
    {
        const float k_ButtonDistance = 0.4f;
        const float k_InFront = 0.03f;
        const int k_ThumbJoint = 3;
        const int k_IndexJoint = 6;
        // tokens: interaction.palmHoldMs and palmHoldDelayMs, palmHoldMoveCm.
        const float k_HoldSeconds = 2f;
        const float k_HoldDelay = 0.5f;
        const float k_HoldMoveMeters = 0.04f;
        // In a game: how long the palm is held still before the button comes.
        const float k_RestSeconds = 0.7f;
        const float k_ButtonDp = 48f;

        HeadPoseFusion m_Fusion;
        HandTracker m_Tracker;
        System.Func<bool> m_OverWindow;
        System.Action m_OpenMenu;
        System.Action m_Recenter;

        readonly PalmFacingState m_Palm = new();
        readonly OneEuroFilter m_ButtonFilter = new(2f, 2f);
        RectTransform m_Button;
        Image m_Ring;
        bool m_ButtonShown;
        float m_ShownFor;
        float m_Held;
        Vector3 m_HoldAnchor;
        float m_Rested;
        Vector3 m_RestAt;

        // overWindow: whether the cursor is on a window, which holds the recenter back.
        public void Initialize(HeadPoseFusion fusion, HandTracker tracker, System.Func<bool> overWindow, System.Action openMenu, System.Action recenter)
        {
            m_Fusion = fusion;
            m_Tracker = tracker;
            m_OverWindow = overWindow;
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
            BB.IconButton("Menu", m_Button, "apps", BBButton.Variant.Filled, Vector2.zero, null, k_ButtonDp - 8f);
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
            if (!m_ButtonShown || m_OverWindow?.Invoke() == true)
                return false;
            Debug.Log("[Palm] Pinched the menu button");
            ShowButton(false);
            m_Palm.Reset();
            m_OpenMenu?.Invoke();
            BBHandEvents.RaisePalmMenuOpened();
            return true;
        }

        void Update()
        {
            if (m_Fusion == null)
                return;
            var seen = false;
            var facing = 0f;
            var place = Vector3.zero;
            if (m_Tracker.isActiveAndEnabled && m_Tracker.IsTracking)
            {
                seen = TryFacing(m_Tracker.ImageLandmarks, m_Tracker.HandednessScore, out facing);
                var joints = m_Tracker.Joints;
                place = (joints[k_ThumbJoint] + joints[k_IndexJoint]) / 2f;
            }

            if (m_Palm.Update(seen, facing, Time.unscaledDeltaTime))
            {
                Debug.Log($"[Palm] Palm {(m_Palm.IsFacing ? "toward" : "away from")} the user (facing {facing:F2})");
            }
            // Measured from the eyes: in a game the ground moves.
            var at = place - m_Fusion.transform.position;
            if (seen && m_Palm.IsFacing && Vector3.Distance(at, m_RestAt) <= k_HoldMoveMeters)
                m_Rested += Time.unscaledDeltaTime;
            else
                (m_Rested, m_RestAt) = (0f, at);
            var show = m_Palm.IsFacing && (!BBHandEvents.InGame || m_ButtonShown || m_Rested >= k_RestSeconds);
            if (show != m_ButtonShown)
            {
                ShowButton(show);
                if (show)
                    BBHandEvents.RaisePalmShown();
            }

            if (!m_ButtonShown)
                return;
            if (seen)
                PlaceButton(place);
            m_ShownFor += Time.unscaledDeltaTime;
            var steady = seen && Vector3.Distance(place, m_HoldAnchor) <= k_HoldMoveMeters && m_OverWindow?.Invoke() != true;
            if (!steady)
            {
                m_HoldAnchor = place;
                m_Held = 0f;
            }
            else if (m_ShownFor >= k_HoldDelay)
            {
                m_Held += Time.unscaledDeltaTime;
            }
            m_Ring.fillAmount = Mathf.Clamp01(m_Held / k_HoldSeconds);
            if (m_Held >= k_HoldSeconds)
            {
                Debug.Log("[Palm] Held still: recentering");
                ShowButton(false);
                m_Palm.Reset();
                m_Recenter?.Invoke();
                BBHandEvents.RaiseRecentered();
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
            m_Held = 0f;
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
