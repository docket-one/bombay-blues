using System.Collections.Generic;
using System.Linq;
using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // The founder, 26 December: "what would help is a navigation or map with my position on it. I am not aware of the curves".
    public class CircuitAheadTests
    {
        const float k_Frame = 1f / 60f;

        static CircuitCar Car(CircuitLine line, float round, float speed)
        {
            var car = new CircuitCar(line);
            car.Put(round, 0f, speed);
            return car;
        }

        [Test]
        public void EveryCurveIsKnownAndPointsTheRightWay([NUnit.Framework.Range(0, 8)] int which)
        {
            var line = CircuitPlace.All[which].Line;
            var ahead = new CircuitAhead(line, 0f);
            Assert.Greater(ahead.Curves.Count, 8);
            // Once round is one whole turn.
            Assert.AreEqual(360f, Mathf.Abs(ahead.Curves.Sum(c => c.Turn)), 25f);
            foreach (var curve in ahead.Curves)
            {
                // Measured on the road itself, bit by bit, since a bend may turn more than half round.
                var turned = 0f;
                for (var s = curve.From - 3f; s < curve.To + 3f; s += 2f)
                    turned += Vector3.SignedAngle(line.Along(s), line.Along(s + 2f), Vector3.up);
                Assert.AreEqual(curve.Turn, turned, 20f, $"at {curve.From:F0} m");
            }
            // Wherever a driver must slow down there is a curve to be told about; the way through starts up to 40 m before it.
            var pilot = new CircuitPilot(line, 0f);
            for (var s = 0f; s < line.Length; s += 5f)
                if (pilot.Corner(s) * CircuitAhead.Pace < 75f)
                    Assert.IsTrue(ahead.Curves.Any(c => Mathf.Repeat(s - c.From + 40f, line.Length) < c.To - c.From + 80f), $"nothing said of {s:F0} m");
        }

        [Test]
        public void TheSignShowsTheNextCurveAndCountsDown([NUnit.Framework.Range(0, 8)] int which)
        {
            var line = CircuitPlace.All[which].Line;
            var ahead = new CircuitAhead(line, 0f);
            foreach (var curve in ahead.Curves)
            {
                // Slowly, so nothing further on matters yet.
                ahead.Look(Car(line, curve.From - 12f, 5f));
                if (ahead.Next.From != curve.From)
                {
                    // Only while the one before is still turning.
                    Assert.Less(Mathf.Repeat(curve.From - 12f - ahead.Next.From, line.Length), ahead.Next.To - ahead.Next.From, $"at {curve.From:F0} m");
                    continue;
                }
                Assert.AreEqual(12f, ahead.Left, 0.5f);
                Assert.AreEqual(CircuitAhead.Call.Clear, ahead.Now);
                ahead.Look(Car(line, curve.From + 0.3f * (curve.To - curve.From), 5f));
                Assert.AreEqual(0f, ahead.Left);
                ahead.Look(Car(line, curve.To, 5f));
                Assert.AreNotEqual(curve.From, ahead.Next.From, "it is behind you");
            }
        }

        // Knows nothing of the circuit but the sign: full power until it says brake, and 0.3 s late at that. Only the steering is
        // done for it.
        [Test]
        public void WhoeverDrivesByTheSignStaysOnTheRoad([NUnit.Framework.Range(0, 8)] int which)
        {
            var line = CircuitPlace.All[which].Line;
            foreach (var wet in new[] { 0f, 1f })
            {
                var (ahead, pilot) = (new CircuitAhead(line, wet), new CircuitPilot(line, wet));
                var car = new CircuitCar(line) { Wet = wet };
                car.Fresh(wet > 0f ? CircuitTyre.Rain : CircuitTyre.Hard, 40f);
                car.Put(0f, 0f, 40f);
                var late = new Queue<bool>(new bool[18]);
                float gas = 0f, brake = 0f, gone = 0f, time = 0f;
                for (; gone < line.Length && time < 200f; time += k_Frame)
                {
                    pilot.Drive(car);
                    ahead.Look(car);
                    late.Enqueue(ahead.Now == CircuitAhead.Call.Brake);
                    var stop = late.Dequeue();
                    gas = Mathf.MoveTowards(gas, stop ? 0f : 1f, k_Frame * 6f);
                    brake = Mathf.MoveTowards(brake, stop ? 1f : 0f, k_Frame * 8f);
                    (car.Throttle, car.Brake) = (gas, brake);
                    car.Move(k_Frame);
                    gone += car.Speed * k_Frame;
                    Assert.Less(Mathf.Abs(car.Across), 10f, $"at {car.Round:F0} m, wet {wet}");
                }
                Assert.AreEqual(0f, car.Hit, "it met a wall");
                Assert.Less(time, line.Length / (wet > 0f ? 20f : 30f), "too careful to race by");
            }
        }

        [Test]
        public void ABrokenCarAndRainAreToldToGoSlower()
        {
            var line = CircuitPlace.All[0].Line;
            CircuitAhead dry = new(line, 0f), wet = new(line, 1f);
            var car = Car(line, 600f, 40f);
            dry.Look(car);
            var whole = dry.Speed;
            wet.Look(car);
            Assert.Less(wet.Speed, whole * 0.9f);
            car.FrontWing = 0f;
            dry.Look(car);
            Assert.Less(dry.Speed, whole * 0.98f);
        }

        [Test]
        public void EveryCarIsOnTheMap([NUnit.Framework.Range(0, 8)] int which)
        {
            var line = CircuitPlace.All[which].Line;
            var ahead = new CircuitAhead(line, 0f);
            Vector2 low = Vector2.one, high = -low;
            for (var s = 0f; s < line.Length; s += 10f)
            {
                var at = ahead.Spot(line.Middle(s));
                (low, high) = (Vector2.Min(low, at), Vector2.Max(high, at));
            }
            Assert.AreEqual(1f, Mathf.Max(high.x - low.x, high.y - low.y), 0.02f);
            Assert.AreEqual(0f, (low + high).magnitude, 0.02f);
            // Never a mirror image: right on the road is right on the map.
            Vector2 on = ahead.Spot(line.Middle(20f)) - ahead.Spot(line.Middle(0f)), right = ahead.Spot(line.Point(0f, 10f)) - ahead.Spot(line.Middle(0f));
            Assert.Less(on.x * right.y - on.y * right.x, 0f);
        }
    }
}
