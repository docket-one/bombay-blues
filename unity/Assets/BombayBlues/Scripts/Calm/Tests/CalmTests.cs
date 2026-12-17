using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace BombayBlues.Calm.Tests
{
    public class BreathPacerTests
    {
        [Test]
        public void PresetsAreValid()
        {
            foreach (var p in BreathPattern.Presets) Assert.IsNull(p.Problem(), p.id);
            Assert.AreEqual(16f, BreathPattern.Box.Cycle);
            Assert.AreEqual(10f, BreathPattern.Unwind.Cycle);
        }

        [TestCase(1f, 0f, 4f, 0f, Description = "rushed in-breath")]
        [TestCase(4f, 0f, 1.5f, 0f, Description = "rushed out-breath")]
        [TestCase(4f, 13f, 4f, 0f, Description = "breath-hold too long")]
        [TestCase(4f, -1f, 4f, 0f, Description = "negative hold")]
        [TestCase(12f, 6f, 12f, 6f, Description = "breath longer than 30 s")]
        public void UnsafePatternsAreRefused(float i, float hi, float e, float ho)
        {
            Assert.IsNotNull(new BreathPattern("x", "X", i, hi, e, ho).Problem());
        }

        [Test]
        public void PatternWithoutIdIsRefused()
        {
            Assert.IsNotNull(new BreathPattern("", "X", 4, 0, 4, 0).Problem());
        }

        [Test]
        public void StateFollowsTheBoxRhythm()
        {
            var box = BreathPattern.Box;
            var s = BreathState.At(box, 0);
            Assert.AreEqual(BreathPhase.Inhale, s.Phase); Assert.AreEqual(0f, s.Fullness, 1e-4f);
            s = BreathState.At(box, 2);
            Assert.AreEqual(BreathPhase.Inhale, s.Phase); Assert.AreEqual(0.5f, s.PhaseProgress, 1e-4f); Assert.AreEqual(0.5f, s.Fullness, 1e-4f);
            Assert.AreEqual(2f, s.SecondsLeftInPhase, 1e-4f);
            s = BreathState.At(box, 5);
            Assert.AreEqual(BreathPhase.HoldIn, s.Phase); Assert.AreEqual(1f, s.Fullness);
            s = BreathState.At(box, 10);
            Assert.AreEqual(BreathPhase.Exhale, s.Phase); Assert.AreEqual(0.5f, s.Fullness, 1e-4f);
            s = BreathState.At(box, 13);
            Assert.AreEqual(BreathPhase.HoldOut, s.Phase); Assert.AreEqual(0f, s.Fullness);
            s = BreathState.At(box, 17);
            Assert.AreEqual(BreathPhase.Inhale, s.Phase); Assert.AreEqual(1, s.Cycle);
        }

        [Test]
        public void FullnessIsEasedAtBothEnds()
        {
            var p = BreathPattern.Even;
            float early = BreathState.At(p, 0.1f * p.inhale).Fullness;
            Assert.Less(early, 0.1f, "starts slower than linear");
            float late = BreathState.At(p, 0.9f * p.inhale).Fullness;
            Assert.Greater(late, 0.9f, "settles softly at the top");
        }

        [Test]
        public void PatternsWithoutHoldsSkipThem()
        {
            var s = BreathState.At(BreathPattern.Unwind, 5);
            Assert.AreEqual(BreathPhase.Exhale, s.Phase);
            Assert.AreEqual(1f / 6f, s.PhaseProgress, 1e-4f);
        }

        [Test]
        public void SessionEndsOnAWholeBreath()
        {
            var s = new BreathSession(BreathPattern.Box, 1); // 60 s → 4 breaths of 16 s
            Assert.AreEqual(64f, s.PlannedSeconds);
            s.Advance(60);
            Assert.IsFalse(s.Finished, "never stops mid-breath");
            s.Advance(10);
            Assert.IsTrue(s.Finished);
            Assert.AreEqual(64f, s.Elapsed);
            Assert.IsEmpty(s.Advance(5), "nothing after the end");
        }

        [Test]
        public void ExactFitNeedsNoExtraBreath()
        {
            Assert.AreEqual(60f, new BreathSession(BreathPattern.Unwind, 1).PlannedSeconds);
        }

        static List<BreathPhase> Expected(BreathPattern p, int breaths)
        {
            var one = new[] { BreathPhase.Inhale, BreathPhase.HoldIn, BreathPhase.Exhale, BreathPhase.HoldOut }
                .Where(ph => p.Duration(ph) > 0).ToList();
            var all = new List<BreathPhase>();
            for (int i = 0; i < breaths; i++) all.AddRange(one);
            all.RemoveAt(0); // the first inhale is raised at Start, not by Advance
            return all;
        }

        [Test]
        public void OneLongFrameStillRaisesEveryCueInOrder()
        {
            var s = new BreathSession(BreathPattern.Box, 1);
            CollectionAssert.AreEqual(Expected(BreathPattern.Box, 4), s.Advance(1000));
        }

        [Test]
        public void SmallFramesGiveTheSameCuesAsOneBigStep()
        {
            foreach (var p in BreathPattern.Presets)
            {
                var s = new BreathSession(p, 3);
                var cues = new List<BreathPhase>();
                int frames = 0;
                while (!s.Finished && frames++ < 100000) cues.AddRange(s.Advance(1f / 72f));
                Assert.IsTrue(s.Finished, p.id);
                int breaths = Mathf.RoundToInt(s.PlannedSeconds / p.Cycle);
                CollectionAssert.AreEqual(Expected(p, breaths), cues, p.id);
            }
        }

        [Test]
        public void PauseStopsTime()
        {
            var s = new BreathSession(BreathPattern.Box, 1);
            s.Advance(3);
            s.Pause();
            Assert.IsEmpty(s.Advance(10));
            Assert.AreEqual(3f, s.Elapsed, 1e-4f);
            s.Resume();
            CollectionAssert.AreEqual(new[] { BreathPhase.HoldIn }, s.Advance(2));
        }

        [Test]
        public void BadSessionsAreRefused()
        {
            Assert.Throws<ArgumentNullException>(() => new BreathSession(null, 1));
            Assert.Throws<ArgumentException>(() => new BreathSession(BreathPattern.Box, 0));
            Assert.Throws<ArgumentException>(() => new BreathSession(BreathPattern.Box, 61));
            Assert.Throws<ArgumentException>(() => new BreathSession(new BreathPattern("x", "X", 1, 0, 1, 0), 1));
        }
    }

    public class CalmGardenTests
    {
        static readonly DateTime Day1 = new DateTime(2026, 12, 8, 7, 30, 0);

        [Test]
        public void ShortSessionCountsButDoesNotGrow()
        {
            var g = new GardenState();
            Assert.IsFalse(g.RecordSession(45, Day1, 21));
            Assert.AreEqual(1, g.sessions);
            Assert.AreEqual(45f, g.totalSeconds);
            Assert.AreEqual(0, g.stage);
            Assert.IsFalse(g.PractisedToday(Day1));
        }

        [Test]
        public void GrowsOncePerDay()
        {
            var g = new GardenState();
            Assert.IsTrue(g.RecordSession(300, Day1, 21));
            Assert.IsFalse(g.RecordSession(300, Day1.AddHours(10), 21), "second session the same day");
            Assert.AreEqual(1, g.stage);
            Assert.AreEqual(2, g.sessions);
            Assert.AreEqual(1, g.daysPractised);
            Assert.IsTrue(g.PractisedToday(Day1.AddHours(12)));
            Assert.IsTrue(g.RecordSession(60, Day1.AddDays(1), 21));
            Assert.AreEqual(2, g.stage);
        }

        [Test]
        public void MissedDaysNeverShrinkIt()
        {
            var g = new GardenState();
            g.RecordSession(120, Day1, 21);
            g.RecordSession(120, Day1.AddDays(1), 21);
            Assert.IsTrue(g.RecordSession(120, Day1.AddDays(30), 21));
            Assert.AreEqual(3, g.stage);
        }

        [Test]
        public void ClockGoingBackDoesNotGrowIt()
        {
            var g = new GardenState();
            g.RecordSession(120, Day1.AddDays(5), 21);
            Assert.IsFalse(g.RecordSession(120, Day1, 21));
            Assert.AreEqual(1, g.stage);
            Assert.AreEqual(GardenState.DayKey(Day1.AddDays(5)), g.lastGrowthDay);
        }

        [Test]
        public void StopsAtTheLastStage()
        {
            var g = new GardenState();
            for (int d = 0; d < 5; d++) g.RecordSession(120, Day1.AddDays(d), 3);
            Assert.AreEqual(3, g.stage);
            Assert.AreEqual(5, g.daysPractised, "days still counted when full grown");
        }

        [Test]
        public void ZeroOrNegativeSessionsAreIgnored()
        {
            var g = new GardenState();
            Assert.IsFalse(g.RecordSession(0, Day1, 21));
            Assert.IsFalse(g.RecordSession(-5, Day1, 21));
            Assert.AreEqual(0, g.sessions);
        }
    }

    public class GardenStoreTests
    {
        string dir;

        [SetUp] public void SetUp() { dir = Path.Combine(Path.GetTempPath(), "bb-calm-" + Guid.NewGuid().ToString("N")); }
        [TearDown] public void TearDown() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

        [Test]
        public void NewGardenWhenNothingSaved()
        {
            var g = new GardenStore(dir).Load();
            Assert.AreEqual(0, g.stage);
            Assert.AreEqual("", g.lastGrowthDay);
        }

        [Test]
        public void RoundTrip()
        {
            var store = new GardenStore(dir);
            var g = new GardenState();
            g.RecordSession(200, new DateTime(2026, 12, 8), 21);
            store.Save(g);
            var back = new GardenStore(dir).Load();
            Assert.AreEqual(1, back.stage);
            Assert.AreEqual(1, back.sessions);
            Assert.AreEqual(200f, back.totalSeconds);
            Assert.AreEqual("2026-12-08", back.lastGrowthDay);
            Assert.IsFalse(File.Exists(Path.Combine(dir, GardenStore.FileName + ".tmp")));
        }

        [Test]
        public void CorruptSaveFallsBackToThePreviousOne()
        {
            var store = new GardenStore(dir);
            var g = new GardenState();
            g.RecordSession(200, new DateTime(2026, 12, 8), 21);
            store.Save(g);
            g.RecordSession(200, new DateTime(2026, 12, 9), 21);
            store.Save(g);
            File.WriteAllText(Path.Combine(dir, GardenStore.FileName), "{ not json");
            var back = store.Load();
            Assert.AreEqual(1, back.stage, "the .bak copy");
        }

        [Test]
        public void UnknownSchemaIsNotTrusted()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, GardenStore.FileName), "{\"schema\":99,\"stage\":40}");
            Assert.AreEqual(0, new GardenStore(dir).Load().stage);
        }

        [Test]
        public void LeftoverTempFileDoesNotBreakSaving()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, GardenStore.FileName + ".tmp"), "half written");
            var store = new GardenStore(dir);
            store.Save(new GardenState { stage = 2 });
            Assert.AreEqual(2, store.Load().stage);
        }
    }

    public class CalmVisitTests
    {
        string dir;
        CalmPackData data;
        DateTime now;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "bb-calm-" + Guid.NewGuid().ToString("N"));
            data = ScriptableObject.CreateInstance<CalmPackData>();
            now = new DateTime(2026, 12, 8, 21, 0, 0);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(data);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        CalmVisit NewVisit() => new CalmVisit(data, dir, () => now);

        [Test]
        public void DefaultDataUsesThePresets()
        {
            Assert.IsEmpty(data.Problems());
            Assert.AreEqual(BreathPattern.Presets.Count, data.Patterns.Count);
        }

        [Test]
        public void BadDataIsRefused()
        {
            data.minutes = new List<int> { 0 };
            Assert.Throws<ArgumentException>(() => NewVisit());
            data.minutes = new List<int> { 5 };
            data.patterns.Add(new BreathPattern("fast", "Fast", 1, 0, 1, 0));
            Assert.Throws<ArgumentException>(() => NewVisit());
        }

        [Test]
        public void FullSessionRaisesCuesGrowsAndSaves()
        {
            var v = NewVisit();
            var cues = new List<BreathPhase>();
            var finished = new List<bool>();
            v.PhaseStarted += cues.Add;
            v.SessionFinished += finished.Add;

            v.Start(BreathPattern.Unwind, 1);
            for (int i = 0; i < 61 * 60; i++) v.Tick(1f / 60f);

            Assert.AreEqual(12, cues.Count, "6 breaths × in/out");
            Assert.AreEqual(BreathPhase.Inhale, cues[0]);
            Assert.AreEqual(BreathPhase.Exhale, cues[cues.Count - 1]);
            CollectionAssert.AreEqual(new[] { true }, finished, "finishes once and grows");
            Assert.AreEqual(1, NewVisit().Garden.stage, "saved to disk");
        }

        [Test]
        public void LeavingEarlyStillCountsTimeBreathed()
        {
            var v = NewVisit();
            bool? grew = null;
            v.SessionFinished += g => grew = g;
            v.Start(BreathPattern.Even, 5);
            v.Tick(90);
            v.Stop();
            Assert.AreEqual(true, grew);
            Assert.IsNull(v.Session);
            Assert.AreEqual(90f, NewVisit().Garden.totalSeconds, 1e-3f);
        }

        [Test]
        public void LeavingVeryEarlyRecordsTheSessionOnly()
        {
            var v = NewVisit();
            bool? grew = null;
            v.SessionFinished += g => grew = g;
            v.Start(BreathPattern.Even, 5);
            v.Tick(30);
            v.Stop();
            Assert.AreEqual(false, grew);
            var back = NewVisit().Garden;
            Assert.AreEqual(1, back.sessions);
            Assert.AreEqual(0, back.stage);
        }

        [Test]
        public void SecondVisitSameDayDoesNotGrowAgain()
        {
            var v = NewVisit();
            v.Start(BreathPattern.Even, 1);
            v.Tick(3600);
            var again = NewVisit();
            bool? grew = null;
            again.SessionFinished += g => grew = g;
            again.Start(BreathPattern.Even, 1);
            again.Tick(3600);
            Assert.AreEqual(false, grew);
            Assert.AreEqual(1, again.Garden.stage);

            now = now.AddDays(1);
            var tomorrow = NewVisit();
            tomorrow.Start(BreathPattern.Even, 1);
            tomorrow.Tick(3600);
            Assert.AreEqual(2, tomorrow.Garden.stage);
        }

        [Test]
        public void StopWithoutASessionDoesNothing()
        {
            var v = NewVisit();
            int finished = 0;
            v.SessionFinished += _ => finished++;
            v.Stop();
            v.Tick(5);
            Assert.AreEqual(0, finished);
            Assert.IsFalse(File.Exists(Path.Combine(dir, GardenStore.FileName)));
        }
    }
}
