using BombayBlues.UI;
using CardboardXR.Hands;
using CardboardXR.Interaction;
using UnityEngine;

namespace BombayBlues.Input
{
    // Only the hand that began an interaction can finish it. Track loss, focus
    // changes and uncertain releases cancel the pending action.
    [DefaultExecutionOrder(-110)]
    public class BBHandPinch : MonoBehaviour
    {
        [SerializeField] HandTracker m_Tracker;
        [SerializeField] HandSubsystemFeed m_Feed;
        [SerializeField] GazePointer m_Gaze;
        [SerializeField] BBGrabber m_Grabber;

        int pinchOwner = -1;
        float sliderStart;
        bool m_Pinched;
        bool m_Claimed;

        public bool IsPinching => m_Pinched;

        BBWindow window;
        GameObject pressed;
        BBSlider slider;
        int owner;
        bool dragging, grip;
        int motionResult, movementVotes;
        Vector3 filteredAim;
        float lastMotion;
        BBWindow gripCandidate;
        float gripSince;
        int gripHand;
        Vector3 startAim, startDirection, startHit, lastHit;
        float started;
        float blankPinch = float.NegativeInfinity;
        BBWindow blankWindow;
        int blankHand;

        void OnEnable() => BBGestures.Started += Gesture;
        void OnDisable()
        {
            BBGestures.Started -= Gesture;
            End();
            blankWindow = gripCandidate = null;
        }

        static BBWindow WindowFor(GameObject target)
        {
            if (!target) return null;
            var group = target.GetComponentInParent<CanvasGroup>();
            if (group && (!group.interactable || !group.blocksRaycasts)) return null;
            return target.GetComponentInParent<BBWindow>();
        }

        Vector3 Aim => (m_Tracker.Primary.PalmCentre - m_Tracker.Primary.CameraPosition).normalized;

        bool BeginWindow(GameObject target)
        {
            var panel = WindowFor(target);
            if (!panel || !m_Gaze.isActiveAndEnabled) return false;
            window = panel;
            owner = m_Tracker.Primary.Index;
            pressed = target;
            slider = target.GetComponentInParent<BBSlider>();
            if (slider) sliderStart = slider.Value;
            startAim = filteredAim = Aim;
            motionResult = m_Tracker.Primary.ResultCount;
            movementVotes = 0;
            lastMotion = Time.unscaledTime;
            gripCandidate = null;
            startDirection = (window.Centre - m_Gaze.transform.position).normalized;
            var ray = m_Gaze.RayOverride ?? new Ray(m_Gaze.transform.position, m_Gaze.transform.forward);
            startHit = lastHit = ray.GetPoint(m_Gaze.TargetDistance);
            started = Time.unscaledTime;
            dragging = false;
            return true;
        }

        void Gesture(int hand, BBGestures.Gesture gesture)
        {
            if (!Application.isFocused || m_Gaze.TrialInputBlocked || !m_Tracker || !m_Tracker.IsTracking || hand != m_Tracker.Primary.Index ||
                !m_Gaze.isActiveAndEnabled || BBHandCursor.IsBusy?.Invoke(hand) == true) return;
            if (grip && gesture == BBGestures.Gesture.Fist) { End(); return; }
            if (window || m_Pinched) return;
            var target = m_Gaze.Target;
            var panel = WindowFor(target);
            if (!panel) return;
            switch (gesture)
            {
                case BBGestures.Gesture.SwipeLeft: panel.Page?.Invoke(1); break;
                case BBGestures.Gesture.SwipeRight: panel.Page?.Invoke(-1); break;
                case BBGestures.Gesture.ThumbsUp: panel.Confirm?.Invoke(); break;
                case BBGestures.Gesture.Grip:
                    // Point and fist also start with three curled fingers. Wait for
                    // the pose to settle before deciding this is a window grab.
                    if (!GazePointer.IsInteractive(target))
                    {
                        gripCandidate = panel;
                        gripSince = Time.unscaledTime;
                        gripHand = hand;
                    }
                    break;
            }
        }

        public static bool ShouldDrag(float seconds, float angle) => seconds >= .08f && angle >= 2.2f;

