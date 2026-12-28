using UnityEngine;

namespace BombayBlues.Experiences
{
    // A quadcopter as a solid thing in the air. The only things that ever move it are its four propellers, which
    // push along its own up axis and nowhere else, gravity, the air and what it hits. So level it can only go up
    // or down; to go anywhere it must tilt, and tilted it sinks unless the propellers push harder.
    // Figures are a 5-inch racing quad's (docs/references/drone-racing.md). Accelerations, so mass is 1.
    public sealed class DroneBody
    {
        public const float Gravity = 9.81f;
        // All four propellers flat out, in g; boost lets the motors take everything the battery has.
        public const float Strongest = 10f, Usual = 0.7f;
        public const float Hover = 1f / Strongest;
        // A propeller moving up through the air this fast has nothing left to push against (m/s).
        const float k_PropSpeed = 62f;
        const float k_RotorDrag = 0.22f, k_EdgeDrag = 0.006f, k_FlatDrag = 0.012f;
        // How fast one side's motors flat out against the other's would spin it up (rad/s2).
        const float k_Twist = 420f, k_YawTwist = 70f;
        const float k_SpinUp = 0.028f, k_SpinDown = 0.045f, k_Idle = 0.012f;
        // How hard it is to turn, against its weight (m2), and the parts that touch things.
        const float k_Inertia = 0.035f, k_Tip = 0.25f, k_TipRadius = 0.1f;
        public const float Belly = 0.25f;

        // Where each motor sits: front left, front right, back left, back right. Neighbours spin opposite ways.
        static readonly float[] s_X = { -1f, 1f, -1f, 1f }, s_Z = { 1f, 1f, -1f, -1f }, s_Turn = { 1f, -1f, -1f, 1f };
        static readonly float[] s_Mix = new float[4];

        public Vector3 Position, Velocity;
        public Quaternion Attitude = Quaternion.identity;
        // Turning, about its own axes (rad/s): x nose down, y nose right, z right side up.
        public Vector3 Spin;
        // Each motor's share of its most, 0..1.
        public readonly float[] Motors = { Hover, Hover, Hover, Hover };
        public Vector3 Wind;
        // The battery gives less when worked hard, and as it empties: 1 is fresh.
        public float Battery { get; private set; } = 1f;
        float m_Used, m_Load;
        Vector3 m_Wash;
        uint m_Seed = 90017u;

        public Vector3 Up => Attitude * Vector3.up;

        public void Rest(Vector3 position, float yaw)
        {
            Position = position;
            Velocity = Spin = m_Wash = Vector3.zero;
            Attitude = Quaternion.Euler(0f, yaw, 0f);
            for (var i = 0; i < 4; i++)
                Motors[i] = Hover;
        }

        static float Inflow(float up) => Mathf.Clamp(1f - up / k_PropSpeed, 0f, 1.25f);

        // What the air does to it at this speed and angle: the propellers drag edge-on, the body most when flat-on.
        public static Vector3 Drag(Vector3 air, Quaternion attitude)
        {
            var own = Quaternion.Inverse(attitude) * air;
            var speed = own.magnitude;
            return attitude * new Vector3(-own.x * (k_RotorDrag + k_EdgeDrag * speed), -own.y * k_FlatDrag * speed, -own.z * (k_RotorDrag + k_EdgeDrag * speed));
        }

        // How it must be tilted to be speeding up like this at this velocity, nose toward the heading.
        public static Quaternion Lean(Vector3 acceleration, Vector3 velocity, float heading)
        {
            var attitude = Quaternion.Euler(0f, heading, 0f);
            for (var i = 0; i < 3; i++)
                attitude = Facing(acceleration + Vector3.up * Gravity - Drag(velocity, attitude), heading);
            return attitude;
        }

        // Turned to the heading, then tilted straight over until its propellers push that way: good at any tilt but upside down.
        public static Quaternion Facing(Vector3 up, float heading) => Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, heading, 0f);

        // The share of all four motors that pushes this hard (m/s2) in the air it is moving through.
        public float ShareFor(float push) => push / (Strongest * Gravity * Mathf.Max(0.12f, Inflow(Vector3.Dot(Velocity - Wind, Up))));

        // The hardest it can push just now (m/s2).
        public float Most(bool boost) => (boost ? 1f : Usual) * 0.92f * Strongest * Gravity * Battery * Mathf.Max(0.12f, Inflow(Vector3.Dot(Velocity - Wind, Up)));

        float Noise()
        {
            m_Seed ^= m_Seed << 13;
            m_Seed ^= m_Seed >> 17;
            m_Seed ^= m_Seed << 5;
            return m_Seed / 2147483648f - 1f;
        }

