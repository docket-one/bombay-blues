using UnityEngine;

namespace BombayBlues.Calm
{
    /// <summary>
    /// The breath cues, synthesised in code (design.md 9): a soft sine swell that glides up a fifth on
    /// the inhale and down a fifth on the exhale. No cue on holds. Quiet (about −18 dB) under the place's sound.
    /// </summary>
    public static class BreathTones
    {
        public const int SampleRate = 44100;
        public const float Seconds = 1.6f;
        public const float Gain = 0.125f; // about −18 dB
        // A warm low register: A3 up to E4 on the inhale, and back down on the exhale.
        public const float Low = 220f, High = 329.63f;

        /// <summary>Samples of one swell: a sine gliding from one pitch to another under a raised-cosine envelope.</summary>
        public static float[] Swell(float fromHz, float toHz, float seconds = Seconds, float gain = Gain, int sampleRate = SampleRate)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds * sampleRate));
            var data = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                // Glide eased so the pitch settles; envelope rises over the first third and fades out slowly.
                float glide = 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI);
                float hz = Mathf.Lerp(fromHz, toHz, glide);
                phase += 2 * System.Math.PI * hz / sampleRate;
                float env = t < 0.33f ? 0.5f - 0.5f * Mathf.Cos(t / 0.33f * Mathf.PI) : 0.5f + 0.5f * Mathf.Cos((t - 0.33f) / 0.67f * Mathf.PI);
                // A quiet octave above for warmth.
                float s = (float)(System.Math.Sin(phase) + 0.18 * System.Math.Sin(2 * phase)) / 1.18f;
                data[i] = s * env * gain;
            }
            return data;
        }

        public static AudioClip Clip(string name, float fromHz, float toHz)
        {
            var samples = Swell(fromHz, toHz);
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip Inhale() => Clip("Calm inhale", Low, High);
        public static AudioClip Exhale() => Clip("Calm exhale", High, Low);
    }
}
