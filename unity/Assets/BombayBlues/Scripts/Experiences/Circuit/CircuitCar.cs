using UnityEngine;

namespace BombayBlues.Experiences
{
    // How a single-seater moves: a body on four springs, four tyres that each have only so much grip, an engine with
    // gears, brakes that can lock a wheel, air that pushes the car down and holds it back. All forces come from the tyres,
    // the air, slopes and hits; nothing is on rails. The circuit is asked for height, kerbs and what the ground is.
    // Angles in radians, speeds in m/s, right and forward positive.
    public sealed partial class CircuitCar
    {
        public const float FrontAxle = 1.96f, RearAxle = -1.64f;    // from the middle of the weight, which sits 1.96 m behind the front axle
        const float k_Dry = 740f, k_Turn = 1050f, k_Pitch = 950f, k_Roll = 210f, k_High = 0.27f, k_Gravity = 9.81f;
        const float k_Track = 0.78f, k_Wheel = 0.36f, k_Step = 1f / 960f;
        const float k_Spring = 135000f, k_Damper = 8200f, k_Travel = 0.075f;
        const float k_Drag = 0.88f, k_Down = 2.55f, k_FrontShare = 0.44f;     // half air density times area
        const float k_Power = 735000f, k_MostBrake = 15500f, k_FrontBrake = 0.57f;
        const float k_Back = 30f / 3.6f, k_BackPush = 9000f;                  // reverse: m/s and N at most
        static readonly float[] s_Gears = { 27f, 38f, 49f, 59f, 69f, 79f, 88f, 98f };   // m/s at 12,000 a minute

        public struct Wheel
        {
            public float Spin, Turned, Load, Squash, Slip, SlipAngle, Sliding, Ground;   // Squash: how far its spring is pressed (m); Sliding: 0 gripping, 1 far past it
            public float Wear, Heat, Disc, Pads, Arm, Toe;     // 0 new .. 1 bald; tyre and brake disc (C); 1 whole .. 0 gone; how far it points off straight
            public bool Burst, Lost;
            public CircuitGround On;
            internal float Lag, LagSide;
        }

        // Where a hit was, which way it pushes, how hard, and how fast the car scrapes along.
        public struct Bump
        {
            public Vector3 At, Away;
            public float Into, Along;
            public bool Wall;
        }

        // What the driver asks for.
        public float Throttle, Brake, Steer;      // Steer: -1 left .. 1 right
        public float? Hand;                       // how far you hold the steering wheel over, -1 .. 1, for it to be seen; null: a pilot drives
        public bool Reverse { get; private set; } // the engine drives it backwards
        public bool Drifting, Help = true;        // Help: no wheelspin or locked wheels unless drifting

        public readonly Wheel[] Wheels = new Wheel[4];     // front left, front right, back left, back right
        public Vector3 At { get; private set; }            // under the middle of the weight, on the level (y is always 0; the wheels know the ground's height)
        public float Yaw, Forward, Sideways, Turning;
        public float Lift, Nose, Lean;                     // the body on its springs: height, nose up, right side down
        float m_LiftRate, m_NoseRate, m_LeanRate, m_Shift, m_Loose;   // loose: 0 gripping .. 1 drifting, never at once
        public float Round { get; private set; }           // metres round the circuit
        public float Across { get; private set; }
        public int Gear { get; private set; } = 1;
        public float Revs { get; private set; }            // 0..1
        public float Wheeled { get; private set; }         // the front wheels' angle
        public Vector3 Push { get; private set; }          // what the driver feels (m/s2): right, up, forward
        public float Hit { get; set; }                     // the hardest hit since it was last read (m/s)
        public Bump Struck;                                // the hardest hit since CircuitDust last saw one
        public float Wet;
        readonly CircuitLine m_Line;
        bool m_Pitted;                                     // on the garages' side of the pit wall; only its open ends let you change sides

        float Mass => k_Dry + Fuel;

