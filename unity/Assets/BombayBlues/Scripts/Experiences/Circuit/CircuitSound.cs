using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // Everything you hear in the car, made as it happens from what the car is doing: no recordings, nothing to download.
    // Your engine (ten cylinders, up to 17,000 a minute), the others' engines around you, wind, road, kerbs, tyres letting go,
    // gravel, rain and hits. Fill can run on the sound thread: it only reads the numbers Hear left it.
    public sealed class CircuitSound
    {
        public struct Other { public float Revs, Near, Side, Closing; }     // near: metres, side: -1 left .. 1 right, closing: m/s

        const int k_Table = 4096, k_Others = 7;
        readonly float m_Rate;
        readonly float[] m_Pull = new float[k_Table], m_Coast = new float[k_Table];
        readonly System.Random m_Random = new(5);
        readonly Other[] m_Others = new Other[k_Others];
        readonly double[] m_OtherAt = new double[k_Others];
        readonly float[] m_OtherLow = new float[k_Others], m_OtherRevs = new float[k_Others], m_OtherLoud = new float[k_Others];
        double m_At, m_Kerb, m_Squeal, m_Turn, m_Whirr;
        uint m_Seed = 77;
        // Wanted now, and where the sound has got to: everything glides, so nothing clicks.
        float m_Revs, m_Throttle, m_Speed, m_Slide, m_OnKerb, m_OnRough, m_Wet, m_Cut, m_Alive = 1f, m_Flap, m_Burn, m_Gun;
        float g_Revs = 0.28f, g_Throttle, g_Speed, g_Slide, g_OnKerb, g_OnRough, g_Wet, g_Cut = 1f, g_Alive = 1f, g_Flap, g_Burn, g_Gun;
        float m_Hit, m_HitAge = 9f, m_Pop;
        float m_A1, m_A2, m_B1, m_B2, m_Wind, m_WindR, m_Low, m_Road, m_Crunch, m_Hiss, m_S1, m_S2, m_Ring;

        public CircuitSound(float rate)
        {
            m_Rate = rate;
            // One turn of the whole engine (two of its crank): ten bangs, no two cylinders quite alike.
            for (var order = 1; order <= 90; order++)
            {
                var bang = order % 10 == 0;
                var half = order % 5 == 0;
                var size = (bang ? 1f : half ? 0.34f : 0.085f * (0.4f + (float)m_Random.NextDouble())) / Mathf.Pow(Mathf.Max(1f, order / 10f), 0.72f);
                if (order < 5)
                    size *= 0.5f;
                var start = (float)m_Random.NextDouble() * 2f * Mathf.PI;
                for (var i = 0; i < k_Table; i++)
                {
                    var wave = Mathf.Sin(2f * Mathf.PI * order * i / k_Table + start);
                    m_Pull[i] += wave * size * 0.42f;
                    m_Coast[i] += wave * size * (bang ? 0.22f : 0.34f) / (1f + order * 0.035f);
                }
            }
        }

        // gun: wheel guns running in your box, 0..1.
        public void Hear(CircuitCar car, float wet, Other[] others, float gun = 0f)
        {
            float slide = 0f, kerb = 0f, rough = 0f;
            float flap = 0f;
            foreach (var wheel in car.Wheels)
            {
                flap = Mathf.Max(flap, wheel.Lost ? 1f : wheel.Burst ? 0.7f : 0f);
                var heavy = Mathf.Clamp01(wheel.Load / 3500f);
                if (wheel.On is CircuitGround.Road or CircuitGround.Kerb)
                    slide += Mathf.InverseLerp(0.9f, 2.6f, wheel.Sliding) * heavy * 0.4f;
                kerb += wheel.On == CircuitGround.Kerb ? 0.5f * heavy : 0f;
                rough += wheel.On is CircuitGround.Grass or CircuitGround.Gravel ? 0.3f : 0f;
            }
            (m_Revs, m_Throttle, m_Speed, m_Wet) = (car.Revs, car.Throttle, car.Speed, wet);
            (m_Slide, m_OnKerb, m_OnRough) = (Mathf.Min(1f, slide) * Mathf.Clamp01(car.Speed / 8f), Mathf.Min(1f, kerb), Mathf.Min(1f, rough) * Mathf.Clamp01(car.Speed / 15f));
            // A sick engine misses beats; a dead one is silent.
            m_Alive = car.Runs ? Mathf.Lerp(0.55f, 1f, car.Engine) : 0f;
            (m_Flap, m_Burn, m_Gun) = (flap * Mathf.Clamp01(car.Speed / 6f), car.Fire, gun);
            m_Cut = car.Shifting || m_Alive < 0.95f && m_Random.NextDouble() > m_Alive + 0.15f ? 0.12f : 1f;
            if (car.Hit > 0.8f && (m_HitAge > 0.12f || car.Hit > m_Hit))
                (m_Hit, m_HitAge) = (Mathf.Min(car.Hit, 22f), 0f);
            for (var i = 0; i < k_Others; i++)
                m_Others[i] = others != null && i < others.Length ? others[i] : new Other { Near = 999f };
        }

        float Noise()
        {
            m_Seed ^= m_Seed << 13;
            m_Seed ^= m_Seed >> 17;
            m_Seed ^= m_Seed << 5;
            return m_Seed / 2147483648f - 1f;
        }

        static float Read(float[] table, double at)
        {
            var f = (float)(at * k_Table);
            var i = (int)f;
            return Mathf.Lerp(table[i & (k_Table - 1)], table[(i + 1) & (k_Table - 1)], f - i);
        }

        // Adds to a buffer of left, right, left, right.
        public void Fill(float[] into, int channels, float loud = 1f)
        {
            float slow = 1f - Mathf.Exp(-1f / (0.030f * m_Rate)), quick = 1f - Mathf.Exp(-1f / (0.006f * m_Rate)), step = 1f / m_Rate;
            for (var i = 0; i < into.Length; i += channels)
            {
                g_Revs += (m_Revs - g_Revs) * slow;
                g_Throttle += (m_Throttle - g_Throttle) * slow;
                g_Speed += (m_Speed - g_Speed) * slow;
                g_Slide += (m_Slide - g_Slide) * slow;
                g_OnKerb += (m_OnKerb - g_OnKerb) * quick;
                g_OnRough += (m_OnRough - g_OnRough) * slow;
                g_Wet += (m_Wet - g_Wet) * slow;
                g_Cut += (m_Cut - g_Cut) * quick;
                g_Alive += ((m_Alive > 0f ? 1f : 0f) - g_Alive) * slow * 0.15f;
                g_Flap += (m_Flap - g_Flap) * slow;
                g_Burn += (m_Burn - g_Burn) * slow;
                g_Gun += (m_Gun - g_Gun) * quick;

                // Your engine, behind you: through its air box and exhaust.
                var cycles = Mathf.Max(0.18f, g_Revs) * 17000f / 120f;
                m_At += cycles * step * (1f + 0.0025f * m_Low);
                m_At -= Math.Floor(m_At);
                var raw = Mathf.Lerp(Read(m_Coast, m_At), Read(m_Pull, m_At), g_Throttle * g_Cut);
                raw = (float)Math.Tanh(raw * (1.3f + 1.9f * g_Throttle)) * (0.35f + 0.65f * g_Revs);
                var white = Noise();
                raw += white * 0.05f * g_Throttle * g_Revs;
                float f1 = 0.09f + 0.10f * g_Revs, f2 = 0.30f + 0.15f * g_Revs;      // two hollow places it rings through
                m_A1 += f1 * m_A2;
                m_A2 += f1 * (raw - m_A1 - 0.55f * m_A2);
                m_B1 += f2 * m_B2;
                m_B2 += f2 * (raw - m_B1 - 0.65f * m_B2);
                // Unburnt fuel cracks in the exhaust when the power is cut.
                if (g_Throttle < 0.3f && g_Revs > 0.55f && Noise() > 1f - 14f * step * 2f || m_Cut < 0.5f && m_Pop < 0.02f)
                    m_Pop = 0.35f + 0.5f * Mathf.Abs(Noise());
                m_Pop *= 0.9975f;
                var engine = (raw * 0.38f + m_A2 * 0.42f + m_B2 * 0.30f) * (0.50f + 0.30f * g_Throttle) + white * m_Pop * 0.16f;
                engine *= g_Alive;

                // Air past the helmet, a little different at each ear.
                var fast = g_Speed / 90f;
                m_Low += (Noise() - m_Low) * 0.02f;
                m_Wind += (white - m_Wind) * (0.03f + 0.16f * fast);
                m_WindR += (Noise() - m_WindR) * (0.03f + 0.16f * fast);
                var gust = fast * fast * (0.42f + 0.8f * m_Low);
                float left = engine + m_Wind * gust, right = engine + m_WindR * gust;

                // The road through the seat, blocks of a kerb, loose ground.
                m_Road += (white - m_Road) * 0.022f;
                m_Kerb += g_Speed / 1.6f * step;
                m_Kerb -= Math.Floor(m_Kerb);
                var block = Mathf.Exp(-(float)m_Kerb * 7f) * Mathf.Sin((float)m_Kerb * 26f);
                m_Crunch = Noise() > 0.93f ? Noise() : m_Crunch * 0.86f;
                var under = m_Road * Mathf.Min(1f, fast * 1.6f) * 0.9f + block * g_OnKerb * 0.55f + m_Crunch * g_OnRough * 0.42f + m_Road * g_OnRough * 1.6f;

                // A torn tyre beats the car once a turn; fire rustles; wheel guns hammer.
                m_Turn += g_Speed / 2.26f * step;
                m_Turn -= Math.Floor(m_Turn);
                under += g_Flap * (Mathf.Exp(-(float)m_Turn * 9f) * Mathf.Sin((float)m_Turn * 40f) * 0.8f + m_Crunch * 0.25f) + g_Burn * (m_Road * 2.4f + m_Crunch * 0.22f);
                m_Whirr += 172f * step;
                m_Whirr -= Math.Floor(m_Whirr);
                under += g_Gun * (Mathf.Exp(-(float)m_Whirr * 5f) * white * 0.42f + Mathf.Sin((float)m_Whirr * 6.283f * 5f) * 0.09f);

                // Rubber letting go: a howl that wanders, over a rough scrub. Wet rubber only hisses.
                m_Squeal += (640f + 260f * g_Slide + 90f * m_Low * 6f + 40f * Mathf.Sin((float)m_Kerb * 6.28f)) * step;
                m_Squeal -= Math.Floor(m_Squeal);
                var howl = (float)m_Squeal * 2f - 1f;
                m_S1 += 0.13f * m_S2;
                m_S2 += 0.13f * (howl * 0.5f + white * 0.9f - m_S1 - 0.22f * m_S2);
                under += m_S2 * g_Slide * g_Slide * 0.30f * (1f - 0.85f * g_Wet);

                // Rain on the screen and water thrown up.
                m_Hiss += (white - m_Hiss) * 0.55f;
                under += (white - m_Hiss) * g_Wet * (0.05f + 0.16f * Mathf.Min(1f, fast * 1.4f)) + (Noise() > 0.9985f ? Noise() * 0.30f * g_Wet : 0f);

                // A hit: weight, breaking carbon, and what still rings after.
                m_HitAge += step;
                if (m_HitAge < 1.4f)
                {
                    var hard = Mathf.Sqrt(m_Hit / 22f);
                    m_Ring += step;
                    under += hard * (Mathf.Sin(2f * Mathf.PI * (48f + 60f * Mathf.Exp(-m_HitAge * 30f)) * m_HitAge) * Mathf.Exp(-m_HitAge * 11f) * 1.1f
                        + white * Mathf.Exp(-m_HitAge * 17f) * 0.95f + m_Crunch * Mathf.Exp(-m_HitAge * 4.5f) * 0.6f
                        + (Mathf.Sin(m_HitAge * 5230f) + Mathf.Sin(m_HitAge * 8410f) * 0.6f) * Mathf.Exp(-m_HitAge * 9f) * 0.10f);
                }
                left += under;
                right += under;

                for (var k = 0; k < k_Others; k++)
                {
                    var other = m_Others[k];
                    var near = Mathf.Clamp01(1.3f - other.Near / 170f);
                    m_OtherLoud[k] += (near * near * 6f / (6f + other.Near) - m_OtherLoud[k]) * slow;
                    if (m_OtherLoud[k] < 0.002f)
                        continue;
                    // Coming at you it sounds higher, going away lower.
                    m_OtherRevs[k] += (other.Revs * 343f / Mathf.Max(200f, 343f - other.Closing) - m_OtherRevs[k]) * slow;
                    m_OtherAt[k] += Mathf.Max(0.18f, m_OtherRevs[k]) * (16600f + 260f * k) / 120f * step;
                    m_OtherAt[k] -= Math.Floor(m_OtherAt[k]);
                    var voice = (float)Math.Tanh(Read(m_Pull, m_OtherAt[k]) * 2.2f);
                    m_OtherLow[k] += (voice - m_OtherLow[k]) * Mathf.Lerp(0.12f, 0.6f, near);
                    voice = m_OtherLow[k] * m_OtherLoud[k] * 0.62f;
                    left += voice * Mathf.Sqrt(0.5f - 0.42f * Mathf.Clamp(other.Side, -1f, 1f));
                    right += voice * Mathf.Sqrt(0.5f + 0.42f * Mathf.Clamp(other.Side, -1f, 1f));
                }
                into[i] += (float)Math.Tanh(left * 0.85f) * loud;
                if (channels > 1)
                    into[i + 1] += (float)Math.Tanh(right * 0.85f) * loud;
            }
        }
    }
}
