using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BombayBlues.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BombayBlues.Calm.Tests
{
    /// <summary>The breathing light, the tones, the words and the garden view: the parts with no Unity objects.</summary>
    public class CalmLookTests
    {
        [Test]
        public void OrbSwellsWithTheBreathAndStaysStillUnderReduceMotion()
        {
            Assert.AreEqual(OrbMotion.MinDiameter, OrbMotion.Diameter(0f, false), 1e-5f);
            Assert.AreEqual(OrbMotion.MaxDiameter, OrbMotion.Diameter(1f, false), 1e-5f);
            Assert.Less(OrbMotion.Diameter(0.3f, false), OrbMotion.Diameter(0.7f, false));
            Assert.AreEqual(OrbMotion.Diameter(0f, true), OrbMotion.Diameter(1f, true), "one size with Reduce motion");
            Assert.Less(OrbMotion.Brightness(0f, true), OrbMotion.Brightness(1f, true), "it still breathes in brightness");
            Assert.Greater(OrbMotion.Brightness(0f, false), 0f, "never dark");
        }

        [Test]
        public void OrbStaysWithinAComfortableAngle()
        {
            float degrees = 2f * Mathf.Atan(OrbMotion.MaxDiameter / 2f / OrbMotion.Distance) * Mathf.Rad2Deg;
            Assert.Less(degrees, 12f);
        }

        [Test]
        public void CaptionShowsForThreeBreathsThenFades()
        {
            Assert.AreEqual(1f, OrbMotion.CaptionAlpha(0, 0.5f));
            Assert.AreEqual(1f, OrbMotion.CaptionAlpha(2, 0.9f));
            Assert.AreEqual(0.5f, OrbMotion.CaptionAlpha(3, 0.5f), 1e-5f);
            Assert.AreEqual(0f, OrbMotion.CaptionAlpha(4, 0.1f));
        }

        [Test]
        public void TonesAreQuietSoftAndTheRightLength()
        {
            var s = BreathTones.Swell(BreathTones.Low, BreathTones.High);
            Assert.AreEqual(Mathf.RoundToInt(BreathTones.Seconds * BreathTones.SampleRate), s.Length);
            Assert.LessOrEqual(s.Max(Mathf.Abs), BreathTones.Gain + 1e-4f, "never louder than the gain");
            Assert.Greater(s.Max(Mathf.Abs), BreathTones.Gain * 0.5f, "audible");
            Assert.Less(Mathf.Abs(s[0]), 1e-3f, "starts from silence (no click)");
            Assert.Less(Mathf.Abs(s[s.Length - 1]), 1e-3f, "ends in silence (no click)");
        }

        [Test]
        public void CaptionsAndTimeAreWordedPlainly()
        {
            Assert.AreEqual("Breathe in", CalmText.Caption(BreathPhase.Inhale));
            Assert.AreEqual("Breathe out", CalmText.Caption(BreathPhase.Exhale));
            Assert.AreEqual("Hold", CalmText.Caption(BreathPhase.HoldIn));
            Assert.AreEqual("Hold", CalmText.Caption(BreathPhase.HoldOut));
            Assert.AreEqual("3 min left", CalmText.TimeLeft(150f));
            Assert.AreEqual("Less than a minute", CalmText.TimeLeft(59f));
            Assert.AreEqual("1 minute of breathing.", CalmText.Breathed(66f));
            Assert.AreEqual("A short breath.", CalmText.Breathed(20f));
        }

        [Test]
        public void GardenWordsSayWhatHappenedAndWhatsNext()
        {
            var now = new DateTime(2026, 12, 9, 8, 0, 0);
            var g = new GardenState();
            StringAssert.Contains("starts to grow", CalmText.GardenLine(g, 21, now));
            g.RecordSession(120f, now, 21);
            StringAssert.Contains("grows again tomorrow", CalmText.GardenLine(g, 21, now));
            StringAssert.Contains("step 1 of 21", CalmText.GardenLine(g, 21, now.AddDays(1)));
            Assert.AreEqual("Your garden grew: step 1 of 21.", CalmText.GardenResult(true, 120f, g, 21));
            StringAssert.Contains("a minute or more", CalmText.GardenResult(false, 30f, g, 21));
            StringAssert.Contains("tomorrow", CalmText.GardenResult(false, 120f, g, 21));
            g.stage = 21;
            StringAssert.Contains("fully grown", CalmText.GardenLine(g, 21, now.AddDays(2)));
        }

        [Test]
        public void GrowthSettlesAtFullSize()
        {
            Assert.AreEqual(0f, GardenView.Overshoot(0f), 1e-4f);
            Assert.AreEqual(1f, GardenView.Overshoot(1f), 1e-3f);
            float peak = 0f;
            for (float t = 0f; t <= 1f; t += 0.01f) peak = Mathf.Max(peak, GardenView.Overshoot(t));
            Assert.That(peak, Is.InRange(1f, 1.06f), "a small settle, no big bounce");
        }
    }

    /// <summary>CalmWorld driven through Tick: the visit from arrival to the garden growing.</summary>
    public class CalmWorldTests
    {
        string dir;
        CalmPackData data;
        GameObject root;
        CalmWorld world;
        GardenView garden;
        DateTime now;
        readonly List<Canvas> pointable = new List<Canvas>();

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "bb-calmworld-" + Guid.NewGuid().ToString("N"));
            data = ScriptableObject.CreateInstance<CalmPackData>();
            data.gardenStages = 3;
            now = new DateTime(2026, 12, 9, 7, 30, 0);
            root = new GameObject("Calm test");
            garden = new GameObject("Garden").AddComponent<GardenView>();
            garden.transform.SetParent(root.transform);
            var steps = new List<Transform>();
            for (int i = 0; i < 3; i++)
            {
                var piece = new GameObject("Step " + i).transform;
                piece.SetParent(garden.transform);
                piece.localScale = Vector3.one * 0.5f;
                steps.Add(piece);
            }
            garden.SetSteps(steps);
            world = root.AddComponent<CalmWorld>();
            world.Configure(data, garden, "Monsoon Breath", "Breathe with the rain");
            pointable.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(data);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        void Begin() => world.Begin(root.transform, dir, pointable.Add, () => now);

        void Run(float seconds, float step = 0.05f)
        {
            for (float t = 0; t < seconds; t += step) world.Tick(step);
        }

        static List<BBButton> Buttons(RectTransform under) => under.GetComponentsInChildren<BBButton>(true).ToList();

        static BBButton.Variant VariantOf(BBButton b) =>
            (BBButton.Variant)new SerializedObject(b).FindProperty("m_Variant").enumValueIndex;

        [Test]
        public void AppPauseFreezesTheActiveSessionUntilResume()
        {
            Begin();
            world.SkipTitle();
            world.BeginSession();
            world.Tick(0.5f);
            var elapsed = world.Visit.Session.Elapsed;
            Assert.Greater(elapsed, 0f);
            world.OnApplicationPause(true);
            world.Tick(3f);
            Assert.AreEqual(elapsed, world.Visit.Session.Elapsed);
            world.OnApplicationPause(false);
            world.Tick(0.5f);
            Assert.Greater(world.Visit.Session.Elapsed, elapsed);
        }

        [Test]
        public void ArrivesWithATitleThenOffersTheChoice()
        {
            Begin();
            Assert.AreEqual(CalmWorld.Stage.Arriving, world.Current);
            Assert.AreEqual(3, pointable.Count, "panel, pill and end card are pointable");
            Run(5f);
            Assert.AreEqual(CalmWorld.Stage.Choosing, world.Current);
            var labels = Buttons(world.Panel).Where(b => b.Label != null).Select(b => b.Label.text).ToList();
            foreach (var p in BreathPattern.Presets) Assert.Contains(p.name, labels);
            Assert.Contains("3 min", labels);
            Assert.Contains(CalmText.Begin, labels);
            Assert.AreEqual(1, Buttons(world.Panel).Count(b => VariantOf(b) == BBButton.Variant.Filled), "one main action");
            foreach (var b in Buttons(world.Panel))
                Assert.GreaterOrEqual(Mathf.Round(((RectTransform)b.transform).rect.height), BBTheme.k_Target, b.name);
        }

        [Test]
        public void TheTitleCanBeSkipped()
        {
            Begin();
            world.SkipTitle();
            Assert.AreEqual(CalmWorld.Stage.Choosing, world.Current);
        }

        [Test]
        public void BreathingDrivesTheLightAndTheCaption()
        {
            Begin();
            world.SkipTitle();
            world.ChoosePattern(1); // Unwind: 4 in, 6 out
            world.ChooseMinutes(0); // 1 min
            world.BeginSession();
            Assert.AreEqual(CalmWorld.Stage.Breathing, world.Current);
            Assert.AreEqual("Breathe in", world.Caption);
            float empty = world.OrbDiameter;
            Run(3.9f);
            Assert.Greater(world.OrbDiameter, empty + 0.1f, "swells on the inhale");
            Run(1f);
            Assert.AreEqual("Breathe out", world.Caption);
        }

        [Test]
        public void AFullSessionGrowsTheGardenAndSaysSo()
        {
            Begin();
            world.SkipTitle();
            world.ChooseMinutes(0);
            world.BeginSession();
            Run(70f, 0.1f);
            Assert.AreEqual(CalmWorld.Stage.Finished, world.Current);
            StringAssert.Contains("1 minute", world.ResultHeadline);
            Assert.AreEqual("Your garden grew: step 1 of 3.", world.ResultLine);
            Assert.IsTrue(garden.Steps[0].gameObject.activeSelf);
            Assert.IsFalse(garden.Steps[1].gameObject.activeSelf);
            Run(GardenView.GrowSeconds + 0.2f);
            garden.Tick(GardenView.GrowSeconds + 0.2f);
            Assert.AreEqual(Vector3.one * 0.5f, garden.Steps[0].localScale, "grown to its own size");
            var end = Buttons(world.EndCard);
            Assert.AreEqual(1, end.Count(b => VariantOf(b) == BBButton.Variant.Filled));

            // Again the same day: counted, but the garden waits for tomorrow.
            world.Again();
            Run(70f, 0.1f);
            StringAssert.Contains("tomorrow", world.ResultLine);
        }

        [Test]
        public void EndingEarlyStillCountsAndAShortOneSaysWhy()
        {
            Begin();
            world.SkipTitle();
            world.ChooseMinutes(2); // 5 min
            world.BeginSession();
            Run(20f, 0.1f);
            world.EndSession();
            Assert.AreEqual(CalmWorld.Stage.Finished, world.Current);
            StringAssert.Contains("a minute or more", world.ResultLine);

            world.Again();
            Run(75f, 0.1f);
            world.EndSession();
            Assert.AreEqual("Your garden grew: step 1 of 3.", world.ResultLine, "leaving after a minute is never punished");
        }

        [Test]
        public void LeavingMidSessionSavesWithoutShowingTheCard()
        {
            Begin();
            world.SkipTitle();
            world.ChooseMinutes(2);
            world.BeginSession();
            Run(65f, 0.1f);
            world.Leave();
            Assert.AreEqual(CalmWorld.Stage.Idle, world.Current);
            Assert.AreEqual(1, new GardenStore(dir).Load().stage, "the minute counted and was saved");
        }

        [Test]
        public void ChoicesAreRememberedNextTime()
        {
            Begin();
            world.SkipTitle();
            world.ChoosePattern(2);
            world.ChooseMinutes(3);
            world.SetTones(false);
            world.BeginSession();
            world.Leave();

            UnityEngine.Object.DestroyImmediate(world);
            world = root.AddComponent<CalmWorld>();
            world.Configure(data, garden, "Monsoon Breath", "");
            Begin();
            Assert.AreEqual(2, world.PatternIndex);
            Assert.AreEqual(3, world.MinutesIndex);
            Assert.IsFalse(world.Prefs.tones);
        }

        [Test]
        public void TheGardenShowsWhereYouLeftIt()
        {
            var store = new GardenStore(dir);
            store.Save(new GardenState { stage = 2, lastGrowthDay = "2026-12-08" });
            Begin();
            Assert.IsTrue(garden.Steps[0].gameObject.activeSelf);
            Assert.IsTrue(garden.Steps[1].gameObject.activeSelf);
            Assert.IsFalse(garden.Steps[2].gameObject.activeSelf);
        }

        [Test]
        public void ReduceMotionKeepsTheLightOneSize()
        {
            world.ReduceMotion = true;
            Begin();
            world.SkipTitle();
            world.BeginSession();
            float first = world.OrbDiameter;
            Run(3f);
            Assert.AreEqual(first, world.OrbDiameter, 1e-5f);
        }
    }
}
