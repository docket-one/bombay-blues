using System;
using CardboardXR.Hands;
using UnityEngine;

namespace BombayBlues.Input
{
    // The hand interaction engine's gesture reader (design.md 6, "The hand interaction engine"): for each of
    // HandTracker's two hands, once per observation, from its 3D joints: grip (middle, ring and little fingers
    // curled), fist (grip plus the index), point (index straight, the rest curled), thumbs-up (held
    // k_ThumbsUpSeconds), an open-hand swipe, a double pinch, and the palm's velocity and grip pose that
    // grabbing and throwing use. Each state has hysteresis, so it never flickers. Finger curl is measured as
    // a fingertip's distance from the palm's centre over the palm's length (wrist to the middle knuckle),
    // so it holds at any distance from the camera. Runs after the tracker and the feed. Logs [Gestures].
    [DefaultExecutionOrder(-100)]
    public class BBGestures : MonoBehaviour
    {
        public enum Gesture { Grip, Fist, Point, ThumbsUp, SwipeLeft, SwipeRight, DoublePinch }

        // Fingertip distance from the palm's centre, over the palm's length: curled under k_Curled,
        // straight over k_Straight; a state ends past the other side's threshold (hysteresis).
        const float k_Curled = 0.62f;
        const float k_Uncurled = 0.8f;
        const float k_Straight = 1.05f;
        const float k_Unstraight = 0.9f;
        const float k_ThumbsUpSeconds = 0.4f;
        const float k_ThumbUp = 0.75f;
        const float k_SwipeSpeed = 0.8f;
        const float k_SwipeDistance = 0.15f;
        const float k_SwipeWindow = 0.35f;
        const float k_SwipeCooldown = 0.6f;
        const float k_DoublePinchSeconds = 0.35f;
        const int k_History = 24;

        static readonly int[] k_Tips = { 8, 12, 16, 20 };

        [SerializeField] HandTracker m_Tracker;
        [SerializeField] HandSubsystemFeed m_Feed;
        [Tooltip("The eyes: swipes are read left and right of where the head faces.")]
        [SerializeField] Transform m_Eyes;

        sealed class HandState
        {
            public bool Grip, Fist, Point, ThumbsUp, ThumbCandidate, Pinched;
            public int LastResult = -1;
            public float OpenSince = -1;
            public float ThumbSince;
            public float LastPinchStart = float.NegativeInfinity;
            public float LastSwipe = float.NegativeInfinity;
            public readonly float[] Times = new float[k_History];
            public readonly Vector3[] Positions = new Vector3[k_History];
            public int Count;
            public int Next;
            public Vector3 Velocity;
            public Pose GripPose;
        }

        readonly HandState[] m_Hands = { new(), new() };

        public static BBGestures Instance { get; private set; }

        // A gesture started or ended on a hand (HandTracker.Hands' index). Swipes, double pinches and
        // thumbs-up only start.
        public static event Action<int, Gesture> Started;
        public static event Action<int, Gesture> Ended;

        public HandTracker Tracker => m_Tracker;
        public HandSubsystemFeed Feed => m_Feed;

        public bool IsGrip(int hand) => m_Hands[hand].Grip;
        public bool IsFist(int hand) => m_Hands[hand].Fist;
        public bool IsPinching(int hand) => IsTracking(hand) && m_Feed && m_Feed.IsPinchingHand(hand);
        public bool IsPointing(int hand) => m_Hands[hand].Point;
        public bool IsTracking(int hand) => isActiveAndEnabled && m_Tracker != null &&
            m_Tracker.isActiveAndEnabled && m_Tracker.Hands[hand].FreshAt(Time.unscaledTime) &&
            (!m_Feed || m_Feed.Usable(hand));

        // The palm's velocity in m/s, fitted over the last 100 ms: what a throw carries.
        public Vector3 Velocity(int hand) => m_Hands[hand].Velocity;

        // Where a held prop sits: at the palm, facing along the hand (wrist to middle knuckle), with up
        // toward the index side (little-finger knuckle to index knuckle). A blaster's barrel is +Z, a
        // sword's blade +Y.
        public Pose GripPose(int hand) => m_Hands[hand].GripPose;

        void OnEnable() => Instance = this;

        void OnDisable()
        {
            ResetHands();
            if (Instance == this)
                Instance = null;
        }

        void ResetHands()
        {
            for (var i = 0; i < m_Hands.Length; i++)
                ResetHand(i, m_Hands[i]);
        }

        void Update()
        {
            if (m_Tracker == null || !m_Tracker.isActiveAndEnabled)
            {
                ResetHands();
                return;
            }
            var now = Time.unscaledTime;
            for (var i = 0; i < m_Hands.Length && i < m_Tracker.Hands.Length; i++)
                UpdateHand(i, m_Tracker.Hands[i], m_Hands[i], now);
        }

        void ResetHand(int index, HandState state)
        {
            state.LastResult = -1;
            state.OpenSince = -1;
            state.Count = 0;
            state.Velocity = Vector3.zero;
            state.Pinched = false;
            state.LastPinchStart = float.NegativeInfinity;
            Set(index, ref state.Grip, false, Gesture.Grip);
            Set(index, ref state.Fist, false, Gesture.Fist);
            Set(index, ref state.Point, false, Gesture.Point);
            state.ThumbsUp = state.ThumbCandidate = false;
        }

