using System.Collections.Generic;
using BombayBlues.Hands;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Hands.Configuration;
using UnityEngine.XR.Hands.ProviderImplementation;

namespace CardboardXR.Hands
{
    // Runs the XR Hands subsystem for the camera-tracked hands (CardboardHandProvider) and supplies it.
    // For each of HandTracker's two hands:
    //   - its joints in the XR Origin's tracking space, where XR Hands' poses are;
    //   - its side (left or right): the landmarker's handedness, smoothed, and never both hands on one side;
    //   - its pointing ray (from the eyes through the point between thumb and index fingertips) as the aim pose;
    //   - its own pinch.
    // XR Hands updates the hands early in each frame and again just before rendering, and XRHandDevice
    // passes them on to input actions. The single-hand properties (IsPinching, PinchValue,
    // TrackedHandedness) are the primary hand's, the one that drives the cursor (HandTracker.Primary).
    // Put it on the XR Origin. It runs after HandTracker and before BBHandPinch, BBGestures and
    // BBGrabber, which use its pinch. Logs [Hands].
    [DefaultExecutionOrder(-119)]
    public class HandSubsystemFeed : MonoBehaviour
    {
        internal enum PoseKind { Aim, Grip, Pinch, Poke }

        // The handedness is smoothed over results, and a hand only changes sides when the smoothed
        // chance of a right hand is this far past even, so a wavering reading doesn't swap it.
        const float k_HandednessRate = 0.3f;
        const float k_SideChangeMargin = 0.2f;
        const float k_StatusSeconds = 5f;
        [SerializeField] HandTracker m_Tracker;
        [Tooltip("The XR Origin's camera offset, which XR Hands' poses are relative to; this object if unset.")]
        [SerializeField] Transform m_TrackingSpace;
        [Tooltip("The eyes: the pointing ray runs from them through the point between the thumb and index fingertips.")]
        [SerializeField] Transform m_Eyes;
        // One tracked hand's side, pinch and joints as XR Hands sees them.
        sealed class Hand
        {
            public TrackedHand Tracked;
            public readonly BBPinchIntent Pinch = new();
            public readonly Vector3[] Landmarks = new Vector3[HandGeometry.JointCount];
            public readonly Pose[] Joints = new Pose[HandSkeleton.JointCount];
            public bool HasHand;
            public bool IsRight;
            // The smoothed chance that the hand is a right hand.
            public float RightChance;
            public int LastResult = -1;
            public float LastGood;
            // The Android Vision detector read this hand's pinch, rather than BBPinchIntent.
            public bool VisionPinch;
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidJavaObject detector;
            static bool s_NoDetector;

            // Android Vision's pinch detector (GPL, QA builds only: vision/NOTICE.md). False when the
            // build leaves it out, and BBPinchIntent, our own recognizer, takes the hand instead.
            public bool ProcessVision(float now)
            {
                if (s_NoDetector) return false;
                if (!(Tracked.VisionGap >= 0 && Tracked.VisionGap < 8 && Tracked.PinchRatio >= 0 &&
                    Tracked.PinchRatio < 8 && Tracked.Presence >= .6f && Tracked.EdgeDistance >= .01f))
                {
                    Cancel();
                    return true;
                }
                try { detector ??= new AndroidJavaObject("com.bombayblues.bridge.VisionBridge"); }
                catch (AndroidJavaException)
                {
                    s_NoDetector = true;
                    Debug.Log("[Hands] Pinches: BBPinchIntent (this build has no Android Vision detector)");
                    return false;
                }
                int state = detector.Call<int>("sample", Tracked.VisionGap, Tracked.PinchRatio, Tracked.Presence);
                Pinch.VisionState(state, now);
                return true;
            }
            public void Dispose() => detector?.Dispose();
#endif
            public void Cancel()
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (Pinch.Usable) detector?.Call("clear");
#endif
                Pinch.Reset();
            }

            public Handedness Side => !HasHand ? Handedness.Invalid : IsRight ? Handedness.Right : Handedness.Left;
            public string SideName => IsRight ? "right" : "left";
        }

        static readonly List<XRHandSubsystemDescriptor> s_Descriptors = new();

