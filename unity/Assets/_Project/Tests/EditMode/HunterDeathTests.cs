using System;
using System.Linq;
using System.Reflection;
using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Mood = BombayBlues.Experiences.HunterFace.Mood;

namespace CardboardXR.Tests
{
    // The 27 ways to go in Hunter Inbound, the blood, and the faces that go with them.
    public class HunterDeathTests
    {
        const BindingFlags k_Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly HunterDeath[] s_All = (HunterDeath[])Enum.GetValues(typeof(HunterDeath));
        static readonly string[] s_Monsters = { "Grinner", "Tinker", "Crusher", "Hook", "Climber", "Whisper", "Bellows" };

        SimulationMode m_Physics;
        bool m_Shown;
        HunterBlood m_Blood;

        [OneTimeSetUp]
        public void OpenTheYard()
        {
            (m_Physics, m_Shown) = (Physics.simulationMode, HunterBlood.Shown);
            Physics.simulationMode = SimulationMode.Script;
            EditorSceneManager.OpenScene("Assets/_Project/Demos/Hunter/Yard.unity", OpenSceneMode.Single);
            m_Blood = UnityEngine.Object.FindAnyObjectByType<HunterBlood>();
            typeof(HunterBlood).GetMethod("OnEnable", k_Any).Invoke(m_Blood, null);
        }