        void UpdateHand(int index, TrackedHand hand, HandState state, float now)
        {
            if (!IsTracking(index))
            {
                ResetHand(index, state);
                return;
            }
            var j = hand.Joints;
            var palm = (j[0] + j[5] + j[9] + j[13] + j[17]) / 5f;
            var length = Mathf.Max(0.03f, Vector3.Distance(j[0], j[9]));
            float Reach(int tip) => Vector3.Distance(j[tip], palm) / length;

            state.GripPose = new Pose(palm, Quaternion.LookRotation(j[9] - j[0], j[5] - j[17]));
            if (state.LastResult == hand.ResultCount) return;
            state.LastResult = hand.ResultCount;
            now = hand.ObservedAt;
            bool pinched = m_Feed && m_Feed.IsPinchingHand(index);
            bool reserved = pinched || (m_Feed && m_Feed.Closing(index));

            // The palm's track, for velocity and swipes.
            state.Times[state.Next] = now;
            state.Positions[state.Next] = palm;
            state.Next = (state.Next + 1) % k_History;
            state.Count = Mathf.Min(state.Count + 1, k_History);
            state.Velocity = BBReleaseMotion.Estimate(state.Times, state.Positions, state.Next, state.Count, now);

            // Grip: middle, ring and little fingers curled (the index is free: a trigger finger).
            var threeCurled = (state.Grip || (!reserved && hand.ShapeFits)) &&
                Curled(Reach(12), state.Grip) && Curled(Reach(16), state.Grip) && Curled(Reach(20), state.Grip);
            Set(index, ref state.Grip, threeCurled, Gesture.Grip);
            Set(index, ref state.Fist, state.Grip && Curled(Reach(8), state.Fist), Gesture.Fist);
            Set(index, ref state.Point, state.Grip && Straight(Reach(8), state.Point), Gesture.Point);

            // Thumbs-up: a fist with the thumb out and pointing up, held a moment.
            var thumbOut = Vector3.Distance(j[4], j[5]) / length > 0.7f;
            var thumbUp = Vector3.Dot((j[4] - j[2]).normalized, Vector3.up) > k_ThumbUp;
            var candidate = !reserved && hand.ShapeFits && state.Fist && thumbOut && thumbUp;
            if (candidate && !state.ThumbCandidate)
                state.ThumbSince = now;
            state.ThumbCandidate = candidate;
            if (candidate && !state.ThumbsUp && now - state.ThumbSince >= k_ThumbsUpSeconds)
            {
                state.ThumbsUp = true;
                Raise(true, index, Gesture.ThumbsUp);
            }
            else if (!candidate)
            {
                state.ThumbsUp = false;
            }

            // Swipe: an open hand moving sideways fast enough, far enough.
            var open = !reserved && hand.ShapeFits && Straight(Reach(8), false) && Straight(Reach(12), false) && Straight(Reach(16), false);
            if (!open) state.OpenSince = -1;
            else if (state.OpenSince < 0) state.OpenSince = now;
            if (open && now - state.LastSwipe > k_SwipeCooldown &&
                TryBack(state, Mathf.Max(state.OpenSince, now - k_SwipeWindow), out var from))
            {
                var right = m_Eyes != null ? Vector3.ProjectOnPlane(m_Eyes.right, Vector3.up).normalized : Vector3.right;
                var across = Vector3.Dot(palm - from, right);
                var speed = Vector3.Dot(state.Velocity, right);
                if (across * across > .6f * (palm - from).sqrMagnitude && Mathf.Abs(across) > k_SwipeDistance && Mathf.Abs(speed) > k_SwipeSpeed && Mathf.Sign(across) == Mathf.Sign(speed))
                {
                    state.LastSwipe = now;
                    Raise(true, index, across > 0f ? Gesture.SwipeRight : Gesture.SwipeLeft);
                }
            }

            // Double pinch: two pinch starts on this hand within k_DoublePinchSeconds.
            if (state.Pinched && !pinched && (!m_Feed || !m_Feed.Released(index)))
                state.LastPinchStart = float.NegativeInfinity;
            if (pinched && !state.Pinched)
            {
                if (now - state.LastPinchStart < k_DoublePinchSeconds)
                {
                    Raise(true, index, Gesture.DoublePinch);
                    state.LastPinchStart = float.NegativeInfinity;
                }
                else
                {
                    state.LastPinchStart = now;
                }
            }
            state.Pinched = pinched;
        }

        static bool Curled(float reach, bool was) => was ? reach < k_Uncurled : reach < k_Curled;

        static bool Straight(float reach, bool was) => was ? reach > k_Unstraight : reach > k_Straight;

        void Set(int index, ref bool state, bool value, Gesture gesture)
        {
            if (state == value)
                return;
            state = value;
            Raise(value, index, gesture);
        }

        static void Raise(bool started, int index, Gesture gesture)
        {
            if (gesture != Gesture.Grip && gesture != Gesture.Point)
                Debug.Log($"[Gestures] Hand {index + 1}: {gesture}{(started ? "" : " ended")}");
            (started ? Started : Ended)?.Invoke(index, gesture);
        }

        // Require at least three distinct observations in the continuous open-hand interval.
        static bool TryBack(HandState state, float time, out Vector3 position)
        {
            position = default;
            for (int k = state.Count; k >= 3; k--)
            {
                int i = (state.Next - k + k_History) % k_History;
                if (state.Times[i] < time) continue;
                position = state.Positions[i];
                return true;
            }
            return false;
        }
    }
}
