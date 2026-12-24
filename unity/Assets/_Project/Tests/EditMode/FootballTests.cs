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
    }
}
