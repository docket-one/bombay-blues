using System.Collections.Concurrent;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // The race's sound, made as it plays: four motors that never quite agree, wind that rises with speed,
    // and short tones for gates, boost, stunts and hits.
    [RequireComponent(typeof(AudioSource))]
    public sealed class DroneSound : MonoBehaviour
    {
        struct Tone { public float From, To, Seconds, Level, Noise; }

        readonly ConcurrentQueue<Tone> m_New = new();
        readonly Tone[] m_Tones = new Tone[6];
        readonly float[] m_Ages = new float[6], m_Angles = new float[6];
        readonly float[] m_Motors = new float[4];
        volatile float m_Motor, m_Wind, m_Gain;
        float m_MotorNow = 90f, m_WindNow, m_GainNow, m_Low, m_Band, m_Buzz, m_Rate;
        uint m_Seed = 77123u;

        void Awake()
        {
            m_Rate = AudioSettings.outputSampleRate;
            var source = GetComponent<AudioSource>();
            source.clip = null;
            source.loop = true;
            source.spatialBlend = 0f;
            source.Play();
        }

        // effort 0..1; speed in m/s; gain 0 silences everything.
        public void Fly(float effort, float speed, float gain)
        {
            m_Motor = Mathf.Lerp(105f, 235f, effort);
            m_Wind = Mathf.Clamp01(speed / 50f);
            m_Gain = gain;
        }

        public void Play(float from, float to, float seconds, float level, float noise = 0f) =>
            m_New.Enqueue(new Tone { From = from, To = to, Seconds = seconds, Level = level, Noise = noise });

        float Noise()
        {
            m_Seed ^= m_Seed << 13;
            m_Seed ^= m_Seed >> 17;
            m_Seed ^= m_Seed << 5;
            return m_Seed / 2147483648f - 1f;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (m_Rate <= 0f)
                return;
            while (m_New.TryDequeue(out var tone))
            {
                var slot = 0;
                for (var i = 1; i < m_Tones.Length; i++)
                    if (m_Ages[i] - m_Tones[i].Seconds > m_Ages[slot] - m_Tones[slot].Seconds)
                        slot = i;
                m_Tones[slot] = tone;
                m_Ages[slot] = m_Angles[slot] = 0f;
            }
            var dt = 1f / m_Rate;
            for (var s = 0; s < data.Length; s += channels)
            {
                m_MotorNow += (m_Motor - m_MotorNow) * 0.0004f;
                m_WindNow += (m_Wind - m_WindNow) * 0.0002f;
                m_GainNow += (m_Gain - m_GainNow) * 0.001f;
                float buzz = 0f, side = 0f;
                for (var i = 0; i < 4; i++)
                {
                    m_Motors[i] += m_MotorNow * (1f + (i - 1.5f) * 0.013f) * dt;
                    if (m_Motors[i] >= 1f)
                        m_Motors[i] -= 1f;
                    var saw = m_Motors[i] * 2f - 1f;
                    buzz += saw;
                    side += (i % 2 == 0 ? saw : -saw);
                }
                m_Buzz += (buzz - m_Buzz) * 0.16f;
                var hiss = Noise();
                m_Low += (hiss - m_Low) * (0.02f + 0.13f * m_WindNow);
                m_Band += (m_Low - m_Band) * 0.012f;
                var bed = m_Buzz * 0.050f + (m_Low - m_Band) * m_WindNow * m_WindNow * 1.15f;
                var tones = 0f;
                for (var i = 0; i < m_Tones.Length; i++)
                {
                    var tone = m_Tones[i];
                    if (m_Ages[i] >= tone.Seconds)
                        continue;
                    var t = m_Ages[i] / tone.Seconds;
                    m_Angles[i] += 2f * Mathf.PI * Mathf.Lerp(tone.From, tone.To, t) * dt;
                    if (m_Angles[i] > 2f * Mathf.PI)
                        m_Angles[i] -= 2f * Mathf.PI;
                    tones += Mathf.Lerp(Mathf.Sin(m_Angles[i]), hiss, tone.Noise) * tone.Level * (1f - t) * Mathf.Min(1f, m_Ages[i] * 400f);
                    m_Ages[i] += dt;
                }
                var left = (bed + side * 0.010f + tones) * m_GainNow;
                var right = (bed - side * 0.010f + tones) * m_GainNow;
                data[s] = Mathf.Clamp(left, -0.95f, 0.95f);
                if (channels > 1)
                    data[s + 1] = Mathf.Clamp(right, -0.95f, 0.95f);
                for (var c = 2; c < channels; c++)
                    data[s + c] = 0f;
            }
        }
    }
}
