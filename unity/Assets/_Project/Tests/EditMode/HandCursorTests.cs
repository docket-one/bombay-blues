using BombayBlues.Input;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class HandCursorTests
    {
        static float Yaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        static float Pitch(Vector3 d) => Mathf.Asin(d.y) * Mathf.Rad2Deg;

        [Test]
        public void HandStraightAhead_PointsStraightAhead()
        {
            var aim = BBHandCursor.Aim(Vector3.zero, new Vector3(0f, 0f, 0.4f));
            Assert.AreEqual(0f, Yaw(aim), 0.01f);
            Assert.AreEqual(0f, Pitch(aim), 0.01f, "no lift");
        }

        [Test]
        public void CursorUsesDisplayedPalmWithoutFingerOffset()
        {
            var joints=new Vector3[21];
            joints[0]=new Vector3(.1f,-.2f,.5f);
            joints[9]=new Vector3(.1f,-.1f,.5f);
            joints[8]=Vector3.left;
            var palm=CardboardXR.Hands.HandSkeleton.PalmPosition(joints);
            var eyes=new Vector3(.02f,.03f,.01f);
            Assert.Less((BBHandCursor.Aim(eyes,palm)-(new Vector3(.1f,-.15f,.5f)-eyes).normalized).magnitude,.00001f);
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
