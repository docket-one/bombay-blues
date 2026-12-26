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
                see.Invoke(hands, new[] { palms.GetValue(0), a + off, when, fists, i });
                stroke.Invoke(hands, new[] { palms.GetValue(0), palms.GetValue(1), when });
                see.Invoke(hands, new[] { palms.GetValue(1), b + off, when, fists, i });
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
