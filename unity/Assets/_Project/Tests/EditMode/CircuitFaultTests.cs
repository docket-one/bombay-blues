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
            car.Wheels[1].Wear = 0.9999f;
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
            for (var i = 0; i < 40; i++)
                Run(car, 0.5f, 1f, 0f);
            Assert.IsTrue(car.Out, "a fire left alone ends the race");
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
            Assert.AreNotEqual(0, car.Lost);
            Assert.Less(car.Health, 0.8f);
            car.Mend(true, true, true, true);
            Assert.AreEqual(1f, car.FrontWing);
        }
    }
}