        void MoveWindow(float now)
        {
            if (!pressed || WindowFor(pressed) != window || owner != m_Tracker.Primary.Index ||
                !m_Gaze.isActiveAndEnabled) { End(); return; }
            var result = m_Tracker.Primary.ResultCount;
            if (motionResult != result)
            {
                motionResult = result;
                filteredAim = Vector3.Slerp(filteredAim, Aim, 1f - Mathf.Exp(-22f * (now - lastMotion)));
                lastMotion = now;
                var travel = Vector3.Angle(startAim, filteredAim);
                movementVotes = ShouldDrag(now - started, travel) ? movementVotes + (travel >= 5 ? 2 : 1) : 0;
            }
            if (!slider && GazePointer.IsInteractive(pressed))
            {
                // A deliberate sweep away from a button cancels its click.
                if (movementVotes >= 2) End();
                return;
            }
            if (!dragging && movementVotes < 2) return;
            if (!dragging) Debug.Log("[Window] Drag started");
            dragging = true;
            var aim = filteredAim;
            blankWindow = null;
            window.KeepOpen?.Invoke();
            var eyes = m_Gaze.transform.position;
            var delta = Quaternion.FromToRotation(startAim, aim);
            if (slider)
            {
                var ray = new Ray(eyes, delta * (startHit - eyes));
                if (new Plane(slider.transform.forward, slider.transform.position).Raycast(ray, out var distance))
                {
                    lastHit = ray.GetPoint(distance);
                    slider.Preview(lastHit);
                    m_Gaze.RayOverride = ray;
                }
                return;
            }
            var direction = Vector3.RotateTowards(startDirection, delta * startDirection, .62f, 0f);
            if (Mathf.Abs(direction.y) < .75f) window.Move(eyes, direction);
            m_Gaze.RayOverride = new Ray(eyes, delta * (startHit - eyes));
        }

        void Drop(bool release)
        {
            var panel = window;
            var target = pressed;
            var track = slider;
            window = null;
            pressed = null;
            slider = null;
            bool wasGrip = grip;
            grip = false;
            if (!release || !panel || !target || !m_Gaze.isActiveAndEnabled ||
                WindowFor(target) != panel || owner != m_Tracker.Primary.Index || wasGrip)
            {
                if (track && dragging) track.Value = sliderStart;
                return;
            }
            if (dragging)
            {
                if (track) track.SetFromPoint(lastHit);
                return;
            }
            if (!GazePointer.IsInteractive(target))
            {
                if (panel == blankWindow && blankHand == owner && started - blankPinch < .35f)
                {
                    panel.Toggle(m_Gaze.transform);
                    blankWindow = null;
                    return;
                }
                blankWindow = panel;
                blankPinch = started;
                blankHand = owner;
                return;
            }
            blankWindow = null;
            if (BBHandCursor.SameButton(m_Gaze.Target, target) && PinchRouter.TryTouch(m_Gaze)) Debug.Log("[Window] Pinch selected");
        }

        void Update()
        {
            var now = Time.unscaledTime;
            if (!m_Tracker.isActiveAndEnabled || !m_Tracker.IsTracking || !m_Feed.Usable(m_Tracker.Primary.Index) ||
                !Application.isFocused || m_Gaze.TrialInputBlocked || !m_Gaze.isActiveAndEnabled ||
                (m_Pinched && pinchOwner != m_Tracker.Primary.Index))
            {
                End();
                blankWindow = null;
                return;
            }

            var pinched = m_Feed.IsPinching;
            if (gripCandidate)
            {
                var gestures = BBGestures.Instance;
                var target = m_Gaze.Target;
                if (!gestures || pinched || gripHand != m_Tracker.Primary.Index ||
                    !gestures.IsGrip(gripHand) || gestures.IsFist(gripHand) || gestures.IsPointing(gripHand) ||
                    WindowFor(target) != gripCandidate || GazePointer.IsInteractive(target) ||
                    BBHandCursor.IsBusy?.Invoke(gripHand) == true)
                    gripCandidate = null;
                else if (now - gripSince >= .18f && BeginWindow(target)) grip = true;
            }
            if (window)
            {
                if (grip && (pinched || !BBGestures.Instance || !BBGestures.Instance.IsGrip(owner))) End();
                else if (pinched || grip) MoveWindow(now);
            }
            if (pinched == m_Pinched)
                return;
            if (!pinched)
            {
                bool released = pinchOwner >= 0 && m_Feed.Released(pinchOwner);
                if (!released) blankWindow = null;
                Drop(released);
                End();
                return;
            }
            var hand = m_Tracker.Primary.Index;
            if (m_Feed.PinchStartedAt(hand) != now) return;
            pinchOwner = hand;
            m_Pinched = true;
            var canGrab = m_Grabber != null && m_Grabber.CanPinchGrab(hand);
            var route = PinchRouter.Begin(PinchSource.Hand, m_Gaze, canGrab, BeginWindow);
            if (route == PinchRoute.Grab)
                m_Grabber.GrabByPinch(hand);
            m_Claimed = route == PinchRoute.Demo;
        }

        void End()
        {
            gripCandidate = null;
            Drop(false);
            m_Pinched = false;
            pinchOwner = -1;
            if (!m_Claimed)
                return;
            m_Claimed = false;
            PinchRouter.End();
        }
    }
}
