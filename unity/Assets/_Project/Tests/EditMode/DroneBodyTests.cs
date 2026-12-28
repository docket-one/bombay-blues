using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // The drone obeys physics: only its propellers, gravity, the air and knocks move it.
    public class DroneBodyTests
    {
        const float k_Step = 1f / 240f;

        static DroneBody Hovering(float height = 100f)
        {
            var body = new DroneBody();
            body.Rest(Vector3.up * height, 0f);
            return body;
        }

        static void Run(DroneBody body, float seconds, float share, Vector3 turning = default, bool boost = false)
        {
            for (var t = 0f; t < seconds; t += k_Step)
                body.Step(k_Step, share, turning, boost, false, Vector3.zero);
        }

        static void Tilt(DroneBody body, float degrees)
        {
            // Nose down until it leans this far, then held there by the motors.
            for (var t = 0f; t < 2f && Vector3.Angle(body.Up, Vector3.up) < degrees - 4f; t += k_Step)
                body.Step(k_Step, DroneBody.Hover, new Vector3(4f, 0f, 0f), false, false, Vector3.zero);
            Run(body, 0.15f, DroneBody.Hover);
        }

        [Test]
        public void LevelItCanOnlyGoUpAndDownHoweverHardThePropellersPush()
        {
            var body = Hovering();
            Run(body, 2f, 0.6f);
            Assert.Greater(body.Velocity.y, 15f);
            Assert.Less(new Vector2(body.Velocity.x, body.Velocity.z).magnitude, 0.05f, "no tilt, no travel");
        }

        [Test]
        public void TiltedItTravelsAndSinksUnlessGivenMoreThrottle()
        {
            var body = Hovering();
            Tilt(body, 40f);
            var before = body.Position;
            Run(body, 1.5f, DroneBody.Hover);
            Assert.Greater(body.Position.z - before.z, 3f, "goes the way it leans");
            Assert.Less(body.Position.y - before.y, -1.5f, "and sinks");
            var more = Hovering();
            Tilt(more, 40f);
            before = more.Position;
            Run(more, 1.5f, DroneBody.Hover * 1.7f);
            Assert.Greater(more.Position.y, before.y);
        }

        [Test]
        public void WithTheThrottleCutItFallsAtOneG()
        {
            var body = Hovering();
            for (var t = 0f; t < 1f; t += k_Step)
                body.Step(k_Step, 0f, Vector3.zero, false, true, Vector3.zero);
            Assert.That(body.Position.y, Is.InRange(95f, 96.2f));
        }

        [Test]
        public void ItCarriesOnAfterLevellingOut()
        {
            var body = Hovering();
            Tilt(body, 45f);
            Run(body, 1.5f, DroneBody.Hover * 1.6f);
            var fast = body.Velocity.z;
            for (var t = 0f; t < 0.7f; t += k_Step)
                body.Step(k_Step, DroneBody.Hover, new Vector3(-2f * Mathf.Asin(body.Attitude.x) * 8f, 0f, 0f), false, false, Vector3.zero);
            Assert.Less(Vector3.Angle(body.Up, Vector3.up), 8f, "level again");
            Assert.Greater(body.Velocity.z, fast * 0.6f, "still sliding forward");
        }

        [Test]
        public void ItTurnsByDrivingItsMotorsUnequally()
        {
            var body = Hovering();
            Run(body, 0.03f, 0.3f, new Vector3(0f, 0f, -8f));
            Assert.Greater(body.Motors[0], body.Motors[1] + 0.05f, "left harder than right to roll right");
            Assert.Greater(body.Motors[2], body.Motors[3] + 0.05f);
            Run(body, 0.12f, 0.3f, new Vector3(0f, 0f, -8f));
            Assert.Less((body.Attitude * Vector3.right).y, -0.3f);
            body = Hovering();
            Run(body, 0.03f, 0.3f, new Vector3(8f, 0f, 0f));
            Assert.Greater(body.Motors[2], body.Motors[0] + 0.05f, "back harder than front to nose over");
            Run(body, 0.12f, 0.3f, new Vector3(8f, 0f, 0f));
            Assert.Less((body.Attitude * Vector3.forward).y, -0.3f);
        }

        [Test]
        public void AClippedPropellerSpinsItRound()
        {
            var body = Hovering();
            body.Velocity = Vector3.forward * 8f;
            var tip = body.Part(2, out var radius);
            var struck = body.Knock(tip, radius, Vector3.back, 0.01f);
            Assert.AreEqual(8f, struck, 0.01f);
            Assert.Greater(Mathf.Abs(body.Spin.y), 3f);
            Assert.Less(body.Velocity.z, 8f);
            Assert.Greater(body.Velocity.z, -8f);
        }

        [Test]
        public void TopSpeedIsARealRacingDrones()
        {
            float Fastest(bool boost)
            {
                var best = 0f;
                for (var lean = 45f; lean <= 80f; lean += 5f)
                {
                    var body = Hovering();
                    body.Attitude = Quaternion.Euler(lean, 0f, 0f);
                    Run(body, 8f, boost ? 1f : DroneBody.Usual, default, boost);
                    if (body.Velocity.y > -1f)
                        best = Mathf.Max(best, body.Velocity.z);
                }
                return best * 3.6f;
            }
            float usual = Fastest(false), boosted = Fastest(true);
            Debug.Log($"[DroneRace] top speed {usual:F0} km/h, boosted {boosted:F0} km/h");
            Assert.That(usual, Is.InRange(110f, 165f));
            Assert.Greater(boosted, usual + 4f);
        }
    }
}
