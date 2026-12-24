using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Tests
{
    public class HunterVoiceTests
    {
        // A voice: a buzz at the speaker's pitch, shaped by the two resonances that make a vowel.
        static float[] Say(float seconds, float pitch, float first, float second, float loud)
        {
            var sound = new float[(int)(seconds * HunterVoice.Rate)];
            float most = 0f;
            for (var k = 1; k * pitch < 7000f; k++)
            {
                float f = k * pitch, a = 1f / (1f + Mathf.Pow((f - first) / 90f, 2f)) + 0.35f / (1f + Mathf.Pow((f - second) / 130f, 2f));
                for (var i = 0; i < sound.Length; i++)
                    sound[i] += a * Mathf.Sin(2f * Mathf.PI * f * i / HunterVoice.Rate);
            }
            foreach (var s in sound) most = Mathf.Max(most, Mathf.Abs(s));
            for (var i = 0; i < sound.Length; i++) sound[i] *= loud / most;
            return sound;
        }

        static float[] Noise(float seconds, float loud)
        {
            var random = new System.Random(3);
            var sound = new float[(int)(seconds * HunterVoice.Rate)];
            for (var i = 0; i < sound.Length; i++) sound[i] = ((float)random.NextDouble() * 2f - 1f) * loud;
            return sound;
        }

        static HunterVoice.Mouth After(params float[][] sounds)
        {
            var voice = new HunterVoice();
            foreach (var sound in sounds) voice.Hear(sound, 0, sound.Length);
            return voice.Now;
        }

        static readonly float[] Aa = Say(0.6f, 125f, 750f, 1200f, 0.3f);

        [Test]
        public void AaOpensTheMouth()
        {
            var mouth = After(Aa);
            Assert.Greater(mouth.Open, 0.7f);
            Assert.Greater(mouth.Loud, 0.4f);
            Assert.Less(mouth.Scream, 0.2f);
        }

        [Test]
        public void EeIsWideAndOoIsRound()
        {
            var ee = After(Say(0.6f, 125f, 290f, 2300f, 0.3f));
            var oo = After(Say(0.6f, 125f, 310f, 700f, 0.3f));
            Assert.Greater(ee.Wide, ee.Round);
            Assert.Greater(oo.Round, oo.Wide);
            Assert.Less(oo.Open, 0.5f);
        }

        [Test]
        public void SilenceAndSteadyNoiseKeepItShut()
        {
            Assert.AreEqual(0f, After(new float[8000]).Loud);
            Assert.AreEqual(0f, After(Noise(1f, 0.005f)).Loud);
        }

        [Test]
        public void OnlyAScreamScreams()
        {
            Assert.Greater(After(Aa, Aa, Say(0.5f, 560f, 1200f, 2200f, 0.95f)).Scream, 0.9f);
            // Loud but short: a cough or a bang.
            Assert.Less(After(Aa, Say(0.05f, 560f, 1200f, 2200f, 0.95f)).Scream, 0.5f);
        }

        // What the ear takes for the pitch: how often the sound repeats.
        static float PitchOf(float[] sound)
        {
            int from = sound.Length / 2, best = 0;
            var most = float.MinValue;
            for (var lag = 24; lag < 260; lag++)
            {
                float dot = 0f, a = 0f, b = 0f;
                for (var i = 0; i < 1600; i++)
                    (dot, a, b) = (dot + sound[from + i] * sound[from + i + lag], a + sound[from + i] * sound[from + i], b + sound[from + i + lag] * sound[from + i + lag]);
                // Two waves match as well as one: the shorter wins.
                var match = dot / Mathf.Sqrt(a * b + 1e-9f) - lag * 0.0004f;
                if (match > most) (most, best) = (match, lag);
            }
            return (float)HunterVoice.Rate / best;
        }

        [TestCase(100f), TestCase(125f), TestCase(170f), TestCase(220f)]
        public void EveryPlayerSoundsLikeAChild(float pitch)
        {
            var sound = Say(2.5f, pitch, 700f, 1200f, 0.4f);
            new HunterVoiceChanger(false).Change(sound, 0, sound.Length);
            Assert.That(PitchOf(sound), Is.InRange(240f, 350f));
        }

        [Test]
        public void AMonsterSoundsDeepAndNeitherIsSilentOrBroken()
        {
            var sound = Say(2.5f, 130f, 700f, 1200f, 0.4f);
            new HunterVoiceChanger(true).Change(sound, 0, sound.Length);
            Assert.Less(PitchOf(sound), 100f);
            var scream = Say(1f, 560f, 1200f, 2200f, 0.95f);
            new HunterVoiceChanger(false).Change(scream, 0, scream.Length);
            float power = 0f;
            foreach (var s in scream)
            {
                Assert.LessOrEqual(Mathf.Abs(s), 1.6f);
                power += s * s;
            }
            Assert.Greater(Mathf.Sqrt(power / scream.Length), 0.05f);
        }

        [Test]
        public void AFaceScreamsAndCalmsDown()
        {
            var face = new HunterFace(1) { Mouth = new HunterVoice.Mouth { Loud = 1f, Open = 1f, Scream = 1f } };
            for (var i = 0; i < 60; i++) face.Step(1f / 60f);
            Assert.Greater(face[HunterFace.Part.Jaw], 1f);
            Assert.Greater(face[HunterFace.Part.Bulge], 1.4f);
            face.Mouth = default;
            for (var i = 0; i < 90; i++) face.Step(1f / 60f);
            Assert.Less(face[HunterFace.Part.Jaw], 0.1f);
        }
    }
}
