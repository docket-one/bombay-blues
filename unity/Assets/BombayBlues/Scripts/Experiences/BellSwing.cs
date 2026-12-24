using UnityEngine;

namespace BombayBlues.Experiences
{
    // A hanging bell: pushed, it swings and settles. Stepped at a fixed rate, so it moves the same at any
    // frame rate. Angles in radians about its hook, ahead (x) and to the right (y).
    public sealed class BellSwing
    {
        const float k_Step = 1f / 120f;
        // A pendulum of 0.35 m, losing most of its swing in about five seconds.
        const float k_Pull = 9.81f / 0.35f;
        const float k_Drag = 0.55f;
        const float k_Widest = 0.6f;
        float m_Owed;

        public Vector2 Angle { get; private set; }
        public Vector2 Speed { get; private set; }

        public void Push(Vector2 speed) => Speed = Vector2.ClampMagnitude(Speed + speed, 3f);

        public void Advance(float seconds)
        {
            m_Owed = Mathf.Min(m_Owed + seconds, 0.25f);
            while (m_Owed >= k_Step)
            {
                m_Owed -= k_Step;
                Speed += (-k_Pull * Angle - k_Drag * Speed) * k_Step;
                Angle = Vector2.ClampMagnitude(Angle + Speed * k_Step, k_Widest);
            }
        }
    }
}
