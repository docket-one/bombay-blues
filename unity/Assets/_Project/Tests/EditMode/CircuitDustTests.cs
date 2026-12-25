using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // Dust comes from what the tyres and walls really do (founder: "impact and surface dependent").
    public class CircuitDustTests
    {
        const float k_Frame = 1f / 60f;
        readonly CircuitLine m_Line = CircuitPlace.All[0].Line;

        static Vector3 Foot(CircuitCar car, int w)
        {
            var p = car.At + car.Ahead * (w < 2 ? CircuitCar.FrontAxle : CircuitCar.RearAxle) + car.Right * (w % 2 == 0 ? -0.78f : 0.78f);
            p.y = car.Wheels[w].Ground;
            return p;
        }

        // Smoke, dust, bits and sparks raised in a third of a second of rolling along this far from the middle.
        int[] Roll(float round, float across, float speed, float wet = 0f)
        {
            var car = new CircuitCar(m_Line) { Wet = wet };
            car.Put(round, across, speed);
            var dust = new CircuitDust();
            var mesh = dust.Begin();
            dust.Clear();
            for (var i = 0; i < 20; i++)
            {
                car.Move(k_Frame);
                dust.Raise(0, car, Foot, k_Frame);
                dust.Blow(new[] { car }, k_Frame);
            }
            dust.Show();
            Object.DestroyImmediate(mesh);
            return dust.Raised;
        }

        // The deepest gravel, and which side of the road it is.
        (float round, float across) Trap()
        {
            float round = 0f, side = 1f;
            for (var at = 0f; at < m_Line.Length; at += 10f)
                foreach (var s in new[] { -1, 1 })
                    if (m_Line.Wall(at, s) > m_Line.Wall(round, (int)side))
                        (round, side) = (at, s);
            return (round, side * (m_Line.Wall(round, (int)side) - 6f));
        }

        [Test]
        public void RollingOnTheRoadRaisesNothing()
        {
            var raised = Roll(300f, 0f, 40f);
            Assert.AreEqual(0, raised[(int)CircuitDust.Kind.Smoke] + raised[(int)CircuitDust.Kind.Dust] + raised[(int)CircuitDust.Kind.Bit]);
        }

        [Test]
        public void GravelRaisesMoreTheFasterYouGoAndNoneStandingStill()
        {
            var (round, across) = Trap();
            const int dust = (int)CircuitDust.Kind.Dust, stones = (int)CircuitDust.Kind.Bit;
            int[] still = Roll(round, across, 0f), slow = Roll(round, across, 5f), fast = Roll(round, across, 30f);
            Assert.AreEqual(0, still[dust] + still[stones]);
            Assert.Greater(slow[dust] + slow[stones], 0);
            Assert.Greater(fast[dust] + fast[stones], slow[dust] + slow[stones]);
        }

        [Test]
        public void WetGravelThrowsStonesButNoDust()
        {
            var (round, across) = Trap();
            var raised = Roll(round, across, 30f, 1f);
            Assert.AreEqual(0, raised[(int)CircuitDust.Kind.Dust]);
            Assert.Greater(raised[(int)CircuitDust.Kind.Bit], 0);
        }
    }
}