        XRHandSubsystem m_Subsystem;
        XRHandProviderUtility.SubsystemUpdater m_Updater;
        Hand[] m_Hands;
        float m_StatusStart;
        // XR Hands' updates since the last status line, early in the frame and just before rendering.
        int m_EarlyUpdates;
        int expiredInTransit, stalled, ambiguous, lostTrack;
        int m_BeforeRenderUpdates;

        Hand PrimaryHand => m_Hands[m_Tracker.Primary.Index];

        // Which side the primary hand is reported as, or Invalid while it isn't tracked.
        public Handedness TrackedHandedness => PrimaryHand.Side;

        public bool HasPose(Handedness side) => isActiveAndEnabled && OnSide(side) != null;

        public bool IsPinching => PrimaryHand.Pinch.IsPinched;

        // From 0 with the fingertips open to 1 once they pinch; 0 while there's no hand.
        public float PinchValue => PinchValueOf(m_Tracker.Primary.Index);

        // Per hand (HandTracker.Hands' index): whether it pinches, how far, which side, and when its
        // pinch last started.
        public bool IsPinchingHand(int index) => m_Hands[index].Pinch.IsPinched;

        public float PinchValueOf(int index)
        {
            var hand = m_Hands[index];
            return !hand.HasHand || !hand.Pinch.Usable ? 0f
                : hand.Pinch.IsPinched ? 1f
                : hand.Pinch.Closure;
        }

        public Handedness SideOf(int index) => m_Hands[index].Side;

        public float PinchStartedAt(int index) => m_Hands[index].Pinch.StartedAt;
        public float AimBeforePinch(int index) => m_Hands[index].Pinch.AimAt;
        public bool Closing(int index) => m_Hands[index].Pinch.Closing;
        public bool Released(int index) => m_Hands[index].Pinch.Released;
        public bool Usable(int index) => isActiveAndEnabled && m_Hands[index].Pinch.Usable;

        // The pinch value of the hand on this side (its mesh's glow), 0 while none is there.
        public float PinchValueOn(Handedness side)
        {
            var hand = OnSide(side);
            return hand == null ? 0f : PinchValueOf(hand.Tracked.Index);
        }

        Transform TrackingSpace => m_TrackingSpace != null ? m_TrackingSpace : transform;

        void Awake()
        {
            m_Hands = new Hand[m_Tracker.Hands.Length];
            for (var i = 0; i < m_Hands.Length; i++)
                m_Hands[i] = new Hand { Tracked = m_Tracker.Hands[i] };
            SubsystemManager.GetSubsystemDescriptors(s_Descriptors);
            foreach (var descriptor in s_Descriptors)
            {
                if (descriptor.id == CardboardHandProvider.Id)
                {
                    m_Subsystem = descriptor.Create();
                    break;
                }
            }
            if (m_Subsystem == null)
            {
                Debug.LogError($"[Hands] XR Hands has no {CardboardHandProvider.Id} subsystem");
                return;
            }
            // XRHandDevice takes its aim, pinch, poke and grip from the provider (see CardboardHandProvider)
            // only with common gestures. By default it works its own out from the joints and leaves the
            // aim and pinch empty.
            m_Subsystem.UpdateHandsConfiguration(new XRHandSubsystemConfiguration
            {
                xrHandDevicePoseSource = XRHandDevicePoseSource.CommonGestures,
            });
            m_Updater = new XRHandProviderUtility.SubsystemUpdater(m_Subsystem);
        }

        void OnEnable()
        {
            if (m_Subsystem == null)
                return;
            CardboardHandProvider.Feed = this;
            m_Subsystem.Start();
            m_Updater.Start();
            m_Subsystem.updatedHands += OnUpdatedHands;
            m_StatusStart = Time.unscaledTime;
            Debug.Log("[Hands] XR Hands running");
        }

        void OnDisable()
        {
            if (m_Subsystem == null)
                return;
            m_Subsystem.updatedHands -= OnUpdatedHands;
            m_Updater.Stop();
            m_Subsystem.Stop();
            if (CardboardHandProvider.Feed == this)
                CardboardHandProvider.Feed = null;
            foreach (var hand in m_Hands)
            {
                hand.HasHand = false;
                hand.Cancel();
                hand.LastResult = -1;
            }
        }

