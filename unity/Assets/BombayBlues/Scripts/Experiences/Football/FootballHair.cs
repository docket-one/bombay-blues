using UnityEngine;

namespace BombayBlues.Experiences
{
    // Hair with weight. Two points hang from the head on springs: the middle of a lock and its tip. They lag when
    // the head moves, swing past when it stops, fall towards the ground when the head tilts, and stream in the wind
    // of running. The shader bends every lock between them, loose at the tip and stiff at the root.
    public sealed class FootballHair
    {
        readonly float m_Reach, m_Stiff;
        Vector3 m_Middle, m_Tip, m_MiddleSpeed, m_TipSpeed;
        bool m_Started;

        // Sideways from where the lock would rest, in world metres.
        public Vector3 Middle { get; private set; }
        public Vector3 Tip { get; private set; }

        public FootballHair(float reach, float stiff)
        {
            m_Reach = reach;
            m_Stiff = stiff;
        }

        // The head has been put somewhere else: start again from there.
        public void Place() => m_Started = false;

        // lift: how strongly the Pulse is drawing it upwards, 0 to 1.
        public void Step(Vector3 head, Quaternion turn, float lift, float time, float dt)
        {
            if (!m_Started)
            {
                (m_Middle, m_Tip, m_Started) = (head, head, true);
                m_MiddleSpeed = m_TipSpeed = Vector3.zero;
            }
            // The shape was made for an upright head: only the change of "down" bends it.
            var fall = (Vector3.down - turn * Vector3.down) * 9.81f + Vector3.up * (lift * (16f + 7f * Mathf.Sin(time * 13f)));
            const float step = 1f / 240f;
            for (var left = dt; left > 1e-5f; left -= step)
            {
                var h = Mathf.Min(step, left);
                One(ref m_Middle, ref m_MiddleSpeed, head, fall, m_Stiff * 1.7f, 9f, h);
                One(ref m_Tip, ref m_TipSpeed, head + (m_Middle - head) * 0.6f, fall, m_Stiff, 5.5f, h);
            }
            Middle = Vector3.ClampMagnitude(m_Middle - head, m_Reach * 0.55f);
            Tip = Vector3.ClampMagnitude(m_Tip - head, m_Reach);
        }

        static void One(ref Vector3 at, ref Vector3 speed, Vector3 rest, Vector3 fall, float stiff, float drag, float h)
        {
            speed += ((rest - at) * stiff + fall - speed * drag * 0.35f) * h;
            at += speed * h;
        }
    }
}
