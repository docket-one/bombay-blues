using CardboardXR.Hands;
using CardboardXR.Interaction;
using UnityEngine;

namespace BombayBlues.Input
{
    // The cursor hand's pinch, routed (design.md 6): when the fingers close, PinchRouter decides in one
    // order what it does: the palm menu's button, a button under the cursor, the scene's demo, a small
    // thing in reach of the pinch (BBGrabber), else a click where the cursor is. BBHandCursor has already
    // moved the pointer back to where it aimed before the fingers closed (PinchRouter.Beginning).
    // A brief loss keeps the pinch, so tracking flickers don't end a drag; after k_LostSeconds it ends.
    // The other hand's pinches take the cursor first (BBHandCursor), then route here as the cursor hand.
    [DefaultExecutionOrder(-110)]
    public class BBHandPinch : MonoBehaviour
    {
        const float k_LostSeconds = 0.25f;

        [SerializeField] HandTracker m_Tracker;
        [SerializeField] HandSubsystemFeed m_Feed;
        [SerializeField] GazePointer m_Gaze;
        [SerializeField] BBGrabber m_Grabber;

        float m_LastSeen = float.NegativeInfinity;
        bool m_Pinched;
        bool m_Claimed;

        public bool IsPinching => m_Pinched;

        void OnDisable() => End();

        void Update()
        {
            var now = Time.unscaledTime;
            if (m_Tracker.enabled && m_Tracker.IsTracking)
                m_LastSeen = now;
            else if (now - m_LastSeen > k_LostSeconds)
            {
                End();
                return;
            }
            else
                return;

            var pinched = m_Feed.IsPinching;
            if (pinched == m_Pinched)
                return;
            if (!pinched)
            {
                End();
                return;
            }
            m_Pinched = true;
            var hand = m_Tracker.Primary.Index;
            var canGrab = m_Grabber != null && m_Grabber.CanPinchGrab(hand);
            var route = PinchRouter.Begin(PinchSource.Hand, m_Gaze, canGrab);
            if (route == PinchRoute.Grab)
                m_Grabber.GrabByPinch(hand);
            m_Claimed = route == PinchRoute.Demo;
        }

        void End()
        {
            m_Pinched = false;
            if (!m_Claimed)
                return;
            m_Claimed = false;
            PinchRouter.End();
        }
    }
}