        // share: how hard all four push together. turning: the spin the pilot asks for (rad/s, own axes).
        // push: anything else pulling on it (m/s2). Dead: the motors have stopped.
        public void Step(float dt, float share, Vector3 turning, bool boost, bool dead, Vector3 push)
        {
            // The flight controller: turn by driving some motors harder than others, as far as they will go.
            var need = turning - Spin;
            var x = Mathf.Clamp(need.x * 18f / k_Twist, -0.35f, 0.35f);
            var y = Mathf.Clamp(need.y * 9f / k_YawTwist, -0.2f, 0.2f);
            var z = Mathf.Clamp(need.z * 18f / k_Twist, -0.35f, 0.35f);
            float low = 0f, high = 0f, most = boost ? 1f : Usual;
            for (var i = 0; i < 4; i++)
            {
                s_Mix[i] = -s_Z[i] * x + s_X[i] * z + s_Turn[i] * y;
                low = Mathf.Min(low, s_Mix[i]);
                high = Mathf.Max(high, s_Mix[i]);
            }
            var fit = Mathf.Min(1f, (most - k_Idle) / Mathf.Max(high - low, 1e-4f));
            // Turning comes first: the push gives way to it, as on a real one.
            share = Mathf.Clamp(share, k_Idle - low * fit, most - high * fit);
            float sum = 0f;
            var twist = Vector3.zero;
            for (var i = 0; i < 4; i++)
            {
                var want = dead ? 0f : share + s_Mix[i] * fit;
                Motors[i] += (want - Motors[i]) * (1f - Mathf.Exp(-dt / (want > Motors[i] ? k_SpinUp : k_SpinDown)));
                sum += Motors[i] / 4f;
                twist += new Vector3(-s_Z[i] * k_Twist, s_Turn[i] * k_YawTwist, s_X[i] * k_Twist) * (Motors[i] / 4f);
            }

            m_Load += (sum - m_Load) * (1f - Mathf.Exp(-dt * 2f));
            m_Used += sum * dt;
            Battery = 1f - 0.05f * m_Load - 0.03f * Mathf.Clamp01(m_Used / 40f);

            var air = Velocity - Wind;
            var rising = Vector3.Dot(air, Up);
            var thrust = sum * Strongest * Gravity * Battery * Inflow(rising);
            // Dropping into its own wash, the propellers bite on churned air and it shudders; moving along, it
            // leaves the wash behind.
            var churn = dead ? 0f : Mathf.InverseLerp(-2.5f, -10f, rising) * Mathf.InverseLerp(16f, 5f, (air - Up * rising).magnitude) * Mathf.Clamp01(sum * 5f);
            m_Wash += (new Vector3(Noise(), Noise() * 0.3f, Noise()) * (150f * churn) - m_Wash) * (1f - Mathf.Exp(-dt * 50f));

            Velocity += (Up * thrust + Vector3.down * Gravity + Drag(air, Attitude) + push) * dt;
            Position += Velocity * dt;
            Spin += (twist + m_Wash - Spin * 0.6f) * dt;
            var rate = Spin.magnitude;
            if (rate > 40f)
                Spin *= 40f / rate;
            if (rate > 1e-5f)
                Attitude = Quaternion.Normalize(Attitude * Quaternion.AngleAxis(Mathf.Min(rate, 40f) * dt * Mathf.Rad2Deg, Spin / rate));
        }

        // The parts that can touch something: the belly, then the four propeller guards.
        public const int Parts = 5;
        public Vector3 Part(int i, out float radius)
        {
            radius = i == 0 ? Belly : k_TipRadius;
            return i == 0 ? Position : Position + Attitude * new Vector3(s_X[i - 1] * k_Tip, 0f, s_Z[i - 1] * k_Tip);
        }

        // A part of it has gone this deep into something solid: out it comes, bounced, dragged and spun by the
        // knock, more the further from the middle it was struck. Gives the speed it struck at.
        public float Knock(Vector3 part, float radius, Vector3 away, float depth)
        {
            Position += away * depth;
            var arm = part - away * radius - Position;
            var spin = Attitude * Spin;
            var moving = Velocity + Vector3.Cross(spin, arm);
            var into = -Vector3.Dot(moving, away);
            if (into <= 0f)
                return 0f;
            var bite = Vector3.Cross(arm, away);
            var knock = (into > 0.6f ? 1.38f : 1f) * into / (1f + bite.sqrMagnitude / k_Inertia);
            var hit = away * knock;
            var slide = moving + away * into;
            var sliding = slide.magnitude;
            if (sliding > 0.01f)
            {
                var along = slide / sliding;
                bite = Vector3.Cross(arm, along);
                hit -= along * Mathf.Min(0.35f * knock, sliding / (1f + bite.sqrMagnitude / k_Inertia));
            }
            Velocity += hit;
            Spin = Quaternion.Inverse(Attitude) * (spin + Vector3.Cross(arm, hit) / k_Inertia);
            return into;
        }
    }
}
