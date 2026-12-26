using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Cue = BombayBlues.Experiences.HunterMatch.Cue;
using Phase = BombayBlues.Experiences.HunterMatch.Phase;

namespace CardboardXR.Tests
{
    // Whole rounds of Hunter Inbound, played by its bots with nobody watching: they end, both sides can win, nobody leaves
    // the building through a wall, and everything a body can do gets done.
    public class HunterRoundTests
    {
        const BindingFlags k_Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        const float k_Step = 1f / 36f;

        SimulationMode m_Physics;
        HunterBlood m_Blood;
        HunterCast m_Cast;
        HunterPlace[] m_Places;
        Transform m_World;
        static readonly int[] s_Both = { 0, 1 };

        [OneTimeSetUp]
        public void OpenTheGame()
        {
            m_Physics = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            EditorSceneManager.OpenScene("Assets/_Project/Demos/HunterInbound/HunterInbound.unity", OpenSceneMode.Single);
            m_Blood = UnityEngine.Object.FindAnyObjectByType<HunterBlood>();
            typeof(HunterBlood).GetMethod("OnEnable", k_Any).Invoke(m_Blood, null);
            m_Cast = UnityEngine.Object.FindAnyObjectByType<HunterCast>();
            m_World = m_Cast.transform.parent;
            m_Places = m_World.GetComponentsInChildren<HunterPlace>(true);
            Assert.AreEqual(2, m_Places.Length);
        }

