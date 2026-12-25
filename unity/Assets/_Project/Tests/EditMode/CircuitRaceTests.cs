using System.Collections.Generic;
using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // Night Circuit's laps, order, penalties and damage.
    public class CircuitRaceTests
    {
        const float k_Frame = 1f / 60f;
        readonly CircuitLine m_Line = CircuitPlace.All[0].Line;

        CircuitCar Car(float round, float across, float speed)
        {
            var car = new CircuitCar(m_Line);
            car.Put(round, across, speed);
            return car;
        }

        [Test]
        public void LapsAreTimedWithinTheFrame()
        {
            var cars = new[] { Car(m_Line.Length - 28f, 0f, 60f), Car(m_Line.Length - 10f, 2f, 60f) };
            var times = new CircuitTimes(cars, m_Line.Length, 2);
            Assert.AreEqual(2, times.Place(0, 0f, new float[2]));
            var (time, quick) = (0f, 60f);
            var laps = 0;
            for (var i = 0; i < 60 * 200 && times.Home[0] == 0f; i++)
            {
                time += 0.05f;
                // The second lap is quicker; the other car is slower throughout.
                quick = times.Lap[0] == 0 ? 60f : 70f;
                cars[0].Put(cars[0].Round + quick * 0.05f, 0f, quick);
                cars[1].Put(cars[1].Round + 55f * 0.05f, 2f, 55f);
                laps += times.Follow(cars, time) ? 1 : 0;
            }
            Assert.AreEqual(2, laps);
            var first = (m_Line.Length + 28f) / 60f;
            Assert.AreEqual(m_Line.Length / 70f, times.BestLap[0], 0.02f);
            Assert.AreEqual(first + m_Line.Length / 70f, times.Home[0], 0.02f);
            Assert.AreEqual(0, times.FastestBy);
            Assert.AreEqual(CircuitTimes.Mark.Fastest, times.LastMark);
            Assert.AreEqual(1, times.Place(0, time, new float[2]));
            Assert.AreEqual(2, times.Place(0, time, new[] { 60f, 0f }), "a big enough penalty costs the win");
        }

        [Test]
        public void ACutLapIsNoRecord()
        {
            var cars = new[] { Car(0f, 0f, 60f) };
            var times = new CircuitTimes(cars, m_Line.Length, 3);
            for (var i = 0; times.Lap[0] == 0; i++)
            {
                times.Void[0] = true;
                cars[0].Put(cars[0].Round + 3f, 0f, 60f);
                times.Follow(cars, i * 0.05f);
            }
            Assert.AreEqual(0f, times.BestLap[0]);
            Assert.AreEqual(-1, times.FastestBy);
            Assert.IsFalse(times.Void[0], "the next one counts");
        }

        // Moves a car along at one speed and distance from the middle, and returns what the referee said.
        List<CircuitReferee.Why> Watched(float from, float to, System.Func<float, float> across, float speed, out CircuitReferee referee)
        {
            var said = new List<CircuitReferee.Why>();
            var cars = new[] { Car(from, across(from), speed) };
            referee = new CircuitReferee(m_Line, cars, 0f) { Ruled = (_, why, _) => said.Add(why) };
            for (var s = from; s < to; s += speed * k_Frame)
            {
                cars[0].Put(s, across(s), speed);
                cars[0].Move(k_Frame);
                referee.Watch(cars, m_Line.Length, k_Frame);
            }
            return said;
        }

        [Test]
        public void ShortCutsAreWarnedThenCostFiveSeconds()
        {
            // The first chicane, straight over the grass, twice.
            float slow = 0f, least = 999f;
            var pilot = new CircuitPilot(m_Line, 0f);
            for (var s = 600f; s < 900f; s += 2f)
                if (pilot.Fast(s) < least)
                    (slow, least) = (s, pilot.Fast(s));
            var over = 11f * -Mathf.Sign(m_Line.Bend(slow));
            var said = Watched(slow - 160f, slow + 160f, s => Mathf.Abs(s - slow) is < 60f or > 90f and < 130f ? over : 0f, 85f, out var referee);
            CollectionAssert.Contains(said, CircuitReferee.Why.CutWarning);
            Assert.AreEqual(CircuitReferee.Why.CutWarning, said[0]);
            Assert.AreEqual(CircuitReferee.Cost * (said.Count - 1), referee.Penalty[0]);
        }

        [Test]
        public void RunningWideAndLosingTimeCostsNothing()
        {
            var said = Watched(100f, 400f, s => s is > 200f and < 300f ? 9.9f : 0f, 40f, out var referee);
            Assert.IsEmpty(said);
            Assert.AreEqual(0f, referee.Penalty[0]);
        }

        [Test]
        public void TheOneBehindIsToBlame()
        {
            var cars = new[] { Car(300f, 0f, 30f), Car(294f, 0.3f, 60f) };
            var said = new List<(int, CircuitReferee.Why, int)>();
            var referee = new CircuitReferee(m_Line, cars, 0f) { Ruled = (who, why, hit) => said.Add((who, why, hit)) };
            for (var i = 0; i < 60 * 3; i++)
            {
                foreach (var car in cars)
                    car.Move(k_Frame);
                var (a, b) = (cars[0].Going, cars[1].Going);
                var hard = CircuitCar.Meet(cars[0], cars[1]);
                if (hard > 0f)
                    referee.Touch(0, 1, cars, a, b, hard);
                // The one in front is sent off.
                if (i == 40)
                    cars[0].Put(cars[0].Round, 10.5f, 20f);
                referee.Watch(cars, m_Line.Length, k_Frame);
            }
            Assert.AreEqual(1, said.Count, "once for one tangle");
            Assert.AreEqual((1, CircuitReferee.Why.Knock, 0), said[0]);
            Assert.AreEqual(0f, referee.Penalty[0]);
        }

        [Test]
        public void HitsCostSpeedAndABrushDoesNot()
        {
            float Reach(float engine)
            {
                var car = Car(10f, 0f, 40f);
                car.Engine = engine;
                var pilot = new CircuitPilot(m_Line, 0f) { Bold = 9f };
                for (var i = 0; i < 60 * 6; i++)
                {
                    pilot.Drive(car);
                    (car.Throttle, car.Brake) = (1f, 0f);
                    car.Move(k_Frame);
                }
                return car.Speed;
            }
            Assert.Less(Reach(0.3f), Reach(1f) - 4f);
            CircuitCar Into(float turn)
            {
                var car = Car(300f, 10f, 40f);
                car.Yaw += turn;
                for (var i = 0; i < 60; i++)
                    car.Move(k_Frame);
                return car;
            }
            Assert.Less(Into(0.6f).Health, 0.96f);
            Assert.Greater(Into(0f).Health, 0.985f);
        }
    }
}
