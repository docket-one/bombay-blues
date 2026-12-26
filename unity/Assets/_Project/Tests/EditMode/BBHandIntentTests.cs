using BombayBlues.Hands;
using BombayBlues.Input;
using NUnit.Framework;
using UnityEngine;

namespace BombayBlues.Tests
{
    public class BBHandIntentTests
    {
        BBPinchIntent hand;
        [SetUp] public void Setup() => hand = new BBPinchIntent();

        void See(int id, float gap, float confidence = .95f, float facing = .65f, bool fits = true) =>
            hand.Observe(id, id * .04f, id * .04f, gap, gap, confidence, fits, .2f, facing);

        [Test]
        public void ArrivingClosedCannotPressAndOpeningCommitsOnce()
        {
            See(0, .3f);
            See(1, .3f);
            Assert.IsFalse(hand.IsPinched);
            See(2, 1.5f);
            See(3, .4f);
            Assert.IsTrue(hand.IsPinched);
            Assert.AreEqual(.08f, hand.AimAt, .0001);
            See(4, 1.5f);
            Assert.IsTrue(hand.Released);
            See(4, 1.5f);
            Assert.IsFalse(hand.Released);
        }

        [Test]
        public void RenderRateCannotTurnBorderlineSamplesIntoClicks()
        {
            See(0, 1.6f);
            for (int i = 0; i < 8; i++) See(1, .7f);
            Assert.IsFalse(hand.IsPinched);
            Assert.IsTrue(hand.Closing);
            See(2, .7f);
            for (int i = 0; i < 8; i++) See(3, 1.1f);
            Assert.IsTrue(hand.IsPinched);
            See(4, 1.1f);
            Assert.IsTrue(hand.Released);
        }

        [TestCase(.2f, 1.5f, .2f)]
        [TestCase(1.5f, .2f, .2f)]
        [TestCase(.3f, .3f, .004f)]
        [TestCase(float.NaN, .3f, .2f)]
        public void ImageAndModelMustAgreeAwayFromTheEdge(float metric, float image, float edge)
        {
            See(0, 1.4f);
            for (int n = 1; n <= 4; n++)
                hand.Observe(n, n*.04f, n*.04f, metric, image, .96f, true, edge, .5f);
            Assert.IsFalse(hand.IsPinched);
        }

        [Test]
        public void HandTurnCancelsAndRequiresFreshOpen()
        {
            See(0, 1.7f);
            See(1, .4f);
            See(2, 1.7f, facing: -.8f);
            Assert.IsFalse(hand.Usable);
            Assert.IsFalse(hand.Released);
            See(3, .4f, facing: -.8f);
            Assert.IsFalse(hand.IsPinched);
        }

        [Test]
        public void MissingOrUncertainObservationsCancelWithoutRelease()
        {
            See(0, 1.5f);
            See(1, .3f);
            See(2, 1.5f, fits: false);
            Assert.IsTrue(hand.IsPinched);
            See(6, 1.5f);
            Assert.IsFalse(hand.IsPinched || hand.Released);
            See(7, 1.5f);
            See(8, .3f);
            Assert.IsTrue(hand.IsPinched);
            hand.Observe(8, .6f, .32f, .3f, .3f, .98f, true, .12f, .6f);
            Assert.IsFalse(hand.IsPinched || hand.Released || hand.Usable);
        }

        [Test]
        public void ApproachingPalmsCancelBeforeTheTrackerMergesSlots()
        {
            See(0, 1.5f);
            See(1, .3f);
            Assert.IsTrue(hand.IsPinched);
            foreach (float distance in new[] { 1.5f, .98f, .75f })
                if (BBPinchIntent.Overlap(distance)) hand.Reset();
            Assert.IsFalse(hand.IsPinched || hand.Released);
            See(2, .3f);
            Assert.IsFalse(hand.IsPinched);
        }

        [Test]
        public void MovingAnOpenHandInDepthCannotPressOrRelease()
        {
            for (int n = 0; n < 20; n++)
            {
                float depth = n % 2 == 0 ? .29f : .56f;
                var facing = BBPinchIntent.Facing(Vector2.zero,new Vector2(1,2)/depth,new Vector2(-1,2)/depth);
                See(n,1.6f,facing:facing);
                Assert.IsTrue(hand.Usable);
                Assert.IsFalse(hand.IsPinched || hand.Released);
            }
        }

        [Test]
        public void MonocularContactNeedsAnOpenPoseAndTwoConsistentContacts()
        {
            See(0,2.2f);
            hand.Observe(1,.04f,.04f,.9f,.14f,.99f,true,.22f,-.51f);
            Assert.IsFalse(hand.IsPinched, "A hand turn must first rearm");
            hand.Observe(2,.08f,.08f,2.2f,2.4f,.99f,true,.22f,-.51f);
            hand.Observe(3,.12f,.12f,.9f,.14f,.99f,true,.22f,-.51f);
            Assert.IsFalse(hand.IsPinched);
            hand.Observe(4,.16f,.16f,1.05f,.17f,.99f,true,.22f,-.51f);
            Assert.IsTrue(hand.IsPinched);
        }

        [Test]
        public void StationaryCrossedFingersDoNotActivate()
        {
            See(0,1.18f);
            for (int i=1; i<10; i++)
                hand.Observe(i,i*.04f,i*.04f,1.08f,.12f,.99f,true,.22f,.54f);
            Assert.IsFalse(hand.IsPinched);
        }

