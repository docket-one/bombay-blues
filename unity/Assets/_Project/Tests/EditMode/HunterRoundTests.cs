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
        static readonly int[] s_All = { 0, 1, 2 };
        static readonly (float wide, float near, float far)[] s_Size = { (14.1f, -16.1f, 46.1f), (15.1f, -9.1f, 22.1f), (37.1f, -27.1f, 27.1f) };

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
            Assert.AreEqual(3, m_Places.Length);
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
            // Each piece still wanted: where, and whether anybody could walk there.
            string Lying => Match.Rule.Mode != HunterMode.NightShift || Match.Now == Phase.Over && Match.Left > 0f ? "" : string.Concat(Match.Place.Things.Where(one => one.Kind == HunterThing.Sort.Piece && one.gameObject.activeSelf).Select(one =>
            {
                var (at, path) = (one.transform.position, new NavMeshPath());
                var way = HunterPlace.Way(Match.Place.Gather, at, path);
                return $" [{at:F1} held {one.Solid.isKinematic} way {way} {path.status} short by {(path.corners.Length > 0 ? Vector3.Distance(path.corners[^1], at) : 99f):F1}]";
            }));
            public string Story => $"{Match.Rule.Mode} {Match.Place.Title} {Match.Rule.Night}{Lying}: {(Match.MonkeysWon ? "monkeys" : "monsters")} after {Match.Time:F0} s, alive {Match.Alive}, out {Match.Out}, {Match.Got}/{Match.Need}, bells left {Match.Bells}, standing about {Still / Mathf.Max(1f, Still + Moving):P0}, fastest {Fastest:F1} {Who}, ways {string.Join(" ", Ways)}, {string.Join(" ", Heard.Select(one => $"{one.Key}:{one.Value}"))}";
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
                    if (!float.IsFinite(at.sqrMagnitude + player.Mover.Speed.sqrMagnitude) || at.y < (player.Mover.Now == HunterMover.State.Posed ? -4.5f : -2.3f) || at.y is > 13.4f || Mathf.Abs(at.x) > s_Size[place].wide || at.z < s_Size[place].near || at.z > s_Size[place].far)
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
        public void EveryPlaceCanBeWalkedTo([ValueSource(nameof(s_All))] int which)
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
        public void HuntsEndAndEitherSideCanWin([ValueSource(nameof(s_All))] int which)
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
        public void TheShapeshifterRoundEnds([ValueSource(nameof(s_All))] int which)
        {
            for (var seed = 1; seed < 3; seed++)
            {
                var one = Play(which, new HunterMatch.Rules { Mode = HunterMode.Shapeshifter, Alone = true, Monkeys = 6 }, seed);
                Assert.AreEqual(Phase.Over, one.Match.Now, one.Story);
                one.Match.End();
            }
        }

        // Thrown into the pool it lay on the bottom, and the night went on until the time ran out.
        [Test]
        public void APieceNobodyCanGetToComesBack([Values(5, 9)] int night)
        {
            var place = Go((night - 1) / HunterMatch.Each);
            var match = new HunterMatch(place, m_Cast, m_World, new HunterMatch.Rules { Mode = HunterMode.NightShift, Alone = true, Night = night, Clever = 0.5f }, 7);
            var piece = place.Things.First(one => one.Kind == HunterThing.Sort.Piece && one.gameObject.activeSelf);
            var from = piece.transform.position;
            piece.Solid.position = piece.transform.position = place.Water.center;
            for (var t = 0f; t < 6f && (piece.transform.position - from).magnitude > 1f; t += k_Step)
            {
                match.Step(k_Step, default);
                Physics.Simulate(k_Step);
            }
            Assert.Less((piece.transform.position - from).magnitude, 1f);
            match.End();
        }

        static HunterMover.Real Real(float x, float y, float z, bool fist = false, bool pull = false) => new() { Seen = true, At = new Vector3(x, y, z), Up = Vector3.up, Point = Vector3.forward, Fist = fist, Pull = pull };

        // Your own hands: where yours are, also while you pull; the body stands on them, and each pull is one footfall.
        [Test]
        public void TheArmsDoWhatYoursDo([Values(HunterSide.Monkey, HunterSide.Monster)] HunterSide side)
        {
            var match = Court(side, "Grinner", new Vector3(26.3f, 0f, -2f), out _);
            var you = match.You.Mover;
            var hands = (System.Array)typeof(HunterMover).GetField("m_Hands", k_Any).GetValue(you);
            bool Stands(int i) => (bool)hands.GetValue(i).GetType().GetField("Down").GetValue(hands.GetValue(i));
            var steps = 0;
            match.Heard += (cue, _, _, by) => steps += by == match.You && cue is Cue.Step or Cue.Thump ? 1 : 0;
            void For(float seconds, Vector3 way, HunterMover.Real left, HunterMover.Real right)
            {
                for (var t = 0f; t < seconds; t += k_Step)
                {
                    match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = Vector3.forward, Way = way, Sprint = true, Yours = true, Left = left, Right = right } });
                    you.Body.Step(k_Step);
                    Physics.Simulate(k_Step);
                }
            }
            For(0.6f, Vector3.zero, Real(-0.2f, 0.05f, 0.4f), Real(0.2f, -0.3f, 0.4f));
            Assert.Greater(you.Body.Hands[0].At.y, you.Body.Shoulder(0).y, "raised");
            Assert.Greater(you.Body.Hands[0].At.y, you.Body.Hands[1].At.y + 0.3f * you.Body.Size);
            Assert.AreEqual(0, steps, "hands that don't pull make no steps");
            var from = you.At.z;
            for (var i = 0; i < 4; i++)
            {
                var stood = false;
                for (var part = 0; part < 6; part++)
                {
                    For(k_Step * 0.9f, Vector3.forward, i % 2 == 0 ? Real(-0.2f, -0.3f, 0.45f, pull: true) : Real(-0.2f, -0.2f, 0.4f), i % 2 == 1 ? Real(0.2f, -0.3f, 0.45f, pull: true) : Real(0.2f, -0.2f, 0.4f));
                    stood |= Stands(i % 2);
                    Assert.IsFalse(Stands(1 - i % 2), "the other one is only held out");
                    if (part > 2)
                        Assert.Less(Vector3.Angle(you.Body.Hands[i % 2].At - you.Body.EyesAt, new Vector3(i % 2 == 0 ? -0.2f : 0.2f, -0.3f, 0.45f)), 5f, "and is seen where yours is, at any speed");
                }
                Assert.IsTrue(stood, $"stroke {i} stands on the floor");
                For(0.3f, Vector3.forward, Real(-0.2f, -0.2f, 0.4f), Real(0.2f, -0.2f, 0.4f));
                Assert.IsFalse(Stands(i % 2), $"stroke {i} is over");
            }
            Assert.AreEqual(4, steps);
            Assert.Greater(you.At.z, from + 3f);
            match.End();
        }

        // Either bare fist takes hold; he hangs from it; a swing ends him, and not before.
        [Test]
        public void YourOwnFistsCatchAndKill([Values(0, 1)] int fist)
        {
            var match = Court(HunterSide.Monster, "Grinner", new Vector3(26.3f, 0f, 1f), out var place);
            var you = match.You;
            var prey = match.Players.First(one => one.Prey && one.Free);
            you.Mover.Put(place.transform.TransformPoint(new Vector3(0f, 0f, -20f)), 0f);
            prey.Mover.Put(you.At + Vector3.forward * 1f + Vector3.down * you.Mover.Body.Stand, 180f);
            prey.Shaken = true;
            var swung = false;
            for (var t = 0f; t < 12f && (prey.Busy || prey.Last == 0); t += k_Step)
            {
                var held = you.Mover.Victim == prey.Mover;
                if (!held && !prey.Busy && prey.Last == 0 && t % 0.5f < k_Step)
                    prey.Mover.Put(you.At + Vector3.forward * 1f + Vector3.down * you.Mover.Body.Stand, 180f);
                var swing = held && prey.Held > 2f;
                if (held && prey.Held is > 1f and < 2f)
                    Assert.AreEqual(fist, you.Mover.Catch);
                if (prey.Busy)
                    Assert.IsTrue(swung, "not before you swing");
                swung |= swing;
                HunterMover.Real mine = Real(fist == 0 ? -0.2f : 0.2f, -0.1f, 0.5f, t > 0.1f), other = Real(fist == 0 ? 0.2f : -0.2f, -0.1f, 0.4f);
                match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = Vector3.forward, Left = fist == 0 ? mine : other, Right = fist == 0 ? other : mine, Grab = !held && t % 0.5f is > 0.1f and < 0.2f, Strike = swing, Swung = swing } });
                Physics.Simulate(k_Step);
            }
            Assert.AreNotEqual((HunterDeath)0, prey.Last);
            Assert.IsTrue(swung);
            Assert.AreEqual(1, you.Catches);
            match.End();
        }

        // Monsters thump, no faster than a heavy thing could; monkeys, and the two that sneak, have feet.
        [Test]
        public void MonstersThumpAndPlayersHaveFootsteps([Values("Crusher", "Whisper")] string kind)
        {
            var match = Court(HunterSide.Monster, kind, new Vector3(26.3f, 0f, -2f), out _);
            var (thumps, steps, theirs) = (new List<float>(), 0, 0);
            match.Heard += (cue, _, _, by) =>
            {
                if (cue == Cue.Thump && by == match.You)
                    thumps.Add(match.Time);
                steps += cue == Cue.Step && by == match.You ? 1 : 0;
                theirs += cue == Cue.Thump && by != match.You && !by.IsBeast ? 1 : 0;
            };
            for (var t = 0f; t < 2f; t += k_Step)
            {
                match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = Vector3.forward, Way = Vector3.forward, Sprint = true } });
                Physics.Simulate(k_Step);
            }
            Assert.AreEqual(0, theirs);
            if (kind == "Whisper")
                Assert.AreEqual((0, true), (thumps.Count, steps > 2));
            else
            {
                Assert.AreEqual(0, steps);
                Assert.That(thumps.Count, Is.InRange(3, 7));
                Assert.Greater(thumps.Zip(thumps.Skip(1), (a, b) => b - a).Min(), 0.3f);
            }
            match.End();
        }

        [Test]
        public void EveryNightCanBePlayed([NUnit.Framework.Range(1, 12)] int night)
        {
            var (won, got) = (0, 0);
            for (var seed = 21; seed < 24; seed++)
            {
                var one = Play((night - 1) / HunterMatch.Each, new HunterMatch.Rules { Mode = HunterMode.NightShift, Alone = true, Night = night, Clever = 0.5f }, seed, 700f);
                // Decided, and not because the time ran out with everybody still looking.
                Assert.IsTrue(one.Match.Now == Phase.Over && one.Match.Left > 0f, one.Story);
                Assert.LessOrEqual(one.Match.Got, one.Match.Need, one.Story);
                (won, got) = (won + (one.Match.MonkeysWon ? 1 : 0), got + one.Match.Got);
                one.Match.End();
            }
            Debug.Log($"[Balance] Night {night}: got out {won} of 3");
            Assert.Greater(got, 0);
            Assert.IsTrue(night is > 4 and not 9 || won > 0, "a night nobody gets out of");
        }

        [Test]
        public void TheBallCountsInTheHoopAndFindsItsWayHome()
        {
            var place = Go(2);
            var match = new HunterMatch(place, m_Cast, m_World, new HunterMatch.Rules { Mode = HunterMode.FreePlay }, 5);
            void Run(float seconds, Func<bool> until = null)
            {
                for (var t = 0f; t < seconds && until?.Invoke() != true; t += k_Step)
                {
                    match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = Vector3.forward } });
                    Physics.Simulate(k_Step);
                }
            }
            Run(20f, () => match.Now == Phase.Play);
            foreach (var hoop in place.Hoops)
            {
                var had = match.Baskets;
                place.Ball.Put(place.transform.TransformPoint(hoop + Vector3.up * 0.8f), Quaternion.identity);
                Run(2f);
                Assert.AreEqual(had + 1, match.Baskets, "through the ring once, and it counts once");
            }
            var home = place.transform.TransformPoint(new Vector3(26.3f, 0.25f, 5.7f));
            place.Ball.Put(place.transform.TransformPoint(new Vector3(-20f, 1f, -12f)), Quaternion.identity);
            Run(17f);
            Assert.Less(Vector3.Distance(place.Ball.transform.position, home), 3f, "it comes back to the gym");
            match.End();
        }

        // You, put on the court with the ball or with somebody in your hand.
        HunterMatch Court(HunterSide side, string kind, Vector3 at, out HunterPlace place)
        {
            place = Go(2);
            var match = new HunterMatch(place, m_Cast, m_World, new HunterMatch.Rules { Mode = HunterMode.Hunt, You = side, Kind = kind, Monkeys = 5 }, 5);
            for (var t = 0f; t < 60f && match.Now != Phase.Play; t += k_Step)
            {
                match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = Vector3.forward } });
                Physics.Simulate(k_Step);
            }
            Assert.AreEqual(Phase.Play, match.Now);
            match.You.Mover.Put(place.transform.TransformPoint(at), 0f);
            return match;
        }

        // ---- What nights stalled on, until their time was up ----

        static void Hold(HunterMover mover, Rigidbody thing)
        {
            thing.isKinematic = true;
            typeof(HunterMover).GetField("m_Thing", k_Any).SetValue(mover, thing);
        }

        static void Take(HunterMover by, HunterMover prey)
        {
            typeof(HunterMover).GetProperty("Victim").SetValue(by, prey);
            prey.Caught(by);
        }

        // Whoever carried something could not open a door, and stood before it for the rest of the night.
        [Test]
        public void FullHandsGetThroughAShutDoor([ValueSource(nameof(s_All))] int which)
        {
            var place = Go(which);
            var match = new HunterMatch(place, m_Cast, m_World, new HunterMatch.Rules { Mode = HunterMode.FreePlay }, 5);
            for (var t = 0f; t < 20f && match.Now != Phase.Play; t += k_Step)
                match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = Vector3.forward } });
            var toy = place.Things.First(one => one.Kind == HunterThing.Sort.Toy).Solid;
            var stuck = new List<string>();
            foreach (var door in place.Doors)
            {
                door.Shut = true;
                for (var t = 0f; t < 0.5f; t += k_Step)
                    door.Step(k_Step);
                Physics.SyncTransforms();
                match.You.Mover.LetGo(true);
                match.You.Mover.Put(door.transform.TransformPoint(new Vector3(0f, 0f, -1.4f)), door.transform.eulerAngles.y);
                Hold(match.You.Mover, toy);
                var through = false;
                for (var t = 0f; t < 3f && !through; t += k_Step)
                {
                    match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = door.transform.forward, Way = door.transform.forward } });
                    Physics.Simulate(k_Step);
                    through = door.transform.InverseTransformPoint(match.You.At).z > 0.6f;
                }
                if (!through)
                    stuck.Add($"{door.transform.position}: at {match.You.At}, shut {door.Shut}, holds {match.You.Mover.Thing != null}");
            }
            match.End();
            Assert.IsEmpty(stuck, string.Join("\n", stuck));
        }

        // The game named a piece that the arm was too short for. Whatever is offered, a closing hand gets.
        [Test]
        public void WhatIsOfferedCanBeTaken()
        {
            var place = Go(2);
            var match = new HunterMatch(place, m_Cast, m_World, new HunterMatch.Rules { Mode = HunterMode.FreePlay }, 5);
            var mover = match.You.Mover;
            var look = new Vector3(0f, -0.5f, 1f).normalized;
            void Run(float seconds, bool grab)
            {
                for (var t = 0f; t < seconds; t += k_Step)
                {
                    match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = look, Grab = grab } });
                    Physics.Simulate(k_Step);
                }
            }
            for (var t = 0f; t < 20f && match.Now != Phase.Play; t += k_Step)
                match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = Vector3.forward } });
            var toy = place.Things.First(one => one.Kind == HunterThing.Sort.Toy);
            var (offered, missed) = (0, new List<string>());
            for (var far = 0.4f; far < 2.2f; far += 0.1f)
            {
                mover.LetGo(true);
                mover.Put(place.transform.TransformPoint(new Vector3(26.3f, 0f, 1f)), 0f);
                Run(0.4f, false);
                toy.Put(mover.At + Vector3.forward * far + Vector3.down * (mover.Body.Stand - 0.15f), Quaternion.identity);
                Physics.SyncTransforms();
                if (mover.Nearest(look) != toy.Solid)
                    continue;
                offered++;
                Run(0.5f, true);
                if (mover.Thing != toy.Solid)
                    missed.Add($"{far:F1} m");
            }
            match.End();
            Assert.Greater(offered, 5);
            Assert.IsEmpty(missed, string.Join(", ", missed));
        }

        // The physics engine didn't find a piece somebody stood on. Here it can't: the piece is on a layer it doesn't look at.
        [Test]
        public void AHandFindsWhatThePhysicsMisses()
        {
            var place = Go(2);
            var match = new HunterMatch(place, m_Cast, m_World, new HunterMatch.Rules { Mode = HunterMode.NightShift, Alone = true, Night = 9, Clever = 0.5f }, 3);
            var piece = place.Things.First(one => one.Kind == HunterThing.Sort.Piece && one.gameObject.activeSelf);
            var mover = match.Players.First(one => one.Prey).Mover;
            mover.Put(HunterPlace.Floor(place.Gather), 0f);
            piece.Put(mover.At + new Vector3(0f, -0.4f, 0.4f), Quaternion.identity);
            piece.gameObject.layer = 0;
            Physics.SyncTransforms();
            Assert.AreEqual(piece.Solid, mover.Nearest(new Vector3(0f, -0.7f, 0.7f)));
            Assert.IsNull(mover.Nearest(new Vector3(0f, 0f, -1f)), "behind it, out of reach");
            match.End();
        }

        // Two monsters took the same monkey, and the second held on to nobody for ever; one took the last piece and kept it.
        [Test]
        public void AMonstersHandDoesNotStayFull()
        {
            var place = Go(2);
            var match = new HunterMatch(place, m_Cast, m_World, new HunterMatch.Rules { Mode = HunterMode.NightShift, Alone = true, Night = 11, Clever = 0.5f }, 3);
            void Run(float seconds, Func<bool> until)
            {
                for (var t = 0f; t < seconds && !until(); t += k_Step)
                {
                    match.Step(k_Step, default);
                    Physics.Simulate(k_Step);
                }
            }
            Run(40f, () => match.Now == Phase.Play);
            var beasts = match.Players.Where(one => one.Hunts).ToArray();
            var prey = match.Players.First(one => one.Prey);
            Take(beasts[0].Mover, prey.Mover);
            Take(beasts[1].Mover, prey.Mover);
            Run(0.1f, () => false);
            Assert.IsNull(beasts[0].Mover.Victim, "somebody else has it");
            var piece = place.Things.First(one => one.Kind == HunterThing.Sort.Piece && one.gameObject.activeSelf).Solid;
            Hold(beasts[0].Mover, piece);
            Run(4f, () => beasts[0].Mover.Thing == null);
            Assert.IsNull(beasts[0].Mover.Thing, "it is no use to it");
            Assert.IsFalse(piece.isKinematic);
            match.End();
        }

        // Shut in on all sides, one of the computer's own goes on from somewhere else; you don't.
        [Test]
        public void ABotThatIsCaughtGoesOnElsewhere()
        {
            var match = Court(HunterSide.Monster, "Grinner", new Vector3(26.3f, 0f, 1f), out var place);
            var prey = match.Players.First(one => one.Prey && one.Free);
            prey.Mover.Put(HunterPlace.Floor(place.Gather), 0f);
            var from = prey.At;
            var walls = Enumerable.Range(0, 4).Select(i =>
            {
                var one = GameObject.CreatePrimitive(PrimitiveType.Cube);
                (one.layer, one.transform.localScale) = (HunterMover.Layer, new Vector3(1.6f, 5f, 0.2f));
                one.transform.SetPositionAndRotation(from + Quaternion.Euler(0f, 90f * i, 0f) * Vector3.forward * 0.7f + Vector3.up * 2f, Quaternion.Euler(0f, 90f * i, 0f));
                return one;
            }).ToArray();
            Physics.SyncTransforms();
            var you = match.You.At;
            var out_ = 0f;
            for (var t = 0f; t < 40f && Vector3.Distance(prey.At, from) < 2.5f; t += k_Step, out_ = t)
            {
                match.You.Mover.Put(place.transform.TransformPoint(new Vector3(26.3f, 0f, 1f)), 0f);
                match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = Vector3.forward } });
                Physics.Simulate(k_Step);
            }
            foreach (var one in walls)
                UnityEngine.Object.DestroyImmediate(one);
            match.End();
            Assert.That(out_, Is.InRange(9f, 39f));
            Assert.Less(Vector3.Distance(match.You.At, you), 1f);
        }

        // It fell into the corner under a staircase and hung there.
        [Test]
        public void NobodyHangsInAGap()
        {
            var match = Court(HunterSide.Monster, "Screamer", new Vector3(26.3f, 0f, 1f), out _);
            var mover = match.You.Mover;
            var middle = mover.At + Vector3.up * 2f;
            var sides = new[] { -1f, 1f }.Select(side =>
            {
                var one = GameObject.CreatePrimitive(PrimitiveType.Cube);
                one.layer = HunterMover.Layer;
                one.transform.localScale = new Vector3(0.2f, 4f, 3f);
                one.transform.SetPositionAndRotation(middle + Vector3.right * (0.62f * side), Quaternion.Euler(0f, 0f, -14f * side));
                return one;
            }).ToArray();
            Physics.SyncTransforms();
            mover.At = middle + Vector3.up * 1.2f;
            typeof(HunterMover).GetField("m_Sure", k_Any).SetValue(mover, mover.At);
            typeof(HunterMover).GetField("Now", k_Any).SetValue(mover, HunterMover.State.Air);
            var hung = 0f;
            for (var t = 0f; t < 6f; t += k_Step)
            {
                var was = mover.At;
                match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = Vector3.forward } });
                Physics.Simulate(k_Step);
                hung += mover.Now == HunterMover.State.Air && Vector3.Distance(was, mover.At) < 0.005f ? k_Step : 0f;
            }
            foreach (var one in sides)
                UnityEngine.Object.DestroyImmediate(one);
            match.End();
            Assert.Greater(hung, 0.3f, "it was caught in it");
            Assert.Less(hung, 1.2f, "and came out");
            Assert.AreEqual(HunterMover.State.Ground, mover.Now);
        }

        // Under a cupboard: a friend stands by it and never gets it, so it goes back to where it was.
        [Test]
        public void APieceNobodyManagesToTakeGoesBack()
        {
            var place = Go(2);
            var match = new HunterMatch(place, m_Cast, m_World, new HunterMatch.Rules { Mode = HunterMode.NightShift, Alone = true, Night = 9, Clever = 0.5f }, 3);
            for (var t = 0f; t < 40f && match.Now != Phase.Play; t += k_Step)
                match.Step(k_Step, default);
            var piece = place.Things.First(one => one.Kind == HunterThing.Sort.Piece && one.gameObject.activeSelf);
            var strays = typeof(HunterMatch).GetMethod("Strays", k_Any);
            var friend = match.Players.First(one => one.Prey);
            piece.Put(HunterPlace.Floor(place.Gather), Quaternion.identity);
            friend.Mover.Put(HunterPlace.Floor(place.Gather + Vector3.right), 0f);
            friend.Mover.Speed = Vector3.zero;
            for (var i = 0; i < 9; i++)
                strays.Invoke(match, new object[] { 0.6f });
            Assert.Less(Vector3.Distance(piece.transform.position, place.Gather), 1f, "not yet");
            for (var i = 0; i < 6; i++)
                strays.Invoke(match, new object[] { 0.6f });
            Assert.Less(Vector3.Distance(piece.transform.position, piece.First), 0.3f);
            match.End();
        }

        // Whatever stands or lies round it, a piece is within reach of whoever stands beside it: before the dead, and before a door.
        [Test]
        public void EveryPieceCanBeTaken([ValueSource(nameof(s_All))] int which)
        {
            var match = new HunterMatch(Go(which), m_Cast, m_World, new HunterMatch.Rules { Mode = HunterMode.NightShift, Alone = true, Night = which * HunterMatch.Each + 1, Clever = 0.5f }, 3);
            var piece = match.Place.Things.First(one => one.Kind == HunterThing.Sort.Piece && one.gameObject.activeSelf);
            var player = match.Players.First(one => one.Prey);
            var mover = player.Mover;
            var litter = Enumerable.Range(0, 14).Select(_ =>
            {
                var one = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                (one.layer, one.transform.localScale) = (HunterMover.Layer, Vector3.one * 0.1f);
                one.AddComponent<Rigidbody>().mass = 1f;
                return one;
            }).ToArray();
            typeof(HunterMatch).GetProperty("Now").SetValue(match, Phase.Play);
            var missed = new List<string>();
            foreach (var spot in match.Place.PieceSpots)
            {
                piece.Put(spot + Vector3.up * 0.06f, Quaternion.identity);
                for (var i = 0; i < litter.Length; i++)
                    litter[i].transform.position = piece.transform.position + Quaternion.Euler(0f, i * 26f, 0f) * new Vector3(0f, 0.12f, 0.2f);
                Physics.SyncTransforms();
                for (var turn = 0f; turn < 360f; turn += 90f)
                {
                    var beside = piece.transform.position + Quaternion.Euler(0f, turn, 0f) * Vector3.back * 0.55f + Vector3.up * 0.4f;
                    if (HunterMover.Blocked(piece.transform.position + Vector3.up * 0.4f, beside))
                        continue;
                    mover.At = beside;
                    var look = (piece.transform.position - beside).normalized;
                    player.Ask.Move.Look = look;
                    if (mover.Nearest(look) != piece.Solid || match.Touches(player) != match.Place.Piece)
                        missed.Add($"{spot} from {turn}: {(mover.Nearest(look) is { } near ? near.name : "nothing")}, {match.Touches(player)}");
                }
            }
            foreach (var one in litter)
                UnityEngine.Object.DestroyImmediate(one);
            match.End();
            Assert.IsEmpty(missed, string.Join("\n", missed));
        }

        // Whoever falls into the sea makes for the house, or is eaten; it used to hop along the far edge until the night was over.
        [Test]
        public void NobodySwimsForEver([Values(-14.8f, 0f, 14.8f)] float x)
        {
            var match = new HunterMatch(Go(1), m_Cast, m_World, new HunterMatch.Rules { Mode = HunterMode.NightShift, Alone = true, Night = 5, Clever = 0.5f }, 3);
            while (match.Now != Phase.Play)
                match.Step(k_Step, default);
            var who = match.Players.First(one => one.Prey);
            who.Mover.Put(new Vector3(x, 0.6f, 18.2f), 0f);
            var wet = 0f;
            for (var t = 0f; t < 12f; t += k_Step)
            {
                match.Step(k_Step, default);
                Physics.Simulate(k_Step);
                wet += who.Prey && !who.Life.Dead && who.At.z > match.Place.Water.min.z + 1f ? k_Step : 0f;
            }
            match.End();
            Assert.Less(wet, 9f);
        }

        // Your hand close to the phone and over the middle: it is seen exactly there, and the elbow stays down and out.
        [Test]
        public void YourArmStaysOutOfYourEyes([Values(0, 1)] int side)
        {
            var match = new HunterMatch(Go(0), m_Cast, m_World, new HunterMatch.Rules { Mode = HunterMode.FreePlay, Monkeys = 1 }, 3);
            var mover = match.You.Mover;
            mover.Body.Own = true;
            var real = new HunterMover.Real { Seen = true, At = new Vector3(side == 0 ? 0.15f : -0.15f, -0.05f, 0.2f), Up = Vector3.up, Point = Vector3.forward };
            for (var t = 0f; t < 3f; t += k_Step)
            {
                match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = Vector3.forward, Left = side == 0 ? real : default, Right = side == 1 ? real : default } });
                Physics.Simulate(k_Step);
            }
            var hands = (System.Array)typeof(HunterMover).GetField("m_Hands", k_Any).GetValue(mover);
            var hand = hands.GetValue(side);
            var arms = (System.Array)typeof(HunterBody).GetField("m_Arms", k_Any).GetValue(mover.Body);
            var arm = arms.GetValue(side);
            var elbow = ((HunterSpring)arm.GetType().GetField("Elbow", k_Any).GetValue(arm)).At - mover.Body.EyesAt;
            var at = (Vector3)hand.GetType().GetField("At").GetValue(hand) - mover.Body.EyesAt;
            mover.Body.Own = false;
            match.End();
            var out_ = side == 0 ? -1f : 1f;
            Assert.Less(Vector3.Angle(at, real.At), 6f, $"hand {at:F2}");
            Assert.Greater(at.magnitude, 0.55f * mover.Body.Reach, $"hand {at:F2}");
            Assert.Less(elbow.y, at.y, $"elbow {elbow:F2}, hand {at:F2}");
            Assert.Greater(out_ * elbow.x, -0.05f, $"elbow {elbow:F2}");
        }

        // The camera sees one hand, or none: the other arm isn't there for you, and is again when it holds somebody.
        [Test]
        public void OnlyHandsThatAreSeenAreShown([Values(0, 1)] int side)
        {
            var match = new HunterMatch(Go(0), m_Cast, m_World, new HunterMatch.Rules { Mode = HunterMode.FreePlay, Monkeys = 1 }, 3);
            var (mover, real) = (match.You.Mover, new HunterMover.Real { Seen = true, At = new Vector3(0f, -0.15f, 0.4f), Up = Vector3.up, Point = Vector3.forward });
            bool[] After(HunterMover.Real left, HunterMover.Real right, bool yours = true)
            {
                for (var t = 0f; t < 0.5f; t += k_Step)
                {
                    match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = Vector3.forward, Way = Vector3.forward, Yours = yours, Left = left, Right = right } });
                    Physics.Simulate(k_Step);
                }
                return (bool[])mover.Body.Unseen.Clone();
            }
            CollectionAssert.AreEqual(new[] { true, true }, After(default, default), "none, and running");
            CollectionAssert.AreEqual(new[] { side == 1, side == 0 }, After(side == 0 ? real : default, side == 1 ? real : default));
            CollectionAssert.AreEqual(new[] { false, false }, After(real, real));
            real.Pull = true;
            After(real, real);
            Assert.Greater(mover.Body.Hands[side].At.y, mover.Body.EyesAt.y - 0.8f * mover.Body.Reach, "in view while it pulls");
            CollectionAssert.AreEqual(new[] { false, false }, After(default, default, false), "a controller");
            match.End();
        }

        [Test]
        public void AWellAimedThrowGoesIn([Values(2.5f, 4.5f, 7f, 10f, 13f)] float far)
        {
            var match = Court(HunterSide.Monkey, "Grinner", new Vector3(26.3f, 0f, 15.05f - far), out var place);
            var ring = place.transform.TransformPoint(place.Hoops[0]);
            place.Ball.Put(match.You.At + new Vector3(0.1f, 0f, 0.5f), Quaternion.identity);
            var had = false;
            for (var t = 0f; t < 5f && match.Baskets == 0; t += k_Step)
            {
                had |= match.You.Mover.Thing != null;
                match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = (ring - match.You.Mover.Body.EyesAt).normalized, Grab = t is > 0.1f and < 0.6f, Throw = t > 1f } });
                Physics.Simulate(k_Step);
            }
            Assert.IsTrue(had, "the ball was taken");
            Assert.AreEqual((1, far > 5.4f ? 3 : 2, 0), (match.Baskets, match.Score[0], match.Score[1]));
            match.End();
        }

        [Test]
        public void EveryMonsterCanDunkWhomItCaught([ValueSource(nameof(s_Kinds))] string kind)
        {
            var match = Court(HunterSide.Monster, kind, new Vector3(26.3f, 0f, 7f), out var place);
            var you = match.You;
            var prey = match.Players.First(one => one.Prey && one.Free);
            var ring = place.transform.TransformPoint(place.Hoops[0]);
            prey.Mover.Put(you.At + Vector3.forward * 1f, 180f);
            you.Mover.Seize(prey.Mover);
            // Nobody shakes free in this one.
            prey.Shaken = true;
            var (near, down) = (false, 0f);
            for (var t = 0f; t < 12f && (prey.Busy || prey.Last == 0); t += k_Step)
            {
                near |= match.Dunk(you) == 2;
                match.Step(k_Step, new HunterAsk { Move = new HunterMover.Wish { Look = Vector3.ProjectOnPlane(ring - you.At, Vector3.up).normalized, Way = near ? Vector3.zero : Vector3.forward, Sprint = true, Grab = true, Throw = near } });
                Physics.Simulate(k_Step);
                down = Mathf.Max(down, you.At.y);
            }
            Assert.AreEqual(HunterDeath.Dunked, prey.Last);
            Assert.AreEqual((1, 0, 2), (match.Baskets, match.Score[0], match.Score[1]));
            Assert.Greater(down, 1.6f, "it leapt");
            Assert.AreEqual(1, you.Catches);
            Assert.IsFalse(you.Busy);
            Assert.Less(you.At.y, 2f, "and came down again");
            match.End();
        }

        // Nothing that hangs over a doorway may stand in the one above it.
        [Test]
        public void ARaisedShutterStaysOnItsOwnFloor([ValueSource(nameof(s_All))] int which)
        {
            foreach (var shutter in Go(which).Shutters)
            {
                shutter.Raise();
                Assert.Less(shutter.Curtain.GetComponentInChildren<Renderer>().bounds.max.y, shutter.transform.position.y + 3.6f);
            }
        }

        // Bots against bots, at the three settings: whoever is set against the monsters must have a chance, and so must they.
        // Prints the shares for the record in docs/references/gilla.md.
        [Test]
        public void NeitherSideAlwaysWins([ValueSource(nameof(s_All))] int which)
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