        void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (m_Hands != null) foreach (var hand in m_Hands) hand?.Dispose();
#endif
            m_Updater?.Destroy();
            m_Subsystem?.Destroy();
            m_Subsystem = null;
        }

        void Update()
        {
            foreach (var hand in m_Hands)
                UpdateHand(hand);
            KeepSidesApart();
            LogStatus();
        }

        void UpdateHand(Hand hand)
        {
            var tracked = hand.Tracked;
            var now = Time.unscaledTime;
            if (!Application.isFocused || !m_Tracker.isActiveAndEnabled || !tracked.FreshAt(now))
            {
                if (hand.HasHand && Application.isFocused && m_Tracker.isActiveAndEnabled)
                {
                    if (tracked.CanHold(now, hand.LastGood))
                    {
                        hand.Pinch.Hold();
                        return;
                    }
                    if (!tracked.IsTracking) lostTrack++;
                    else if (tracked.ResultCount <= tracked.AmbiguousThrough) ambiguous++;
                    else if (tracked.CameraAgeAtResult > BBPinchIntent.StaleSeconds) expiredInTransit++;
                    else stalled++;
                }
                hand.HasHand = false;
                hand.Cancel();
                hand.LastResult = -1;
                return;
            }
            hand.LastGood = now;
            hand.Pinch.Hold();
            if (tracked.ResultCount != hand.LastResult)
            {
                hand.LastResult = tracked.ResultCount;
                UpdateSide(hand);
#if UNITY_ANDROID && !UNITY_EDITOR
                hand.VisionPinch = hand.ProcessVision(now);
#endif
            }
            if (hand.VisionPinch) return;
            var points = tracked.ImageLandmarks;
            hand.Pinch.Observe(tracked.ResultCount, now, tracked.ObservedAt, tracked.MetricGap,
                tracked.PinchRatio, tracked.Presence, tracked.ShapeFits, tracked.EdgeDistance,
                BBPinchIntent.Facing(points[0], points[5], points[17]));
        }

        void UpdateSide(Hand hand)
        {
            // MediaPipe documents its handedness as if the image were mirrored, as a selfie camera's
            // is, which would swap the rear camera's hands. On the phone it reads them the right way
            // round: swapping them put the other hand's mesh, turned over, on the real hand.
            var right = hand.Tracked.HandednessScore;
            if (!hand.HasHand)
            {
                hand.HasHand = true;
                hand.RightChance = right;
                hand.IsRight = right >= 0.5f;
                Debug.Log($"[Hands] XR Hands found a {hand.SideName} hand (chance of a right hand {right:F2})");
                return;
            }
            hand.RightChance = Mathf.Lerp(hand.RightChance, right, k_HandednessRate);
            if (hand.IsRight ? hand.RightChance < 0.5f - k_SideChangeMargin : hand.RightChance > 0.5f + k_SideChangeMargin)
            {
                hand.IsRight = !hand.IsRight;
                Debug.Log($"[Hands] XR Hands now reads it as a {hand.SideName} hand (chance of a right hand {hand.RightChance:F2})");
            }
        }

        // Two hands are never on the same side. When the landmarker reads both as one side, the one it
        // is less sure of goes to the other; if it's as sure of both, the one more to the left in the
        // image is the left hand.
        void KeepSidesApart()
        {
            if (m_Hands.Length < 2 || !m_Hands[0].HasHand || !m_Hands[1].HasHand || m_Hands[0].IsRight != m_Hands[1].IsRight)
                return;
            var a = m_Hands[0];
            var b = m_Hands[1];
            var sureA = Mathf.Abs(a.RightChance - 0.5f);
            var sureB = Mathf.Abs(b.RightChance - 0.5f);
            Hand flip;
            if (Mathf.Abs(sureA - sureB) > 0.05f)
                flip = sureA < sureB ? a : b;
            else
            {
                var aLeft = a.Tracked.ImagePalm.x < b.Tracked.ImagePalm.x;
                // Both read right: the left one in the image becomes the left hand; both left: the right one becomes right.
                flip = a.IsRight ? (aLeft ? a : b) : (aLeft ? b : a);
            }
            flip.IsRight = !flip.IsRight;
            Debug.Log($"[Hands] Two hands read as one side; the less certain is now the {flip.SideName} hand");
        }

        Hand OnSide(Handedness side)
        {
            foreach (var hand in m_Hands)
            {
                if (hand.HasHand && hand.Side == side)
                    return hand;
            }
            return null;
        }

        // The joints of the hand on this side in the tracking space, for the provider; false while there's none.
        internal bool TryGetJoints(Handedness side, out Pose[] joints)
        {
            joints = null;
            var hand = OnSide(side);
            if (hand == null || !hand.Tracked.IsTracking)
                return false;
            var space = TrackingSpace;
            var world = hand.Tracked.Joints;
            for (var i = 0; i < hand.Landmarks.Length; i++)
                hand.Landmarks[i] = space.InverseTransformPoint(world[i]);
            HandSkeleton.Build(hand.Landmarks, hand.IsRight, hand.Joints);
            joints = hand.Joints;
            return true;
        }

        // The provider asks for these after the joints (TryGetJoints), in the same update.
        internal bool TryGetPose(Handedness side, PoseKind kind, out Pose pose)
        {
            pose = Pose.identity;
            var hand = OnSide(side);
            if (hand == null)
                return false;
            switch (kind)
            {
                case PoseKind.Grip:
                    pose = hand.Joints[HandSkeleton.Palm];
                    break;
                case PoseKind.Poke:
                    pose = hand.Joints[HandSkeleton.IndexTip];
                    break;
                default:
                    var space = TrackingSpace;
                    var fingertips = (hand.Landmarks[HandGeometry.ThumbTip] + hand.Landmarks[HandGeometry.IndexTip]) / 2f;
                    var eyes = space.InverseTransformPoint(m_Eyes.position);
                    pose = new Pose(fingertips, Quaternion.LookRotation(fingertips - eyes, space.InverseTransformDirection(m_Eyes.up)));
                    break;
            }
            return true;
        }

        // The pinch value runs from 0 with the fingertips open to 1 once they pinch.
        internal bool TryGetPinch(Handedness side, out float value, out bool pinched)
        {
            value = 0f;
            pinched = false;
            var hand = OnSide(side);
            if (hand == null)
                return false;
            pinched = hand.Pinch.IsPinched;
            value = PinchValueOf(hand.Tracked.Index);
            return true;
        }

        // What XR Hands and its input device report for the primary hand, to check them against the tracker.
        void LogStatus()
        {
            if (Time.unscaledTime - m_StatusStart < k_StatusSeconds)
                return;
            m_StatusStart = Time.unscaledTime;
            var primary = PrimaryHand;
            var status = $"[Hands] XR Hands: {m_Tracker.TrackedCount} hands tracked";
            foreach (var hand in m_Hands)
            {
                if (hand.HasHand)
                    status += $", {hand.SideName}{(hand == primary ? " (cursor)" : "")} chance of right {hand.RightChance:F2}" +
                              $"{(hand.Pinch.IsPinched ? " pinching" : "")}";
            }
            if (primary.HasHand)
            {
                var xrHand = primary.IsRight ? m_Subsystem.rightHand : m_Subsystem.leftHand;
                var wrist = TrackingSpace.TransformPoint(xrHand.rootPose.position);
                status += $"; cursor hand's wrist {Vector3.Distance(wrist, primary.Tracked.Joints[0]) * 100f:F1} cm from the tracker's";
                var device = primary.IsRight ? XRHandDevice.rightHand : XRHandDevice.leftHand;
                if (device != null)
                    status += $", device pinch {device.pinchValue.ReadValue():F2} (touched {device.pinchTouched.isPressed})";
            }
            status += $"; {m_EarlyUpdates} early and {m_BeforeRenderUpdates} before-render updates" +
                $"; pose drops lost={lostTrack} overlap={ambiguous} late={expiredInTransit} stalled={stalled}";
            expiredInTransit = stalled = ambiguous = lostTrack = 0;
            Debug.Log(status);
            m_EarlyUpdates = m_BeforeRenderUpdates = 0;
        }

        void OnUpdatedHands(XRHandSubsystem subsystem, XRHandSubsystem.UpdateSuccessFlags flags, XRHandSubsystem.UpdateType updateType)
        {
            if (updateType == XRHandSubsystem.UpdateType.Dynamic)
                m_EarlyUpdates++;
            else
                m_BeforeRenderUpdates++;
        }
    }
}
