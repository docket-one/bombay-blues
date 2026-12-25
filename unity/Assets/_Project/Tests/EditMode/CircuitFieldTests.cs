using System;
using System.Linq;
using System.Threading.Tasks;
using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // Twenty-one cars, nine circuits, pit stops: whole races, without pictures.
    public class CircuitFieldTests
    {
        const float k_Frame = 1f / 60f;

        sealed class Race
        {
            public CircuitCar[] Cars;
            public CircuitPilot[] Pilots;
            public CircuitTimes Times;
            public CircuitPits Pits;
            public float Time, Hardest;
            public int Early, Sped;
            public bool Stubborn;           // yours never stops
            public readonly System.Collections.Generic.List<int> Skipped = new();
            readonly int Laps;

            public Race(CircuitLine line, int laps, float wet)
            {
                const int many = 21;
                Laps = laps;
                (Cars, Pilots) = (new CircuitCar[many], new CircuitPilot[many]);
                for (var i = 0; i < many; i++)
                {
                    Pilots[i] = i == 0 ? new CircuitPilot(line, wet) : new CircuitPilot(Pilots[0]);
                    Pilots[i].Beside = 0.25f * (i * 3 % 5 - 2);
                    // As CircuitGame.Line has them; yours like one in the middle.
                    Pilots[i].Learn(i == 0 ? 0.81f : Mathf.Lerp(0.88f, 0.74f, (i - 1f) / 19f) + 0.006f * (i * 7 % 5 - 2));
                    Pilots[i].Box = CircuitPits.BoxOf(i);
                    Cars[i] = new CircuitCar(line) { Wet = wet };
                    Cars[i].Fresh(wet > 0f ? CircuitTyre.Rain : i % 2 == 0 ? CircuitTyre.Hard : CircuitTyre.Soft, laps < 5 ? 30f : 32f);
                    Cars[i].Put(line.Length - 8f * i - 4.2f, i % 2 == 0 ? 3.1f : -3.1f, 0f);
                }
                Times = new CircuitTimes(Cars, line.Length, laps);
                Pits = new CircuitPits(line, Cars, Pilots, Times, laps, wet) { Sped = _ => Sped++, Skipped = Skipped.Add };
            }

            public void Go(float until)
            {
                for (; Time < until && !Enumerable.Range(0, Cars.Length).All(i => Times.Home[i] > 0f || Cars[i].Out); Time += k_Frame)
                {
                    for (var i = 0; i < Cars.Length; i++)
                        if (!Cars[i].Gone)
                        {
                            // Nobody plans the first car's stop: that one is yours. Asked for well before the way in, not beside its wall.
                            if (Stubborn)
                                Cars[0].Fuel = Mathf.Max(Cars[0].Fuel, 20f);
                            Pilots[0].Pit |= !Stubborn && Times.Lap[0] == (Laps < 5 ? 1 : 2) && Pits.Stops[0].Made == 0 && Cars[0].Round is > 1000f and < 2000f;
                            Pilots[i].Mind(Cars[i], Cars, k_Frame);
                            Pilots[i].Drive(Cars[i]);
                        }
                    foreach (var car in Cars)
                        if (!car.Gone)
                            car.Move(k_Frame);
                    for (var i = 0; i < Cars.Length; i++)
                        for (var j = i + 1; j < Cars.Length; j++)
                            if (!Cars[i].Gone && !Cars[j].Gone && CircuitCar.Meet(Cars[i], Cars[j]) is var hard && hard > 0f)
                            {
                                Hardest = Mathf.Max(Hardest, hard);
                                Early += Time < 25f && hard > 4f ? 1 : 0;
                            }
                    Times.Follow(Cars, Time);
                    Pits.Move(k_Frame);
                }
            }
        }

        [Test]
        public void TheNineCircuitsCloseAndHaveRoomForPits()
        {
            Assert.AreEqual(9, CircuitPlace.All.Length);
            Assert.AreEqual(9, CircuitPlace.All.Select(p => p.Id).Distinct().Count());
            foreach (var place in CircuitPlace.All)
            {
                var line = place.Line;
                Assert.That(line.Length, Is.InRange(2500f, 7500f), place.Name);
                for (var s = 0f; s < line.Length; s += 2f)
                    Assert.Less((line.Middle(s + 2f) - line.Middle(s)).magnitude, 2.4f, $"{place.Name} at {s}");
                for (var b = 0; b < CircuitLine.PitBoxes; b++)
                    Assert.IsTrue(line.Parted(line.Box(b)), $"{place.Name} box {b}");
            }
        }

        // Every circuit at once, one to a core: half an hour of racing.
        static readonly Lazy<(Race[] starts, Race full)> s_Races = new(() =>
        {
            var lines = CircuitPlace.All.Select(p => p.Line).ToArray();
            var races = new Race[lines.Length + 1];
            Parallel.For(0, races.Length, i =>
            {
                races[i] = i == 9 ? new Race(lines[0], CircuitPlace.All[0].Laps, 0f) : new Race(lines[i], 3, i % 3 == 2 ? 1f : 0f);
                races[i].Go(i == 9 ? 700f : 170f);
            });
            return (races.Take(9).ToArray(), races[9]);
        });

        [Test]
        public void TwentyOneStartWithoutAPileUpAndGetRound([NUnit.Framework.Range(0, 8)] int which)
        {
            var race = s_Races.Value.starts[which];
            Assert.AreEqual(0, race.Early, "hard hits in the first 25 s");
            Assert.LessOrEqual(race.Cars.Count(c => c.Out), 2);
            Assert.GreaterOrEqual(race.Times.Lap.Count(l => l >= 1), 19);
        }

        [Test]
        public void AFullRaceNeedsAStopAndEveryoneMakesOne()
        {
            var race = s_Races.Value.full;
            var lost = string.Join("; ", Enumerable.Range(0, 21).Where(i => race.Times.Home[i] <= 0f).Select(i => $"{i} at {race.Cars[i].Round:F0} m, lap {race.Times.Lap[i]}, lost {race.Cars[i].Lost}, fire {race.Cars[i].Fire:F1}, fuel {race.Cars[i].Fuel:F0}, rubber {race.Cars[i].Rubber:F1}"));
            Assert.GreaterOrEqual(race.Times.Home.Count(h => h > 0f), 18, lost);
            var stopped = Enumerable.Range(0, 21).Count(i => race.Pits.Stops[i].Made > 0);
            Assert.GreaterOrEqual(stopped, 18);
            Assert.LessOrEqual(race.Sped, 1, "they keep to the pits' speed limit");
        }

        // "they are not forced to pit": in the short race the founder plays, nobody ever did.
        [Test]
        public void InAShortRaceEveryRivalStopsAndWhoeverDoesNotPays()
        {
            var race = new Race(CircuitPlace.All[6].Line, 3, 0f) { Stubborn = true };
            race.Go(330f);
            Assert.GreaterOrEqual(Enumerable.Range(1, 20).Count(i => race.Pits.Stops[i].Made > 0), 19);
            Assert.LessOrEqual(Enumerable.Range(1, 20).Count(i => race.Pits.Stops[i].Made > 1), 3, "and not twice for nothing");
            Assert.Greater(race.Times.Home[0], 0f);
            CollectionAssert.AreEqual(new[] { 0 }, race.Skipped);
        }

        [Test]
        public void ACarParkedInTheRoadStopsNobody()
        {
            var line = CircuitPlace.All[0].Line;
            var race = new Race(line, 3, 0f);
            race.Go(3f);
            // Yours, dead in the middle of the road; and one stopped a length behind it, with no run-up to steer.
            race.Cars[0].Put(1600f, 0f, 0f);
            race.Cars[0].Retire();
            race.Cars[1].Put(1592f, 0f, 0f);
            race.Go(130f);
            Assert.AreEqual(0, race.Times.Lap[0]);
            Assert.GreaterOrEqual(race.Times.Lap.Count(l => l >= 1), 19, string.Join(" ", race.Cars.Select(c => $"{c.Round:F0}")));
            Assert.GreaterOrEqual(race.Times.Lap[1], 1, "the one behind it got round");
        }

        [Test]
        public void TheCrewChangesTyresFillsTheTankAndMends()
        {
            var line = CircuitPlace.All[0].Line;
            var race = new Race(line, 7, 0f);
            race.Go(2f);
            var (car, pilot) = (race.Cars[0], race.Pilots[0]);
            foreach (var other in race.Cars.Skip(1))
                other.Gone = true;
            car.Fresh(CircuitTyre.Hard, 9f);
            (car.FrontWing, car.Wheels[2].Wear) = (0.3f, 0.8f);
            car.Put(line.PitIn - 150f, 0f, 40f);
            pilot.Pit = true;
            var stood = 0f;
            for (var t = 0f; t < 60f && race.Pits.Stops[0].Made == 0; t += k_Frame)
            {
                race.Go(race.Time + k_Frame);
                stood += race.Pits.Yours ? k_Frame : 0f;
            }
            Assert.AreEqual(1, race.Pits.Stops[0].Made);
            Assert.AreEqual(CircuitTyre.Soft, car.Tyre);
            Assert.Greater(car.Fuel, 25f);
            Assert.AreEqual(1f, car.FrontWing);
            Assert.Greater(car.Rubber, 0.95f);
            Assert.That(stood, Is.InRange(2.5f, 14f));
        }
    }
}
