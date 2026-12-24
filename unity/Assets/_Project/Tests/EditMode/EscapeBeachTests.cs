using System.Collections.Generic;
using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class EscapeBeachTests
    {
        static Ray Look(float yaw, float down) => new(Vector3.zero, Quaternion.Euler(down, yaw, 0f) * Vector3.forward);

        [Test]
        public void RaysFindWaterOnlyWhereTheSeaIs()
        {
            Assert.IsTrue(BeachShore.TryHit(Look(0f, 20f), out var point));
            Assert.AreEqual(-BeachShore.Eye, point.y, 1e-4f);
            Assert.AreEqual(BeachShore.Eye / Mathf.Tan(20f * Mathf.Deg2Rad), point.z, 1e-3f);
            Assert.IsFalse(BeachShore.TryHit(Look(0f, 45f), out _), "the sand at the feet");
            Assert.IsFalse(BeachShore.TryHit(Look(180f, 20f), out _), "the dunes behind");
            Assert.IsFalse(BeachShore.TryHit(Look(0f, 3f), out _), "past where a hand can stir the sea");
            Assert.IsFalse(BeachShore.TryHit(Look(0f, -10f), out _), "the sky");
        }

        [Test]
        public void OffshoreIsZeroOnTheFoamLineAndGrowsSeaward()
        {
            for (var yaw = -150f; yaw <= 90f; yaw += 15f)
            {
                var d = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
                var near = BeachShore.Near(yaw);
                Assert.AreEqual(0f, BeachShore.Offshore(d.x * near, d.y * near), 0.06f, $"yaw {yaw}");
                Assert.Greater(BeachShore.Offshore(d.x * (near + 1f), d.y * (near + 1f)), 0.1f, $"yaw {yaw}");
                Assert.Less(BeachShore.Offshore(d.x * (near - 0.5f), d.y * (near - 0.5f)), -0.05f, $"yaw {yaw}");
            }
        }

        [Test]
        public void TheSeaAlwaysEndsBeyondWhereItStarts()
        {
            for (var yaw = BeachShore.YawFrom; yaw <= BeachShore.YawTo; yaw += 1f)
                Assert.Greater(BeachShore.Far(yaw), BeachShore.Near(yaw), $"yaw {yaw}");
        }

        [Test]
        public void EveryHandRippleFitsTheRippleSquare()
        {
            for (var yaw = BeachShore.YawFrom; yaw <= BeachShore.YawTo; yaw += 2f)
            {
                for (var down = 4f; down < 40f; down += 1f)
                {
                    if (!BeachShore.TryHit(Look(yaw, down), out var p))
                        continue;
                    Assert.Less(Mathf.Abs(p.x - BeachWater.Middle.x), BeachWater.Side / 2f + 0.01f, $"yaw {yaw} down {down}");
                    Assert.Less(Mathf.Abs(p.z - BeachWater.Middle.y), BeachWater.Side / 2f + 0.01f, $"yaw {yaw} down {down}");
                }
            }
        }

        static List<(StoneFlight.Event what, Vector3 where)> Fly(Vector3 from, Vector3 velocity, float dt, out StoneFlight flight)
        {
            var contacts = new List<(StoneFlight.Event, Vector3)>();
            flight = new StoneFlight(-BeachShore.Eye, BeachShore.IsWater);
            flight.Launch(from, velocity);
            for (var t = 0f; t < 20f && flight.Flying; t += dt)
                flight.Advance(dt, (what, where, _) => contacts.Add((what, where)));
            Assert.IsFalse(flight.Flying, "it comes down");
            return contacts;
        }

        static readonly Vector3 k_Rock = new(0f, -0.6f, 0.52f);

        [Test]
        public void AnAimedStoneFirstTouchesTheTarget()
        {
            foreach (var target in new[] { new Vector3(0f, -1.35f, 3f), new Vector3(-4f, -1.35f, 3f), new Vector3(2f, -1.35f, 9f) })
            {
                var contacts = Fly(k_Rock, StoneFlight.Aim(k_Rock, target), 1f / 60f, out _);
                Assert.Less(Vector3.Distance(contacts[0].where, target), 0.15f, $"{target} got {contacts[0].where}");
            }
        }

        [Test]
        public void AFlatThrowSkipsAndAStrikeStraightDownSinks()
        {
            Fly(k_Rock, new Vector3(0f, 0.5f, 7f), 1f / 60f, out var flat);
            Assert.GreaterOrEqual(flat.Skips, 2);
            var steep = Fly(new Vector3(0f, 1f, 4f), new Vector3(0f, 0f, 0.5f), 1f / 60f, out var dropped);
            Assert.AreEqual(0, dropped.Skips);
            Assert.AreEqual(StoneFlight.Event.Sink, steep[0].what);
        }

        [Test]
        public void AStoneDroppedOnTheSandStops()
        {
            var contacts = Fly(k_Rock, Vector3.zero, 1f / 60f, out _);
            Assert.AreEqual(1, contacts.Count);
            Assert.AreEqual(StoneFlight.Event.Sand, contacts[0].what);
        }

        [Test]
        public void AThrowFliesTheSameAtAnyFrameRate()
        {
            var smooth = Fly(k_Rock, new Vector3(0.4f, 0.8f, 6.5f), 1f / 120f, out _);
            var rough = Fly(k_Rock, new Vector3(0.4f, 0.8f, 6.5f), 1f / 24f, out _);
            Assert.AreEqual(smooth.Count, rough.Count);
            for (var i = 0; i < smooth.Count; i++)
                Assert.Less(Vector3.Distance(smooth[i].where, rough[i].where), 1e-3f);
        }

        [Test]
        public void SurfLoudnessJoinsUpFromOneWaveToTheNext()
        {
            var last = BeachSurf.Loudness(0.9999f);
            var first = BeachSurf.Loudness(0f);
            Assert.AreEqual(last.roll, first.roll, 0.01f);
            Assert.AreEqual(last.wash, first.wash, 0.01f);
            Assert.AreEqual(last.drain, first.drain, 0.01f);
        }

        [Test]
        public void TheSeaIsHeardFromItsOwnSide()
        {
            var (left, right) = BeachSurf.Ears(Mathf.PI / 2f);
            Assert.Greater(right, left * 1.5f);
            var ahead = BeachSurf.Ears(0f);
            Assert.AreEqual(ahead.left, ahead.right, 1e-5f);
        }
    }
}
