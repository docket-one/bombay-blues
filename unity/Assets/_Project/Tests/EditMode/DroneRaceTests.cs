using System.Collections.Generic;
using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    [TestFixture(DroneCourse.Stage.MidnightMonsoon)]
    [TestFixture(DroneCourse.Stage.KiteDay)]
    [TestFixture(DroneCourse.Stage.OldWorks)]
    public class DroneRaceTests
    {
        readonly DroneCourse m_Course;

        public DroneRaceTests(DroneCourse.Stage stage) => m_Course = new DroneCourse(stage);

        DroneRace Fly(float dt, List<DroneRace.Event> events, bool boost = false, float limit = 420f, bool byHand = false)
        {
            var race = new DroneRace(m_Course);
            race.Happened += events.Add;
            race.Happened += e => { if (e is DroneRace.Event.Missed or DroneRace.Event.Crash) Debug.Log($"[DroneRace] {m_Course.Place}: {e} near gate {race.NextGate} at {race.At:F0} m, {race.Position}, {race.Velocity.magnitude:F0} m/s"); };
            while (!race.Finished && race.Seconds < limit)
            {
                var sticks = race.Pilot();
                sticks.Boost = boost && (race.Boost > 0.5f || race.Boosting);
                race.Advance(dt, byHand ? race.ByHand(sticks) : sticks);
            }
            return race;
        }

        [Test]
        public void TheRacingLineIsClearOfEveryWall()
        {
            for (var at = 0f; at < m_Course.Length; at += 2f)
                Assert.Greater(m_Course.Clear(m_Course.Point(at), DroneRace.Radius, out _), 3f, $"{at:F0} m round, at {m_Course.Point(at)}");
        }

        [Test]
        public void ALapHasTwoCheckpointsWellApartAndAFinishLine()
        {
            Assert.AreEqual(3, m_Course.Gates.Count);
            var last = 0f;
            foreach (var gate in m_Course.Gates)
            {
                Assert.Greater(gate.At - last, 200f, $"checkpoint at {gate.At:F0} m");
                last = gate.At;
            }
            Assert.AreEqual(m_Course.Length, last, 0.1f);
        }

        [Test]
        public void ACrashPutsYouBackNearWhereItHappened()
        {
            var race = new DroneRace(m_Course);
            while (race.At < 180f && race.Seconds < 30f)
                race.Advance(1f / 60f, race.Pilot());
            var at = race.At;
            race.GiveUp();
            while (race.Crashed)
                race.Advance(1f / 60f, default);
            Assert.That(race.At, Is.InRange(at - 12f, at + 2f));
        }

        [Test]
        public void EveryGateFitsBetweenTheWalls()
        {
            foreach (var gate in m_Course.Gates)
            {
                var across = Vector3.Cross(Vector3.up, gate.Forward).normalized;
                var up = Vector3.Cross(gate.Forward, across);
                for (var a = 0; a < 12; a++)
                {
                    var p = gate.Centre + (across * Mathf.Cos(a * Mathf.PI / 6f) + up * Mathf.Sin(a * Mathf.PI / 6f)) * DroneCourse.GateRadius;
                    Assert.Greater(m_Course.Clear(p, 0.1f, out _), 0f, $"gate at {gate.At:F0} m");
                }
            }
        }

        [Test]
        public void AGoodPilotFinishesThreeLapsThroughEveryGateWithoutCrashing()
        {
            var events = new List<DroneRace.Event>();
            var race = Fly(1f / 60f, events);
            Debug.Log($"[DroneRace] {m_Course.Place}: {m_Course.Length:F0} m a lap, race {race.Time:F1} s, best lap {race.BestLap:F1} s, {m_Course.Walls.Count} walls");
            Assert.IsTrue(race.Finished, $"stopped on lap {race.Lap} at gate {race.NextGate} after {race.Seconds:F0} s");
            Assert.AreEqual(0, events.FindAll(e => e == DroneRace.Event.Crash).Count, "crashes");
            Assert.AreEqual(0, events.FindAll(e => e == DroneRace.Event.Missed).Count, "missed gates");
            Assert.AreEqual(m_Course.Gates.Count * DroneRace.Laps, events.FindAll(e => e == DroneRace.Event.Gate).Count);
            Assert.That(race.Time, Is.InRange(110f, 260f));
        }

        // Nothing but throttle, tilt and yaw: every stage can be flown with the real sticks.
        [Test]
        public void APilotOnThrottleTiltAndYawAloneGetsRound()
        {
            var events = new List<DroneRace.Event>();
            var race = Fly(1f / 60f, events, byHand: true);
            Debug.Log($"[DroneRace] {m_Course.Place} by hand: race {race.Time:F1} s, best lap {race.BestLap:F1} s, {events.FindAll(e => e == DroneRace.Event.Missed).Count} missed, {events.FindAll(e => e == DroneRace.Event.Crash).Count} crashes");
            Assert.IsTrue(race.Finished, $"stopped on lap {race.Lap} at gate {race.NextGate}");
            Assert.LessOrEqual(events.FindAll(e => e == DroneRace.Event.Crash).Count, 1);
            Assert.LessOrEqual(events.FindAll(e => e == DroneRace.Event.Missed).Count, 1);
        }

        [Test]
        public void GivingUpPutsYouBackOnTheLine()
        {
            var race = new DroneRace(m_Course);
            race.GiveUp();
            Assert.IsTrue(race.Crashed);
            for (var t = 0f; t < 1.5f; t += 1f / 60f)
                race.Advance(1f / 60f, default);
            Assert.IsFalse(race.Crashed);
        }

        [Test]
        public void TheRaceIsTheSameAtAnyFrameRate()
        {
            var smooth = Fly(1f / 60f, new List<DroneRace.Event>());
            var slow = Fly(1f / 30f, new List<DroneRace.Event>());
            Assert.AreEqual(smooth.Time, slow.Time, 3f);
        }

        [Test]
        public void BoostIsFaster()
        {
            Assert.Less(Fly(1f / 60f, new List<DroneRace.Event>(), boost: true).Seconds, Fly(1f / 60f, new List<DroneRace.Event>()).Seconds - 1f);
        }

        [Test]
        public void AStuntPaysInBoostAndChainsAreWorthMore()
        {
            var race = new DroneRace(m_Course);
            var before = race.Boost;
            for (var i = 1; i <= 2; i++)
            {
                Assert.IsTrue(race.Start(DroneRace.Trick.RollLeft));
                Assert.IsFalse(race.Start(DroneRace.Trick.FlipBack), "one at a time");
                for (var t = 0f; race.Tricks < i && t < 1f; t += 1f / 60f)
                    race.Advance(1f / 60f, race.Pilot());
                Assert.AreEqual(i, race.Tricks);
            }
            Assert.AreEqual(300, race.Score);
            Assert.Greater(race.Boost, before + 0.3f);
        }

        [Test]
        public void AStuntGateIsWorthMoreInTheMiddleOfAStunt()
        {
            if (!m_Course.Stunts)
            {
                Assert.IsFalse(m_Course.Gates.Exists(g => g.Stunt));
                return;
            }
            int Points(bool roll)
            {
                var race = new DroneRace(m_Course);
                var gates = 0;
                while (race.Lap == 0 && race.Seconds < 100f)
                {
                    var next = m_Course.Gates[race.NextGate];
                    var far = Vector3.Distance(race.Position, next.Centre);
                    if (roll && next.Stunt && far < 11f)
                        race.Start(DroneRace.Trick.RollRight);
                    race.Advance(1f / 60f, race.Pilot());
                    gates = race.StuntGates;
                }
                return gates;
            }
            Assert.AreEqual(0, Points(false));
            Assert.AreEqual(2, Points(true));
        }

        [Test]
        public void HittingAWallHeadOnCrashesAndPutsYouBackOnTheLine()
        {
            var race = new DroneRace(m_Course);
            var events = new List<DroneRace.Event>();
            race.Happened += events.Add;
            for (var t = 0f; t < 12f && !events.Contains(DroneRace.Event.Crash); t += 1f / 60f)
                race.Advance(1f / 60f, new DroneRace.Sticks { Climb = -1f });
            Assert.Contains(DroneRace.Event.Crash, events, "into the street");
            for (var t = 0f; t < 1.5f; t += 1f / 60f)
                race.Advance(1f / 60f, default);
            Assert.Contains(DroneRace.Event.Back, events);
            Assert.IsFalse(race.Crashed);
            Assert.Greater(m_Course.Clear(race.Position, DroneRace.Radius, out _), 0f);
        }

        DroneRace Wander(int seed, bool help, float seconds, List<DroneRace.Event> events)
        {
            var random = new System.Random(seed);
            var race = new DroneRace(m_Course, free: true);
            race.Happened += events.Add;
            var sticks = new DroneRace.Sticks();
            for (var i = 0; i < seconds * 60f; i++)
            {
                if (i % 50 == 0)
                    sticks = new DroneRace.Sticks { Turn = (float)random.NextDouble() * 2f - 1f, Climb = (float)random.NextDouble() * 1.4f - 0.7f, Boost = i % 100 == 0 };
                race.Advance(1f / 60f, help ? race.Guard(sticks) : sticks);
                Assert.Greater(m_Course.Clear(race.Position, 0.1f, out _), -0.05f, $"step {i}");
            }
            return race;
        }

        [Test]
        public void FreestyleHasNoGatesLapsOrFinish()
        {
            var events = new List<DroneRace.Event>();
            var race = new DroneRace(m_Course, free: true);
            race.Happened += events.Add;
            // Straight down the racing line, through where every gate would be.
            for (var i = 0; i < 60 * 30; i++)
                race.Advance(1f / 60f, new DroneRace.Sticks { Climb = i < 120 ? 1f : 0f });
            Assert.IsFalse(race.Finished);
            Assert.AreEqual(0, race.Lap);
            Assert.AreEqual(0f, race.Penalty);
            Assert.IsFalse(events.Exists(e => e is DroneRace.Event.Gate or DroneRace.Event.Missed or DroneRace.Event.Lap or DroneRace.Event.StuntGate));
        }

        [Test]
        public void TheAcceleratorBuildsSpeedAndLettingGoLosesIt()
        {
            var race = new DroneRace(m_Course, free: true);
            void Hold(float gas, float seconds)
            {
                for (var i = 0; i < seconds * 60f; i++)
                    race.Advance(1f / 60f, race.Guard(new DroneRace.Sticks { Throttled = true, Gas = gas }));
            }
            Hold(0f, 4f);
            Assert.Less(race.Velocity.magnitude, 3f, "let go, it hovers");
            Hold(1f, 0.6f);
            var soon = race.Velocity.magnitude;
            Hold(1f, 1f);
            Assert.Greater(race.Velocity.magnitude, soon + 4f, "still gaining after the first moment");
            Hold(0f, 4f);
            Assert.Less(race.Velocity.magnitude, 5f, "let go, it slows again");
        }

        [Test]
        public void FullThrottleAllTheWayRoundFinishesTheRace()
        {
            var race = new DroneRace(m_Course);
            var crashes = 0;
            race.Happened += e => crashes += e == DroneRace.Event.Crash ? 1 : 0;
            while (!race.Finished && race.Seconds < 420f)
            {
                var sticks = race.Pilot();
                (sticks.Throttled, sticks.Gas) = (true, 1f);
                race.Advance(1f / 60f, sticks);
            }
            Debug.Log($"[DroneRace] {m_Course.Place}: full throttle {race.Time:F1} s, {crashes} crashes");
            Assert.IsTrue(race.Finished);
            Assert.LessOrEqual(crashes, 1);
        }

        [Test]
        public void FreestyleStopsAndHovers()
        {
            var race = new DroneRace(m_Course, free: true);
            for (var i = 0; i < 60 * 5; i++)
                race.Advance(1f / 60f, new DroneRace.Sticks { Brake = 1f });
            Assert.Less(race.Velocity.magnitude, 1.5f, "the wind moves it a little");
            var height = race.Position.y;
            for (var i = 0; i < 60; i++)
                race.Advance(1f / 60f, new DroneRace.Sticks { Brake = 1f, Climb = 0.5f });
            Assert.Greater(race.Position.y, height + 1f, "lifts straight up");
        }

        [Test]
        public void FreestyleNeverLeavesThePlaceAndACrashPutsYouBackNearby()
        {
            var race = new DroneRace(m_Course, free: true);
            var turned = false;
            var crashed = Vector3.zero;
            race.Happened += e =>
            {
                turned |= e == DroneRace.Event.Edge;
                if (e == DroneRace.Event.Crash)
                    crashed = race.Position;
                if (e == DroneRace.Event.Back)
                    Assert.Less(Vector3.Distance(race.Position, crashed), 90f, "back near the crash");
            };
            // Up over everything, then flat out for the horizon, whatever the stick says.
            for (var i = 0; i < 60 * 70; i++)
            {
                race.Advance(1f / 60f, new DroneRace.Sticks { Climb = i < 60 * 7 ? 1f : 0f, Boost = true });
                var out2 = race.Position - m_Course.Middle;
                Assert.Less(new Vector2(out2.x, out2.z).magnitude, m_Course.Reach + 70f, $"step {i}");
            }
            Assert.IsTrue(turned, "reached the edge");
            Wander(9, false, 60f, new List<DroneRace.Event>());
        }

        [Test]
        public void FreestyleHelpKeepsYouOffTheWalls()
        {
            int Crashes(bool help)
            {
                var events = new List<DroneRace.Event>();
                for (var seed = 1; seed <= 3; seed++)
                    Wander(seed, help, 60f, events);
                return events.FindAll(e => e == DroneRace.Event.Crash).Count;
            }
            int with = Crashes(true), without = Crashes(false);
            Debug.Log($"[DroneRace] {m_Course.Place}: freestyle wandering for 3 minutes crashed {with} times with help, {without} without");
            Assert.Less(with, without / 2f);
        }

        [Test]
        public void NothingYouDoEscapesThroughAWall()
        {
            var random = new System.Random(4);
            var race = new DroneRace(m_Course);
            var sticks = new DroneRace.Sticks();
            for (var i = 0; i < 6000; i++)
            {
                if (i % 40 == 0)
                    sticks = new DroneRace.Sticks { Turn = (float)random.NextDouble() * 2f - 1f, Climb = (float)random.NextDouble() * 2f - 1f, Boost = i % 80 == 0 };
                race.Advance(1f / 60f, sticks);
                Assert.Greater(m_Course.Clear(race.Position, 0.1f, out _), -0.05f, $"step {i}");
            }
            race.Advance(1f / 60f, new DroneRace.Sticks { Turn = float.NaN, Climb = float.PositiveInfinity });
            Assert.IsFalse(float.IsNaN(race.Position.x));
        }

        [Test]
        public void RivalsKeepTheirOwnPaceToTheFinish()
        {
            float Finish(float pace)
            {
                var rival = new DroneRival(m_Course, 1, pace);
                var t = 0f;
                for (; rival.FinishedAt <= 0f && t < 400f; t += 1f / 60f)
                    rival.Advance(1f / 60f, t);
                return t;
            }
            Assert.Less(Finish(34f), Finish(27f));
        }
    }
}
