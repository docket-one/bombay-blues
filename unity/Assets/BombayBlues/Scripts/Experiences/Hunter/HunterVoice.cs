using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // Turns a player's voice into what a mouth does: how loud, how open, "oo" or "ee", a hiss, a scream. Works on this
    // phone alone: only these six numbers are ever needed by a face, so friends' faces move without extra data.
    public sealed class HunterVoice
    {
        // All 0..1.
        public struct Mouth
        {
            public float Loud, Open, Round, Wide, Hiss, Scream;
        }

        public const int Rate = 16000;
        const int k_Window = 512, k_Hop = 256;

        readonly float[] m_Ring = new float[k_Window], m_Re = new float[k_Window], m_Im = new float[k_Window], m_Shape = new float[k_Window];
        int m_At, m_New;
        // How loud this room is when nobody speaks, and how loud this player usually is: both learnt as they go.
        float m_Floor = 0.004f, m_Usual = 0.09f, m_Heat;
        public Mouth Now;

        public HunterVoice()
        {
            for (var i = 0; i < k_Window; i++)
                m_Shape[i] = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * i / (k_Window - 1));
        }

        // Sound as it comes from the microphone, 16,000 a second, in pieces of any size.
        public void Hear(float[] sound, int from, int count)
        {
            for (var i = 0; i < count; i++)
            {
                m_Ring[m_At] = sound[from + i];
                m_At = (m_At + 1) % k_Window;
                if (++m_New >= k_Hop)
                {
                    m_New = 0;
                    Listen();
                }
            }
        }

        public void Quiet() => (Now, m_Heat) = (default, 0f);

        void Listen()
        {
            const float dt = (float)k_Hop / Rate;
            var power = 0f;
            for (var i = 0; i < k_Window; i++)
            {
                var s = m_Ring[(m_At + i) % k_Window];
                power += s * s;
                (m_Re[i], m_Im[i]) = (s * m_Shape[i], 0f);
            }
            var level = Mathf.Sqrt(power / k_Window);
            // The floor drops at once and climbs slowly, so steady noise is soon ignored and speech isn't.
            m_Floor = level < m_Floor ? Mathf.Lerp(m_Floor, level, 0.3f) : Mathf.Min(0.05f, m_Floor * Mathf.Exp(0.25f * dt) + 1e-6f);
            var speaking = level > Mathf.Max(0.008f, m_Floor * 3f);
            if (!speaking)
            {
                m_Heat = Mathf.MoveTowards(m_Heat, 0f, dt / 0.12f);
                Now = new Mouth { Open = Now.Open, Round = Now.Round, Wide = Now.Wide, Scream = Mathf.SmoothStep(0f, 1f, m_Heat) };
                return;
            }
            Turn(m_Re, m_Im);
            float low = 0f, mid = 0f, upper = 0f, high = 0f, hiss = 0f, all = 1e-9f, middle = 0f;
            for (var i = 3; i < k_Window / 2; i++)
            {
                var hertz = i * (float)Rate / k_Window;
                var e = m_Re[i] * m_Re[i] + m_Im[i] * m_Im[i];
                all += e;
                middle += e * hertz;
                if (hertz < 200f) continue;
                if (hertz < 480f) low += e;
                else if (hertz < 1000f) mid += e;
                else if (hertz < 1700f) upper += e;
                else if (hertz is > 1900f and < 3400f) high += e;
                else if (hertz > 3800f) hiss += e;
            }
            middle /= all;
            var sum = low + mid + upper + high + hiss + 1e-9f;
            var bright = Mathf.InverseLerp(900f, 1400f, middle);
            var teeth = Mathf.InverseLerp(0.25f, 0.6f, hiss / sum);
            // A scream: far louder than this player usually is, and brighter. It has to last, or a cough would do.
            var above = level / m_Usual;
            var heat = Mathf.Max(Mathf.InverseLerp(1.9f, 3f, above * (1f + 0.5f * bright)), Mathf.InverseLerp(0.30f, 0.42f, level)) * (1f - teeth);
            m_Heat = Mathf.MoveTowards(m_Heat, heat, dt / (heat > m_Heat ? 0.16f : 0.22f));
            // Shouting doesn't become the new usual while it lasts.
            m_Usual = Mathf.Clamp(Mathf.Lerp(m_Usual, level, (m_Heat > 0.4f ? 0.02f : 0.25f) * dt), 0.02f, 0.16f);

            var open = Mathf.InverseLerp(0.40f, 0.92f, (mid + upper) / sum);
            var wide = Mathf.InverseLerp(0.015f, 0.07f, high / sum) * Mathf.InverseLerp(0.35f, 0.7f, low / sum);
            var now = new Mouth
            {
                Loud = Mathf.Clamp01(Mathf.Pow(level / (m_Usual * 1.7f), 0.7f)),
                Open = open,
                Wide = wide,
                Round = (1f - wide) * (1f - open) * (1f - teeth),
                Hiss = teeth,
            };
            // Shapes glide over some 40 ms; loudness is passed on at once.
            const float ease = 0.42f;
            Now.Loud = now.Loud;
            Now.Open = Mathf.Lerp(Now.Open, now.Open, ease);
            Now.Wide = Mathf.Lerp(Now.Wide, now.Wide, ease);
            Now.Round = Mathf.Lerp(Now.Round, now.Round, ease);
            Now.Hiss = Mathf.Lerp(Now.Hiss, now.Hiss, 0.6f);
            Now.Scream = Mathf.SmoothStep(0f, 1f, m_Heat);
        }

        // The usual fast Fourier transform, in place.
        static void Turn(float[] re, float[] im)
        {
            var n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                var bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1)
                    j ^= bit;
                j ^= bit;
                if (i < j)
                    (re[i], re[j], im[i], im[j]) = (re[j], re[i], im[j], im[i]);
            }
            for (var size = 2; size <= n; size <<= 1)
            {
                var angle = -2.0 * Math.PI / size;
                float stepRe = (float)Math.Cos(angle), stepIm = (float)Math.Sin(angle);
                for (var start = 0; start < n; start += size)
                {
                    float wRe = 1f, wIm = 0f;
                    for (var k = 0; k < size / 2; k++)
                    {
                        int a = start + k, b = a + size / 2;
                        float xRe = re[b] * wRe - im[b] * wIm, xIm = re[b] * wIm + im[b] * wRe;
                        (re[b], im[b]) = (re[a] - xRe, im[a] - xIm);
                        (re[a], im[a]) = (re[a] + xRe, im[a] + xIm);
                        (wRe, wIm) = (wRe * stepRe - wIm * stepIm, wRe * stepIm + wIm * stepRe);
                    }
                }
            }
        }
    }
}