        [OneTimeTearDown]
        public void CloseTheGame()
        {
            foreach (var place in m_Places)
                place.Close();
            typeof(HunterBlood).GetMethod("OnDisable", k_Any).Invoke(m_Blood, null);
            Physics.simulationMode = m_Physics;
            Shader.SetGlobalVector("_HunterView", Vector4.zero);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        HunterPlace Go(int which)
        {
            foreach (var one in m_Places)
            {
                one.Close();
                one.gameObject.SetActive(false);
            }
            m_Places[which].gameObject.SetActive(true);
            m_Places[which].Open();
            Physics.SyncTransforms();
            return m_Places[which];
        }

        sealed class Seen
        {
            public HunterMatch Match;
            public readonly Dictionary<Cue, int> Heard = new();
            public readonly HashSet<HunterDeath> Ways = new();
            public float Fastest, Still, Moving;
            public int Catches;
            public string Who;
            public string Story => $"{Match.Rule.Mode} {Match.Place.Title} {Match.Rule.Night}: {(Match.MonkeysWon ? "monkeys" : "monsters")} after {Match.Time:F0} s, alive {Match.Alive}, out {Match.Out}, {Match.Got}/{Match.Need}, bells left {Match.Bells}, standing about {Still / Mathf.Max(1f, Still + Moving):P0}, fastest {Fastest:F1} {Who}, ways {string.Join(" ", Ways)}, {string.Join(" ", Heard.Select(one => $"{one.Key}:{one.Value}"))}";
        }

        // Plays until it is over; the building is checked round everybody all the time.
        Seen Play(int place, HunterMatch.Rules rules, int seed, float most = 400f, Func<HunterMatch, HunterAsk> you = null)
        {
            var match = new HunterMatch(Go(place), m_Cast, m_World, rules, seed);
            var seen = new Seen { Match = match };
            match.Heard += (cue, _, _, _) => seen.Heard[cue] = seen.Heard.GetValueOrDefault(cue) + 1;
            var path = new Dictionary<HunterPlayer, List<string>>();
            var roped = 0f;
            while (match.Now != Phase.Over && match.Time < most)
            {
                match.Step(k_Step, you?.Invoke(match) ?? default);
                Physics.Simulate(k_Step);
                foreach (var player in match.Players)
                {
                    if (player.Last != 0)
                        seen.Ways.Add(player.Last);
                    if (player.Ghost || player.Safe || player.Life.Dead)
                        continue;
                    var at = player.At;
                    if (!path.TryGetValue(player, out var steps))
                        path[player] = steps = new List<string>();
                    if (steps.Count > 7)
                        steps.RemoveAt(0);
                    steps.Add($"{at:F2} {player.Mover.Now} {player.Mover.Speed:F1}");
                    if (!float.IsFinite(at.sqrMagnitude + player.Mover.Speed.sqrMagnitude) || at.y < (player.Mover.Now == HunterMover.State.Posed ? -4.5f : -2.3f) || at.y is > 13.4f || Mathf.Abs(at.x) > (place == 0 ? 14.1f : 15.1f) || at.z < (place == 0 ? -16.1f : -9.1f) || at.z > (place == 0 ? 46.1f : 22.1f))
                        Assert.Fail($"{player.Name} {player.Kind} left the building at {at}, {match.Now} {match.Time:F1}, {player.Mover.Now}, busy {player.Busy}, dead {player.Life.Dead}, last {player.Last}: {string.Join(", ", steps)}. {seen.Story}");
                    if (match.Now == Phase.Play && player.Free && player.Mover.Now == HunterMover.State.Ground)
                    {
                        var speed = Vector3.ProjectOnPlane(player.Mover.Speed, Vector3.up).magnitude;
                        // Hook's rope is quicker than legs, on purpose; it still carries on for a moment when let go.
                        roped = player.Rope > 0 ? match.Time : roped;
                        if (speed > seen.Fastest && (player.Kind != "Hook" || match.Time > roped + 1.5f))
                            (seen.Fastest, seen.Who) = (speed, $"{player.Kind} beast {player.IsBeast} helper {player.Helper} {match.Time:F1} s, active {player.Active:F1}");
                        if (speed < 0.3f && player.Kind != "Usher")
                            seen.Still += k_Step;
                        else
                            seen.Moving += k_Step;
                    }
                }
            }
            seen.Catches = match.Players.Sum(player => player.Catches);
            TestContext.WriteLine(seen.Story);
            Debug.Log("[Round] " + seen.Story);
            return seen;
        }

        [Test]
        public void EveryPlaceCanBeWalkedTo([ValueSource(nameof(s_Both))] int which)
        {
            var place = Go(which);
            var path = new NavMeshPath();
            var wrong = new List<string>();
            void Check(string what, Vector3 to, float near = 1.2f)
            {
                if (!HunterPlace.Way(place.Gather, to, path) || path.status != NavMeshPathStatus.PathComplete)
                    wrong.Add($"{what} {to}: no way");
                else if (Vector3.Distance(path.corners[^1], to) > near)
                    wrong.Add($"{what} {to}: ends at {path.corners[^1]}");
            }
            foreach (var at in place.Spots) Check("spot", at);
            foreach (var at in place.PieceSpots) Check("piece", at);
            foreach (var at in place.MonkeyStarts.Concat(place.MonsterStarts)) Check("start", at);
            foreach (var thing in place.Things) Check(thing.Kind.ToString(), thing.transform.position);
            Check("machine", place.Machine.position, 2.2f);
            Check("bell", place.Bell.position, 2.2f);
            Check("way out", place.Exit.center, 2.2f);
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
            Assert.AreEqual(place.PieceSpots.Length, place.PieceSpots.Distinct().Count());
        }

        [Test]
        public void HuntsEndAndEitherSideCanWin([ValueSource(nameof(s_Both))] int which)
        {
            var seen = Enumerable.Range(1, 3).Select(seed =>
            {
                var one = Play(which, new HunterMatch.Rules { Mode = HunterMode.Hunt, Alone = true, Monkeys = 5, Clever = seed * 0.5f - 0.5f }, seed);
                Assert.AreEqual(Phase.Over, one.Match.Now, one.Story);
                Assert.LessOrEqual(one.Fastest, 13f, "nobody runs away from their own rules");
                Assert.Less(one.Still / (one.Still + one.Moving), 0.6f, "a hunt is a chase");
                one.Match.End();
                return one;
            }).ToArray();
            Assert.Greater(seen.Sum(one => one.Catches), 3, "they are hunted");
            Assert.IsTrue(seen.Any(one => one.Heard.ContainsKey(Cue.Bellow)));
        }

        [Test]
        public void TheShapeshifterRoundEnds([ValueSource(nameof(s_Both))] int which)
        {
            for (var seed = 1; seed < 3; seed++)
            {
                var one = Play(which, new HunterMatch.Rules { Mode = HunterMode.Shapeshifter, Alone = true, Monkeys = 6 }, seed);
                Assert.AreEqual(Phase.Over, one.Match.Now, one.Story);
                one.Match.End();
            }
        }

        [Test]
        public void EveryNightCanBePlayed([NUnit.Framework.Range(1, 8)] int night)
        {
            var (won, got) = (0, 0);
            for (var seed = 21; seed < 24; seed++)
            {
                var one = Play(night > 4 ? 1 : 0, new HunterMatch.Rules { Mode = HunterMode.NightShift, Alone = true, Night = night, Clever = 0.5f }, seed, 700f);
                // Decided, and not because the time ran out with everybody still looking.
                Assert.IsTrue(one.Match.Now == Phase.Over && one.Match.Left > 0f, one.Story);
                Assert.LessOrEqual(one.Match.Got, one.Match.Need, one.Story);
                (won, got) = (won + (one.Match.MonkeysWon ? 1 : 0), got + one.Match.Got);
                one.Match.End();
            }
            Debug.Log($"[Balance] Night {night}: got out {won} of 3");
            Assert.Greater(got, 0);
            Assert.IsTrue(night > 4 || won > 0, "a night nobody gets out of");
        }

        // Bots against bots, at the three settings: whoever is set against the monsters must have a chance, and so must they.
        // Prints the shares for the record in docs/references/gilla.md.
        [Test]
        public void NeitherSideAlwaysWins([ValueSource(nameof(s_Both))] int which)
        {
            var monkeys = 0;
            foreach (var clever in new[] { 0f, 0.5f, 1f })
            {
                var won = 0;
                for (var seed = 11; seed < 15; seed++)
                {
                    var one = Play(which, new HunterMatch.Rules { Mode = HunterMode.Hunt, Alone = true, Monkeys = 5, Clever = clever }, seed);
                    won += one.Match.MonkeysWon ? 1 : 0;
                    one.Match.End();
                }
                Debug.Log($"[Balance] {m_Places[which].Title}, rivals {clever}: monkeys won {won} of 4");
                monkeys += won;
            }
            Assert.That(monkeys, NUnit.Framework.Is.InRange(1, 11), "of 12 hunts");
        }

        static readonly string[] s_Kinds = HunterCast.Monsters;
        static readonly HunterPower[] s_Powers = (HunterPower[])Enum.GetValues(typeof(HunterPower));

        // You, standing still, press your power once the round runs.
        HunterPlayer Press(HunterMatch.Rules rules, List<Cue> heard)
        {
            var match = new HunterMatch(Go(0), m_Cast, m_World, rules, 5);
            match.Heard += (cue, _, _, by) => { if (by != null && by.You) heard.Add(cue); };
            for (float played = 0f, all = 0f; played < 2f && all < 60f; all += k_Step)
            {
                played += match.Now == Phase.Play ? k_Step : 0f;
                match.Step(k_Step, new HunterAsk { Power = played > 0.5f, Move = new HunterMover.Wish { Look = Vector3.forward } });
                Physics.Simulate(k_Step);
                if (match.You.Rest > 0f && played > 0.5f)
                    break;
            }
            return match.You;
        }

        [Test]
        public void EveryMonstersPowerWorks([ValueSource(nameof(s_Kinds))] string kind)
        {
            var heard = new List<Cue>();
            var you = Press(new HunterMatch.Rules { Mode = HunterMode.Hunt, You = HunterSide.Monster, Kind = kind }, heard);
            Assert.IsTrue(you.IsBeast, kind);
            Assert.AreEqual(kind, you.Kind);
            // Whisper has nothing to press: it fades by keeping still.
            if (kind == "Whisper")
                Assert.AreEqual(0f, you.Rest);
            else
                Assert.Greater(you.Rest, 0f, $"{kind} did nothing: {string.Join(" ", heard)}");
        }

        [Test]
        public void EveryMonkeysPowerWorks([ValueSource(nameof(s_Powers))] HunterPower power)
        {
            var heard = new List<Cue>();
            var you = Press(new HunterMatch.Rules { Mode = HunterMode.Hunt, You = HunterSide.Monkey, Power = power }, heard);
            Assert.IsFalse(you.IsBeast);
            // Nobody is held yet, so a medic keeps the power.
            if (power == HunterPower.Medic)
                Assert.AreEqual(0f, you.Rest);
            else
                Assert.Greater(you.Rest, 0f, $"{power} did nothing: {string.Join(" ", heard)}");
        }
    }
}
