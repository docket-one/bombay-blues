using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Rules = BombayBlues.Experiences.PulseRules;

namespace CardboardXR.Stereo.Tests
{
    public sealed class FootballTests
    {
        static float TimeTo(ref BallFlight ball, float z)
        {
            var time = 0f;
            for (; ball.Position.z < z && time < 4f; time += BallFlight.Step)
                ball.Advance(BallFlight.Step);
            return time;
        }

        // Two free kicks from 18 m out and 6 m to the side, simulated from wind tunnel data by Carre, Goodwill and
        // Haake: 0.9 s struck through the middle at 26 m/s, 1.4 s curled at 18.5 m/s with 64 rad/s. Aimed as a taker would.
        [TestCase(26f, 0f, 15f, 24f, 0.9f)]
        [TestCase(18.5f, 64f, 28f, -35f, 1.4f)]
        public void FreeKicksTakeAsLongAsPublished(float speed, float spin, float up, float side, float seconds)
        {
            var ball = BallFlight.At(Vector3.up * BallFlight.Radius, Quaternion.Euler(-up, side, 0f) * Vector3.forward * speed, Vector3.up * spin);
            Assert.AreEqual(seconds, TimeTo(ref ball, 18f), 0.09f);
            Assert.That(ball.Position.y, Is.InRange(0.5f, 2.9f));
        }

        [Test]
        public void SpinCurlsTheBallTheWayItTurns()
        {
            float Across(float spin)
            {
                var ball = BallFlight.At(Vector3.up * BallFlight.Radius, new Vector3(0f, 5f, 18f), Vector3.up * spin);
                TimeTo(ref ball, 18f);
                return ball.Position.x;
            }
            Assert.AreEqual(0f, Across(0f), 0.001f);
            Assert.That(Across(64f), Is.InRange(1.5f, 4f));
            Assert.AreEqual(-Across(64f), Across(-64f), 0.001f);
        }

        [Test]
        public void BallNeverGainsEnergyOrSinksAndComesToRest()
        {
            var ball = BallFlight.At(new Vector3(0f, 3f, 0f), new Vector3(4f, 6f, 9f), new Vector3(40f, 20f, -30f));
            float Energy() => 9.81f * ball.Position.y + 0.5f * ball.Velocity.sqrMagnitude + 0.5f * (2f / 3f) * BallFlight.Radius * BallFlight.Radius * ball.Spin.sqrMagnitude;
            var before = Energy();
            for (var t = 0; t < 60 * 30; t++)
            {
                ball.Advance(1f / 60f);
                Assert.GreaterOrEqual(ball.Position.y, BallFlight.Radius - 0.001f);
                Assert.LessOrEqual(Energy(), before + 0.05f);
                before = Energy();
            }
            Assert.Less(ball.Velocity.magnitude, 0.05f);
        }

        [Test]
        public void EveryNatureBeatsOneAndLosesToOne()
        {
            foreach (var mine in new[] { Rules.Nature.Ember, Rules.Nature.Tide, Rules.Nature.Gale })
            {
                int wins = 0, losses = 0;
                foreach (var theirs in new[] { Rules.Nature.Ember, Rules.Nature.Tide, Rules.Nature.Gale })
                {
                    Assert.AreEqual(1f, Rules.Against(mine, theirs) * Rules.Against(theirs, mine), 1e-5f);
                    if (Rules.Against(mine, theirs) > 1f) wins++;
                    if (Rules.Against(mine, theirs) < 1f) losses++;
                }
                Assert.AreEqual((1, 1), (wins, losses));
            }
        }

