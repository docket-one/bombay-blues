using System.Linq;
using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // Night Circuit's slow view from beside the road: only for big moments, once for each, and it costs nothing in the pits.
    public class CircuitWatchTests
    {
        const float k_Frame = 1f / 60f;
        readonly CircuitLine m_Line = CircuitPlace.All[0].Line;

        CircuitCar Car(float speed, float round = 100f)
        {
            var car = new CircuitCar(m_Line);
            car.Put(round, 0f, speed);
            return car;
        }

        // Lives through this many seconds as CircuitGame does.
        void Live(CircuitWatch watch, CircuitCar car, float seconds, System.Action<float> each = null)
        {
            for (var t = 0f; t < seconds; t += k_Frame)
            {
                watch.Move(k_Frame, default, false);
                var raced = k_Frame * watch.Rate(default);
                each?.Invoke(raced);
                watch.Look(car, default, raced);
            }
        }

        // The founder: "not every small damage % needs a slo mo".
        [Test]
        public void HitsThatBreakNothingBigNeverStartIt([Values(0f, 1f)] float backwards)
        {
            foreach (var speed in new[] { 20f, 45f, 90f, 130f, 175f })
            {
                var car = Car(0f);
                var watch = new CircuitWatch();
                car.Put(1500f, 6.5f, 0f);
                var tail = backwards > 0f;
                car.Yaw += tail ? -Mathf.PI / 2f + 0.25f : Mathf.PI / 2f - 0.25f;
                car.Forward = (tail ? -1f : 1f) * speed / 3.6f / Mathf.Cos(0.25f);
                car.Turning = 0f;
                var hit = 0f;
                Live(watch, car, 12f, raced =>
                {
                    (car.Throttle, car.Brake, car.Steer) = (0f, 1f, 0f);
                    car.Move(raced);
                    hit = Mathf.Max(hit, car.Hit);
                });
                Assert.Greater(hit, speed / 3.6f * 0.5f, "it did hit");
                Assert.Less(car.Health, 1f + 0.001f);
                Assert.AreEqual(0, watch.Seen, $"at {speed} km/h, health {car.Health}");
            }
        }

        [Test]
        public void BentPartsHeatAndAnEmptyTankAreNoMoment()
        {
            var car = Car(50f);
            var watch = new CircuitWatch();
            (car.FrontWing, car.RearWing, car.Radiator[0], car.Hot, car.Fuel, car.Wheels[0].Arm, car.Wheels[1].Wear, car.Wheels[2].Pads, car.Wheels[3].Disc) = (0f, 0.1f, 0f, 150f, 0f, 0.1f, 1f, 0.05f, 1300f);
            Live(watch, car, 5f);
            Assert.AreEqual(0, watch.Seen);
        }

        static readonly (CircuitMoment moment, System.Action<CircuitCar> how)[] s_Failures =
        {
            (CircuitMoment.Wheel, c => c.Tear(1)),
            (CircuitMoment.Tyre, c => c.Pop(2)),
            (CircuitMoment.Fire, c => c.Fire = 0.01f),
            (CircuitMoment.Engine, c => c.Engine = 0f),
            (CircuitMoment.Brakes, c => (c.Wheels[0].Pads, c.Wheels[1].Pads) = (0f, 0f)),
        };

        [Test]
        public void EachFailureStartsItExactlyOnce()
        {
            foreach (var (moment, how) in s_Failures)
            {
                var car = Car(50f);
                var watch = new CircuitWatch();
                Live(watch, car, 2f);
                Assert.AreEqual(0, watch.Seen);
                how(car);
                Live(watch, car, 1f);
                Assert.AreEqual(moment, watch.Moment);
                // It stays broken for a minute, and is not shown again.
                Live(watch, car, 60f);
                Assert.AreEqual(1, watch.Seen, moment.ToString());
                Assert.IsFalse(watch.On);
                Assert.AreEqual(0f, watch.Dark);
            }
        }

        [Test]
        public void WhatBreaksTogetherIsOneView()
        {
            var car = Car(50f);
            var watch = new CircuitWatch();
            car.Pop(0);
            Live(watch, car, 1f);
            car.Tear(1);
            Live(watch, car, 6f);
            // The same crash goes on after you are back.
            car.Fire = 0.01f;
            Live(watch, car, 30f);
            Assert.AreEqual(1, watch.Seen);
            // Something else, much later, is its own event.
            car.Engine = 0f;
            Live(watch, car, 10f);
            Assert.AreEqual(2, watch.Seen);
        }

        [Test]
        public void ItGoesDarkBeforeTheEyeMovesAndSitsYouDownAgain()
        {
            var watch = new CircuitWatch();
            watch.Begin(CircuitMoment.Wheel);
            int looks = 0, backs = 0;
            var before = 0f;
            for (var t = 0f; watch.On && t < 9f; t += k_Frame)
            {
                before = watch.Dark;
                var beat = watch.Move(k_Frame, default, false);
                if (beat == CircuitBeat.None)
                    continue;
                (looks, backs) = (looks + (beat == CircuitBeat.Look ? 1 : 0), backs + (beat == CircuitBeat.Back ? 1 : 0));
                Assert.Greater(Mathf.Max(before, watch.Dark), 0.85f, "nothing jumps in the light");
            }
            Assert.AreEqual((1, 1), (looks, backs));
            watch.Begin(CircuitMoment.Wheel);
            var asked = 0;
            for (var t = 0f; t < 9f; t += k_Frame)
                asked += watch.Move(k_Frame, default, true) == CircuitBeat.Ask ? 1 : 0;
            Assert.AreEqual(1, asked, "a finished car asks once instead");
        }

        // Your stop, served from beginning to end: raced is what the clock of the race says, lived what yours does.
        (float raced, float lived, float early, int seen) Stop(bool watched, float fuel, bool hurt)
        {
            var car = Car(0f, 900f);
            var cars = new[] { car };
            var pilots = new[] { new CircuitPilot(m_Line, 0f) };
            var times = new CircuitTimes(cars, m_Line.Length, 5);
            var pits = new CircuitPits(m_Line, cars, pilots, times, 5, 0f);
            car.Fuel = fuel;
            if (hurt)
                (car.FrontWing, car.Wheels[0].Arm) = (0.3f, 0.5f);
            car.Put(m_Line.Box(CircuitPits.BoxOf(0)), -(m_Line.Base + CircuitLine.PitStand), 0f);
            var watch = new CircuitWatch();
            float raced = 0f, lived = 0f, back = -1f, may = -1f;
            for (; lived < 90f && pits.Stops[0].Made == 0; lived += k_Frame)
            {
                if (watch.Move(k_Frame, pits.Stops[0], false) == CircuitBeat.Back)
                    back = lived;
                var step = k_Frame * watch.Rate(pits.Stops[0]);
                raced += step;
                pits.Move(step);
                if (watched)
                    watch.Look(car, pits.Stops[0], step);
                if (may < 0f && pits.Stops[0].Now == CircuitPits.Step.Wait)
                    may = lived;
            }
            Assert.AreEqual(1, pits.Stops[0].Made);
            return (raced, lived, (may < 0f ? lived : may) - back, watch.Seen);
        }

        [Test]
        public void TheCrewsViewCostsNoTimeAndEndsBeforeTheyDo()
        {
            foreach (var (fuel, hurt) in new[] { (60f, false), (8f, false), (8f, true) })
            {
                var (plain, seen) = (Stop(false, fuel, hurt), Stop(true, fuel, hurt));
                Assert.AreEqual(0, plain.seen);
                Assert.AreEqual(1, seen.seen);
                Assert.AreEqual(plain.raced, seen.raced, 0.05f, "the race clock");
                Assert.Less(seen.lived - plain.lived, 4f, "and little of yours");
                Assert.Greater(seen.early, 0.8f, "back in the seat before you may go");
            }
        }

        [Test]
        public void ATowBringsNoViewOfTheCrew()
        {
            var car = Car(0f, 900f);
            var pits = new CircuitPits(m_Line, new[] { car }, new[] { new CircuitPilot(m_Line, 0f) }, new CircuitTimes(new[] { car }, m_Line.Length, 5), 5, 0f);
            var watch = new CircuitWatch();
            car.Tear(0);
            watch.Look(car, pits.Stops[0], k_Frame);
            Assert.AreEqual(1, watch.Seen);
            watch.Stop();
            pits.Tow(0);
            for (var t = 0f; t < 60f && pits.Stops[0].Made == 0; t += k_Frame)
            {
                watch.Move(k_Frame, pits.Stops[0], false);
                pits.Move(k_Frame);
                watch.Look(car, pits.Stops[0], k_Frame);
            }
            Assert.AreEqual(1, pits.Stops[0].Made);
            Assert.AreEqual(1, watch.Seen);
        }
    }
}
