using System.Reflection;
using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Tests
{
    // What hands in front of the camera do in Hunter Inbound, at the 20 looks a second a phone manages; and what is kept.
    public class HunterHandTests
    {
        const BindingFlags k_Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const float k_Look = 0.05f;

        // Both hands move at these speeds for this long, from rest before the chest.
        static HunterHands Move(Vector3 left, Vector3 right, float seconds, bool fists = false, float shake = 0f)
        {
            var hands = new HunterHands();
            var palms = (System.Array)Of(hands, "m_Palms");
            MethodInfo see = typeof(HunterHands).GetMethod("See", k_Any), stroke = typeof(HunterHands).GetMethod("Stroke", k_Any);
            Vector3 a = new(-0.2f, -0.2f, 0.45f), b = new(0.2f, -0.2f, 0.45f);
            var looks = 6 + Mathf.RoundToInt(seconds / k_Look);
            for (var i = 0; i < looks; i++)
            {
                var when = 10f + i * k_Look;
                var moving = i >= 6 ? k_Look : 0f;
                (a, b) = (a + left * moving, b + right * moving);
                var off = Vector3.one * (i % 2 == 0 ? shake : -shake);
                see.Invoke(hands, new[] { palms.GetValue(0), a + off, when, fists, i, 1f / a.z });
                stroke.Invoke(hands, new[] { palms.GetValue(0), palms.GetValue(1), when });
                see.Invoke(hands, new[] { palms.GetValue(1), b + off, when, fists, i, 1f / b.z });
                stroke.Invoke(hands, new[] { palms.GetValue(1), palms.GetValue(0), when });
            }
            return hands;
        }

        static object Of(object from, string name) => from.GetType().GetField(name, k_Any).GetValue(from);
        static (bool run, bool jump, float turn) Got(HunterHands hands) => ((float)Of(hands, "m_Go") > 0f, (float)Of(hands, "m_JumpFor") > 0f, (float)Of(hands, "m_Swipe"));

        [Test]
        public void AStrokeRunsAndDoesNotJump()
        {
            Assert.AreEqual((true, false, 0f), Got(Move(new(0f, -0.2f, -1f), Vector3.zero, 0.25f)));
            Assert.AreEqual((true, false, 0f), Got(Move(Vector3.zero, new(0f, -0.2f, -1f), 0.25f)));
        }

        [Test]
        public void BothHandsDownJump() => Assert.IsTrue(Got(Move(new(0f, -1.6f, 0f), new(0f, -1.6f, 0f), 0.2f)).jump);

        // The other one holds the phone.
        [Test]
        public void OneHandFlickedUpJumps()
        {
            Assert.IsTrue(Got(Move(Vector3.zero, new(0f, 1.6f, 0f), 0.2f)).jump);
            Assert.IsTrue(Got(Move(new(0.2f, 1.5f, 0.3f), Vector3.zero, 0.2f)).jump);
            // Going back for the next pull is no jump, and neither is a fist.
            Assert.IsFalse(Got(Move(Vector3.zero, new(0f, 0.8f, 1.2f), 0.25f)).jump);
            Assert.IsFalse(Got(Move(Vector3.zero, new(0f, 1.6f, 0f), 0.2f, true)).jump);
        }

        [Test]
        public void ABlurredFistIsStillAFist()
        {
            var hands = new HunterHands();
            var palm = ((System.Array)Of(hands, "m_Palms")).GetValue(1);
            var see = typeof(HunterHands).GetMethod("See", k_Any);
            var result = 0;
            bool After(bool fist) { see.Invoke(hands, new[] { palm, Vector3.forward * 0.4f, 10f + ++result * k_Look, fist, result, 1f }); return (bool)Of(palm, "Fist"); }
            Assert.IsTrue(After(true));
            Assert.IsTrue(After(false), "one look");
            Assert.IsTrue(After(true));
            After(false);
            After(false);
            Assert.IsFalse(After(false), "really opened");
        }

        // Right is right and left is left, wherever they are seen; one wrong look changes nothing.
        [Test]
        public void EachHandIsItsOwn()
        {
            var hands = new HunterHands();
            var palms = (System.Array)Of(hands, "m_Palms");
            MethodInfo left = typeof(HunterHands).GetMethod("Left", BindingFlags.Static | BindingFlags.NonPublic), judge = typeof(HunterHands).GetMethod("Judge", k_Any), see = typeof(HunterHands).GetMethod("See", k_Any);
            var (was, now, result) = (0, 10f, 0);
            // The slot of the left hand, after this look at hand `i`.
            int Look(int i, float right, float x)
            {
                now += k_Look;
                judge.Invoke(hands, new[] { palms.GetValue(i), palms.GetValue(1 - i), right, now });
                see.Invoke(hands, new[] { palms.GetValue(i), new Vector3(x, -0.2f, 0.4f), now, false, ++result, 1f });
                return was = (int)left.Invoke(null, new[] { palms.GetValue(0), palms.GetValue(1), was });
            }
            void Lose(int i) => palms.GetValue(i).GetType().GetField("Seen").SetValue(palms.GetValue(i), false);
            Assert.AreEqual(1, Look(0, 0.95f, -0.2f), "a right hand on the left side");
            for (var i = 0; i < 20; i++)
                Assert.AreEqual(1, Look(0, i % 5 == 4 ? 0.15f : 0.95f, -0.2f), "read wrongly now and then");
            Lose(0);
            now += 0.6f;
            Assert.AreEqual(1, Look(0, 0.2f, 0.2f), "back soon, and read wrongly at first");
            Assert.AreEqual(1, Look(0, 0.95f, 0.2f));
            Assert.AreEqual(1, Look(1, 0.05f, 0.3f), "a left hand comes in, on the right side");
            Lose(0);
            Lose(1);
            now += 5f;
            Assert.AreEqual(0, Look(0, 0.05f, 0.2f), "later, a left hand");
        }

        // A fist closed too soon, or out of the camera's sight, still takes; a hand lost in the middle of a throw still throws.
        [Test]
        public void ActionsSurviveAShortGap()
        {
            var hands = new HunterHands();
            var palm = ((System.Array)Of(hands, "m_Palms")).GetValue(1);
            const BindingFlags fixed_ = BindingFlags.Static | BindingFlags.NonPublic;
            void Set(string name, object to) => palm.GetType().GetField(name).SetValue(palm, to);
            bool Says(string name, float now) => (bool)typeof(HunterHands).GetMethod(name, fixed_).Invoke(null, new[] { palm, now });
            bool Throws(float now) => (bool)typeof(HunterHands).GetMethod("Throws", k_Any).Invoke(hands, new[] { palm, true, now });
            (string, object)[] seen = { ("Seen", true), ("When", 10f), ("Fist", false) };
            foreach (var (name, to) in seen)
                Set(name, to);
            Set("Seen", false);
            Assert.IsTrue(Says("Open", 10.4f), "lost while open, back as a fist");
            Assert.IsFalse(Says("Open", 11f), "too long ago");
            foreach (var (name, to) in new (string, object)[] { ("Seen", true), ("Fist", true), ("Shut", 10.4f) })
                Set(name, to);
            Assert.IsTrue(Says("Closing", 10.45f));
            Assert.IsFalse(Says("StillShut", 10.6f), "the first grab is still on its way");
            Assert.IsTrue(Says("StillShut", 11f));
            Assert.IsFalse(Says("StillShut", 12f), "a fist held for long is no grab");
            foreach (var (name, to) in new (string, object)[] { ("Grip", true), ("Fast", 2f) })
                Set(name, to);
            Assert.IsFalse(Throws(12f), "still closed");
            Set("Seen", false);
            Set("Grip", false);
            Assert.IsFalse(Throws(12.1f), "gone, so nothing is dropped");
            foreach (var (name, to) in new (string, object)[] { ("Seen", true), ("Fast", 0f) })
                Set(name, to);
            Assert.IsTrue(Throws(12.3f), "found again open");
            Assert.IsFalse(Throws(12.4f), "once");
            Set("Grip", true);
            Throws(13f);
            Set("Grip", false);
            Assert.IsFalse(Throws(13.1f), "opened at rest it keeps hold");
        }

        // The fingers on screen do what yours do.
        [Test]
        public void FingersCloseWithYours()
        {
            var curl = typeof(HunterHands).GetMethod("Curl", BindingFlags.Static | BindingFlags.NonPublic);
            Vector3 Of(float reach)
            {
                var joints = new Vector3[21];
                for (var finger = 0; finger < 5; finger++)
                    for (var joint = 1; joint < 5; joint++)
                    {
                        var x = (finger - 2) * 0.02f;
                        joints[finger * 4 + joint] = new Vector3(x, finger == 0 ? 0.03f * joint * reach : 0.09f + 0.028f * (joint - 1) * (reach * 2f - 1f), 0f);
                    }
                return (Vector3)curl.Invoke(null, new object[] { joints });
            }
            var (open, fist) = (Of(1f), Of(0.5f));
            Assert.Less(open.y, 0.1f);
            Assert.Less(open.z, 0.1f);
            Assert.Greater(fist.y, 0.9f);
            Assert.Greater(fist.z, 0.9f);
        }

        [Test]
        public void AFingerThatHoldsThePhoneIsNoButton()
        {
            var hands = new HunterHands();
            var rests = typeof(HunterHands).GetMethod("Rests", k_Any);
            var away = typeof(HunterHands).GetField("m_Away", k_Any);
            bool Rests(bool down) => (bool)rests.Invoke(hands, new object[] { down });
            Assert.IsFalse(Rests(true), "nobody ever showed a hand");
            Rests(false);
            away.SetValue(hands, 0f);
            Assert.IsTrue(Rests(true), "a hand is seen");
            away.SetValue(hands, 9f);
            Assert.IsTrue(Rests(true), "still the same touch");
            Assert.IsFalse(Rests(false));
            Assert.IsFalse(Rests(true), "a new one, long after the last hand");
            hands.Rest();
            Assert.IsTrue(Rests(true), "the one that started the game");
        }

        [Test]
        public void ASwipeTurnsItsOwnWay()
        {
            Assert.AreEqual((false, false, 30f), Got(Move(Vector3.zero, new(1.8f, 0f, 0f), 0.2f)));
            Assert.AreEqual((false, false, -30f), Got(Move(new(-1.8f, 0f, 0f), Vector3.zero, 0.2f)));
        }

        [Test]
        public void TremblingHandsAndFistsStayWhereTheyAre()
        {
            Assert.AreEqual((false, false, 0f), Got(Move(Vector3.zero, Vector3.zero, 1f, false, 0.003f)));
            Assert.AreEqual((false, false, 0f), Got(Move(new(0f, -1.6f, -1f), new(0f, -1.6f, -1f), 0.25f, true)));
        }

        // As the founder's phone saw hands: 15 looks a second, and the distance wrong by centimetres each time.
        static (float moving, int jumps, int turns) Noisy(System.Func<float, Vector3> where, float seconds, int seed, float deep = 0.035f, float looks = 15f, System.Func<float, Vector3> truly = null)
        {
            var random = new System.Random(seed);
            float Off(float size) => size * Mathf.Sqrt(-2f * Mathf.Log(1f - (float)random.NextDouble())) * Mathf.Cos(6.2831853f * (float)random.NextDouble());
            var hands = new HunterHands();
            var palms = (System.Array)Of(hands, "m_Palms");
            MethodInfo see = typeof(HunterHands).GetMethod("See", k_Any), stroke = typeof(HunterHands).GetMethod("Stroke", k_Any);
            FieldInfo go = typeof(HunterHands).GetField("m_Go", k_Any), jump = typeof(HunterHands).GetField("m_JumpFor", k_Any), swipe = typeof(HunterHands).GetField("m_Swipe", k_Any);
            var (moving, jumps, turns) = (0f, 0, 0);
            for (var i = 0; i < seconds * looks; i++)
            {
                var when = 10f + i / looks;
                see.Invoke(hands, new[] { palms.GetValue(0), where(i / looks) + new Vector3(Off(0.008f), Off(0.008f), Off(deep)), when, false, i, Mathf.Exp(Off(0.03f)) / (truly ?? where)(i / looks).z });
                stroke.Invoke(hands, new[] { palms.GetValue(0), palms.GetValue(1), when });
                moving += (float)go.GetValue(hands) > 0f ? 1f / looks : 0f;
                go.SetValue(hands, Mathf.Max(0f, (float)go.GetValue(hands) - 1f / looks));
                if ((float)jump.GetValue(hands) > 0f) { jumps++; jump.SetValue(hands, 0f); }
                if ((float)swipe.GetValue(hands) != 0f) { turns++; swipe.SetValue(hands, 0f); }
            }
            return (moving, jumps, turns);
        }

        [Test]
        public void AHandHeldStillGoesNowhere()
        {
            var (moving, jumps, turns) = (0f, 0, 0);
            for (var seed = 1; seed <= 10; seed++)
            {
                var one = Noisy(_ => new Vector3(0.1f, -0.15f, 0.3f), 60f, seed);
                (moving, jumps, turns) = (moving + one.moving, jumps + one.jumps, turns + one.turns);
            }
            Debug.Log($"[Still] moved {moving:F1} of 600 s, {jumps} jumps, {turns} turns");
            Assert.Less(moving, 9f, "1.5 in 100");
            Assert.AreEqual((0, 0), (jumps, turns));
        }

        // The second log: every second or so the distance leaps by up to 35 cm, and what is seen off the middle leaps with it, while
        // the hand is as big in the picture as before. Smoothed on the way, as the tracker does.
        static System.Func<float, Vector3> Leaping(System.Func<float, Vector3> where, int seed)
        {
            var random = new System.Random(seed);
            var (next, to, by) = (0f, 1f, 1f);
            return t =>
            {
                if (t >= next)
                    (next, to) = (t + 0.3f + 1.2f * (float)random.NextDouble(), Mathf.Exp(Mathf.Lerp(-0.5f, 0.5f, (float)random.NextDouble())));
                return where(t) * (by = Mathf.Lerp(by, to, 0.5f));
            };
        }

        static (float moving, int jumps, int turns) Leapt(System.Func<float, Vector3> where, float looks)
        {
            var (moving, jumps, turns) = (0f, 0, 0);
            for (var seed = 1; seed <= 5; seed++)
            {
                var one = Noisy(Leaping(where, seed), 60f, seed, 0.015f, looks, where);
                (moving, jumps, turns) = (moving + one.moving, jumps + one.jumps, turns + one.turns);
            }
            Debug.Log($"[Leap] at {looks} looks: moved {moving:F1} of 300 s, {jumps} jumps, {turns} turns");
            return (moving, jumps, turns);
        }

        [Test]
        public void AStillHandWhoseDistanceLeapsGoesNowhere([Values(15f, 28f)] float looks)
        {
            var (moving, jumps, turns) = Leapt(_ => new Vector3(0.1f, -0.15f, 0.32f), looks);
            Assert.Less(moving, 6f, "2 in 100");
            Assert.AreEqual((0, 0), (jumps, turns));
        }

        [Test]
        public void PullsStillCountWhileTheDistanceLeaps([Values(15f, 28f)] float looks) => Assert.Greater(Leapt(Pull, looks).moving, 150f);

        static Vector3 Pull(float t)
        {
            var part = Mathf.Repeat(t, 0.9f);
            var drawn = part < 0.33f ? part / 0.33f : 1f - (part - 0.33f) / 0.57f;
            return new Vector3(0.1f, -0.08f - 0.09f * drawn, 0.42f - 0.16f * drawn);
        }

        // As the founder walks (recorded, 26 December): reach out open, close the hand, pull it down out of the picture; once a second.
        static (float moving, float fast, int jumps) Rope(float looks, float quick, float size = 1f, bool closed = false)
        {
            var hands = new HunterHands();
            var palms = (System.Array)Of(hands, "m_Palms");
            MethodInfo see = typeof(HunterHands).GetMethod("See", k_Any), stroke = typeof(HunterHands).GetMethod("Stroke", k_Any);
            FieldInfo go = typeof(HunterHands).GetField("m_Go", k_Any), jump = typeof(HunterHands).GetField("m_JumpFor", k_Any);
            var random = new System.Random(4);
            var (moving, fast, jumps, step, seen) = (0f, 0f, 0, 1f / looks, 0);
            for (var t = 0f; t < 20f; t += step)
            {
                var part = Mathf.Repeat(t / quick, 1f);
                // Up in the first half, down in the second; for the last fifth it is out of the picture.
                var down = part < 0.5f ? Mathf.SmoothStep(1f, 0f, part / 0.5f) : Mathf.SmoothStep(0f, 1f, (part - 0.5f) / 0.4f);
                if (part is > 0.08f and < 0.88f)
                {
                    var angle = (-6f - 24f * size * down) * Mathf.Deg2Rad;
                    var far = 0.27f * (0.8f + 0.4f * (float)random.NextDouble());
                    see.Invoke(hands, new[] { palms.GetValue(0), new Vector3(0.05f, far * Mathf.Sin(angle), far * Mathf.Cos(angle)), 10f + t, closed || down > 0.45f, seen++, 1f });
                    stroke.Invoke(hands, new[] { palms.GetValue(0), palms.GetValue(1), 10f + t });
                }
                var left = (float)go.GetValue(hands);
                moving += left > 0f ? step : 0f;
                fast += left > 0f && 10f + t - (float)Of(hands, "m_Quick") < 1.6f ? step : 0f;
                go.SetValue(hands, Mathf.Max(0f, left - step));
                if ((float)jump.GetValue(hands) > 0f) { jumps++; jump.SetValue(hands, 0f); }
            }
            return (moving, fast, jumps);
        }

        [Test]
        public void PullingAsOnARopeRunsAtFullSpeed([Values(10f, 15f, 28f)] float looks)
        {
            var (moving, fast, jumps) = Rope(looks, 1f);
            Debug.Log($"[Rope] at {looks} looks: moved {moving:F1} of 20 s, {fast:F1} fast, {jumps} jumps");
            Assert.Greater(moving, 17f);
            Assert.Greater(fast, 17f);
            Assert.AreEqual(0, jumps);
        }

        [Test]
        public void SlowPullsAreQuiet()
        {
            var (moving, fast, _) = Rope(15f, 1.5f, 0.68f);
            Assert.Greater(moving, 10f);
            Assert.Less(fast, 0.15f * moving);
        }

        [Test]
        public void OneSwingOfAFistIsNoStepButARowOfThemIs()
        {
            Assert.IsFalse(Got(Move(Vector3.zero, new(0f, -1.6f, 0f), 0.25f, true)).run);
            Assert.Greater(Rope(15f, 1f, 1f, true).moving, 15f);
        }

        [Test]
        public void AHandHeldStillStops()
        {
            var hands = Move(Vector3.zero, Vector3.zero, 0.6f);
            Assert.Greater((float)Of(((System.Array)Of(hands, "m_Palms")).GetValue(0), "Still"), 0.45f);
            hands = Move(new(0f, -0.2f, -1f), Vector3.zero, 0.25f);
            Assert.AreEqual(0f, (float)Of(((System.Array)Of(hands, "m_Palms")).GetValue(0), "Still"));
        }

        // Down and towards you by 18 cm in a third of a second, and back up slower.
        [Test]
        public void PullingAgainAndAgainKeepsYouGoing([Values(15f, 28f)] float looks)
        {
            var (moving, jumps, turns) = (0f, 0, 0);
            for (var seed = 1; seed <= 5; seed++)
            {
                var one = Noisy(Pull, 30f, seed, 0.03f, looks);
                (moving, jumps, turns) = (moving + one.moving, jumps + one.jumps, turns + one.turns);
            }
            Debug.Log($"[Pull] at {looks} looks: moved {moving:F1} of 150 s, {jumps} jumps, {turns} turns");
            Assert.Greater(moving, 95f);
            Assert.AreEqual(0, turns);
            Assert.Less(jumps, 3);
        }

        // ---- What is kept ----

        static readonly string[] s_Keys = { "bb.hunter.save", "bb.hunter.save.before" };
        string[] m_Kept;

        [SetUp] public void KeepYours() => m_Kept = System.Array.ConvertAll(s_Keys, key => PlayerPrefs.GetString(key, null));

        [TearDown]
        public void GiveYoursBack()
        {
            for (var i = 0; i < s_Keys.Length; i++)
                if (string.IsNullOrEmpty(m_Kept[i]))
                    PlayerPrefs.DeleteKey(s_Keys[i]);
                else
                    PlayerPrefs.SetString(s_Keys[i], m_Kept[i]);
            PlayerPrefs.Save();
        }

        [Test]
        public void ADamagedSaveFallsBackToTheOneBefore()
        {
            HunterSave.Forget();
            Assert.AreEqual(0, HunterSave.Load().Points);
            var save = new HunterSave { Points = 700, Night = 2, Out = new[] { 2, 0, 0 }, Kind = "Crusher", Learned = true };
            save.Keep();
            Assert.AreEqual((700, 2, 2, "Crusher", true), (HunterSave.Load().Points, HunterSave.Load().Night, HunterSave.Load().Out[0], HunterSave.Load().Kind, HunterSave.Load().Learned));
            save.Points = 900;
            save.Keep();
            Assert.AreEqual(900, HunterSave.Load().Points);
            // Half of it was written when the phone went off.
            var text = PlayerPrefs.GetString(s_Keys[0]);
            PlayerPrefs.SetString(s_Keys[0], text[..(text.Length / 2)]);
            Assert.AreEqual(700, HunterSave.Load().Points);
            PlayerPrefs.SetString(s_Keys[1], "nonsense");
            Assert.AreEqual(0, HunterSave.Load().Points);
        }

        [Test]
        public void NothingIsPlayedThatWasNotEarned()
        {
            HunterSave.Forget();
            new HunterSave { Points = 10, Kind = "Bellows", Night = 8, Out = new[] { 1, 0, 0 } }.Keep();
            var save = HunterSave.Load();
            Assert.AreEqual(("Grinner", 1), (save.Kind, save.Night));
        }

        [Test]
        public void EveryBuildingsFirstNightIsOpenAndGettingOutOpensTheNext()
        {
            HunterSave.Forget();
            var save = HunterSave.Load();
            CollectionAssert.AreEqual(new[] { 1, 5, 9 }, System.Linq.Enumerable.Where(System.Linq.Enumerable.Range(0, 15), save.Open));
            Assert.AreEqual((5, 1), (save.Beside(1), save.Beside(-1)));
            save.GotOut(9);
            Assert.AreEqual((10, true, false), (save.Night, save.Open(10), save.Open(11)));
            save.GotOut(12);
            Assert.AreEqual(12, save.Night);
            // A save from when there were two buildings and nights came one after another.
            new HunterSave { Night = 6, Reached = 6 }.Keep();
            save = HunterSave.Load();
            Assert.AreEqual((6, 4, 1, 0, 0), (save.Night, save.Out[0], save.Out[1], save.Out[2], save.Reached));
        }
    }
}