        [Test]
        public void MeetingsRunFromHeldToThroughWithoutGaps()
        {
            var last = -1;
            var order = new[] { Rules.Meeting.Held, Rules.Meeting.Loose, Rules.Meeting.Struggle, Rules.Meeting.Through };
            var charge = 0f;
            for (var ball = 1f; ball <= Rules.Best; ball++)
            {
                var result = Rules.Meet(ball, Rules.Nature.Tide, 60f, Rules.Nature.Tide);
                var at = System.Array.IndexOf(order, result.Meeting);
                Assert.GreaterOrEqual(at, last);
                last = at;
                Assert.That(result.Speed, Is.InRange(0f, 1f));
                Assert.LessOrEqual(result.Charge, ball);
                if (result.Meeting == Rules.Meeting.Through)
                {
                    Assert.Greater(result.Charge, charge);
                    charge = result.Charge;
                }
            }
            Assert.AreEqual(order.Length - 1, last);
        }

        [Test]
        public void TwoGuardsWearDownAShotOneAloneCouldNotStop()
        {
            var first = Rules.Meet(100f, Rules.Nature.Tide, 60f, Rules.Nature.Tide);
            Assert.AreEqual(Rules.Meeting.Through, first.Meeting);
            Assert.AreNotEqual(Rules.Meeting.Through, Rules.Meet(first.Charge, Rules.Nature.Tide, 60f, Rules.Nature.Tide).Meeting);
        }

        [Test]
        public void ChainsNeverPassTheMostABallCanHold() =>
            Assert.AreEqual(Rules.Best, Rules.Chain(Rules.Chain(Rules.Chain(90f, 90f), 90f), 90f));

