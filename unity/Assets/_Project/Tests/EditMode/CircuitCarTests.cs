using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // Night Circuit's cars against what real single-seaters do.
    public class CircuitCarTests
    {
        const float k_Frame = 1f / 60f;
        readonly CircuitLine m_Line = CircuitPlace.All[0].Line;

        float Until(CircuitCar car, float throttle, float brake, System.Func<bool> done)
        {
            var pilot = new CircuitPilot(m_Line, car.Wet) { Bold = 9f };
            var time = 0f;
            for (; time < 15f && !done(); time += k_Frame)
            {
                pilot.Drive(car);
                (car.Throttle, car.Brake) = (throttle, brake);
                car.Move(k_Frame);
            }
            return time;
        }

        [Test]
        public void TheRoadClimbsAndDropsWithoutAStep()
        {
            float low = 999f, high = 0f;
            for (var s = 0f; s < m_Line.Length; s += 2f)
            {
                low = Mathf.Min(low, m_Line.Height(s));
                high = Mathf.Max(high, m_Line.Height(s));
                Assert.Less(Mathf.Abs(m_Line.Height(s + 2f) - m_Line.Height(s)), 0.2f);
            }
            Assert.Greater(high - low, 20f);
        }

        [Test]
        public void PullsAwayAndStopsLikeTheRealThing()
        {
            var car = new CircuitCar(m_Line);
            car.Put(10f, 0f, 0f);
            Assert.That(Until(car, 1f, 0f, () => car.Speed > 200f / 3.6f), Is.InRange(4.4f, 6f));
            car.Put(100f, 0f, 200f / 3.6f);
            Until(car, 0f, 1f, () => car.Speed < 0.5f);
            Assert.That(car.Round - 100f, Is.InRange(55f, 80f));
            var at = car.Round;
            for (var i = 0; i < 120; i++)
            {
                car.Brake = 1f;
                car.Move(k_Frame);
            }
            Assert.AreEqual(at, car.Round, 0.3f, "a parked car stays parked, on a slope too");
        }

        [Test]
        public void RainMakesItSlowerToStop()
        {
            float Stop(float wet)
            {
                var car = new CircuitCar(m_Line) { Wet = wet };
                car.Put(100f, 0f, 200f / 3.6f);
                Until(car, 0f, 1f, () => car.Speed < 0.5f);
                return car.Round - 100f;
            }
            Assert.Greater(Stop(1f), Stop(0f) * 1.15f);
        }

        [Test]
        public void ADriverLapsWithoutLeavingTheRoad([Values(0f, 1f)] float wet)
        {
            var car = new CircuitCar(m_Line) { Wet = wet };
            var pilot = new CircuitPilot(m_Line, wet);
            car.Put(0f, 0f, 50f);
            for (var i = 0; i < 60 * 60; i++)
            {
                pilot.Drive(car);
                car.Move(k_Frame);
                Assert.Less(Mathf.Abs(car.Across), 7f, $"at {car.Round:F0} m");
            }
            Assert.AreEqual(0f, car.Hit);
        }

        [Test]
        public void ADriftHangsTheTailOutAndComesBack()
        {
            // By hand: turn in, power on, tail out; then drive on.
            var car = new CircuitCar(m_Line);
            var pilot = new CircuitPilot(m_Line, 0f) { Bold = 0.6f };
            car.Put(1580f, 0f, 30f);
            var most = 0f;
            for (var i = 0; i < 150; i++)
            {
                pilot.Drive(car);
                if (i < 50)
                    (car.Drifting, car.Steer, car.Throttle, car.Brake) = (true, -0.6f, 0.7f, 0f);
                car.Move(k_Frame);
                most = Mathf.Max(most, Mathf.Abs(car.Slide) * Mathf.Rad2Deg);
            }
            Assert.Less(Mathf.Abs(car.Slide) * Mathf.Rad2Deg, 6f);
            Assert.That(most, Is.InRange(10f, 40f));
            Assert.AreEqual(0f, car.Hit);
        }

        [Test]
        public void ACrashSharesTheSpeedOut()
        {
            CircuitCar front = new(m_Line), back = new(m_Line);
            front.Put(300f, 0f, 30f);
            back.Put(295.2f, 0.4f, 50f);
            var before = front.Going + back.Going;
            Assert.Greater(CircuitCar.Meet(front, back), 5f);
            Assert.Less((front.Going + back.Going - before).magnitude, 0.05f);
            Assert.Greater(front.Speed, 30f);
            Assert.Less(back.Speed, 50f);
            Assert.Greater(front.Hit, 5f);
        }

        [Test]
        public void DriversKeepOffTheCarInFront()
        {
            CircuitCar front = new(m_Line), back = new(m_Line);
            CircuitPilot slow = new(m_Line, 0f) { Bold = 0.7f }, quick = new(m_Line, 0f);
            front.Put(200f, 0f, 45f);
            back.Put(150f, 0f, 70f);
            var all = new[] { front, back };
            for (var i = 0; i < 60 * 25; i++)
            {
                slow.Mind(front, all, k_Frame);
                quick.Mind(back, all, k_Frame);
                slow.Drive(front);
                quick.Drive(back);
                front.Move(k_Frame);
                back.Move(k_Frame);
                CircuitCar.Meet(front, back);
            }
            Assert.Less(Mathf.Max(front.Hit, back.Hit), 3f);
            Assert.Greater(back.Round, front.Round, "and gets past");
        }
    }
}
