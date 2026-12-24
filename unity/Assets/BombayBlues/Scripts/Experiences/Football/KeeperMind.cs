using UnityEngine;

namespace BombayBlues.Experiences
{
    // How a keeper thinks. It narrows the angle, sees a shot only after a person's reaction time, works out where
    // the ball will cross its line from the ball's own flight, and goes for it if its body can get there. It never
    // knows where a shot was aimed, so curl and dip fool it as they fool people.
    public sealed class KeeperMind
    {
        public enum Save { None, Catch, DiveLeft, DiveRight, Beaten }

        // Skill 0 to 1: a slower or quicker eye, a shorter or longer spring.
        public readonly float Reaction, Spring;
        public Vector3 Meet { get; private set; }
        public float In { get; private set; }
        const float k_Standing = 0.75f, k_Reach = 1.75f, k_Crouch = 0.18f;
        readonly float m_Goal, m_Side;
        float m_Seen;

        // goalZ: the line it guards. The pitch is the side of it nearer zero.
        public KeeperMind(float skill, float goalZ)
        {
            Reaction = Mathf.Lerp(0.34f, 0.19f, skill);
            Spring = Mathf.Lerp(3.2f, 4.6f, skill);
            m_Goal = goalZ;
            m_Side = Mathf.Sign(goalZ);
        }

        // Where to stand: on the line from the ball to the middle of the goal, further out as the ball comes closer.
        public Vector3 Place(Vector3 ball)
        {
            var middle = new Vector3(0f, 0f, m_Goal);
            var way = new Vector3(ball.x, 0f, ball.z) - middle;
            var far = way.magnitude;
            var spot = middle + way / Mathf.Max(far, 0.1f) * Mathf.Min(Mathf.Lerp(3.4f, 0.7f, Mathf.InverseLerp(7f, 26f, far)), far * 0.5f);
            spot.z = m_Side * Mathf.Min(spot.z * m_Side, m_Goal * m_Side - 0.4f);
            return spot;
        }

        // Called every step while a shot is on its way.
        public Save Read(in BallFlight ball, Vector3 self, float dt)
        {
            if (ball.Velocity.z * m_Side < 6f)
            {
                m_Seen = 0f;
                return Save.None;
            }
            m_Seen += dt;
            if (m_Seen < Reaction)
                return Save.None;
            // A person reads speed and spin, not the push a Pulse shot hides.
            var guess = ball;
            guess.Push = Vector3.zero;
            In = 0f;
            while (guess.Position.z * m_Side < self.z * m_Side && In < 1.5f)
            {
                guess.Advance(1f / 60f);
                In += 1f / 60f;
            }
            Meet = guess.Position;
            var across = (Meet.x - self.x) * m_Side;           // plus: to the keeper's left
            if (Mathf.Abs(Meet.x) > 2.7f || Meet.y > 2.5f)
                return Save.None;                               // going wide or over
            if (Mathf.Abs(across) < k_Standing)
                return Save.Catch;
            if (Mathf.Abs(across) > k_Standing + k_Reach * Mathf.Clamp01(In / 0.35f) + Spring * Mathf.Max(0f, In - k_Crouch) * 0.5f)
                return Save.Beaten;
            return across > 0f ? Save.DiveLeft : Save.DiveRight;
        }
    }
}