        [Test]
        public void EveryMovementLoadsAndKeepsThePlayerUpright()
        {
            var moves = new FootballMoves(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/BombayBlues/Art/Football/football-moves.bytes").bytes);
            Assert.AreEqual(283, moves.Count);
            var body = new FootballMoves.Body(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BombayBlues/Art/Football/Footballer.fbx"), new GameObject("Player").transform).transform.parent);
            foreach (var name in moves.Names)
            {
                for (var part = 0f; part <= 1f; part += 0.25f)
                {
                    body.Pose(moves[name], moves[name].Seconds * part);
                    Assert.That(Mathf.Min(body.LeftFoot.position.y, body.RightFoot.position.y), Is.InRange(-0.02f, 1.3f), name);
                }
                Assert.Greater(moves[name].Seconds, 0f, name);
                Assert.Less(moves[name].TouchAt, moves[name].Seconds, name);
            }
            // A sprinting shot meets the ball in front of the player.
            Assert.Greater(moves["shot/sprint/010_close"].Touch.z, 0.5f);
            body.Pose(moves["movement/idle/000_idlelevel1"], 0f);
            Assert.That(body.Head.position.y, Is.InRange(1.3f, 1.7f));
            Object.DestroyImmediate(body.Head.root.gameObject);
        }

        [Test]
        public void LightStaysTiedAndNeverStretchesAcrossThePitch()
        {
            var light = new PulseLight(1);
            light.Place(0, Vector3.zero);
            for (var t = 0; t < 240; t++)
            {
                light.Strands[0] = new PulseLight.Strand { Anchor = Vector3.forward * (t * 0.13f), Drift = Vector3.back, Length = 1f, Width = 0.1f, Power = 1f, Lift = 26f, Lash = 6f };
                light.Advance(1f / 60f);
            }
            light.Draw();
            var points = light.Mesh.vertices;
            foreach (var point in points)
            {
                Assert.IsFalse(float.IsNaN(point.x + point.y + point.z));
                Assert.Less(Vector3.Distance(point, light.Strands[0].Anchor), 1.6f);
            }
            Assert.Less(points[^1].z, light.Strands[0].Anchor.z - 0.3f, "it should trail behind a runner");
        }

        // A runner at each speed: the feet that carry the weight stay put, and neither sinks into the grass.
        [Test]
        public void FeetStayWhereTheyLand([Values(3f, 5.5f, 7.5f)] float speed)
        {
            var player = new GameObject("Player").transform;
            Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BombayBlues/Art/Football/Footballer.fbx"), player);
            var body = new FootballMoves.Body(player);
            var motion = new FootballMotion(3) { Velocity = Vector3.forward * speed };
            var before = new Vector3[2];
            var held = new int[2];
            float slid = 0f, lowest = 1f, highest = 0f, least = 2f, most = 0f;
            var steps = 0;
            for (var i = 0; i < 480; i++)
            {
                motion.Step(1f / 120f, Vector3.forward * speed, 0f);
                body.Pose(motion, 1f / 120f);
                for (var foot = 0; foot < 2; foot++)
                {
                    var at = (foot == 0 ? body.LeftFoot : body.RightFoot).position;
                    held[foot] = motion.Down[foot] ? held[foot] + 1 : 0;
                    if (i > 120 && held[foot] > 8 && held[foot] < 16)
                    {
                        slid += Vector3.Distance(at, before[foot]);
                        steps++;
                    }
                    before[foot] = at;
                    if (i > 120)
                        (lowest, highest) = (Mathf.Min(lowest, at.y), Mathf.Max(highest, at.y));
                }
                if (i > 120)
                    (least, most) = (Mathf.Min(least, body.Head.position.y), Mathf.Max(most, body.Head.position.y));
            }
            Object.DestroyImmediate(player.gameObject);
            Assert.Greater(steps, 20);
            Assert.Less(slid / steps * 120f, speed * 0.25f, "metres a second a planted foot slides");
            Assert.Greater(lowest, -0.03f);
            Assert.Greater(highest, 0.25f, "the heel comes up behind");
            Assert.That(most - least, Is.InRange(0.02f, 0.20f), "the body rises and falls with each step");
        }

        // A slow phone must not throw the bodies about: at any frame rate a runner stays upright.
        [Test]
        public void RunnersStayUprightAtEveryFrameRate([Values(20f, 30f, 60f, 120f)] float rate)
        {
            var motion = new FootballMotion(3);
            for (var i = 0; i < rate * 6f; i++)
            {
                var t = i / rate;
                motion.Step(1f / rate, Quaternion.Euler(0f, t * 40f, 0f) * Vector3.forward * (t < 1f ? 0f : t < 5f ? 6.5f : 0f), t * 40f);
                Assert.Less(Vector3.Angle(motion.World[0] * Vector3.up, Vector3.up), 45f, $"hips at {t:F2} s");
                Assert.Less(Vector3.Angle(motion.World[1] * Vector3.up, Vector3.up), 60f, $"chest at {t:F2} s");
            }
        }

        // A jump goes up and comes down as gravity says, whatever the move.
        [Test]
        public void TheMonsoonDiveFallsLikeAnythingElse()
        {
            var act = FootballMotion.Monsoon;
            var top = act.Pose[System.Array.IndexOf(act.At, 0f)][(int)FootballMotion.Dof.Rise];
            for (var k = 0; k < act.At.Length; k++)
                if (Mathf.Abs(act.At[k]) < 0.4f)
                    Assert.AreEqual(top - 4.905f * act.At[k] * act.At[k], act.Pose[k][(int)FootballMotion.Dof.Rise], 0.01f);
        }

        [Test]
        public void HairFallsTowardsTheGroundAndTrailsTheHead()
        {
            var hair = new FootballHair(0.3f, 46f);
            void Run(System.Func<float, Vector3> head, Quaternion turn, float seconds)
            {
                for (var t = 0f; t < seconds; t += 1f / 60f)
                    hair.Step(head(t), turn, 0f, t, 1f / 60f);
            }
            Run(_ => Vector3.zero, Quaternion.identity, 2f);
            Assert.Less(hair.Tip.magnitude, 0.01f, "upright and still, it hangs as it was made");
            Run(_ => Vector3.zero, Quaternion.Euler(0f, 0f, 90f), 3f);
            Assert.Less(hair.Tip.y, -0.05f, "lying down, it falls");
            Run(t => Vector3.forward * (7f * t), Quaternion.identity, 1f);
            Assert.Less(hair.Tip.z, -0.05f, "running, it streams behind");
        }

        // Pass, through ball, shot, skill, tackle, slide and Pulse shot can be told apart by the body alone.
        [Test]
        public void EveryActionLooksDifferent()
        {
            var acts = new[] { FootballMotion.Pass, FootballMotion.Through, FootballMotion.Strike, FootballMotion.StepOver, FootballMotion.Roulette, FootballMotion.Tackle, FootballMotion.Slide, FootballMotion.Monsoon, FootballMotion.Header, FootballMotion.Bicycle, FootballMotion.Fouled, FootballMotion.KneeSlide };
            for (var a = 0; a < acts.Length; a++)
                for (var b = a + 1; b < acts.Length; b++)
                {
                    var most = 0f;
                    for (var part = 0f; part <= 1f; part += 0.1f)
                    {
                        var one = acts[a].Pose[Mathf.RoundToInt(part * (acts[a].Pose.Length - 1))];
                        var two = acts[b].Pose[Mathf.RoundToInt(part * (acts[b].Pose.Length - 1))];
                        var sum = 0f;
                        for (var k = 0; k < one.Length; k++)
                            sum += Mathf.Abs(one[k] - two[k]);
                        most = Mathf.Max(most, sum);
                    }
                    Assert.Greater(most, 150f, $"{acts[a].Name} and {acts[b].Name}");
                }
        }

        static KeeperMind.Save Shot(KeeperMind keeper, Vector3 from, Vector3 velocity, out float saidAfter)
        {
            var self = keeper.Place(from);
            var ball = BallFlight.At(from, velocity);
            for (var t = 0f; ball.Position.z < self.z; t += 1f / 120f)
            {
                ball.Advance(1f / 120f);
                var save = keeper.Read(ball, self, 1f / 120f);
                saidAfter = t;
                if (save != KeeperMind.Save.None)
                    return save;
            }
            saidAfter = -1f;
            return KeeperMind.Save.None;
        }

        [Test]
        public void KeeperReadsTheBallAndCanBeBeaten()
        {
            Assert.AreEqual(KeeperMind.Save.Catch, Shot(new KeeperMind(0.5f, 30f), new Vector3(0f, 0.11f, 12f), new Vector3(0f, 3.5f, 22f), out var after));
            Assert.GreaterOrEqual(after, 0.19f, "nobody reacts at once");
            // It faces the other way, so our left is its right.
            Assert.AreEqual(KeeperMind.Save.DiveRight, Shot(new KeeperMind(0.5f, 30f), new Vector3(0f, 0.11f, 10f), new Vector3(-2.3f, 4f, 22f), out _));
            Assert.AreEqual(KeeperMind.Save.DiveLeft, Shot(new KeeperMind(0.5f, 30f), new Vector3(0f, 0.11f, 10f), new Vector3(2.3f, 4f, 22f), out _));
            Assert.AreEqual(KeeperMind.Save.None, Shot(new KeeperMind(0.5f, 30f), new Vector3(0f, 0.11f, 10f), new Vector3(8f, 4f, 22f), out _), "wide: leave it");
            var close = Shot(new KeeperMind(0f, 30f), new Vector3(-5f, 0.11f, 23f), new Vector3(20f, 4f, 20f), out _);
            Assert.That(close, Is.EqualTo(KeeperMind.Save.Beaten).Or.EqualTo(KeeperMind.Save.None), "hard and close beats a slow keeper");
        }

        [Test]
        public void KeeperNarrowsTheAngle()
        {
            var keeper = new KeeperMind(0.5f, 30f);
            Vector3 far = keeper.Place(new Vector3(0f, 0f, 0f)), near = keeper.Place(new Vector3(0f, 0f, 21f)), wide = keeper.Place(new Vector3(10f, 0f, 20f));
            Assert.Less(near.z, far.z, "out towards a close ball");
            Assert.Greater(wide.x, 0.5f, "across towards a wide one");
            Assert.LessOrEqual(wide.z, 29.61f);
        }
    }
}
