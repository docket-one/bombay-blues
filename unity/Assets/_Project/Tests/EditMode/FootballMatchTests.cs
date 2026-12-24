using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;
using Happening = BombayBlues.Experiences.FootballMatch.Event;

namespace CardboardXR.Stereo.Tests
{
    // Whole matches, played out by the computer.
    public sealed class FootballMatchTests
    {
        static (FootballMatch match, Dictionary<Happening, int> seen, float seconds) Whole(int seed, float skill, bool offsides = false)
        {
            var match = new FootballMatch(seed, skill, 180f, offsides);
            var seen = new Dictionary<Happening, int>();
            match.Happened += (what, _, _) => seen[what] = seen.GetValueOrDefault(what) + 1;
            var time = 0f;
            while (match.Now != FootballMatch.Phase.FullTime && time < 1500f)
            {
                match.Advance(1f / 30f, new FootballMatch.Controls { Auto = true });
                time += 1f / 30f;
                if (match.Now == FootballMatch.Phase.HalfTime)
                    match.SecondHalf();
                foreach (var man in match.Men)
                    Assert.IsFalse(float.IsNaN(man.At.x) || man.At.magnitude > 45f, $"{man.Index} at {man.At}, {time} s");
                Assert.IsFalse(float.IsNaN(match.Ball.Position.x) || match.Ball.Position.magnitude > 80f, $"ball at {match.Ball.Position}, {time} s, {match.Now}");
            }
            return (match, seen, time);
        }

        [Test]
        public void MatchesArePlayedToTheEndAndLookLikeFootball()
        {
            var all = new Dictionary<Happening, int>();
            float goals = 0f, shots = 0f, passes = 0f, fouls = 0f, tackles = 0f, saves = 0f, length = 0f;
            const int count = 6;
            // They share nothing, so they are played side by side.
            var played = new (FootballMatch, Dictionary<Happening, int>, float)[count];
            Parallel.For(0, count, seed => played[seed] = Whole(seed, 0.5f, seed % 2 == 1));
            for (var seed = 0; seed < count; seed++)
            {
                var (match, seen, seconds) = played[seed];
                Assert.AreEqual(FootballMatch.Phase.FullTime, match.Now, "it ends");
                foreach (var (what, times) in seen)
                    all[what] = all.GetValueOrDefault(what) + times;
                goals += match.HomeGoals + match.AwayGoals;
                shots += match.Shots.Sum();
                passes += match.Passes.Sum();
                fouls += match.FoulsBy.Sum();
                tackles += match.Tackles.Sum();
                saves += match.Saves.Sum();
                length += seconds;
                Debug.Log($"[GFC] seed {seed}: {match.HomeGoals}-{match.AwayGoals}, shots {string.Join("-", match.Shots)}, saves {string.Join("-", match.Saves)}, passes {string.Join("-", match.Passes)}, tackles {string.Join("-", match.Tackles)}, fouls {string.Join("-", match.FoulsBy)}, held {match.Held[0]:0}-{match.Held[1]:0} s, {seconds:0} s in all");
            }
            Debug.Log("[GFC] " + string.Join(", ", all.OrderBy(e => e.Key).Select(e => $"{e.Key} {e.Value}")));
            Assert.That(goals / count, Is.InRange(1.5f, 9f), "goals a match");
            Assert.That(shots / count, Is.InRange(8f, 45f), "shots a match");
            Assert.Greater(passes / count, 25f, "passes a match");
            Assert.That(fouls / count, Is.InRange(0.3f, 8f), "fouls a match");
            Assert.Greater(tackles / count, 5f);
            Assert.Greater(saves / count, 2f);
            Assert.Less(length / count, 720f, "seconds in all");
            foreach (var need in new[] { Happening.Corner, Happening.GoalKick, Happening.FreeKick, Happening.Header, Happening.Wall, Happening.Pulse, Happening.Meet, Happening.Skill })
                Assert.Greater(all.GetValueOrDefault(need), 0, $"{need} happens");
        }

        [Test]
        public void BetterRivalsWinMore()
        {
            var ahead = new int[12];
            Parallel.For(0, ahead.Length, i =>
            {
                var (match, _, _) = Whole(20 + i / 2, i % 2);
                ahead[i] = match.HomeGoals - match.AwayGoals;
            });
            int easy = ahead.Where((_, i) => i % 2 == 0).Sum(), hard = ahead.Where((_, i) => i % 2 == 1).Sum();
            Debug.Log($"[GFC] against the easiest {easy:+0;-0}, against the hardest {hard:+0;-0}, over 6 each");
            Assert.Greater(easy, hard);
        }
    }
}
