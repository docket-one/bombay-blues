using BombayBlues.Input;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class HandCursorTests
    {
        [Test]
        public void DelayedFramesDoNotHandCursorToHeadOrAcceptStaleMotion()
        {
            var go = new GameObject("Control timing");
            try
            {
                var tracker = go.AddComponent<CardboardXR.Hands.HandTracker>();
                var cursor = go.AddComponent<BBHandCursor>();
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                typeof(BBHandCursor).GetField("m_Tracker", flags).SetValue(cursor,tracker);
                var sample = typeof(BBHandCursor).GetMethod("UpdateAim", flags);
                var h = tracker.Primary;
                void Set(string name,object value) => h.GetType().GetProperty(name).SetValue(h,value);
                Set("IsTracking",true);
                Set("ShapeFits",true);
                Set("Presence",.99f);
                int drops=0;
                for (int n=0;n<200;n++)
                {
                    bool late = n%9==5;
                    Set("ResultCount",n+1);
                    Set("ObservedAt",n*.05f);
                    Set("CameraAgeAtResult",late ? .205f : .168f);
                    h.Joints[4]=h.Joints[8]=new Vector3(late ? .32f : .05f,0,.45f);
                    sample.Invoke(cursor,new object[]{0,true,go.transform,n*.05f});
                    if (!cursor.TryGetAim(0,out var ray)) drops++;
                    else Assert.Less(Vector3.Angle(ray.direction,new Vector3(.05f,0,.45f)),.1f);
                }
                Debug.Log($"[CursorReplay] Unexpected losses {drops}/200");
                Assert.AreEqual(0,drops);
                sample.Invoke(cursor,new object[]{0,true,go.transform,11f});
                Assert.False(cursor.TryGetAim(0,out _),"frozen camera");
                sample.Invoke(cursor,new object[]{0,false,go.transform,11.01f});
                Assert.False(cursor.TryGetAim(0,out _),"focus lost");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AimRestsThroughTremorAndKeepsUpWithASweep()
        {
            const float frame = 1f / 60;
            var random = new System.Random(312);
            var shown = Vector3.forward;
            double raw = 0, eased = 0;
            var hand = Vector3.forward;
            for (int n = 0; n < 600; n++)
            {
                if (n % 3 == 0) hand = Quaternion.Euler(0, (float)(random.NextDouble() * .56 - .28), 0) * Vector3.forward;
                shown = BBHandCursor.Follow(shown, hand, frame);
                raw += Mathf.Pow(Vector3.Angle(Vector3.forward, hand), 2);
                eased += Mathf.Pow(Vector3.Angle(Vector3.forward, shown), 2);
            }
            Assert.Less(System.Math.Sqrt(eased / raw), .45, "Under half the tremor reaches the cursor");
            // 30 degrees in half a second, hand results at 20 a second.
            shown = hand = Vector3.forward;
            float worst = 0;
            for (int n = 0; n <= 30; n++)
            {
                if (n % 3 == 0) hand = Quaternion.Euler(0, n, 0) * Vector3.forward;
                shown = BBHandCursor.Follow(shown, hand, frame);
                worst = Mathf.Max(worst, Vector3.Angle(shown, hand));
            }
            Assert.Less(worst, 3.5f, "A sweep trails by about one hand result at most");
            for (int n = 0; n < 12; n++) shown = BBHandCursor.Follow(shown, hand, frame);
            Assert.Less(Vector3.Angle(shown, hand), .5f, "Arrives within 0.2 s");
        }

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
            var motion = new BBPointerMotion();
            var still = Vector3.forward;
            var jitter = Quaternion.Euler(0,.25f,0) * still;
            var sweep = Quaternion.Euler(0,4,0) * still;
            motion.Sample(0,0,still);
            Assert.Less(motion.Sample(1,.016f,jitter).x,jitter.x*.5f);
            Assert.Less(Vector3.Distance(sweep,motion.Sample(2,.032f,sweep)),.0001f);
            Assert.AreEqual(jitter,motion.Sample(3,.3f,jitter));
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
        public void PinchMarkerFollowsTheMidpointOfTheLiveTips()
        {
            var index = new Vector3(.02f,.03f,.45f);
            var thumb = new Vector3(-.02f,.01f,.35f);
            var contact = BBRoomHand.Contact(index,thumb);
            Assert.Less(Vector3.Distance(contact,new Vector3(0,.02f,.4f)),.00001f);
            Assert.AreEqual(contact,BBRoomHand.Contact(thumb,index));
        }

        [Test]
        public void RoomMarkersUseOnlyTwoQuadsAndKeepTargetAtPanelDepth()
        {
            var markers = BBRoomHand.Create();
            Assert.IsNotNull(markers);
            var eyes = new GameObject("Eyes");
            try
            {
                var index = new Vector3(.05f,.02f,.4f);
                var thumb = new Vector3(.02f,0,.4f);
                var hit = new Vector3(.15f,.2f,1.8f);
                markers.Draw(eyes.transform,index,thumb,hit,false,true,true,1);
                var mesh = markers.GetComponent<MeshFilter>().sharedMesh;
                Assert.AreEqual(8,mesh.vertexCount);
                Assert.AreEqual(12,mesh.triangles.Length);
                Assert.AreEqual(85,mesh.colors32[0].r);
                Assert.AreEqual(0,mesh.colors32[4].r);
                Assert.Less(Vector3.Distance((mesh.vertices[4]+mesh.vertices[6])*.5f,index),.00001f);
                markers.Draw(eyes.transform,index,thumb,hit,true,true,true,1);
                Assert.AreEqual(170,mesh.colors32[0].r);
                Assert.AreEqual(255,mesh.colors32[4].r);
                Assert.Less(Vector3.Distance((mesh.vertices[4]+mesh.vertices[6])*.5f,hit),.00001f);
                Assert.Less(Vector3.Distance((mesh.vertices[0]+mesh.vertices[2])*.5f,(index+thumb)*.5f),.00001f);
                markers.Draw(eyes.transform,index,thumb,hit,false,true,false,1);
                Assert.Zero(mesh.colors32[0].a);
                Assert.AreEqual(255,mesh.colors32[4].a);
            }
            finally
            {
                Object.DestroyImmediate(markers.gameObject);
                Object.DestroyImmediate(eyes);
            }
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

        [Test]
        public void BehindCameraOrInvalidTipsCannotSteer()
        {
            Assert.IsTrue(BBHandCursor.ValidTip(Vector3.zero,Vector3.forward,Vector3.forward*.3f));
            Assert.IsFalse(BBHandCursor.ValidTip(Vector3.zero,Vector3.forward,Vector3.back));
            Assert.IsFalse(BBHandCursor.ValidTip(Vector3.zero,Vector3.forward,new Vector3(float.NaN,0,.4f)));
            Assert.IsFalse(BBHandCursor.ValidTip(Vector3.zero,Vector3.forward,new Vector3(0,0,float.PositiveInfinity)));
        }

        [Test]
        public void FingerCurlAndBriefTremorsDoNotStartDrag()
        {
            Assert.Zero(BBHandPinch.DragVotes(0,.03f,9));
            int votes = BBHandPinch.DragVotes(0,.1f,3);
            Assert.AreEqual(1,votes);
            Assert.Zero(BBHandPinch.DragVotes(votes,.15f,1));
            Assert.AreEqual(2,BBHandPinch.DragVotes(votes,.15f,3));
            Assert.AreEqual(2,BBHandPinch.DragVotes(0,.12f,6));
        }

        [TestCase(.25f)]
        [TestCase(.65f)]
        public void ProjectedAimIsIndependentOfFingerDepth(float depth)
        {
            var axis = new Vector3(.28f,-.15f,1).normalized;
            Assert.Less((axis - BBHandCursor.RoomDirection(Vector3.zero,axis*depth)).magnitude,.00001f);
        }

        static float Yaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        static float Pitch(Vector3 d) => Mathf.Asin(d.y) * Mathf.Rad2Deg;

        [Test]
        public void FingerStraightAheadHasNoArtificialLift()
        {
            var aim = BBHandCursor.RoomDirection(Vector3.zero, new Vector3(0f, 0f, 0.4f));
            Assert.AreEqual(0f, Yaw(aim), 0.01f);
            Assert.AreEqual(0f, Pitch(aim), 0.01f);
        }

        [Test]
        public void MovingTheHand_MovesTheCursorByTheSameAngle()
        {
            // 10 cm right at 40 cm: the hand moved atan(0.1 / 0.4) = 14 degrees as you see it.
            var aim = BBHandCursor.RoomDirection(Vector3.zero, new Vector3(0.1f, 0f, 0.4f));
            Assert.AreEqual(14.04f, Yaw(aim), 0.05f);
        }

        [Test]
        public void TheHandsGuessedDistance_DoesNotMoveTheCursor()
        {
            // Turning the hand makes the palm look smaller, so its distance is guessed further away,
            // along the same pixel's ray. The old shoulder ray swung here; this one must not.
            var camera = new Vector3(0.02f, 1.6f, 0.05f);
            var palm = new Vector3(0.12f, -0.25f, 0.4f);
            var near = BBHandCursor.RoomDirection(camera, camera + palm);
            var far = BBHandCursor.RoomDirection(camera, camera + palm * 1.4f);
            Assert.Less(Vector3.Angle(near, far), 0.01f);
        }

        [Test]
        public void TurningTheHead_LeavesTheCursorWithTheHand()
        {
            // The aim has no head input at all: a hand held still keeps its cursor wherever you look.
            var hand = Quaternion.Euler(0f, 40f, 0f) * new Vector3(0f, -0.1f, 0.45f);
            Assert.AreEqual(40f, Yaw(BBHandCursor.RoomDirection(Vector3.zero, hand)), 0.01f, "the old gain put this at 64 degrees");
        }
    }
}
