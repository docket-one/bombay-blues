using UnityEngine;

namespace BombayBlues.Experiences
{
    // A football in real air: weight, drag that drops when the ball is fast, and curl from spin.
    // Drag: wind tunnel fit for the Tango 12 (arXiv 1710.02784, equation 5 and its table). Curl: levels off as
    // measured, 0.14 at spin 0.06 and 0.33 at 0.31 (same paper). BallFlightTests checks two published kicks.
    public struct BallFlight
    {
        public const float Radius = 0.11f, Mass = 0.43f, Step = 1f / 240f;
        const float k_Air = 1.2f, k_Area = Mathf.PI * Radius * Radius, k_Gravity = 9.81f;
        const float k_Bounce = 0.62f, k_Grip = 0.72f, k_Roll = 0.9f;

        public Vector3 Position, Velocity;
        // Radians a second about each axis. Left-handed, as Unity is: spin about +up curls a forward ball right.
        public Vector3 Spin;
        // What a special move adds, in metres a second each second. The ball is never placed or aimed: only pushed.
        public Vector3 Push;
        public float Gravity;

        public static BallFlight At(Vector3 position, Vector3 velocity, Vector3 spin = default) =>
            new() { Position = position, Velocity = velocity, Spin = spin, Gravity = 1f };

        public static float Drag(float speed) =>
            (0.5452f - 0.1657f) / (1f + Mathf.Exp((speed - 12.86f) / 1.304f)) + 0.1657f +
            Mathf.Clamp01((speed - 16.22f) / 18.78f) * 0.0296f;

        public static float Curl(float spin, float speed) =>
            0.345f * (1f - Mathf.Exp(-9f * spin)) / (1f + Mathf.Exp((9.5f - speed) / 1.2f));

        public void Advance(float seconds)
        {
            for (var left = seconds; left > 1e-5f; left -= Step)
                One(Mathf.Min(left, Step));
        }

        void One(float dt)
        {
            var speed = Velocity.magnitude;
            var pull = Vector3.down * (k_Gravity * Gravity) + Push;
            var resting = Position.y <= Radius + 0.002f && Mathf.Abs(Velocity.y) < 0.35f && pull.y <= 0f;
            if (speed > 0.01f)
            {
                var air = 0.5f * k_Air * k_Area * speed * speed / Mass;
                pull -= Velocity / speed * (air * Drag(speed));
                var across = Vector3.Cross(Spin, Velocity);
                if (across.sqrMagnitude > 1e-6f)
                    pull += across.normalized * (air * Curl(Radius * Spin.magnitude / speed, speed));
            }
            if (resting)
            {
                pull.y = 0f;
                Velocity.y = 0f;
                Position.y = Radius;
                var slow = Mathf.Min(speed, k_Roll * dt);
                if (speed > 0.001f)
                    Velocity -= Velocity / speed * slow;
            }
            Velocity += pull * dt;
            Position += Velocity * dt;
            if (Position.y < Radius && Velocity.y < 0f)
                Bounce(Vector3.up, Position.y - Radius);
        }

        // Off grass, a post, a wall or a body: what goes in comes out slower, and spin grips the surface.
        public void Bounce(Vector3 normal, float depth)
        {
            Position -= normal * depth;
            var into = Vector3.Dot(Velocity, normal);
            if (into >= 0f)
                return;
            var along = Velocity - normal * into;
            var skid = along + Vector3.Cross(Spin, -normal * Radius);
            // A hollow ball: two fifths of the skid stops it, and friction can't push harder than the bounce does.
            var grip = Vector3.ClampMagnitude(-skid * 0.4f, k_Grip * -into * (1f + k_Bounce));
            Velocity = along + grip - normal * (into * k_Bounce);
            Spin += Vector3.Cross(-normal, grip) * (1.5f / Radius);
        }
    }
}
