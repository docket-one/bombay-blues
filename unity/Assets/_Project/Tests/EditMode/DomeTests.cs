using System;
using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class DomeTests
    {
        [Test]
        public void EverySeatSeesTheWholeScreenInFrontAndOverhead()
        {
            for (var seat = 0; seat < DomeHall.SeatNames.Length; seat++)
            {
                var eye = DomeHall.Eye(seat);
                Assert.Less((eye - DomeHall.Centre).magnitude, DomeHall.Radius - 3f);
                // Nobody in a row further forward reaches the line from your eye to the screen's lower edge.
                var edge = DomeHall.OnScreen(0f, DomeHall.Edge(0f) + 6f);
                foreach (var (_, _, at, round) in DomeHall.Seats())
                {
                    if (Mathf.Abs(at.x) > 0.7f || at.z <= eye.z + 0.3f)
                        continue;
                    var line = Mathf.Lerp(eye.y, edge.y, Mathf.InverseLerp(eye.z, edge.z, at.z));
                    Assert.Less(at.y + 1.30f, line + 0.25f, $"seat {seat}, head at {at}");
                }
            }
        }

        [Test]
        public void SeatsStayInsideTheHallAndNumberThousands()
        {
            var count = 0;
            foreach (var (_, _, at, _) in DomeHall.Seats())
            {
                count++;
                Assert.IsTrue(DomeHall.Fits(at));
            }
            Assert.That(count, Is.InRange(2500, 7000));
        }

        [Test]
        public void ARayMeetsTheScreenOnItsSurface()
        {
            var hit = DomeHall.Hit(DomeHall.Eye(2), new Vector3(0.3f, 0.8f, 0.2f));
            Assert.AreEqual(DomeHall.Radius, (hit - DomeHall.Centre).magnitude, 0.01f);
        }

        [TestCase("holiday", 1920, 1080, DomeVideo.Layout.Fill, 1f)]
        [TestCase("Reef 360", 3840, 1920, DomeVideo.Layout.Full, 1f)]
        [TestCase("dive", 5760, 2880, DomeVideo.Layout.Full, 1f)]
        [TestCase("concert_VR180", 5760, 2880, DomeVideo.Layout.Half, 0.5f)]
        [TestCase("film 3D SBS", 3840, 1080, DomeVideo.Layout.Fill, 0.5f)]
        [TestCase("portrait", 1080, 1920, DomeVideo.Layout.Fill, 1f)]
        // Not every number is a shape.
        [TestCase("IMG_20360180", 1920, 1080, DomeVideo.Layout.Fill, 1f)]
        public void AFilmsShapeIsWorkedOut(string name, int wide, int high, DomeVideo.Layout layout, float part)
        {
            var guess = DomeVideo.Guess(name, wide, high);
            Assert.AreEqual(layout, guess.layout);
            Assert.AreEqual(part, guess.part.width, 0.001f);
        }

        [TestCase(16f / 9f)]
        [TestCase(2.39f)]
        [TestCase(4f / 3f)]
        [TestCase(9f / 16f)]
        public void AFlatFilmKeepsItsShapeAndSitsAboveTheStage(float aspect)
        {
            foreach (var layout in new[] { DomeVideo.Layout.Fill, DomeVideo.Layout.Screen })
            {
                var fit = DomeVideo.For(layout, aspect);
                Assert.AreEqual(aspect, fit.HalfWide / fit.HalfHigh, 0.01f);
                Assert.GreaterOrEqual(fit.Up - fit.HalfHigh, -5f, "its foot is hidden by the hall");
                Assert.LessOrEqual(fit.Up + fit.HalfHigh, 80f);
            }
        }

        static Color32[] Picture(int bars, int sides, byte bright)
        {
            var picture = new Color32[64 * 64];
            for (var y = 0; y < 64; y++)
                for (var x = 0; x < 64; x++)
                    if (y >= bars && y < 64 - bars && x >= sides && x < 64 - sides)
                        picture[y * 64 + x] = new Color32(bright, bright, bright, 255);
            return picture;
        }

        [Test]
        public void BlackBarsAreCutButDarkScenesAreNot()
        {
            var bars = new DomeVideo.Bars(64, 64);
            bars.Look(new Color32[64 * 64]);
            Assert.AreEqual(1f, bars.Picture().height, "black so far: nothing is known");
            // A night scene lit only in the middle, then a bright one: the bars are what never lit up.
            bars.Look(Picture(20, 20, 200));
            bars.Look(Picture(8, 0, 120));
            var part = bars.Picture();
            Assert.AreEqual(1f - 16f / 64f, part.height, 0.001f);
            Assert.AreEqual(1f, part.width, 0.001f);
        }

        // ---- Sound ----

        const int k_Rate = 48000;

        static float[] Heard(Func<int, Vector2> sound, float seconds, float turn = 0f, int seat = 1)
        {
            var hall = new DomeAcoustics(k_Rate) { Turn = turn * Mathf.Deg2Rad, Seat = seat };
            var all = new float[(int)(seconds * k_Rate) * 2];
            var block = new float[1024];
            for (var from = 0; from + block.Length <= all.Length; from += block.Length)
            {
                for (var i = 0; i < block.Length; i += 2)
                    (block[i], block[i + 1]) = (sound((from + i) / 2).x, sound((from + i) / 2).y);
                hall.Process(block, 2);
                Array.Copy(block, 0, all, from, block.Length);
            }
            return all;
        }

        static float Rms(float[] data, int ear, float from, float to)
        {
            double sum = 0;
            int a = (int)(from * k_Rate), b = (int)(to * k_Rate);
            for (var i = a; i < b; i++)
                sum += data[i * 2 + ear] * data[i * 2 + ear];
            return Mathf.Sqrt((float)(sum / (b - a)));
        }

        static Vector2 Tone(int i, float hertz, float left, float right) => new Vector2(left, right) * (0.2f * Mathf.Sin(2f * Mathf.PI * hertz * i / k_Rate));

        [Test]
        public void TheStageStaysPutWhenYouTurnYourHead()
        {
            // Facing it, both ears alike. Turned right, the stage is on your left.
            // Hiss, not a note: a held note sits differently in each ear in any real hall.
            var random = new System.Random(4);
            var hiss = new float[k_Rate * 2];
            for (var i = 0; i < hiss.Length; i++)
                hiss[i] = (float)random.NextDouble() * 0.3f - 0.15f;
            var ahead = Heard(i => Vector2.one * hiss[i], 1.5f);
            Assert.AreEqual(1f, Rms(ahead, 0, 1f, 1.4f) / Rms(ahead, 1, 1f, 1.4f), 0.06f);
            var turned = Heard(i => Vector2.one * hiss[i], 1.5f, 90f);
            Assert.Greater(Rms(turned, 0, 1f, 1.4f), Rms(turned, 1, 1f, 1.4f) * 1.5f);
        }

        [Test]
        public void TheHallAnswersThenFallsSilent()
        {
            var clap = Heard(i => i < 480 ? Tone(i, 700f, 3f, 3f) : Vector2.zero, 4f, seat: 2);
            var early = Rms(clap, 0, 0.12f, 0.3f);
            Assert.Greater(early, 0.0005f, "no tail");
            Assert.Less(Rms(clap, 0, 2.2f, 2.8f), early * 0.03f, "the tail rings on");
            Assert.Less(Rms(clap, 0, 3.5f, 3.9f), 0.0001f);
        }

        [Test]
        public void TheTailGrowsWithDistanceAndBassIsDeep()
        {
            float Tail(int seat) => Rms(Heard(i => i < 480 ? Tone(i, 700f, 3f, 3f) : Vector2.zero, 1f, seat: seat), 0, 0.12f, 0.4f);
            Assert.Greater(Tail(2), Tail(0) * 1.6f);
            var bass = Heard(i => Tone(i, 40f, 1f, 1f), 2f);
            var voice = Heard(i => Tone(i, 1000f, 1f, 1f), 2f);
            Assert.Greater(Rms(bass, 0, 1f, 1.9f), Rms(voice, 0, 1f, 1.9f) * 1.15f);
        }

        [Test]
        public void NothingGoesOverFullHoweverLoudTheFilm()
        {
            foreach (var hertz in new[] { 40f, 55f, 300f, 2000f })
                foreach (var sample in Heard(i => Tone(i, hertz, 5f, 5f), 1f))
                    Assert.LessOrEqual(Mathf.Abs(sample), 0.985f);
        }

        // What the phone's own renderer is given for YouTube and other apps.
        [Test]
        public void HallPacksForTheSharedAppView()
        {
            var mesh = new UnityEngine.Mesh { vertices = new[] { Vector3.zero, Vector3.right, Vector3.up }, triangles = new[] { 0, 1, 2 } };
            var packed = LiveHall.Pack(LiveHall.Dome, new float[7], 1, writer =>
                LiveHall.Part(writer, mesh, Vector3.forward, 0, 0f, Color.white, null, new[] { new Vector2(3f, 0.5f) }));
            // Kind, header and part count, then the part's own header, three corners of 36 bytes and three indices.
            Assert.AreEqual(4 + 28 + 4 + 16 + 4 + 3 * 36 + 4 + 12, packed.Length);
            Assert.AreEqual(new byte[] { 0x31, 0x4D, 0x4F, 0x44 }, new[] { packed[0], packed[1], packed[2], packed[3] });
            Assert.AreEqual(1f, System.BitConverter.ToSingle(packed, 4 + 28 + 4 + 16 + 4 + 8));
            UnityEngine.Object.DestroyImmediate(mesh);
        }
    }
}
