using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // What the founder found by playing, 26 December: "i was able to pass through walls and boundaries", "steer does not follow my
    // arrows", "the current rate of damage has to be 2x".
    public class CircuitDriveTests
    {
        const float k_Frame = 1f / 60f;

        static Vector3 Flat(Vector3 p) => new(p.x, 0f, p.z);

        static bool Crosses(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            static float Side(Vector3 o, Vector3 p, Vector3 q) => (p.x - o.x) * (q.z - o.z) - (p.z - o.z) * (q.x - o.x);
            return Side(a, b, c) * Side(a, b, d) < 0f && Side(c, d, a) * Side(c, d, b) < 0f;
        }

        // The walls as they are drawn (CircuitRoadside), in pieces of 6 m.
        static List<(Vector3 from, Vector3 to)> Walls(CircuitLine line)
        {
            var walls = new List<(Vector3, Vector3)>();
            for (var s = 0f; s < line.Length; s += 6f)
            {
                foreach (var side in new[] { -1, 1 })
                    walls.Add((Flat(line.Point(s, side * line.Wall(s, side))), Flat(line.Point(s + 6f, side * line.Wall(s + 6f, side)))));
                if (line.Parted(s + 0.5f) && line.Parted(s + 5.5f))
                    walls.Add((Flat(line.Point(s, -line.Base - 0.25f)), Flat(line.Point(s + 6f, -line.Base - 0.25f))));
            }
            return walls;
        }

        [Test]
        public void NoCarGetsThroughAnyWall([NUnit.Framework.Range(0, 8)] int which)
        {
            var line = CircuitPlace.All[which].Line;
            var walls = Walls(line);
            var through = new ConcurrentBag<string>();
            Parallel.For(0, (int)(line.Length / 70f), i =>
            {
                foreach (var turned in new[] { -1.2f, -0.4f, 0.4f, 1.2f })
                    foreach (var (speed, frame) in new[] { (22f, 0.05f), (75f, 0.05f), (50f, k_Frame) })
                    {
                        var car = new CircuitCar(line);
                        car.Put(i * 70f, 0f, speed);
                        car.Yaw += turned;
                        for (var t = 0f; t < 3f; t += frame)
                        {
                            (car.Throttle, car.Steer) = (1f, Mathf.Sin(t * 5f + i));
                            var was = car.At;
                            car.Move(frame);
                            if (Mathf.Abs(car.Across) > 5f && walls.Any(w => (w.from - was).sqrMagnitude < 400f && Crosses(was, car.At, w.from, w.to)))
                            {
                                through.Add($"from {i * 70} m, turned {turned}, {speed} m/s, at {car.Round:F0} m");
                                break;
                            }
                        }
                    }
            });
            Assert.IsEmpty(through, string.Join("; ", through.Take(5)));
        }

        // A barrier that crosses itself has a hole in it.
        [Test]
        public void NoWallStandsNearerToAnotherPieceOfItsRoad([NUnit.Framework.Range(0, 8)] int which)
        {
            var line = CircuitPlace.All[which].Line;
            foreach (var side in new[] { -1, 1 })
                for (var s = 0f; s < line.Length; s += 4f)
                {
                    var wall = line.Wall(s, side);
                    var p = Flat(line.Point(s, side * wall));
                    var nearest = 999f;
                    for (var k = -60f; k <= 60f; k += 2f)
                        nearest = Mathf.Min(nearest, (Flat(line.Middle(s + k)) - p).magnitude);
                    Assert.Greater(nearest, wall - 0.5f, $"at {s} m, side {side}");
                }
        }

        // A key held one way, then let go: which way the car and the wheel you see go.
        [Test]
        public void TheCarAndItsWheelFollowTheKeys([Values(0f, 1f)] float wet)
        {
            var line = CircuitPlace.All[5].Line;
            foreach (var speed in new[] { 15f, 25f, 40f, 60f, 80f })
                foreach (var gas in new[] { 0f, 1f })
                    foreach (var key in new[] { -1f, 1f })
                    {
                        var car = new CircuitCar(line) { Wet = wet };
                        car.Fresh(wet > 0f ? CircuitTyre.Rain : CircuitTyre.Hard, 30f);
                        // At the start of a long straight.
                        car.Put(740f, 0f, speed);
                        var hands = new CircuitHands();
                        var what = $"{speed * 3.6f:F0} km/h, gas {gas}, key {key}, wet {wet}";
                        for (var i = 0; i < 36; i++)
                        {
                            hands.Take(car, false, key, gas, 0f, false, k_Frame);
                            car.Move(k_Frame);
                            if (i < 12 || car.Hit > 0f)
                                continue;
                            Assert.Greater(car.Turning * key, 0.05f, what);
                            Assert.Greater(car.Wheeled * key, 0f, "the front wheels, " + what);
                            Assert.AreEqual(key, car.Hand, "the steering wheel, " + what);
                        }
                        var turned = Mathf.Abs(car.Turning);
                        for (var i = 0; i < 24; i++)
                        {
                            hands.Take(car, false, 0f, gas, 0f, false, k_Frame);
                            car.Move(k_Frame);
                        }
                        Assert.AreEqual(0f, car.Hand);
                        // Wet tyres take longer; a car that has met the wall says nothing.
                        if (car.Hit == 0f)
                            Assert.Less(Mathf.Abs(car.Turning), Mathf.Max(turned * 0.6f, wet > 0f ? 0.36f : 0.12f), "it stops turning when you do, " + what);
                    }
        }

        // However bent, you can still steer it both ways.
        [Test]
        public void ABentCarStillGoesWhereYouSteer()
        {
            var line = CircuitPlace.All[5].Line;
            foreach (var key in new[] { -1f, 1f })
            {
                var car = new CircuitCar(line);
                car.Put(740f, 0f, 60f);
                (car.Wheels[1].Arm, car.Wheels[1].Toe) = (0.1f, -0.09f);
                var (hands, yaw) = (new CircuitHands(), car.Yaw);
                for (var i = 0; i < 36; i++)
                {
                    hands.Take(car, false, key, 1f, 0f, false, k_Frame);
                    car.Move(k_Frame);
                }
                Assert.Greater((car.Yaw - yaw) * key, 0.1f);
            }
        }

        // The rate before: 0.27 of a front wing for a square hit at 130 km/h.
        [Test]
        public void DamageAddsUpTwiceAsFastAsAtFirst()
        {
            var line = CircuitPlace.All[0].Line;
            CircuitCar car = new(line), post = new(line);
            car.Put(1500f, 0f, 30f);
            post.Put(1504f, 0f, 0f);
            CircuitCar.Meet(car, post);
            var hit = car.Hit;
            Assert.AreEqual(0, car.Lost);
            Assert.That(hit, Is.InRange(8f, 49f));
            Assert.AreEqual(2f * 0.27f * Mathf.Pow((hit - CircuitCar.Brush) / (CircuitCar.Bad - CircuitCar.Brush), 1.3f), 1f - car.FrontWing, 0.01f);
        }

        [Test]
        public void ABetterDriverIsQuickerButAllGoFlatOutOnAStraight()
        {
            var line = CircuitPlace.All[0].Line;
            CircuitPilot best = new(line, 0f), last = new(best);
            best.Learn(0.88f);
            last.Learn(0.74f);
            float Lap(CircuitPilot pilot) => Enumerable.Range(0, (int)line.Length).Sum(s => 1f / pilot.Fast(s));
            Assert.Greater(Lap(last), Lap(best) * 1.05f);
            Assert.AreEqual(Enumerable.Range(0, (int)line.Length).Max(s => best.Fast(s)), Enumerable.Range(0, (int)line.Length).Max(s => last.Fast(s)), 0.1f);
        }
    }
}