        [OneTimeTearDown]
        public void CloseTheYard()
        {
            typeof(HunterBlood).GetMethod("OnDisable", k_Any).Invoke(m_Blood, null);
            (Physics.simulationMode, HunterBlood.Shown) = (m_Physics, m_Shown);
            Shader.SetGlobalVector("_HunterView", Vector4.zero);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void TheFounders27AndTheDunkCanAllHappen()
        {
            CollectionAssert.AreEqual(Enumerable.Range(1, 28), s_All.Select(kind => (int)kind));
            CollectionAssert.AreEquivalent(s_All, s_Monsters.SelectMany(HunterDeaths.For).Concat(HunterDeaths.Others).Distinct());
            foreach (var monster in s_Monsters)
                Assert.IsNotEmpty(HunterDeaths.For(monster), monster);
        }

        [Test]
        public void EachPlaysToItsEnd([ValueSource(nameof(s_All))] HunterDeath kind)
        {
            var play = Type.GetType("ProjectBootstrap.HunterFilm, Assembly-CSharp-Editor", true).GetMethod("PlayThrough", k_Any);
            var (seconds, pieces, landed, dead, by, freed) = ((float, int, int, bool, HunterDeath, bool))play.Invoke(null, new object[] { kind });
            Assert.That(seconds, Is.InRange(1f, 12f), "long enough to follow, short enough to bear");
            Assert.IsTrue(dead, "it is over for the victim");
            Assert.AreEqual(kind, by);
            Assert.IsTrue(freed, "the monster goes on hunting");
            Assert.Greater(landed, 0, "it leaves a trace");
            Assert.Less(pieces, 11);
        }

        [Test]
        public void BloodIsNeverMoreThanAPhoneCanDraw()
        {
            m_Blood.Clear();
            for (var i = 0; i < 40; i++)
            {
                m_Blood.Burst(Vector3.up, Vector3.up * 3f, 1f);
                m_Blood.Blast(Vector3.up, 1f);
            }
            Assert.AreEqual(HunterBlood.Drops, m_Blood.Flying);
            for (var i = 0; i < 300; i++)
            {
                m_Blood.Land(new Vector3(i * 0.3f % 9f, 0f, i * 0.05f), Vector3.up, 0.2f);
                m_Blood.Step(1f / 60f);
            }
            Assert.LessOrEqual(m_Blood.Fallen, HunterBlood.Splashes);
            Assert.AreEqual(0, m_Blood.Flying, "nothing hangs in the air");
            m_Blood.Clear();
            Assert.AreEqual(0, m_Blood.Fallen);
        }

        [Test]
        public void BloodCanBeTurnedOff()
        {
            HunterBlood.Shown = false;
            Assert.IsFalse(HunterBlood.Shown);
            Assert.AreEqual(1f, Shader.GetGlobalFloat("_HunterToys"));
            HunterBlood.Shown = true;
            Assert.AreEqual(0f, Shader.GetGlobalFloat("_HunterToys"));
        }

        [Test]
        public void ThreePunchesKill()
        {
            Assert.Less(HunterLife.Punch * 2f, 1f);
            Assert.GreaterOrEqual(HunterLife.Punch * 3f, 1f);
        }

        static HunterLife.Sense Quiet => new() { Threat = 99f, Prey = 99f, SinceHurt = 99f, SinceKill = 99f, SinceSawDeath = 99f, SinceDanger = 99f, Left = 1f };

        [Test]
        public void NobodyIsCalmWithAMonsterAbout()
        {
            Mood At(Func<HunterLife.Sense, HunterLife.Sense> change) => HunterLife.Feel(change(Quiet));
            Assert.AreEqual(Mood.Calm, HunterLife.Feel(Quiet));
            Assert.AreEqual(Mood.Scared, At(s => { s.Threat = 12f; return s; }));
            Assert.AreEqual(Mood.Cry, At(s => { s.Threat = 12f; s.Hunted = 4f; return s; }), "chased for long, it cries");
            Assert.AreEqual(Mood.Terror, At(s => { s.Threat = 3f; return s; }));
            Assert.AreEqual(Mood.Pain, At(s => { s.Threat = 3f; s.SinceHurt = 0.1f; return s; }));
            Assert.AreEqual(Mood.Shock, At(s => { s.Held = true; s.HeldFor = 0.1f; return s; }));
            Assert.AreEqual(Mood.Terror, At(s => { s.Held = true; s.HeldFor = 1f; return s; }));
            Assert.AreEqual(Mood.Cry, At(s => { s.Held = true; s.HeldFor = 3f; return s; }));
            Assert.AreEqual(Mood.Shock, At(s => { s.SinceSawDeath = 0.2f; return s; }));
            for (var far = 0f; far < HunterLife.Far; far += 0.25f)
                for (var hunted = 0f; hunted < 6f; hunted += 1f)
                    CollectionAssert.Contains(new[] { Mood.Scared, Mood.Terror, Mood.Cry }, At(s => { s.Threat = far; s.Hunted = hunted; return s; }));
            var last = 0f;
            for (var far = 25f; far > 0f; far -= 0.5f)
            {
                Assert.GreaterOrEqual(HunterLife.Fear(far), last, "nearer is never less frightening");
                last = HunterLife.Fear(far);
            }
            Assert.AreEqual(1f, last);
        }

        // The founder saw a lot of look-alikes: no two faces may come close to each other again.
        [Test]
        public void NoTwoFacesLookAlike()
        {
            var moods = (Mood[])Enum.GetValues(typeof(Mood));
            var parts = (HunterFace.Part[])Enum.GetValues(typeof(HunterFace.Part));
            Assert.AreEqual(12, moods.Length);
            var faces = moods.Select(mood =>
            {
                // Over a second, so that blinks and trembling count for nothing.
                var face = new HunterFace(5) { Now = mood };
                var sum = new float[parts.Length];
                for (var i = 0; i < 180; i++)
                {
                    face.Step(1f / 60f);
                    for (var k = 0; k < parts.Length && i >= 120; k++)
                        sum[k] += face[parts[k]] / 60f;
                }
                return sum;
            }).ToArray();
            for (var a = 0; a < moods.Length; a++)
                for (var b = a + 1; b < moods.Length; b++)
                {
                    var apart = Mathf.Sqrt(faces[a].Zip(faces[b], (x, y) => (x - y) * (x - y)).Sum());
                    Assert.Greater(apart, 0.45f, $"{moods[a]} and {moods[b]}");
                }
        }
    }
}
