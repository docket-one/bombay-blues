using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Hands
{
    // One of the (up to two) hands HandTracker follows: what was found in the latest image, placed in the
    // world, plus the state that follows it from image to image (its region for the next image, its
    // filters, its last trusted shape). HandTracker writes it; everything else reads it.
    public class TrackedHand
    {
        // Which of HandTracker.Hands this is.
        public int Index { get; }

        public bool IsTracking { get; internal set; }

        // The 21 joints' world positions, in MediaPipe's order, while IsTracking.
        public Vector3[] Joints { get; } = new Vector3[HandGeometry.JointCount];

        // The palm's distance ahead of the camera, in meters, while IsTracking.
        public float HandDistance { get; internal set; }

        // How far apart the thumb and index fingertips are in the model's hand shape, in meters, while
        // IsTracking. The shape doesn't depend on how far away the hand is thought to be.
        public float PinchDistance { get; internal set; }

        // Where the camera was, in world space, for the image the joints came from. The direction from
        // it to a joint is read straight from the image, so it doesn't carry the guessed distance.
        public Vector3 CameraPosition { get; internal set; }

        // The palm's centre (the wrist and the four knuckles), in world space, while IsTracking: it
        // moves least as the fingers pinch or the hand turns.
        public Vector3 PalmCentre => HandGeometry.PalmCentre(Joints);

        // Midway between the thumb and index fingertips, in world space, while IsTracking.
        public Vector3 PinchPoint => (Joints[HandGeometry.ThumbTip] + Joints[HandGeometry.IndexTip]) / 2f;

        // Goes up by one with each result placed.
        public int ResultCount { get; internal set; }
        public float ObservedAt { get; internal set; }
        public float CameraAgeAtResult { get; internal set; }
        internal int AmbiguousThrough = -1;
        public float VisionGap { get; internal set; }
        public Vector3 MeasuredJoint(int index) =>
            ResultJoints[index] != Vector3.zero ? ResultJoints[index] : Joints[index];

        // Preserve ownership briefly without accepting any input from a late frame.
        public bool CanHold(float now, float lastGood) => IsTracking && ResultCount > AmbiguousThrough &&
            now >= lastGood && now - lastGood <= .18f;

        public float MetricGap { get; internal set; }
        // A warm G57 delivers a hand 155 to 213 ms after its picture was taken. At .19 good hands blinked.
        public const float OldestSeconds = .26f;

        // Validate capture latency when a result arrives. Between results the
        // relevant clock is the time since delivery. Counting camera latency
        // again on every render dropped a live hand at 20 Hz input / 60 Hz UI.
        public static bool RecentResult(float ageAtDelivery, float sinceDelivery) =>
            ageAtDelivery >= 0 && ageAtDelivery <= OldestSeconds &&
            sinceDelivery >= 0 && sinceDelivery <= .2f;

        public bool FreshAt(float now) => IsTracking && ResultCount > AmbiguousThrough &&
            RecentResult(CameraAgeAtResult, now - ObservedAt);

        // For the latest result: the thumb and index fingertips' distance in the image over the palm's
        // size there, from the model's 2D landmarks, its most reliable output; its hand presence
        // score; and whether its 3D shape fit (if not, PinchDistance is from the last one that did).
        public float PinchRatio { get; internal set; }
        public float Presence { get; internal set; }
        public bool ShapeFits { get; internal set; }

        // For the latest result: the landmarker's handedness, as the chance that it's a right hand.
        public float HandednessScore { get; internal set; }

        // When this hand was found (unscaled time), so the one held longest can stay the cursor's.
        public float TrackedSince { get; internal set; }

        // The latest result's 21 landmarks in the camera image, in pixels (x right, y down).
        public IReadOnlyList<Vector2> ImageLandmarks => ImagePoints;

        // How near the hand comes to the camera image's edge, as the smallest of its landmarks' distances
        // to an edge over the image's size there: 0 touching it, 0.5 in the middle.
        public float EdgeDistance
        {
            get
            {
                if (ImageWidth <= 0 || ImageHeight <= 0)
                    return 0.5f;
                var nearest = 0.5f;
                foreach (var point in ImagePoints)
                {
                    var x = point.x / ImageWidth;
                    var y = point.y / ImageHeight;
                    nearest = Mathf.Min(nearest, Mathf.Min(Mathf.Min(x, 1f - x), Mathf.Min(y, 1f - y)));
                }
                return nearest;
            }
        }

        // ---- HandTracker's working state for this hand ----

        internal readonly Vector2[] ImagePoints = new Vector2[HandGeometry.JointCount];
        internal int ImageWidth;
        internal int ImageHeight;
        // Where to look in the next image: from this image's landmarks, or from the palm detector.
        internal HandRegion? Region;
        // The camera's rotation and time for the image Region came from, how fast the hand crosses the image besides
        // (pixels a second), and where the region would be in the image in flight if only the camera had turned.
        internal Quaternion RegionRotation = Quaternion.identity;
        internal long RegionNs;
        internal Vector2 Drift, StillCentre;
        // Region is the detector's, whose middle lies elsewhere than the landmarks': it says nothing about speed.
        internal bool FromDetector;
        // The region the landmarker ran on for the image in flight.
        internal HandRegion RunRegion;
        internal IHandModelRunner Landmarker;
        internal float[] Pixels;
        internal readonly float[] LandmarkValues = new float[HandGeometry.JointCount * 3];
        internal readonly float[] MetricValues = new float[HandGeometry.JointCount * 3];
        internal readonly OneEuroFilter[] JointFilters;
        internal readonly OneEuroFilter DepthFilter;
        // The latest result's smoothed joints, their image's time, and the palm's smoothed speed, which
        // every joint is moved on by (see HandTracker.PredictJoints).
        internal readonly BombayBlues.Hands.BBHandContour Contour = new();
        public readonly Vector3[] ObservedJoints = new Vector3[HandGeometry.JointCount];
        internal readonly Vector3[] ResultJoints = new Vector3[HandGeometry.JointCount];
        internal Vector3 HandSpeed;
        internal readonly PalmStabilizer Stabilizer = new();
        internal LowLightInput InputFilter;
        internal long ResultImageNs;
        // A region from the palm detector with no result from it yet: a new hand, which must be
        // within reach, rather than one being followed.
        internal bool Acquiring;
        // Results in a row whose hand-presence score fell short while the hand was tracked (HandTracker
        // rides through a couple of these rather than dropping the hand).
        internal int WeakResults;
        // The last shape that fit its landmarks, and its smoothed depth, for images whose shape collapsed.
        internal readonly Vector3[] GoodShape = new Vector3[HandGeometry.JointCount];
        internal bool HasGoodShape;
        internal float GoodDepth;
        // One wild guess of the depth among three is left out.
        float m_DepthBefore = float.NaN, m_DepthLast = float.NaN;
        internal float Steady(float depth)
        {
            var (a, b) = (m_DepthBefore, m_DepthLast);
            (m_DepthBefore, m_DepthLast) = (b, depth);
            return float.IsNaN(a) ? depth : Mathf.Max(Mathf.Min(a, b), Mathf.Min(Mathf.Max(a, b), depth));
        }

        // For logging jumps in distance and losses.
        internal float LastDistance;
        internal float LastPalmSpan;
        internal float LastResultTime = float.NegativeInfinity;
        internal float LastJumpLog = float.NegativeInfinity;
        internal float LastLossLog = float.NegativeInfinity;

        internal TrackedHand(int index, float jointMinCutoff, float jointBeta, float depthMinCutoff, float depthBeta)
        {
            Index = index;
            JointFilters = new OneEuroFilter[HandGeometry.JointCount];
            for (var i = 0; i < JointFilters.Length; i++)
                JointFilters[i] = new OneEuroFilter(jointMinCutoff, jointBeta);
            DepthFilter = new OneEuroFilter(depthMinCutoff, depthBeta);
        }

        // Lets go of the hand and everything learned from its last results.
        internal void Forget()
        {
            IsTracking = false;
            Region = null;
            Acquiring = false;
            WeakResults = 0;
            foreach (var filter in JointFilters)
                filter.Reset();
            DepthFilter.Reset();
            HandSpeed = Vector3.zero;
            Drift = Vector2.zero;
            m_DepthBefore = m_DepthLast = float.NaN;
            Stabilizer.Reset();
            Contour.Reset();
            HasGoodShape = false;
        }

        // The palm's middle in the image, from the latest landmarks.
        internal Vector2 ImagePalm
        {
            get
            {
                var sum = Vector2.zero;
                foreach (var id in HandGeometry.Palm)
                    sum += ImagePoints[id];
                return sum / HandGeometry.Palm.Length;
            }
        }
    }
}
