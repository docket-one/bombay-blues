using System;

namespace BombayBlues.Experiences
{
    // How the Dome sounds from a seat, for headphones: the stage's left and right stay where they are as the
    // head turns, the bass is deep, and the hall answers with a short tail that grows with distance.
    // Runs on the audio thread: no allocation after it is made.
    public sealed class DomeAcoustics
    {
        const int k_Room = 16384;
        // The hall's echo paths (s): unequal, so no single note rings.
        static readonly float[] s_Paths = { 0.0713f, 0.0897f, 0.1031f, 0.1193f };
        static readonly float[] s_Tail = { 0.05f, 0.085f, 0.125f }, s_Far = { 0f, 0.25f, 0.45f };

        readonly float m_Rate;
        readonly float[][] m_Paths = new float[4][];
        readonly int[] m_At = new int[4];
        readonly float[] m_Soft = new float[4], m_Early = new float[k_Room], m_Left = new float[64], m_Right = new float[64];
        int m_Now;
        float m_Sub1, m_Sub2, m_DullL, m_DullR, m_ShadeL, m_ShadeR, m_Tail, m_Far;
        float m_NearL = 1f, m_NearR = 1f, m_CrossL, m_CrossR;

        // How far the head is turned from the stage, right positive (radians). Set from the main thread.
        public volatile float Turn;
        // 0 front, 1 middle, 2 high.
        public volatile int Seat;
        // 0 the plain sound, 1 the hall.
        public volatile float Amount = 1f;

        public DomeAcoustics(float rate)
        {
            m_Rate = rate;
            for (var i = 0; i < 4; i++)
                m_Paths[i] = new float[(int)(s_Paths[i] * rate)];
            m_Tail = s_Tail[1];
        }

        float Slow(float hertz) => 1f - (float)Math.Exp(-2.0 * Math.PI * hertz / m_Rate);

        // Stereo, in place.
        public void Process(float[] data, int channels)
        {
            if (channels != 2)
                return;
            float sub = Slow(62f), dull = Slow(7500f), shade = Slow(1800f), damp = Slow(3800f), glide = Slow(6f);
            int seat = Math.Clamp(Seat, 0, 2), early = (int)(0.031f * m_Rate);
            // Two walls of speakers, 38 degrees either side of the stage's middle.
            float nearL = 0f, nearR = 0f, crossL = 0f, crossR = 0f;
            Ears(-0.66f - Turn, ref nearL, ref crossL);
            Ears(0.66f - Turn, ref crossR, ref nearR);
            for (var i = 0; i < data.Length; i += 2)
            {
                float l = data[i], r = data[i + 1];
                m_Tail += (s_Tail[seat] - m_Tail) * glide;
                m_Far += (s_Far[seat] - m_Far) * glide;
                m_NearL += (nearL - m_NearL) * glide;
                m_NearR += (nearR - m_NearR) * glide;
                m_CrossL += (crossL - m_CrossL) * glide;
                m_CrossR += (crossR - m_CrossR) * glide;
                // Air and distance take the top off.
                m_DullL += (l - m_DullL) * dull;
                m_DullR += (r - m_DullR) * dull;
                l += (m_DullL - l) * m_Far;
                r += (m_DullR - r) * m_Far;
                var middle = (l + r) * 0.5f;
                m_Sub1 += (middle - m_Sub1) * sub;
                m_Sub2 += (m_Sub1 - m_Sub2) * sub;

                // Each wall reaches the far ear a moment late and without its treble.
                m_Left[m_Now & 63] = l;
                m_Right[m_Now & 63] = r;
                var late = (int)(0.00042f * m_Rate);
                m_ShadeL += (m_Left[(m_Now - late) & 63] - m_ShadeL) * shade;
                m_ShadeR += (m_Right[(m_Now - late) & 63] - m_ShadeR) * shade;
                var outL = l * m_NearL + m_ShadeR * m_CrossR;
                var outR = r * m_NearR + m_ShadeL * m_CrossL;

                m_Early[m_Now & (k_Room - 1)] = middle;
                var into = m_Early[(m_Now - early) & (k_Room - 1)];
                float a = m_Paths[0][m_At[0]], b = m_Paths[1][m_At[1]], c = m_Paths[2][m_At[2]], d = m_Paths[3][m_At[3]];
                // Each path feeds the others and loses its top on the way round.
                var half = (a + b + c + d) * 0.5f;
                Feed(0, into + (a - half) * 0.7f, damp);
                Feed(1, into + (b - half) * 0.7f, damp);
                Feed(2, into + (c - half) * 0.7f, damp);
                Feed(3, into + (d - half) * 0.7f, damp);
                outL += (a - c) * m_Tail + into * m_Tail * 0.5f + m_Sub2 * 0.75f;
                outR += (b - d) * m_Tail + into * m_Tail * 0.5f + m_Sub2 * 0.75f;
                m_Now++;

                data[i] = Limit(data[i] + (outL * 0.8f - data[i]) * Amount);
                data[i + 1] = Limit(data[i + 1] + (outR * 0.8f - data[i + 1]) * Amount);
            }
        }

        void Feed(int path, float value, float damp)
        {
            m_Soft[path] += (value - m_Soft[path]) * damp;
            m_Paths[path][m_At[path]] = m_Soft[path];
            m_At[path] = (m_At[path] + 1) % m_Paths[path].Length;
        }

        // How loud something this far round (radians, right positive) is at each ear.
        static void Ears(float round, ref float left, ref float right)
        {
            var side = (float)Math.Sin(round);
            left = (float)Math.Sqrt(0.5f * (1f - 0.85f * side));
            right = (float)Math.Sqrt(0.5f * (1f + 0.85f * side));
        }

        // Straight through until it is loud, then gently held under full.
        static float Limit(float x)
        {
            var size = Math.Abs(x);
            if (size <= 0.7f)
                return x;
            return Math.Sign(x) * (0.7f + 0.28f * (float)Math.Tanh((size - 0.7f) / 0.28f));
        }
    }
}
