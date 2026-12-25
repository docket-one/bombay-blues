using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // Night Circuit's tyres, brakes, engine, fuel and broken parts: each one must change how the car drives.
    public class CircuitFaultTests
    {
        const float k_Frame = 1f / 60f;
        readonly CircuitLine m_Line = CircuitPlace.All[0].Line;

        CircuitCar Car(float speed, float round = 100f)
        {
            var car = new CircuitCar(m_Line);
            car.Put(round, 0f, speed);
            return car;
        }

        // Full power, full brakes or neither for a while, steered along the road.
        void Run(CircuitCar car, float seconds, float throttle, float brake, bool steered = true)
        {
            var pilot = new CircuitPilot(m_Line, car.Wet) { Bold = 9f };
            for (var t = 0f; t < seconds; t += k_Frame)
            {
                pilot.Drive(car);
                (car.Throttle, car.Brake) = (throttle, brake);
                if (!steered)
                    car.Steer = 0f;
                car.Move(k_Frame);
            }
        }

        float Stop(System.Action<CircuitCar> hurt)
        {
            var car = Car(200f / 3.6f);
            hurt(car);
            var pilot = new CircuitPilot(m_Line, 0f) { Bold = 9f };
            for (var i = 0; i < 60 * 20 && car.Speed > 1f; i++)
            {
                pilot.Drive(car);
                (car.Throttle, car.Brake) = (0f, 1f);
                car.Move(k_Frame);
            }
            return car.Round - 100f;
        }

        [Test]
        public void GlowingBrakesFadeAndWornOutOnesFail()
        {
            var good = Stop(_ => { });
            void All(CircuitCar car, float disc, float pads)
            {
                for (var i = 0; i < 4; i++)
                    (car.Wheels[i].Disc, car.Wheels[i].Pads) = (disc, pads);
            }
            var hot = Stop(c => All(c, 1250f, 1f));
            Assert.Greater(hot, good * 1.1f);
            Assert.Greater(Stop(c => All(c, 300f, 0f)), hot * 1.5f, "no pads, hardly any braking");
        }

        [Test]
        public void HardBrakingHeatsTheDiscsAndDrivingCoolsThem()
        {
            var car = Car(80f);
            var before = car.Wheels[0].Disc;
            Run(car, 1.5f, 0f, 1f);
            var hot = car.Wheels[0].Disc;
            Assert.Greater(hot, before + 150f);
            Run(car, 8f, 0.6f, 0f);
            Assert.Less(car.Wheels[0].Disc, hot - 100f);
        }

        [Test]
        public void SoftGripsBestHardLastsLongestRainIsForRain()
        {
            float Able(CircuitTyre tyre, float wet)
            {
                var car = new CircuitCar(m_Line) { Wet = wet };
                car.Fresh(tyre, 30f);
                car.Put(100f, 0f, 50f);
                return car.Able;
            }
            Assert.Greater(Able(CircuitTyre.Soft, 0f), Able(CircuitTyre.Hard, 0f));
            Assert.Greater(Able(CircuitTyre.Hard, 0f), Able(CircuitTyre.Rain, 0f));
            Assert.Greater(Able(CircuitTyre.Rain, 1f), Able(CircuitTyre.Soft, 1f) * 1.1f);
            float Worn(CircuitTyre tyre)
            {
                var car = Car(60f);
                car.Fresh(tyre, 30f);
                Run(car, 6f, 0.5f, 0f);
                return 1f - car.Rubber;
            }
            Assert.Greater(Worn(CircuitTyre.Soft), Worn(CircuitTyre.Hard) * 1.3f);
        }

        [Test]
        public void AFinishedTyreBurstsAndPullsTheCarAside()
        {
            var car = Car(60f);
            car.Wheels[1].Wear = 1.1499f;
            Run(car, 2f, 0.5f, 0f);
            Assert.IsTrue(car.Wheels[1].Burst);
            var straight = Car(60f, 10f);
            var torn = Car(60f, 10f);
            torn.Pop(1);
            Run(straight, 1.2f, 0.4f, 0f, false);
            Run(torn, 1.2f, 0.4f, 0f, false);
            Assert.Greater(Mathf.Abs(torn.Yaw - straight.Yaw), 0.01f);
            Assert.Less(torn.Speed, straight.Speed);
        }

        [Test]
        public void ABentArmPullsToOneSide()
        {
            CircuitCar straight = Car(60f, 10f), bent = Car(60f, 10f);
            (bent.Wheels[1].Arm, bent.Wheels[1].Toe) = (0.4f, 0.06f);
            Run(straight, 1f, 0.4f, 0f, false);
            Run(bent, 1f, 0.4f, 0f, false);
            Assert.Greater(Mathf.Abs(bent.Yaw - straight.Yaw), 0.01f);
        }

        [Test]
        public void ABlockedRadiatorOverheatsLosesPowerSmokesAndBurns()
        {
            var car = Car(70f);
            (car.Radiator[0], car.Radiator[1]) = (0f, 0f);
            float smoked = 0f, burnt = 0f;
            for (var t = 0f; t < 90f && burnt == 0f; t += 0.5f)
            {
                Run(car, 0.5f, 1f, 0f);
                if (smoked == 0f && car.Smoke > 0.2f)
                    smoked = t;
                if (car.Fire > 0f)
                    burnt = t;
            }
            Assert.Greater(smoked, 3f, "not at once");
            Assert.Greater(burnt, smoked + 3f, "smoke warns you before the fire");
            Assert.Less(car.Engine, 1f);
            Assert.Greater(burnt - smoked, 15f, "long enough to do something about it");
            for (var i = 0; i < 80; i++)
                Run(car, 0.5f, 1f, 0f);
            Assert.AreEqual(CircuitEnd.Engine, car.Unfit, "a fire left alone ends it");
        }

        [Test]
        public void AWholeCarStaysCool()
        {
            var car = new CircuitCar(m_Line);
            var pilot = new CircuitPilot(m_Line, 0f) { Bold = 0.85f };
            car.Fresh(CircuitTyre.Hard, CircuitCar.Tank);
            car.Put(0f, 0f, 50f);
            for (var i = 0; i < 60 * 150; i++)
            {
                pilot.Drive(car);
                car.Move(k_Frame);
                Assert.Less(car.Hot, 122f, $"after {i / 60} s");
                Assert.Less(car.Wheels[0].Disc, 1250f, $"after {i / 60} s");
            }
            Assert.Greater(car.Rubber, 0.4f);
            Assert.Less(car.Fuel, CircuitCar.Tank - 10f, "and burns fuel");
            Assert.AreEqual(1f, car.Health, 0.05f);
        }

        [Test]
        public void ALostWingMeansSlowerCorners()
        {
            float Able(float wing)
            {
                var car = Car(60f);
                car.FrontWing = wing;
                return car.Able;
            }
            Assert.Less(Able(0f), Able(1f) * 0.92f);
        }

        [Test]
        public void AFullTankIsSlowerAndAnEmptyOneStopsYou()
        {
            float Reach(float fuel)
            {
                var car = Car(20f);
                car.Fuel = fuel;
                Run(car, 5f, 1f, 0f);
                return car.Speed;
            }
            Assert.Greater(Reach(5f), Reach(60f) + 0.5f);
            Assert.Less(Reach(0f), 20f);
        }

        [Test]
        public void AHardWallBreaksPartsOff()
        {
            var car = new CircuitCar(m_Line);
            car.Put(300f, 8f, 60f);
            car.Yaw += 1.1f;
            for (var i = 0; i < 90; i++)
                car.Move(k_Frame);
            Assert.AreNotEqual(0, car.Lost, "over 180 km/h straight in");
            Assert.Less(car.Health, 0.8f);
            car.Mend(true, true, true, true);
            Assert.AreEqual(1f, car.FrontWing);
        }

        // Into the wall on the right with this much speed straight at it (km/h), nose first or tail first, and left to settle.
        void Crash(CircuitCar car, float straight, bool tail = false)
        {
            car.Put(1500f, 6.5f, 0f);
            car.Yaw += tail ? -Mathf.PI / 2f + 0.25f : Mathf.PI / 2f - 0.25f;
            car.Forward = (tail ? -1f : 1f) * straight / 3.6f / Mathf.Cos(0.25f);
            car.Turning = 0f;
            for (var i = 0; i < 60 * 3; i++)
            {
                (car.Throttle, car.Brake, car.Steer) = (0f, i < 20 ? 0f : 1f, 0f);
                car.Move(k_Frame);
            }
        }

        static bool AnyBurst(CircuitCar car) => System.Array.Exists(car.Wheels, w => w.Burst);

        // The founder: "even 2-3 crashes lead to fire or i loose a tire very quickly"; then, with that cured, "multiple damage
        // by 2x". Two ordinary bad crashes only bend it.
        [Test]
        public void OrdinaryCrashesBendTheCarAndNoMore([Values(0f, 1f)] float backwards)
        {
            foreach (var speed in new[] { 40f, 80f, 125f })
            {
                var car = Car(0f);
                var whole = car.Health;
                for (var i = 0; i < (speed > 100f ? 2 : 3); i++)
                {
                    Crash(car, speed, backwards > 0f);
                    Assert.Less(car.Health, whole, "each one shows");
                    whole = car.Health;
                }
                Assert.IsFalse(AnyBurst(car), $"burst at {speed}");
                Assert.AreEqual(0, car.Lost & 0xF0, $"a wheel at {speed}");
                Assert.AreEqual(0f, car.Fire, $"fire at {speed}");
                Assert.AreEqual(CircuitEnd.None, car.Unfit);
                // And it is still a racing car: no fire on the way round either.
                car.Put(100f, 0f, 40f);
                var pilot = new CircuitPilot(m_Line, 0f) { Bold = 0.67f };
                for (var i = 0; i < 60 * 90; i++)
                {
                    pilot.Drive(car);
                    car.Move(k_Frame);
                }
                Assert.AreEqual(0f, car.Fire);
                Assert.Less(car.Baked, 0.2f);
                Assert.IsFalse(AnyBurst(car));
            }
        }

        [Test]
        public void ManySolidCrashesOrOneExtremeOneTakeAWheel()
        {
            var car = Car(0f);
            var needed = 0;
            while ((car.Lost & 0xF0) == 0 && needed < 30)
            {
                Crash(car, 125f);
                needed++;
            }
            Assert.That(needed, Is.InRange(3, 4));
            var once = Car(0f);
            Crash(once, 240f);
            Assert.AreNotEqual(0, once.Lost & 0xF0);
            var tail = Car(0f);
            Crash(tail, 240f, true);
            Assert.Greater(tail.Fire, 0f);
        }

        [Test]
        public void AWholeCarNeverCooksItselfHoweverSlowlyItIsDriven()
        {
            foreach (var speed in new[] { 5f, 12f, 20f, 35f, 60f })
            {
                var car = Car(speed);
                for (var i = 0; i < 60 * 90; i++)
                {
                    car.Put(100f, 0f, speed);
                    (car.Throttle, car.Brake) = (1f, 0f);
                    car.Move(k_Frame);
                }
                Assert.Less(car.Hot, 135f, $"at {speed} m/s");
                Assert.AreEqual(1f, car.Engine, 0.001f);
            }
        }

        [Test]
        public void AFinishedTyreGivesTimeToReachThePits()
        {
            var car = Car(60f);
            car.Wheels[1].Wear = 1f;
            var ran = 0f;
            for (; ran < 60f && !car.Wheels[1].Burst; ran += 0.5f)
                Run(car, 0.5f, 0.6f, 0f);
            Assert.Greater(ran, 20f);
        }

        static readonly (CircuitEnd why, System.Action<CircuitCar> how)[] s_Ends =
        {
            (CircuitEnd.Wheel, c => c.Tear(1)),
            (CircuitEnd.Tyres, c => { c.Pop(0); c.Pop(3); }),
            (CircuitEnd.Engine, c => c.Engine = 0f),
            (CircuitEnd.Engine, c => c.Fire = 1f),
            (CircuitEnd.Fuel, c => c.Fuel = 0f),
            (CircuitEnd.Brakes, c => { for (var i = 0; i < 4; i++) c.Wheels[i].Pads = 0f; }),
        };

        // Uphill, downhill and in corners, fast and already standing: you are always asked, and soon.
        [Test]
        public void EveryUnfitCarIsStoppedAndAsksWhatNext()
        {
            foreach (var (why, how) in s_Ends)
                foreach (var speed in new[] { 0f, 12f, 80f })
                    for (var at = 0f; at < m_Line.Length; at += 700f)
                    {
                        var car = Car(speed, at);
                        var halt = new CircuitHalt();
                        Assert.IsFalse(halt.Follow(car, k_Frame, false), "a whole one drives on");
                        how(car);
                        var took = 0f;
                        while (!halt.Follow(car, k_Frame, false))
                        {
                            took += k_Frame;
                            Assert.AreEqual(why, halt.Why);
                            Assert.LessOrEqual(took, CircuitHalt.Most + 0.1f, $"{why} at {at} m, {speed} m/s");
                            (car.Throttle, car.Brake) = (0f, 1f);
                            car.Move(k_Frame);
                        }
                        Assert.IsNotEmpty(CircuitHalt.Say(car, halt.Why, new[] { "a", "b", "c", "d" }));
                    }
        }

        [Test]
        public void OneBurstTyreMayLimpHome()
        {
            var car = Car(50f);
            car.Pop(2);
            Assert.AreEqual(CircuitEnd.None, car.Unfit);
            Assert.IsFalse(new CircuitHalt().Follow(car, 60f, false));
        }

        [Test]
        public void ATowMakesAnyCarWholeAndNeverPays()
        {
            foreach (var (_, how) in s_Ends)
                foreach (var at in new[] { 300f, 2000f, m_Line.Length - 200f })
                {
                    var car = Car(20f, 10f);
                    var cars = new[] { car, Car(0f, 900f) };
                    var pilots = new[] { new CircuitPilot(m_Line, 0f), new CircuitPilot(m_Line, 0f) };
                    var times = new CircuitTimes(cars, m_Line.Length, 5);
                    var pits = new CircuitPits(m_Line, cars, pilots, times, 5, 0f);
                    var time = 0f;
                    for (var s = 10f; s < at; s += 20f)
                    {
                        car.Put(s, 0f, 60f);
                        times.Follow(cars, time += 0.3f);
                    }
                    how(car);
                    var (before, way) = (times.Gone[0], pits.Way(0));
                    Assert.That(way, Is.LessThan(0f).Or.LessThan(CircuitPits.Near));
                    pits.Tow(0);
                    var waited = 0f;
                    for (; waited < 90f && pits.Stops[0].Made == 0; waited += k_Frame)
                    {
                        pilots[0].Drive(car);
                        car.Move(k_Frame);
                        times.Follow(cars, time += k_Frame);
                        pits.Move(k_Frame);
                    }
                    Assert.AreEqual(1, pits.Stops[0].Made);
                    Assert.AreEqual(CircuitEnd.None, car.Unfit);
                    Assert.AreEqual(0, car.Lost);
                    Assert.Greater(car.Fuel, 5f);
                    Assert.IsTrue(car.Runs);
                    Assert.AreEqual(before + way, times.Gone[0], 3f, $"{how.Method.Name} {at} {car.Round} {car.Across} {car.Speed} {waited}");
                    // At racing speed the same road takes less than the tow.
                    Assert.Greater(waited, Mathf.Max(way, 0f) / 60f + 5f);
                    Assert.IsTrue(times.Void[0]);
                    Assert.AreEqual(0, times.Lap[0]);
                }
        }

        [Test]
        public void ATowNeverTakesTheFlag()
        {
            var car = Car(20f, m_Line.Length - 150f);
            var times = new CircuitTimes(new[] { car }, m_Line.Length, 1);
            var pits = new CircuitPits(m_Line, new[] { car }, new[] { new CircuitPilot(m_Line, 0f) }, times, 1, 0f);
            times.Gone[0] = m_Line.Length - 150f;
            car.Tear(0);
            pits.Tow(0);
            times.Follow(new[] { car }, 100f);
            Assert.AreEqual(0f, times.Home[0]);
        }

        [Test]
        public void ARivalThatCantRaceOnPullsOffAndRetires()
        {
            foreach (var (_, how) in s_Ends)
            {
                var cars = new[] { Car(0f, 900f), Car(50f, 100f) };
                var pilots = new[] { new CircuitPilot(m_Line, 0f), new CircuitPilot(m_Line, 0f) };
                var pits = new CircuitPits(m_Line, cars, pilots, new CircuitTimes(cars, m_Line.Length, 5), 5, 0f);
                how(cars[1]);
                for (var t = 0f; t < 40f && !cars[1].Gone; t += k_Frame)
                {
                    pilots[1].Drive(cars[1]);
                    cars[1].Move(k_Frame);
                    pits.Move(k_Frame);
                }
                Assert.IsTrue(cars[1].Out);
                Assert.IsTrue(cars[1].Gone);
            }
        }
    }
}
