using UnityEngine;

namespace BombayBlues.Experiences
{
    // Gives a player their character's voice while they speak: every monkey sounds like a child, a monster like something
    // large. It learns how high this player usually speaks and moves that to the character's own pitch, so a deep voice and a
    // high one both arrive there with their ups and downs kept. The size of the throat moves separately, which is what
    // makes it a child and not a fast tape. Runs before anything is sent: the real voice never leaves the phone.
    public sealed class HunterVoiceChanger
    {
        const int k_Rate = HunterVoice.Rate, k_Ring = 4096, k_Mask = k_Ring - 1;
        // The longest wave it follows: 70 a second.
        const int k_Long = 228, k_Short = 26;
        // What goes in comes out this much later: 40 ms.
        public const int Late = 640;

        readonly float[] m_In = new float[k_Ring], m_Sum = new float[k_Ring], m_Weight = new float[k_Ring];
        readonly float[] m_Near = new float[256 + 116];
        readonly bool m_Deep;
        readonly float m_Goal;
        long m_Heard;
        double m_Next = k_Ring, m_Mark = k_Ring;
        float m_Wave = 128f, m_Usual, m_Known, m_PowerIn, m_PowerOut;
        bool m_Voiced;
        int m_Hop;

        // How high the voice last was, before the change; 0 when it isn't a voice.
        public float Pitch => m_Voiced ? k_Rate / m_Wave : 0f;

        public HunterVoiceChanger(bool monster)
        {
            m_Deep = monster;
            m_Goal = monster ? 78f : 310f;
            m_Usual = 165f;
            m_Heard = k_Ring;
        }

        float Ratio => m_Deep ? Mathf.Clamp(m_Goal / m_Usual, 0.45f, 0.85f) : Mathf.Clamp(m_Goal / m_Usual, 1.2f, 3.1f);

        // Changes a piece of sound in place.
        public void Change(float[] sound, int from, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var s = sound[from + i];
                m_In[m_Heard++ & k_Mask] = s;
                if (++m_Hop >= 160)
                {
                    m_Hop = 0;
                    Follow();
                }
                while (m_Next + k_Long * 1.7 < m_Heard)
                    Grain();
                var at = (int)((m_Heard - Late) & k_Mask);
                var made = m_Weight[at] > 1e-3f ? m_Sum[at] / Mathf.Max(m_Weight[at], 0.35f) : 0f;
                (m_Sum[at], m_Weight[at]) = (0f, 0f);
                // As loud as it was spoken.
                var old = m_In[at];
                m_PowerIn += (old * old - m_PowerIn) * 0.0006f;
                m_PowerOut += (made * made - m_PowerOut) * 0.0006f;
                var gain = Mathf.Clamp(Mathf.Sqrt((m_PowerIn + 1e-7f) / (m_PowerOut + 1e-7f)), 0.6f, 2.2f);
                made *= gain;
                sound[from + i] = made / (1f + Mathf.Max(0f, Mathf.Abs(made) - 0.7f));
            }
        }

        // Finds the length of one wave of the voice, a hundred times a second.
        void Follow()
        {
            const int size = 256, most = k_Long / 2, least = k_Short / 2;
            var start = m_Heard - (size + most + 2) * 2;
            for (var i = 0; i < size + most + 2 && i < m_Near.Length; i++)
                m_Near[i] = m_In[(start + i * 2) & k_Mask] + m_In[(start + i * 2 + 1) & k_Mask];
            float power = 0f, best = 0f;
            for (var i = 0; i < size; i++)
                power += m_Near[i] * m_Near[i];
            m_Voiced = false;
            if (power < 0.02f)
                return;
            var other = 0f;
            for (var i = 0; i < size; i++)
                other += m_Near[least - 1 + i] * m_Near[least - 1 + i];
            for (var lag = least - 1; lag <= most; lag++)
            {
                var dot = 0f;
                for (var i = 0; i < size; i++)
                    dot += m_Near[i] * m_Near[i + lag];
                m_Match[lag] = dot / Mathf.Sqrt(power * other + 1e-9f);
                best = Mathf.Max(best, m_Match[lag]);
                other += m_Near[lag + size] * m_Near[lag + size] - m_Near[lag] * m_Near[lag];
            }
            if (best < 0.6f)
                return;
            // The first good match is one wave; later ones are two or three.
            for (var lag = least; lag < most; lag++)
            {
                float a = m_Match[lag - 1], b = m_Match[lag], c = m_Match[lag + 1];
                if (b < best * 0.88f || b < a || b < c)
                    continue;
                var bend = a - 2f * b + c;
                m_Wave = 2f * (lag + (bend < -1e-6f ? 0.5f * (a - c) / bend : 0f));
                m_Voiced = true;
                // A scream isn't how somebody usually speaks.
                var pitch = k_Rate / m_Wave;
                if (pitch < 380f)
                {
                    // Quick in the first second, then steady, so a sentence keeps its tune.
                    m_Known = Mathf.Min(m_Known + 0.01f, 1f);
                    m_Usual *= Mathf.Pow(pitch / m_Usual, Mathf.Lerp(0.15f, 0.012f, m_Known));
                }
                return;
            }
        }

        readonly float[] m_Match = new float[k_Long / 2 + 2];

        // Lays down one wave of the new voice, taken from the old one where it is now.
        void Grain()
        {
            var ratio = m_Voiced ? Ratio : 1f;
            var throat = m_Deep ? 0.80f : 1f + Mathf.Min(Ratio - 1f, 1.4f) * 0.24f;
            var wave = m_Voiced ? Mathf.Clamp(m_Wave, k_Short, k_Long) : 96f;
            while (m_Mark + wave * 0.5 < m_Next)
            {
                m_Mark += wave;
                if (!m_Voiced)
                    continue;
                // Each wave is cut at its own peak, or the joins would buzz.
                var reach = (int)(wave * 0.18f);
                var middle = (long)m_Mark;
                var most = float.MinValue;
                for (var i = -reach; i <= reach; i++)
                {
                    var v = m_In[(middle + i) & k_Mask] + 0.6f * (m_In[(middle + i - 1) & k_Mask] + m_In[(middle + i + 1) & k_Mask]) - 0.002f * Mathf.Abs(i);
                    if (v > most)
                        (most, m_Mark) = (v, middle + i);
                }
            }
            var half = Mathf.Min(wave / throat, k_Long);
            // A deep voice leaves gaps between waves: longer pieces fill them.
            if (ratio < 1f)
                half = Mathf.Min(wave / ratio, k_Long);
            long first = (long)System.Math.Ceiling(m_Next - half), last = (long)(m_Next + half);
            for (var n = first; n <= last; n++)
            {
                var t = (float)(n - m_Next);
                var window = 0.5f + 0.5f * Mathf.Cos(Mathf.PI * t / half);
                var from = m_Mark + t * throat;
                var whole = (long)System.Math.Floor(from);
                var part = (float)(from - whole);
                if (whole + 1 >= m_Heard)
                    break;
                var s = m_In[whole & k_Mask] * (1f - part) + m_In[(whole + 1) & k_Mask] * part;
                m_Sum[n & k_Mask] += s * window;
                m_Weight[n & k_Mask] += window;
            }
            m_Next += m_Voiced ? wave / ratio : wave * 0.5f;
        }
    }
}
