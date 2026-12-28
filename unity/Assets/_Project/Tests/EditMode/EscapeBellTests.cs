using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class EscapeBellTests
    {
        static BellSwing Swung(float seconds, float dt)
        {
            var bell = new BellSwing();
            bell.Push(new Vector2(1.5f, 0.4f));
            for (var i = 0; i < Mathf.RoundToInt(seconds / dt); i++)
                bell.Advance(dt);
            return bell;
        }

        [Test]
        public void APushSwingsTheBellThatWayAndItSettles()
        {
            var early = Swung(0.1f, 1f / 60f);
            Assert.Greater(early.Angle.x, 0.02f);
            Assert.Greater(early.Angle.y, 0f);
            Assert.Less(Swung(25f, 1f / 60f).Angle.magnitude, 0.002f);
        }

        [Test]
        public void ItSwingsTheSameAtAnyFrameRate()
        {
            var smooth = Swung(1f, 1f / 120f);
            var slow = Swung(1f, 1f / 20f);
            Assert.AreEqual(smooth.Angle.x, slow.Angle.x, 0.02f);
            Assert.AreEqual(smooth.Angle.y, slow.Angle.y, 0.02f);
        }

        [Test]
        public void HoweverOftenItIsStruckItNeverSwingsOverItsBeam()
        {
            var bell = new BellSwing();
            for (var i = 0; i < 200; i++)
            {
                bell.Push(Vector2.one * 9f);
                bell.Advance(1f / 60f);
                Assert.LessOrEqual(bell.Angle.magnitude, 0.61f);
            }
        }

        [Test]
        public void AFasterHandRingsItLouder()
        {
            Assert.Greater(EscapeBell.Strength(1.5f), EscapeBell.Strength(0.4f));
            Assert.Greater(EscapeBell.Strength(0f), 0.1f, "even a slow touch is heard");
            Assert.LessOrEqual(EscapeBell.Strength(50f), 1f);
        }
    }
}
