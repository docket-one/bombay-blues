using System.Collections.Generic;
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
    // Put it on the XR Origin. It runs after HandTracker and before HandInteractorRig and XRI's
    // interaction manager, which use its pinch. Logs [Hands].
    [DefaultExecutionOrder(-115)]
    public class HandSubsystemFeed : MonoBehaviour
    {
        internal enum PoseKind { Aim, Grip, Pinch, Poke }

        // The handedness is smoothed over results, and a hand only changes sides when the smoothed
        // chance of a right hand is this far past even, so a wavering reading doesn't swap it.
        const float k_HandednessRate = 0.3f;
        const float k_SideChangeMargin = 0.2f;
        const float k_StatusSeconds = 5f;
        // A pinch only ends on k_OpenResults tracker results in a row that read the fingers open, with
        // the hand at least k_EdgeMargin of the image from its edge: telling letting go from the hand
        // leaving the camera's view, where most losses happen (0-10% from the edge in the logs; false
        // opens read at most 2%, so 3% holds back few real releases).
        const int k_OpenResults = 2;
        // Longer than HandInteractorRig's m_LostSeconds (0.25 s).
        const float k_PinchKeptSeconds = 0.3f;
        const float k_EdgeMargin = 0.03f;

        [SerializeField] HandTracker m_Tracker;
        [Tooltip("The XR Origin's camera offset, which XR Hands' poses are relative to; this object if unset.")]
        [SerializeField] Transform m_TrackingSpace;
        [Tooltip("The eyes: the pointing ray runs from them through the point between the thumb and index fingertips.")]
        [SerializeField] Transform m_Eyes;
        // From the pinch study: fingertips about 2-3 cm apart pinched and 9.5-10.4 cm open.
        [Tooltip("Fingertips closer than this, in meters, start a pinch.")]
        [SerializeField] float m_PinchDistance = 0.05f;
        [Tooltip("Fingertips farther apart than this, in meters, end a pinch.")]
        [SerializeField] float m_ReleaseDistance = 0.07f;
        [Tooltip("Fingertips at least this far apart, in meters, give a pinch value of 0.")]
        [SerializeField] float m_OpenDistance = 0.09f;
        [Tooltip("Fingertips this far apart in the image, over the palm's width there, end a pinch " +
                 "whatever the hand's 3D shape says. The pinch study measured about 0.23 pinched and " +
                 "1.8 to 2.1 open.")]
        [SerializeField] float m_OpenRatio = 1f;

        // One tracked hand's side, pinch and joints as XR Hands sees them.
        sealed class Hand
        {
            public TrackedHand Tracked;
            public PinchDetector Pinch;
            public readonly HandTurnGate Turn = new();
            public readonly Vector3[] Landmarks = new Vector3[HandGeometry.JointCount];
            public readonly Pose[] Joints = new Pose[HandSkeleton.JointCount];
            public bool HasHand;
            public bool IsRight;
            // The smoothed chance that the hand is a right hand.
            public float RightChance;
            public int LastResult = -1;
            public int PinchResult = -1;
            public float LostSince = -1f;
            public int OpenResults;
            public bool LoggedEdge;
            // Whether a pinch was held back during this turn, to log it once.
            public bool LoggedTurn;
            // When its pinch last started (unscaled time), so the cursor can go to the hand that pinched last.
            public float PinchedAt = float.NegativeInfinity;

            public Handedness Side => !HasHand ? Handedness.Invalid : IsRight ? Handedness.Right : Handedness.Left;
            public string SideName => IsRight ? "right" : "left";
        }

        static readonly List<XRHandSubsystemDescriptor> s_Descriptors = new();

        XRHandSubsystem m_Subsystem;
        XRHandProviderUtility.SubsystemUpdater m_Updater;
        Hand[] m_Hands;
        // Frames where the image gap read open while the fitting 3D shape held the pinch, for the status line.
        int m_IgnoredOpens;
        float m_StatusStart;
        // XR Hands' updates since the last status line, early in the frame and just before rendering.
        int m_EarlyUpdates;
        int m_BeforeRenderUpdates;

        Hand PrimaryHand => m_Hands[m_Tracker.Primary.Index];

        // Which side the primary hand is reported as, or Invalid while it isn't tracked.
        public Handedness TrackedHandedness => PrimaryHand.Side;

        public bool IsPinching => PrimaryHand.Pinch.IsPinched;

        // From 0 with the fingertips open to 1 once they pinch; 0 while there's no hand.
        public float PinchValue => PinchValueOf(m_Tracker.Primary.Index);

        // Per hand (HandTracker.Hands' index): whether it pinches, how far, which side, and when its
        // pinch last started.
        public bool IsPinchingHand(int index) => m_Hands[index].Pinch.IsPinched;

        public float PinchValueOf(int index)
        {
            var hand = m_Hands[index];
            return !hand.HasHand ? 0f
                : hand.Pinch.IsPinched ? 1f
                : Mathf.InverseLerp(m_OpenDistance, m_PinchDistance, hand.Tracked.PinchDistance);
        }

        public Handedness SideOf(int index) => m_Hands[index].Side;

        public float PinchStartedAt(int index) => m_Hands[index].PinchedAt;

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
                m_Hands[i] = new Hand { Tracked = m_Tracker.Hands[i], Pinch = new PinchDetector(m_PinchDistance, m_ReleaseDistance) };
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
                hand.HasHand = false;
        }

        void OnDestroy()
        {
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
            if (!tracked.IsTracking)
            {
                if (hand.HasHand)
                    Debug.Log($"[Hands] XR Hands lost the {hand.SideName} hand");
                hand.HasHand = false;
                // A pinch outlasts a brief miss: dropping it at once read as the fingers opening when the
                // hand came back, which let go of (and threw) what it held. Past HandInteractorRig's grace
                // the hand counts as lost, and the pinch goes.
                if (hand.LostSince < 0f)
                    hand.LostSince = Time.unscaledTime;
                if (Time.unscaledTime - hand.LostSince > k_PinchKeptSeconds)
                    hand.Pinch.Reset();
                hand.Turn.Reset();
                return;
            }
            hand.LostSince = -1f;

            if (tracked.ResultCount != hand.LastResult)
            {
                hand.LastResult = tracked.ResultCount;
                UpdateSide(hand);
                var landmarks = tracked.ImageLandmarks;
                hand.Turn.Update(PalmGesture.Facing(landmarks[PalmGesture.k_Wrist], landmarks[PalmGesture.k_IndexKnuckle],
                    landmarks[PalmGesture.k_PinkyKnuckle], tracked.HandednessScore >= 0.5f), Time.unscaledTime);
            }
            var wasPinched = hand.Pinch.IsPinched;
            UpdatePinch(hand);
            if (!wasPinched && hand.Pinch.IsPinched)
                hand.PinchedAt = Time.unscaledTime;
        }

        // The fingertips' gap in the model's 3D hand shape decides the pinch, except that closed
        // fingers hide each other and collapse that shape: the tracker then reuses the last one it
        // trusted, whose fingertips are still together, and a hand that has opened goes on reading as
        // pinched. The gap in the image over the palm's width there comes straight from the 2D
        // landmarks, which survive that, so it ends a pinch on its own. It only ever opens a pinch,
        // never closes one, since it's the noisier of the two when the hand is edge-on.
        //
        // And only after a collapse. While the shape still fits, it's the better witness: pressing
        // the fingertips together hides one behind the other, and on the iPhone the image then
        // threw one away, reading 1.0 to 1.6 palm-widths open for up to 0.8 s at a time, while the
        // 3D shape kept them together. Every pinch lost dragging a cube was that.
        //
        // A pinch doesn't start while the hand is turning over (HandTurnGate): passing edge-on, the
        // shape squeezes the fingertips together for a few frames.
        void UpdatePinch(Hand hand)
        {
            var tracked = hand.Tracked;
            var newResult = tracked.ResultCount != hand.PinchResult;
            hand.PinchResult = tracked.ResultCount;
            if (!hand.Pinch.IsPinched)
            {
                hand.OpenResults = 0;
                if (!tracked.ShapeFits)
                    return;
                var wouldClose = tracked.PinchDistance < m_PinchDistance;
                if (wouldClose && hand.Turn.IsTurning)
                {
                    if (!hand.LoggedTurn)
                        Debug.Log($"[Hands] Fingertips {tracked.PinchDistance * 100f:F1} cm apart while the {hand.SideName} hand turned over; not a pinch");
                    hand.LoggedTurn = true;
                }
                else
                {
                    hand.Pinch.Update(tracked.PinchDistance);
                }
                if (!hand.Turn.IsTurning)
                    hand.LoggedTurn = false;
                return;
            }

            // Pinched: whether this result says the fingers have opened, by the 3D shape while it fits,
            // by the image's gap once it has collapsed.
            var opens = tracked.ShapeFits ? tracked.PinchDistance > m_ReleaseDistance : tracked.PinchRatio > m_OpenRatio;
            if (tracked.ShapeFits && !opens && tracked.PinchRatio > m_OpenRatio)
                m_IgnoredOpens++;
            if (!opens)
            {
                hand.OpenResults = 0;
                hand.LoggedEdge = false;
                return;
            }
            if (!newResult)
                return;
            // Near the image's edge the fingers are often partly out of view, and read open as the hand
            // leaves it: that's a hand being lost, not let go, so the pinch holds. Either the hand comes
            // back into view or it's lost (and what it held stays where it was).
            var edge = tracked.EdgeDistance;
            if (edge < k_EdgeMargin)
            {
                if (!hand.LoggedEdge)
                    Debug.Log($"[Hands] Fingers read open {edge * 100f:F0}% from the image's edge; holding the pinch");
                hand.LoggedEdge = true;
                hand.OpenResults = 0;
                return;
            }
            // And only once it lasts: a single result can be a glitch.
            if (++hand.OpenResults < k_OpenResults)
                return;
            if (!tracked.ShapeFits)
                Debug.Log($"[Hands] Fingers opened to {tracked.PinchRatio:F2} of the palm's width; ending the pinch, " +
                          "whose 3D shape had collapsed");
            hand.Pinch.Reset();
            hand.OpenResults = 0;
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
            status += $"; {m_EarlyUpdates} early and {m_BeforeRenderUpdates} before-render updates; {m_IgnoredOpens} frames " +
                      "the image read open fingers while the 3D shape held the pinch";
            Debug.Log(status);
            m_EarlyUpdates = m_BeforeRenderUpdates = m_IgnoredOpens = 0;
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
