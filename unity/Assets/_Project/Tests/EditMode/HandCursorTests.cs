using BombayBlues.Input;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // design.md 6 (Ray): the cursor lies on the ray from the hand camera through the palm centre, tilted
    // up a little. It moves with the hand in a straight line, and neither the hand's guessed distance nor
    // the head's turn moves it.
    public class HandCursorTests
    {
        [Test]
        public void OnlyFreshRoomFramesCanUseCameraRelativeHands()
        {
            const long frame = 200_000_000;
            Assert.IsTrue(CardboardXR.Hands.ArHandCamera.CanUseDisplayedPose(true, false, frame, frame - 33_000_000));
            Assert.IsFalse(CardboardXR.Hands.ArHandCamera.CanUseDisplayedPose(true, false, frame, frame - 80_000_000));
            Assert.IsFalse(CardboardXR.Hands.ArHandCamera.CanUseDisplayedPose(false, false, frame, frame));
            Assert.IsTrue(CardboardXR.Hands.ArHandCamera.CanUseDisplayedPose(true, true, frame, frame));
            Assert.IsTrue(CardboardXR.Hands.ArHandCamera.CanUseDisplayedPose(true, true, frame, frame - 33_000_000));
            Assert.IsFalse(CardboardXR.Hands.ArHandCamera.CanUseDisplayedPose(true, true, frame, frame - 40_000_000));
            Assert.IsFalse(CardboardXR.Hands.ArHandCamera.CanUseDisplayedPose(true, false, 0, 0));
        }

        [Test]
        public void CameraKeepsDetailWhenCoolAndAvoidsUpscaling()
        {
            Assert.AreEqual(1080, PassthroughController.RoomHeight(720,1440,0));
            Assert.AreEqual(900, PassthroughController.RoomHeight(720,1080,1));
            Assert.AreEqual(720, PassthroughController.RoomHeight(720,1080,2));
            Assert.AreEqual(480, PassthroughController.RoomHeight(720,480,0));
            Assert.AreEqual(720, PassthroughController.RoomHeight(720,0,0));
        }

        [Test]
        public void RoomTipDampsTremorButReacquiresAndMovesWithoutTrailing()
        {
            var still = Vector3.forward;
            var jitter = Quaternion.Euler(0,.25f,0) * still;
            var sweep = Quaternion.Euler(0,4,0) * still;
            Assert.Less(BBHandCursor.SteadyTip(still,jitter,.016f).x, jitter.x*.5f);
            Assert.Less(Vector3.Distance(sweep,BBHandCursor.SteadyTip(still,sweep,.016f)),.0001f);
            Assert.AreEqual(jitter,BBHandCursor.SteadyTip(still,jitter,.25f));
        }

        [Test]
        public void ChildGraphicsCanShareOneButtonButNeverBridgeAdjacentButtons()
        {
            var a = new GameObject("First",typeof(UnityEngine.UI.Button));
            var b = new GameObject("Second",typeof(UnityEngine.UI.Button));
            try
            {
                var icon = new GameObject("Icon");
                var label = new GameObject("Text");
                icon.transform.SetParent(a.transform);
                label.transform.SetParent(a.transform);
                Assert.IsTrue(BBHandCursor.SameButton(icon,label));
                Assert.IsFalse(BBHandCursor.SameButton(icon,b));
                Assert.IsFalse(BBHandCursor.SameButton(null,b));
            }
            finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
        }

        [Test]
        public void ForegroundIndicesFollowHandOwnershipAndVisibility()
        {
            Assert.AreEqual(BBRoomHand.Layout(3,0,.25f),BBRoomHand.Layout(3,0,1));
            Assert.AreNotEqual(BBRoomHand.Layout(3,0,1),BBRoomHand.Layout(3,1,1));
            Assert.AreNotEqual(BBRoomHand.Layout(1,0,1),BBRoomHand.Layout(1,0,0));
            Assert.AreEqual(BBRoomHand.Layout(1,-1,0),BBRoomHand.Layout(1,1,1));
            var joints = new Vector3[21];
            for (int i=0;i<21;i++) joints[i] = Vector3.forward*.4f;
            Assert.IsTrue(BBRoomHand.CanDraw(joints,Matrix4x4.identity));
            joints[4] = new Vector3(.2f,.1f,.01f);
            Assert.IsFalse(BBRoomHand.CanDraw(joints,Matrix4x4.identity));
        }

        [Test]
        public void SecondPalmSearchSharesTimeWithMappingAndHonoursPowerLimit()
        {
            Assert.AreEqual(.3f,CardboardXR.Hands.HandTracker.SecondSearchDelay(.3f,0,false));
            Assert.AreEqual(.55f,CardboardXR.Hands.HandTracker.SecondSearchDelay(.3f,0,true));
            Assert.AreEqual(.66f,CardboardXR.Hands.HandTracker.SecondSearchDelay(.3f,.33f,true),.001f);
        }

        [Test]
        public void RoomAimPassesThroughFingerWithoutPalmLift()
        {
            var eyes = new Vector3(1.5f, 1.7f, -.3f);
            var tip = eyes + new Vector3(.1f, -.02f, .45f);
            var ray = new Ray(eyes, BBHandCursor.RoomDirection(eyes, tip));
            Assert.Less(Vector3.Distance(tip, ray.GetPoint(Vector3.Distance(eyes, tip))), .0001f);
            Assert.Less(ray.direction.y, 0f);
            Assert.Less(Vector3.Distance(ray.GetPoint(1.8f / ray.direction.z), eyes + new Vector3(.4f, -.08f, 1.8f)), .0001f);
        }

        [TestCase(.23f)]
        [TestCase(.52f)]
        public void RoomPressRequiresSameButtonStrokeAndRetraction(float depth)
        {
            var touch = new BBHandCursor.RoomPress();
            var a = new object();
            var b = new object();
            Assert.IsFalse(touch.Step(a, depth, 0));
            Assert.IsFalse(touch.Step(b, depth + .05f, .1f));
            Assert.IsFalse(touch.Step(b, depth, .15f));
            Assert.IsTrue(touch.Step(b, depth + .05f, .25f));
            Assert.IsFalse(touch.Step(b, depth + .09f, .35f));
            Assert.IsFalse(touch.Step(b, depth, .45f));
            Assert.IsTrue(touch.Step(b, depth + .05f, .55f));
            Assert.IsFalse(touch.Step(b, depth + .1f, .9f));
        }

        [Test]
        public void TouchRequiresApproachAndRetraction()
        {
            var touch = new BBHandCursor.TouchPress();
            var button = new object();
            Assert.IsFalse(touch.Step(button, -.01f, 0));
            Assert.IsFalse(touch.Step(button, .065f, .1f));
            Assert.IsTrue(touch.Step(button, .005f, .15f));
            Assert.IsFalse(touch.Step(button, .02f, .2f));
            Assert.IsFalse(touch.Step(button, -.01f, .3f));
            Assert.IsFalse(touch.Step(button, .07f, .4f));
            Assert.IsTrue(touch.Step(button, 0, .5f));
        }

        [Test]
        public void ChangingButtonOrLosingTrackingCancelsTouch()
        {
            var touch = new BBHandCursor.TouchPress();
            var first = new object();
            var second = new object();
            Assert.IsFalse(touch.Step(first, .08f, 0));
            Assert.IsFalse(touch.Step(second, 0, .05f));
            Assert.IsFalse(touch.Step(second, .1f, .1f));
            touch.Reset();
            Assert.IsFalse(touch.Step(second, 0, .15f));
            Assert.IsFalse(touch.Step(second, .1f, .2f));
            Assert.IsFalse(touch.Step(second, 0, .6f));
        }

        static float Yaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        static float Pitch(Vector3 d) => Mathf.Asin(d.y) * Mathf.Rad2Deg;

        [Test]
        public void HandStraightAheadOfTheCamera_PointsAheadAndALittleUp()
        {
            var aim = BBHandCursor.Aim(Vector3.zero, new Vector3(0f, 0f, 0.4f));
            Assert.AreEqual(0f, Yaw(aim), 0.01f);
            Assert.AreEqual(15f, Pitch(aim), 0.01f, "the ray lift");
        }

        [Test]
        public void MovingTheHand_MovesTheCursorByTheSameAngle()
        {
            // 10 cm right at 40 cm: the hand moved atan(0.1 / 0.4) = 14 degrees as you see it.
            var aim = BBHandCursor.Aim(Vector3.zero, new Vector3(0.1f, 0f, 0.4f));
            Assert.AreEqual(14.04f, Yaw(aim), 0.05f);
        }

        [Test]
        public void TheHandsGuessedDistance_DoesNotMoveTheCursor()
        {
            // Turning the hand makes the palm look smaller, so its distance is guessed further away,
            // along the same pixel's ray. The old shoulder ray swung here; this one must not.
            var camera = new Vector3(0.02f, 1.6f, 0.05f);
            var palm = new Vector3(0.12f, -0.25f, 0.4f);
            var near = BBHandCursor.Aim(camera, camera + palm);
            var far = BBHandCursor.Aim(camera, camera + palm * 1.4f);
            Assert.Less(Vector3.Angle(near, far), 0.01f);
        }

        [Test]
        public void TurningTheHead_LeavesTheCursorWithTheHand()
        {
            // The aim has no head input at all: a hand held still keeps its cursor wherever you look.
            var hand = Quaternion.Euler(0f, 40f, 0f) * new Vector3(0f, -0.1f, 0.45f);
            Assert.AreEqual(40f, Yaw(BBHandCursor.Aim(Vector3.zero, hand)), 0.01f, "the old gain put this at 64 degrees");
        }
    }
}