        public CircuitCar(CircuitLine line)
        {
            m_Line = line;
            Fresh(CircuitTyre.Hard, Tank);
        }

        public bool Shifting => m_Shift > 0f;
        public float Speed => Mathf.Sqrt(Forward * Forward + Sideways * Sideways);
        public float Slide => Speed < 3f ? 0f : Mathf.Atan2(Sideways, Mathf.Abs(Forward));
        public Vector3 Ahead => new(Mathf.Sin(Yaw), 0f, Mathf.Cos(Yaw));
        public Vector3 Right => new(Mathf.Cos(Yaw), 0f, -Mathf.Sin(Yaw));
        public Vector3 Going => Ahead * Forward + Right * Sideways;

        public void Put(float round, float across, float speed)
        {
            var along = m_Line.Along(round);
            (Round, Across) = (round, across);
            m_Pitted = across < -m_Line.Base - 0.25f;
            At = Vector3.Scale(m_Line.Point(round, across), new Vector3(1f, 0f, 1f));
            Yaw = Mathf.Atan2(along.x, along.z);
            (Forward, Sideways, Turning) = (speed, 0f, speed * m_Line.Bend(round));
            Nose = Mathf.Asin(along.y);
            Lean = m_Line.Height(round, across - 0.5f) - m_Line.Height(round, across + 0.5f);
            Lift = m_Line.Height(round, across) + k_Travel - Mass * k_Gravity / (4f * k_Spring);
            (m_LiftRate, m_NoseRate, m_LeanRate) = (along.y * speed, 0f, 0f);
            (Gear, Reverse) = (1, false);
            while (Gear < 8 && speed > s_Gears[Gear - 1] * 0.92f)
                Gear++;
            for (var i = 0; i < 4; i++)
                (Wheels[i].Spin, Wheels[i].Lag, Wheels[i].LagSide, Wheels[i].Slip, Wheels[i].SlipAngle, Wheels[i].Sliding, Wheels[i].Squash) = (speed / k_Wheel, 0f, 0f, 0f, 0f, 0f, 0f);
        }

        // Car and driven wheels all but still: after pushing against a wall they may be spinning on.
        public bool Stands => Speed < 0.6f && Mathf.Abs(Wheels[2].Spin) + Mathf.Abs(Wheels[3].Spin) < 6f;

        // Into reverse or out of it, with nothing left in the tyres of the way they pushed before.
        public void Shift(bool back)
        {
            if (Reverse == back)
                return;
            Reverse = back;
            for (var i = 0; i < 4; i++)
                Wheels[i].Lag = 0f;
        }

        // A small step sideways, for a rival boxed in behind a dead car.
        public void Edge(float metres) => At += Right * metres;

        // Small ripples no eye can see but every spring feels, blocks on the kerbs, and rough ground beyond.
        static float Rough(float s, float x, CircuitGround on) => on switch
        {
            CircuitGround.Kerb => 0.020f * Mathf.Abs(Mathf.Sin(s * 1.96f)) + 0.012f,
            CircuitGround.Grass => 0.022f * Mathf.Sin(s * 1.7f + x) + 0.016f * Mathf.Sin(s * 4.1f + x * 2.3f),
            CircuitGround.Gravel => 0.030f * Mathf.Sin(s * 2.3f + x * 1.4f) + 0.014f * Mathf.Sin(s * 6.7f),
            _ => 0.0045f * Mathf.Sin(s * 0.41f + x * 0.8f) + 0.0022f * Mathf.Sin(s * 1.33f + x * 1.9f) + 0.0012f * Mathf.Sin(s * 3.7f - x * 2.6f),
        };

        // A tyre's grip against how hard it is asked: rises to 1 at 1, then lets go and settles lower.
        static float Curve(float s) => Mathf.Sin(1.45f * Mathf.Atan(1.88f * s));

