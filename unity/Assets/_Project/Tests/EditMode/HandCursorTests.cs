using BombayBlues.Input;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // design.md 6: the cursor lies on the hand's own ray, from its shoulder through its pinch point,
    // tilted up a little; never pushed away from the hand when the head turns.
    public class HandCursorTests
    {
        static float Yaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        static float Pitch(Vector3 d) => Mathf.Asin(d.y) * Mathf.Rad2Deg;

        [Test]
        public void HandStraightAhead_OfItsShoulder_PointsAheadAndALittleUp()
        {
            // Right hand 45 cm ahead, level with its shoulder (15 cm below and 18 cm right of the eyes).
            var eyes = Vector3.zero;
            var aim = BBHandCursor.Aim(eyes, 0f, new Vector3(0.18f, -0.15f, 0.45f), 1f);
            Assert.AreEqual(0f, Yaw(aim), 0.01f);
            Assert.AreEqual(10f, Pitch(aim), 0.01f, "the ray lift");
        }

        [Test]
        public void TurningTheHead_TurnsTheRayWithTheHand_NotPastIt()
        {
            // Head turned 40 degrees right, hand held straight out in front of the turned shoulder.
            var turn = Quaternion.Euler(0f, 40f, 0f);
            var hand = turn * new Vector3(0.18f, -0.15f, 0.45f);
            var aim = BBHandCursor.Aim(Vector3.zero, 40f, hand, 1f);
            Assert.AreEqual(40f, Yaw(aim), 0.01f, "the old gain put this at 64 degrees");
        }

        [Test]
        public void EachHand_PointsFromItsOwnShoulder()
        {
            // Both hands at the same point straight ahead of the eyes: the right hand's ray crosses inward
            // (to the left) and the left hand's to the right.
            var point = new Vector3(0f, -0.15f, 0.45f);
            Assert.Less(Yaw(BBHandCursor.Aim(Vector3.zero, 0f, point, 1f)), 0f);
            Assert.Greater(Yaw(BBHandCursor.Aim(Vector3.zero, 0f, point, -1f)), 0f);
        }
    }
}