        [Test]
        public void MissedFramesHoldOnlyVisualsThenFadeAndClear()
        {
            var pose = new BBHandVisibility();
            Assert.Zero(pose.Update(0,false));
            Assert.AreEqual(1,pose.Update(.1f,true));
            for (int n = 0; n < 120; n++)
                Assert.AreEqual(1,pose.Update(.1f+n/60f,n%6==0));
            Assert.That(pose.Update(2.17f,false),Is.InRange(.48f,.52f));
            Assert.Zero(pose.Update(2.24f,false));
            Assert.AreEqual(1,pose.Update(2.26f,true));
            pose.Reset();
            Assert.Zero(pose.Update(2.27f,false));
        }

        [Test]
        public void ContourFollowsFastFingerMotionWithoutOverwritingSmoothedDistance()
        {
            var contour = new BBHandContour();
            var observed = new Vector3[21];
            var filtered = new Vector3[21];
            var origin = new Vector3(3,1,-2);
            observed[8] = origin + Vector3.forward;
            filtered[8] = origin + .4f * Vector3.forward;
            contour.Align(origin,observed,filtered,0,0,1);
            observed[8] = origin + BBHandCursor.Direction(.15f,0);
            contour.Align(origin,observed,filtered,.03f,0,1);
            Assert.Less((filtered[8]-origin).normalized.x,.001f);
            observed[8] = origin + BBHandCursor.Direction(7,0);
            contour.Align(origin,observed,filtered,.03f,0,1);
            Assert.Less(((filtered[8]-origin).normalized - (observed[8]-origin)).magnitude,.0001f);
            Assert.AreEqual(.4f,(filtered[8]-origin).magnitude,.0001f);
        }

        [Test]
        public void CameraProcessingDoesNotConsumeTheNextObservationInterval()
        {
            // Reproduce the handset cadence. A completed result first reaches
            // consumers one render after the camera task finishes.
            int before = 0, after = 0;
            bool previousOld = true, previousNew = true;
            for (int frame = 0; frame < 600; frame++)
            {
                float age = (frame / 3) % 2 == 0 ? .137f : .144f;
                float elapsed = (1 + frame % 3) / 60f;
                bool old = age + elapsed <= BBPinchIntent.StaleSeconds;
                bool current = CardboardXR.Hands.TrackedHand.RecentResult(age,elapsed);
                if (previousOld && !old) before++;
                if (previousNew && !current) after++;
                previousOld = old;
                previousNew = current;
            }
            Assert.AreEqual(100,before);
            Assert.Zero(after);
        }

        [Test]
        public void StoppedStreamAndAlreadyExpiredImagesAreRejected()
        {
            Assert.IsTrue(CardboardXR.Hands.TrackedHand.RecentResult(.144f,.10f));
            Assert.IsFalse(CardboardXR.Hands.TrackedHand.RecentResult(.144f,.21f));
            // A warm phone's good hand, and one too old.
            Assert.IsTrue(CardboardXR.Hands.TrackedHand.RecentResult(.213f,.07f));
            Assert.IsFalse(CardboardXR.Hands.TrackedHand.RecentResult(.27f,0));
            Assert.IsFalse(CardboardXR.Hands.TrackedHand.RecentResult(float.NaN,0));
            Assert.IsFalse(CardboardXR.Hands.TrackedHand.RecentResult(.1f,-.01f));
        }

        [TestCase(15)]
        [TestCase(30)]
        [TestCase(60)]
        public void StationaryReplayAndFastReach(int rate)
        {
            var filter = new BBPointerMotion();
            var rng = new System.Random(312);
            double raw = 0, filtered = 0;
            int n = rate * 10;
            for (int i = 0; i < n; ++i)
            {
                float yaw = (float)(rng.NextDouble() - .5) * .56f;
                var input = BBHandCursor.Direction(yaw, 0);
                var output = filter.Sample(i, (float)i/rate, input);
                var repeat = filter.Sample(i, (float)i/rate, input);
                Assert.Less((repeat - output).magnitude, .00001f);
                raw += input.x * input.x;
                filtered += output.x * output.x;
            }
            var reach = BBHandCursor.Direction(6, 0);
            var moved = filter.Sample(n, 10, reach);
            Debug.Log($"[HandReplay] {rate} Hz horizontal RMS in degrees {Mathf.Sqrt((float)(raw/n))*Mathf.Rad2Deg:F4} to {Mathf.Sqrt((float)(filtered/n))*Mathf.Rad2Deg:F4}, 6 degree step error {(moved-reach).magnitude*Mathf.Rad2Deg:F4}");
            Assert.Less(filtered, raw * .60);
            Assert.Less((moved - reach).magnitude, .0001f);
        }

        [Test]
        public void SeparateHandsAndResetHaveNoSharedMotion()
        {
            var a = new BBPointerMotion();
            var b = new BBPointerMotion();
            a.Sample(0, 0, Vector3.forward);
            var right = BBHandCursor.Direction(.1f, 0);
            Assert.Less(a.Sample(1, .02f, right).x, right.x * .5f);
            Assert.AreEqual(right, b.Sample(1, .02f, right));
            a.Reset();
            Assert.AreEqual(right, a.Sample(1, .02f, right));
        }
    }
}