        // How far past its grip the engine has a wheel. Hardly rolling, only how fast it spins counts: a car standing across a
        // slope leans on its tyres, and that must not cut its power.
        float Spinning(int wheel, float rolls) => Mathf.Lerp(Mathf.Max(0f, (Wheels[wheel].Spin * k_Wheel - Forward) * (Reverse ? -1f : 1f)) * 0.42f, Wheels[wheel].Sliding, rolls);

        public void Move(float seconds)
        {
            m_Loose = Mathf.MoveTowards(m_Loose, Drifting ? 1f : 0f, seconds * (Drifting ? 3.5f : 1.6f));
            var steps = Mathf.Max(1, Mathf.RoundToInt(seconds / k_Step));
            var dt = seconds / steps;
            Vector3 felt = default;
            // The circuit under each wheel now, and how it changes as the car moves over it.
            (Round, Across) = m_Line.Locate(At, Round);
            var way = m_Line.Along(Round);
            var off = Yaw - Mathf.Atan2(way.x, way.z);
            float C = Mathf.Cos(off), S = Mathf.Sin(off);
            var kerb = 0f;
            for (var k = -24f; k <= 24f; k += 8f)
                if (Mathf.Abs(m_Line.Bend(Round + k)) > Mathf.Abs(kerb))
                    kerb = m_Line.Bend(Round + k);
            kerb = Mathf.Abs(kerb) > 0.0045f ? Mathf.Sign(kerb) : 0f;
            var bend = m_Line.Bend(Round);
            System.Span<float> rubbed = stackalloc float[4], stopped = stackalloc float[4], hold0 = stackalloc float[4], bites = stackalloc float[4];
            float mass = Mass, pulls = Pulls, front = Mathf.Lerp(0.30f, 1f, FrontWing), rear = Mathf.Lerp(0.40f, 1f, RearWing);
            var (rubber, water, _, _) = s_Tyres[(int)Tyre];
            System.Span<float> s0 = stackalloc float[4], x0 = stackalloc float[4], h0 = stackalloc float[4], hs = stackalloc float[4], hx = stackalloc float[4];
            for (var i = 0; i < 4; i++)
            {
                float f = i < 2 ? FrontAxle : RearAxle, r = i % 2 == 0 ? -k_Track : k_Track;
                s0[i] = Round + f * C - r * S;
                x0[i] = Across + f * S + r * C - 0.5f * bend * f * f;
                h0[i] = m_Line.Height(s0[i], x0[i]);
                hs[i] = (m_Line.Height(s0[i] + 1f, x0[i]) - m_Line.Height(s0[i] - 1f, x0[i])) / 2f;
                hx[i] = m_Line.Height(s0[i], x0[i] + 0.5f) - m_Line.Height(s0[i], x0[i] - 0.5f);
                Wheels[i].On = m_Line.On(s0[i], x0[i], kerb);
                hold0[i] = Wheels[i].Burst ? 0.42f : Wheels[i].Lost ? 0.30f : rubber * Held(Wheels[i]);
                bites[i] = Bites(Wheels[i]);
            }
            float movedS = 0f, movedX = 0f;

            // Hands turn less at speed; the wheel itself can only be turned so fast.
            var most = Mathf.Lerp(0.36f, 0.075f, Mathf.InverseLerp(8f, 80f, Speed));
            var want = Mathf.Clamp(Steer, -1f, 1f) * most;
            if (Help && Speed > 6f && !Reverse)
            {
                // Steers into a slide, as a driver does. A few degrees are only how a tyre corners: they are no slide, and
                // catching those turned the wheels back against the player's own key.
                var slid = Mathf.Sign(Slide) * Mathf.Max(0f, Mathf.Abs(Slide) - Mathf.Lerp(0.10f, 0f, m_Loose));
                want = Mathf.Clamp(Mathf.Lerp(want, Steer * 0.15f, m_Loose) + slid * Mathf.Lerp(0.8f, 1f, m_Loose), -0.50f, 0.50f);
            }
            // How fast the car should come round: as the driver steers, and along the road only in a drift.
            var asked = Forward * Mathf.Lerp(Mathf.Clamp(Steer, -1f, 1f) * most / (3.6f * (1f + Speed * Speed * 0.00012f)), bend, m_Loose);
            // A bent arm pulls, but never as hard as you can steer: at speed the wheels turn far less too.
            var pulled = Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(8f, 60f, Speed));
            // Nobody stays stuck: at walking pace the tyres dig in and the ground lets go, whatever it is.
            var crawl = Mathf.Clamp01(Throttle * 2f) * Mathf.InverseLerp(7f, 4f, Speed);
            // Rubber gives like a spring, and near standstill only its own damping stops the car rocking on it.
            var rolls = Mathf.InverseLerp(3f, 6f, Speed);
            var calm = 0.04f * Mathf.InverseLerp(6f, 2f, Speed);
            for (var n = 0; n < steps; n++)
            {
                Wheeled = Mathf.MoveTowards(Wheeled, want, 2.6f * dt);
                float fx = 0f, fy = 0f, turn = 0f, up = 0f, nose = 0f, lean = 0f;
                // The engine, through whichever gear.
                var spin = Mathf.Max(0f, (Wheels[2].Spin + Wheels[3].Spin) / (Reverse ? -2f : 2f));
                m_Shift -= dt;
                if (Reverse)
                    Gear = 1;
                else if (m_Shift < -0.12f && Gear < 8 && spin * k_Wheel > s_Gears[Gear - 1] * 0.975f && (Throttle > 0.3f || spin * k_Wheel > s_Gears[Gear - 1]))
                    (Gear, m_Shift) = (Gear + 1, 0.045f);
                else if (m_Shift < -0.10f && Gear > 1 && spin * k_Wheel < s_Gears[Gear - 2] * (Throttle > 0.5f ? 0.72f : 0.80f))
                    (Gear, m_Shift) = (Gear - 1, 0.035f);
                var limit = (Reverse ? k_Back : s_Gears[Gear - 1]) / k_Wheel;
                Revs = Mathf.MoveTowards(Revs, Mathf.Clamp(Mathf.Max(spin / limit, 0.28f + (Speed < 6f ? 0.45f * Throttle : 0f)), 0f, 1.02f), 9f * dt);
                var turning = spin / limit;
                var pull = k_Power * pulls / Mathf.Max(spin, limit * 0.80f) * Mathf.Lerp(0.62f, 1f, Mathf.Clamp01(turning / 0.6f)) * (turning > 1f ? 0f : 1f);
                var open = Throttle;
                if (Help)
                    open *= Drifting ? 1f - 0.9f * Mathf.InverseLerp(0.10f, 0.28f, Mathf.Max(Wheels[2].Lag, Wheels[3].Lag)) : 1f - Mathf.InverseLerp(0.85f, 1.7f, Mathf.Max(Spinning(2, rolls), Spinning(3, rolls)));
                if (Limiter)
                    open *= Mathf.InverseLerp(22.3f, 21.6f, Forward);
                var drive = m_Shift > 0f ? 0f : pull * open - (1f - Throttle) * 42f * limit / 20f * Mathf.Clamp01(spin / 20f);
                if (Reverse)
                    drive = (1f - Throttle) * 300f * Mathf.Clamp01(spin / 5f) - k_BackPush * k_Wheel * Mathf.Min(1f, pulls) * open * Mathf.InverseLerp(1f, 0.8f, turning);
                var air = Forward * Mathf.Abs(Forward);
                var straight = Mathf.Cos(Slide);
                var press = k_Down * Forward * Forward * straight * straight;
                float ahead = press * k_FrontShare * front, behind = press * (1f - k_FrontShare) * rear;
                for (var i = 0; i < 4; i++)
                {
                    ref var w = ref Wheels[i];
                    float f = i < 2 ? FrontAxle : RearAxle, r = i % 2 == 0 ? -k_Track : k_Track;
                    var x = x0[i] + movedX;
                    w.Ground = h0[i] + hs[i] * movedS + hx[i] * movedX + Rough(s0[i] + movedS, x, w.On);
                    // A burst tyre runs on its rim; with no wheel the car drags its corner.
                    var tall = w.Lost ? 0.19f : w.Burst ? 0.075f + 0.02f * Mathf.Sin(w.Turned * 3f) : 0f;
                    // The spring.
                    var squash = Mathf.Max(0f, w.Ground + k_Travel - tall - (Lift + f * Nose - r * Lean));
                    var speed = (squash - w.Squash) / dt;
                    w.Load = squash <= 0f ? 0f : Mathf.Max(0f, k_Spring * squash + Mathf.Clamp(k_Damper * speed, -9000f, 9000f) + (squash > 0.07f ? (squash - 0.07f) * 900000f : 0f));
                    w.Squash = squash;
                    // The tyre.
                    var steer = (i < 2 ? Wheeled : 0f) + w.Toe * pulled;
                    float cs = Mathf.Cos(steer), ss = Mathf.Sin(steer);
                    float u = Forward - Turning * r, v = Sideways + Turning * f, along = u * cs + v * ss, side = v * cs - u * ss;
                    var (grip, hold) = w.On switch { CircuitGround.Kerb => (0.92f, 60f), CircuitGround.Grass => (0.42f, 420f), CircuitGround.Gravel => (0.48f, 2100f), _ => (1f, 32f) };
                    grip *= hold0[i];
                    hold += w.Lost ? 3600f : w.Burst ? 850f : 0f;
                    if (Wet > 0f)
                        grip *= 1f - Wet * ((w.On == CircuitGround.Road ? water : 0.14f + water) + 0.10f * Mathf.InverseLerp(45f, 85f, Mathf.Abs(u)));
                    if (crawl > 0f && !w.Lost)
                        (grip, hold) = (Mathf.Max(grip, 0.62f * crawl), Mathf.Lerp(hold, Mathf.Min(hold, 420f), crawl));
                    grip *= (i < 2 ? 1.78f : 1.86f) * Mathf.Clamp(1f - 0.034f * (w.Load / 2000f - 1f), 0.6f, 1.05f);
                    var hang = i >= 2 ? 1f - 0.08f * m_Loose : 1f;
                    var rolling = Mathf.Abs(along);
                    w.Lag = Mathf.Clamp((w.Lag + dt * (w.Spin * k_Wheel - along) / 0.22f) / (1f + dt * rolling / 0.22f), -4f, 4f);
                    w.LagSide = Mathf.Clamp((w.LagSide + dt * side / 0.28f) / (1f + dt * rolling / 0.28f), -4f, 4f);
                    (w.Slip, w.SlipAngle) = (w.Lag, Mathf.Atan(w.LagSide));
                    float sx = (w.Lag + calm * (w.Spin * k_Wheel - along)) / 0.095f, sy = (w.LagSide + calm * side) / ((i < 2 ? 0.105f : 0.100f) * hang), all = Mathf.Sqrt(sx * sx + sy * sy);
                    w.Sliding = all;
                    var force = grip * w.Load * Curve(all) / Mathf.Max(all, 1e-4f);
                    float px = force * sx, py = -force * sy * hang;
                    // The wheel itself: driven, braked, turned by the road.
                    var heavy = i < 2 ? 1.15f : 2.1f;
                    var twist = i < 2 ? 0f : drive / 2f + Mathf.Clamp((Wheels[5 - i].Spin - w.Spin) * 260f, -900f, 900f);
                    if (w.Lost)
                        twist = 0f;
                    var stop = Brake * bites[i] * k_MostBrake * (i < 2 ? k_FrontBrake : 1f - k_FrontBrake) / 2f * k_Wheel * Mathf.Clamp(0.55f + Mathf.Abs(Forward) / 60f, 0.55f, 1.9f);
                    if (Help && !Drifting)
                        stop *= 1f - 0.93f * Mathf.InverseLerp(-0.085f, -0.15f, w.Lag);
                    stopped[i] += stop * Mathf.Abs(w.Spin) * dt;
                    rubbed[i] += (Mathf.Abs(px * (w.Spin * k_Wheel - along)) + Mathf.Abs(py * side)) * dt;
                    stop += hold * 0.5f * k_Wheel;
                    w.Spin += (twist - px * k_Wheel) / heavy * dt;
                    var slow = stop / heavy * dt;
                    w.Spin = Mathf.Abs(w.Spin) <= slow ? 0f : w.Spin - Mathf.Sign(w.Spin) * slow;
                    w.Turned = Mathf.Repeat(w.Turned + w.Spin * dt, 2f * Mathf.PI);
                    // Onto the car; slopes push too, since the ground pushes straight out of itself.
                    float bx = px * cs - py * ss - w.Load * (hs[i] * C + hx[i] * S), by = px * ss + py * cs - w.Load * (hx[i] * C - hs[i] * S);
                    // Torn rubber beats the road and the floor scrapes on that side, whatever weight is on it.
                    if (w.Burst || w.Lost)
                        bx -= (w.Lost ? 2200f : 1300f) * Mathf.Clamp(u / 15f, -1f, 1f);
                    fx += bx;
                    fy += by;
                    turn += f * by - r * bx;
                    up += w.Load;
                    nose += w.Load * f;
                    lean -= w.Load * r;
                }
                fx -= k_Drag * air * (1f + 0.5f * Mathf.Abs(Slide));
                fy -= 1.6f * Sideways * Mathf.Abs(Sideways);
                turn -= 900f * Turning * Mathf.Clamp01(Speed / 20f);
                if (Help && Speed > 9f)
                {
                    // Drifting: holds the tail out at a driver's angle. Gripping: catches it before it comes round,
                    // and stops turning when the driver does.
                    var aim = -Mathf.Sign(Mathf.Abs(Steer) > 0.08f ? Steer : -Slide) * Mathf.Lerp(0.26f, 0.50f, Mathf.Abs(Steer)) * m_Loose;
                    var free = Mathf.Lerp(0.10f, 0f, m_Loose);
                    var off1 = Slide - aim;
                    off1 = Mathf.Sign(off1) * Mathf.Max(0f, Mathf.Abs(off1) - free);
                    var hurry = Mathf.Lerp(Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(0.05f, 0.25f, Mathf.Abs(off1))), 1f, m_Loose);
                    turn += Mathf.Clamp(off1 * 70000f - (Turning - asked) * 15000f * hurry, -32000f, 32000f);
                }
                // Standing with the brakes on, it stands.
                if (Speed < 1f && Brake > 0.1f)
                {
                    fx -= Forward * 9000f;
                    fy -= Sideways * 9000f;
                }
                up += -mass * k_Gravity - ahead - behind;
                nose += -(ahead * FrontAxle + behind * RearAxle) + fx * k_High;
                lean -= fy * k_High;
                felt += new Vector3(fy, up, fx) / mass;
                var (f0, g0) = (Forward, Sideways);
                Forward += (fx / mass + Turning * g0) * dt;
                Sideways += (fy / mass - Turning * f0) * dt;
                Turning += turn / k_Turn * dt;
                m_LiftRate += up / mass * dt;
                m_NoseRate += (nose / k_Pitch - 1.5f * m_NoseRate) * dt;
                m_LeanRate += (lean / k_Roll - 1.5f * m_LeanRate) * dt;
                Lift += m_LiftRate * dt;
                Nose += m_NoseRate * dt;
                Lean += m_LeanRate * dt;
                Yaw += Turning * dt;
                At += Going * dt;
                movedS += (Forward * C - Sideways * S) * dt;
                movedX += (Forward * S + Sideways * C) * dt;
            }
            Push = felt / steps;
            Suffer(seconds, rubbed, stopped);
            Walls(seconds);
        }

        // The body's frame on its springs, and the plane its wheels stand on: the two move separately.
        public float RoadNose => (Wheels[0].Ground + Wheels[1].Ground - Wheels[2].Ground - Wheels[3].Ground) / (2f * (FrontAxle - RearAxle));
        public float RoadLean => (Wheels[0].Ground - Wheels[1].Ground + Wheels[2].Ground - Wheels[3].Ground) / (4f * k_Track);
        public float RoadHigh => (Wheels[0].Ground + Wheels[1].Ground) / 2f * -RearAxle / (FrontAxle - RearAxle) + (Wheels[2].Ground + Wheels[3].Ground) / 2f * FrontAxle / (FrontAxle - RearAxle);
        public static float Rest => k_Travel - (k_Dry + Tank) * k_Gravity / (4f * k_Spring);

        static readonly Vector2[] s_Corners = { new(-0.95f, 2.85f), new(0.95f, 2.85f), new(-0.95f, -2.2f), new(0.95f, -2.2f) };

        void Walls(float seconds)
        {
            (Round, Across) = m_Line.Locate(At, Round);
            if (!m_Line.Parted(Round))
                m_Pitted = Across < -m_Line.Base - 0.25f;
            if (Mathf.Abs(Across) < 6f && !m_Pitted)
                return;
            var touching = 0;
            foreach (var corner in s_Corners)
            {
                var out1 = Right * corner.x + Ahead * corner.y;
                var (s, x) = m_Line.Locate(At + out1, Round);
                var side = x < 0f ? -1 : 1;
                var deep = Mathf.Abs(x) - m_Line.Wall(s, side);
                // The wall between road and pits holds from both sides.
                if (side < 0 && m_Line.Parted(s))
                    if (!m_Pitted)
                        deep = -x - m_Line.Base;
                    else if (m_Line.Base + 0.8f + x is var back && back > deep)
                        (deep, side) = (back, 1);
                deep += 0.05f;
                if (deep <= 0f)
                    continue;
                // No further back than it can have come since the last time.
                deep = Mathf.Min(deep, (Speed + Mathf.Abs(Turning) * 3f) * seconds + 0.3f);
                var along = m_Line.Along(s);
                var into = new Vector3(along.z, 0f, -along.x).normalized * side;
                At -= into * deep;
                Knock(out1, -into, 0.18f, 0.32f, Vector3.zero, wall: true);
                touching = corner.x < 0f ? -1 : 1;
            }
            // Leaning on a wall grinds the car away.
            if (touching == 0)
                return;
            // But never through: that takes a crash.
            var ground = Speed * seconds * 0.0005f * k_Rate;
            int side1 = touching < 0 ? 0 : 1;
            FrontWing = Mathf.Max(Mathf.Min(FrontWing, 0.4f), FrontWing - ground);
            Radiator[side1] = Mathf.Max(Mathf.Min(Radiator[side1], 0.6f), Radiator[side1] - ground * 0.5f);
            Wheels[side1].Wear = Mathf.Max(Wheels[side1].Wear, Mathf.Min(Wheels[side1].Wear + ground, 0.9f));
        }

        // One hit at a point: away from it, a little bounce, and scrape along it. Returns the push it gave (N s).
        Vector3 Knock(Vector3 from, Vector3 away, float bounce, float scrape, Vector3 other, float heavier = 0f, float turnier = 0f, bool wall = false)
        {
            var speed = Going + Turning * new Vector3(from.z, 0f, -from.x) - other;
            var into = -Vector3.Dot(speed, away);
            if (into <= 0f)
                return default;
            var arm = Vector3.Cross(from, away).y;
            var push = (1f + (into > 1f ? bounce : 0f)) * into / (1f / Mass + arm * arm / k_Turn + heavier + turnier);
            var rub = speed + away * into;
            var total = away * push - rub.normalized * Mathf.Min(scrape * push, rub.magnitude * Mass * 0.5f);
            Shove(from, total);
            Hit = Mathf.Max(Hit, into);
            Break(into, Vector3.Dot(from, Right), Vector3.Dot(from, Ahead), Vector3.Dot(away, Right));
            if (into > Struck.Into)
                Struck = new Bump { At = new Vector3(At.x + from.x, Wheels[0].Ground, At.z + from.z), Away = away, Into = into, Along = rub.magnitude, Wall = wall };
            return total;
        }

        void Shove(Vector3 from, Vector3 push)
        {
            Forward += Vector3.Dot(push, Ahead) / Mass;
            Sideways += Vector3.Dot(push, Right) / Mass;
            Turning += Vector3.Cross(from, push).y / k_Turn;
            m_LeanRate += Mathf.Clamp(Vector3.Dot(push, Right) / Mass * 0.35f, -1.2f, 1.2f);
            m_NoseRate += Mathf.Clamp(Vector3.Dot(push, Ahead) / Mass * 0.06f, -0.5f, 0.5f);
        }

        static readonly float[] s_Rounds = { 2.1f, 0.45f, -1.35f };

        // Two cars: three round shapes each. What one gets, the other gives. Returns how hard they met (m/s), 0 if they didn't.
        public static float Meet(CircuitCar a, CircuitCar b)
        {
            if ((a.At - b.At).sqrMagnitude > 49f)
                return 0f;
            var met = 0f;
            foreach (var i in s_Rounds)
                foreach (var j in s_Rounds)
                {
                    Vector3 pa = a.Ahead * i, pb = b.Ahead * j, gap = a.At + pa - b.At - pb;
                    gap.y = 0f;
                    var deep = 1.84f - gap.magnitude;
                    if (deep <= 0f)
                        continue;
                    var away = gap.sqrMagnitude > 1e-4f ? gap.normalized : a.Right;
                    a.At += away * (deep * 0.5f);
                    b.At -= away * (deep * 0.5f);
                    Vector3 fa = pa - away * 0.92f, fb = pb + away * 0.92f;
                    var arm = Vector3.Cross(fb, away).y;
                    var push = a.Knock(fa, away, 0.2f, 0.25f, b.Going + b.Turning * new Vector3(fb.z, 0f, -fb.x), 1f / b.Mass, arm * arm / k_Turn);
                    if (push == default)
                        continue;
                    b.Shove(fb, -push);
                    var hard = push.magnitude / b.Mass;
                    b.Hit = Mathf.Max(b.Hit, hard);
                    b.Break(hard, Vector3.Dot(fb, b.Right), Vector3.Dot(fb, b.Ahead), -Vector3.Dot(away, b.Right));
                    met = Mathf.Max(met, hard);
                }
            return met;
        }
    }

    public enum CircuitGround { Road, Kerb, Grass, Gravel }

    // The driver's head: heavy, on a neck. It lags behind the car, so braking throws it forward and corners pull it out.
    public sealed class CircuitHead
    {
        public Vector3 Off { get; private set; }     // from where it rests in the cockpit (m)
        public float Tip { get; private set; }       // leaning into the corner (radians)
        Vector3 m_Going;

        public void Move(CircuitCar car, float seconds)
        {
            var push = Vector3.ClampMagnitude(car.Push, 45f);
            for (var left = seconds; left > 0f; left -= 0.004f)
            {
                var dt = Mathf.Min(left, 0.004f);
                m_Going += (-push * 0.85f - Off * 640f - m_Going * 30f) * dt;
                Off += m_Going * dt;
            }
            Off = Vector3.Min(Vector3.Max(Off, new Vector3(-0.05f, -0.035f, -0.05f)), new Vector3(0.05f, 0.035f, 0.065f));
            Tip = Mathf.Lerp(Tip, Mathf.Clamp(-push.x * 0.0022f, -0.07f, 0.07f), 1f - Mathf.Exp(-seconds * 5f));
        }
    }
}
