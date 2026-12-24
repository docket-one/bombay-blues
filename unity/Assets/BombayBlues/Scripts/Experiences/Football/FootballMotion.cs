using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // How a player moves. Every movement is a set of angles (Dof), so running, a strike and a dive blend into each
    // other. On top of them: lean from real speed, braking and turning, hips and shoulders that twist against each
    // other, a chest and arms that arrive a little late like real weight, feet that stay where they land, and a head
    // that watches the ball. +x right, +y up, +z the way the player faces.
    public sealed class FootballMotion
    {
        public enum Dof
        {
            Spin, Bank, Tumble,                              // the whole body
            Rise, Lean, HipYaw, HipRoll,                     // the hips
            ChestPitch, ChestYaw, ChestRoll, NeckPitch, NeckYaw,
            LArm, LArmOut, LArmTurn, LElbow, RArm, RArmOut, RArmTurn, RElbow,
            LHip, LOut, LTurn, LKnee, LAnkle, RHip, ROut, RTurn, RKnee, RAnkle, Count,
        }
        const int k_Count = (int)Dof.Count;

        // A signature movement: poses at times, with the plant foot's contact. Time 0 is the touch.
        public sealed class Act
        {
            public string Name;
            public float[] At;
            public float[][] Pose;
            public Vector2 LeftDown = new(9f, 9f), RightDown = new(9f, 9f);
            // A whole turn on the way through: undone unseen at the end.
            public float Turns;
            public float From => At[0];
            public float To => At[^1];
        }

        // ---- State ----
        public Vector3 Position, Velocity, LookAt;
        public float Heading;                                // degrees round y
        public Act Doing;
        public float DoingTime;
        public float Low;                                    // 0 upright, 1 a low ready stance
        public readonly Quaternion[] World = new Quaternion[13];
        public float Hips;
        public Quaternion Whole = Quaternion.identity;
        public readonly bool[] Down = new bool[2];

        readonly float[] m_Now = new float[k_Count], m_Seen = new float[k_Count], m_Rate = new float[k_Count], m_Run = new float[k_Count], m_Act = new float[k_Count];
        readonly float m_Own;
        float m_Phase, m_ActPart, m_Since, m_Turn, m_LastHeading, m_Idle;
        Vector3 m_Push;
        bool m_Started;

        public FootballMotion(int seed)
        {
            m_Own = Mathf.Repeat(seed * 0.618f, 1f);
            m_Phase = m_Own;
            m_Idle = m_Own * 20f;
        }

        // ---- The running cycle: one leg from landing (0) to landing (1). Degrees, bending forward is plus. ----
        static readonly float[] k_At = { 0f, 0.08f, 0.16f, 0.28f, 0.38f, 0.50f, 0.62f, 0.74f, 0.86f, 0.94f };
        static readonly float[] k_SprintHip = { 40f, 27f, 8f, -22f, -20f, 14f, 58f, 78f, 66f, 50f };
        static readonly float[] k_SprintKnee = { 26f, 38f, 36f, 16f, 58f, 116f, 122f, 84f, 38f, 20f };
        static readonly float[] k_SprintAnkle = { 4f, 14f, 18f, -30f, -34f, -14f, 4f, 10f, 8f, 2f };
        static readonly float[] k_JogHip = { 27f, 20f, 6f, -14f, -13f, 6f, 28f, 40f, 37f, 31f };
        static readonly float[] k_JogKnee = { 17f, 32f, 36f, 20f, 40f, 80f, 82f, 56f, 26f, 15f };
        static readonly float[] k_JogAnkle = { 6f, 10f, 18f, -20f, -22f, -8f, 4f, 8f, 8f, 6f };

        static float Cycle(float[] keys, float phase)
        {
            phase = Mathf.Repeat(phase, 1f);
            var n = k_At.Length;
            var i = n - 1;
            for (var k = 0; k < n - 1; k++)
                if (phase < k_At[k + 1])
                {
                    i = k;
                    break;
                }
            float T(int k) => k_At[(k % n + n) % n] + Mathf.Floor(k / (float)n);
            float V(int k) => keys[(k % n + n) % n];
            return Curve(T(i - 1), V(i - 1), T(i), V(i), T(i + 1), V(i + 1), T(i + 2), V(i + 2), phase);
        }

        // A smooth curve through keys at uneven times: no corner at any key.
        static float Curve(float ta, float a, float tb, float b, float tc, float c, float td, float d, float t)
        {
            var span = Mathf.Max(1e-4f, tc - tb);
            var s = Mathf.Clamp01((t - tb) / span);
            var mb = (c - a) / Mathf.Max(1e-4f, tc - ta) * span;
            var mc = (d - b) / Mathf.Max(1e-4f, td - tb) * span;
            float s2 = s * s, s3 = s2 * s;
            return (2f * s3 - 3f * s2 + 1f) * b + (s3 - 2f * s2 + s) * mb + (3f * s2 - 2f * s3) * c + (s3 - s2) * mc;
        }

        public static float Stride(float speed) => 0.95f + 0.37f * speed;

        void Run(float speed, float[] to)
        {
            Array.Clear(to, 0, k_Count);
            var fast = Mathf.InverseLerp(3.2f, 7f, speed);
            var moving = Mathf.SmoothStep(0f, 1f, speed / 2f);
            var uneven = 1f + (m_Own - 0.5f) * 0.12f;
            for (var leg = 0; leg < 2; leg++)
            {
                var phase = m_Phase + leg * 0.5f;
                var at = (int)(leg == 0 ? Dof.LHip : Dof.RHip);
                to[at] = Mathf.Lerp(Cycle(k_JogHip, phase), Cycle(k_SprintHip, phase), fast) * moving * uneven + (1f - moving) * 7f;
                to[at + 3] = Mathf.Lerp(Cycle(k_JogKnee, phase), Cycle(k_SprintKnee, phase), fast) * moving + (1f - moving) * 13f;
                to[at + 4] = Mathf.Lerp(Cycle(k_JogAnkle, phase), Cycle(k_SprintAnkle, phase), fast) * moving + (1f - moving) * 6f;
                to[at + 1] = Mathf.Lerp(7f, 1.5f, moving);
                to[at + 2] = Mathf.Lerp(12f, 3f, moving);
            }
            var turn = 2f * Mathf.PI * m_Phase;
            // The left leg is furthest forward near the end of its swing: the hips turn with it, the chest against it.
            var reach = Mathf.Cos(turn + 0.9f) * moving;
            to[(int)Dof.HipYaw] = reach * Mathf.Lerp(8f, 14f, fast);
            to[(int)Dof.ChestYaw] = -reach * Mathf.Lerp(18f, 31f, fast);
            to[(int)Dof.HipRoll] = Mathf.Sin(turn + 0.5f) * Mathf.Lerp(3f, 6f, fast) * moving;
            to[(int)Dof.ChestRoll] = -Mathf.Sin(turn + 0.5f) * Mathf.Lerp(4f, 8f, fast) * moving;
            to[(int)Dof.ChestPitch] = Mathf.Lerp(3f, 8f, fast) + Mathf.Cos(2f * turn - 0.7f) * 3f * moving;
            to[(int)Dof.Lean] = Mathf.Lerp(5f, 17f, fast) * moving + 2f;
            // Arms drive against the legs, elbows closing in front and opening behind.
            float left = -reach, right = reach, swing = Mathf.Lerp(30f, 58f, fast);
            to[(int)Dof.LArm] = left * swing - 6f * moving;
            to[(int)Dof.RArm] = right * swing - 6f * moving;
            to[(int)Dof.LArmOut] = Mathf.Lerp(9f, 15f, moving) - left * 6f;
            to[(int)Dof.RArmOut] = Mathf.Lerp(9f, 15f, moving) - right * 6f;
            to[(int)Dof.LArmTurn] = to[(int)Dof.RArmTurn] = -14f * moving;
            to[(int)Dof.LElbow] = Mathf.Lerp(22f, 86f, moving) + left * 24f;
            to[(int)Dof.RElbow] = Mathf.Lerp(22f, 86f, moving) + right * 24f;
            // Standing still is never still: weight shifts, chest breathes.
            var idle = 1f - moving;
            to[(int)Dof.HipRoll] += Mathf.Sin(m_Idle * 1.1f) * 3f * idle;
            to[(int)Dof.ChestRoll] -= Mathf.Sin(m_Idle * 1.1f) * 3.5f * idle;
            to[(int)Dof.ChestPitch] += Mathf.Sin(m_Idle * 2.3f) * 1.6f * idle;
            to[(int)Dof.ChestYaw] += Mathf.Sin(m_Idle * 0.7f + 1f) * 5f * idle;
            // A low, ready stance: hips back, arms wide.
            if (Low > 0f)
            {
                void Toward(Dof d, float value) => to[(int)d] = Mathf.Lerp(to[(int)d], value, Low * 0.85f);
                void Add(Dof d, float value) => to[(int)d] += value * Low;
                Add(Dof.Lean, 20f); Add(Dof.ChestPitch, 10f); Add(Dof.LHip, 36f); Add(Dof.RHip, 36f); Add(Dof.LKnee, 42f); Add(Dof.RKnee, 42f);
                Add(Dof.LAnkle, 10f); Add(Dof.RAnkle, 10f); Add(Dof.LOut, 12f); Add(Dof.ROut, 12f);
                Toward(Dof.LArmOut, 44f); Toward(Dof.RArmOut, 44f); Toward(Dof.LElbow, 58f); Toward(Dof.RElbow, 58f);
            }
        }

        static void Sample(Act act, float time, float[] to)
        {
            var i = 0;
            while (i < act.At.Length - 2 && time >= act.At[i + 1])
                i++;
            int a = Mathf.Max(0, i - 1), b = i, c = i + 1, d = Mathf.Min(act.At.Length - 1, i + 2);
            for (var k = 0; k < k_Count; k++)
                to[k] = Curve(act.At[a], act.Pose[a][k], act.At[b], act.Pose[b][k], act.At[c], act.Pose[c][k], act.At[d], act.Pose[d][k], time);
        }

        // ---- One step ----
        // from: part way in, when there is less time than the whole wind-up takes.
        public void Start(Act act, float from = float.MinValue)
        {
            if (Doing != null)
                m_Seen[(int)Dof.Spin] -= m_Act[(int)Dof.Spin];
            Doing = act;
            m_Since = 0f;
            DoingTime = Mathf.Clamp(from, act.From, act.To);
        }

        public void Stop()
        {
            if (Doing == null)
                return;
            m_Seen[(int)Dof.Spin] -= m_Act[(int)Dof.Spin];
            m_Act[(int)Dof.Spin] = 0f;
            Doing = null;
        }

        public void Step(float dt, Vector3 wanted, float heading)
        {
            if (!m_Started)
            {
                m_LastHeading = Heading;
                m_Started = true;
            }
            // Weight: speed is gained and lost over steps, not at once.
            var change = Vector3.ClampMagnitude((wanted - Velocity) * 5f, wanted.sqrMagnitude < Velocity.sqrMagnitude ? 11f : 8f);
            Velocity += change * dt;
            Position += Velocity * dt;
            Heading = Mathf.LerpAngle(Heading, heading, 1f - Mathf.Exp(-9f * dt));
            var spin = Mathf.DeltaAngle(m_LastHeading, Heading) / dt;
            m_LastHeading = Heading;
            m_Turn += (spin - m_Turn) * (1f - Mathf.Exp(-7f * dt));
            var facing = Quaternion.Euler(0f, Heading, 0f);
            var push = Quaternion.Inverse(facing) * change;
            m_Push += (push - m_Push) * (1f - Mathf.Exp(-8f * dt));

            var speed = Velocity.magnitude;
            m_Phase = Mathf.Repeat(m_Phase + speed / Stride(speed) * dt, 1f);
            m_Idle += dt;
            Run(speed, m_Run);

            var want = 0f;
            if (Doing != null)
            {
                DoingTime += dt;
                m_Since += dt;
                Sample(Doing, Mathf.Min(DoingTime, Doing.To), m_Act);
                want = Mathf.SmoothStep(0f, 1f, m_Since / 0.16f) * Mathf.SmoothStep(0f, 1f, (Doing.To - DoingTime) / 0.24f);
                if (DoingTime >= Doing.To)
                {
                    m_Seen[(int)Dof.Spin] -= Doing.Turns;
                    m_Act[(int)Dof.Spin] -= Doing.Turns;
                    Doing = null;
                }
            }
            m_ActPart = want;
            for (var k = 0; k < k_Count; k++)
                m_Now[k] = Mathf.Lerp(m_Run[k], m_Act[k], m_ActPart);
            if (Doing != null)
                m_Now[(int)Dof.Spin] = m_Act[(int)Dof.Spin];

            // Lean into the push and into the turn, as far as gravity asks for.
            var sideways = speed * m_Turn * Mathf.Deg2Rad;
            m_Now[(int)Dof.Bank] -= Mathf.Clamp(Mathf.Atan2(sideways + m_Push.x * 0.6f, 9.81f) * Mathf.Rad2Deg * 0.8f, -34f, 34f) * (1f - m_ActPart * 0.6f);
            m_Now[(int)Dof.Tumble] += Mathf.Clamp(Mathf.Atan2(m_Push.z, 9.81f) * Mathf.Rad2Deg * 0.55f, -20f, 20f) * (1f - m_ActPart * 0.6f);
            m_Now[(int)Dof.ChestYaw] += Mathf.Clamp(m_Turn * 0.07f, -18f, 18f) * (1f - m_ActPart);

            // The chest, neck and arms follow the hips a moment late and settle past the mark.
            for (var k = 0; k < k_Count; k++)
            {
                var soft = k >= (int)Dof.ChestPitch && k <= (int)Dof.RElbow;
                var root = k <= (int)Dof.HipRoll;
                if (!soft && !root)
                {
                    m_Seen[k] = m_Now[k];
                    continue;
                }
                float frequency = soft ? 5.2f : 9f, damping = soft ? 0.62f : 0.9f, w = 2f * Mathf.PI * frequency;
                // In small steps whatever the frame rate: a stiff spring taken in one stride throws the body about.
                var steps = Mathf.CeilToInt(dt * 240f);
                for (var s = 0; s < steps; s++)
                {
                    m_Rate[k] += ((m_Now[k] - m_Seen[k]) * w * w - 2f * damping * w * m_Rate[k]) * (dt / steps);
                    m_Seen[k] += m_Rate[k] * (dt / steps);
                }
            }
            Turn(facing);
            var stance = Mathf.Lerp(0.40f, 0.27f, Mathf.InverseLerp(3.2f, 7f, speed));
            var act = Doing;
            Down[0] = m_ActPart > 0.5f && act != null ? DoingTime >= act.LeftDown.x && DoingTime <= act.LeftDown.y : speed < 0.4f || m_Phase < stance;
            Down[1] = m_ActPart > 0.5f && act != null ? DoingTime >= act.RightDown.x && DoingTime <= act.RightDown.y : speed < 0.4f || Mathf.Repeat(m_Phase + 0.5f, 1f) < stance;
        }

        float Get(Dof d) => m_Seen[(int)d];
        static Quaternion X(float a) => Quaternion.AngleAxis(a, Vector3.right);
        static Quaternion Y(float a) => Quaternion.AngleAxis(a, Vector3.up);
        static Quaternion Z(float a) => Quaternion.AngleAxis(a, Vector3.forward);

        void Turn(Quaternion facing)
        {
            Whole = Y(Get(Dof.Spin)) * Z(Get(Dof.Bank)) * X(Get(Dof.Tumble));
            Hips = Get(Dof.Rise);
            var body = Whole * Y(Get(Dof.HipYaw)) * X(Get(Dof.Lean)) * Z(Get(Dof.HipRoll));
            var chest = body * Y(Get(Dof.ChestYaw)) * X(Get(Dof.ChestPitch)) * Z(Get(Dof.ChestRoll));
            World[0] = body;
            World[1] = chest;
            // Eyes on the ball, as far as a neck goes; the rest of the way the head stays level.
            var level = Whole * Y(Get(Dof.HipYaw) + Get(Dof.ChestYaw)) * Y(Get(Dof.NeckYaw)) * X(Get(Dof.NeckPitch));
            var see = Quaternion.Inverse(facing) * (LookAt - Position - Vector3.up * 1.6f);
            if (see.sqrMagnitude > 0.04f && m_ActPart < 0.98f)
                level = Quaternion.Slerp(level, Quaternion.RotateTowards(level, Quaternion.LookRotation(see, Vector3.up), 62f), 0.85f);
            World[2] = Quaternion.Slerp(chest, level, 0.85f);
            Arm(chest, 3, Dof.LArm, -1f);
            Arm(chest, 5, Dof.RArm, 1f);
            var under = Whole * Y(Get(Dof.HipYaw) * 0.6f) * Z(Get(Dof.HipRoll) * 0.4f);
            Leg(under, 7, Dof.LHip, -1f);
            Leg(under, 10, Dof.RHip, 1f);
        }

        void Arm(Quaternion chest, int at, Dof first, float side)
        {
            var i = (int)first;
            World[at] = chest * X(-m_Seen[i]) * Z(m_Seen[i + 1] * side) * Y(m_Seen[i + 2] * side);
            World[at + 1] = World[at] * X(-m_Seen[i + 3]);
        }

        void Leg(Quaternion under, int at, Dof first, float side)
        {
            var i = (int)first;
            World[at] = under * X(-m_Seen[i]) * Z(m_Seen[i + 1] * side) * Y(m_Seen[i + 2] * side);
            World[at + 1] = World[at] * X(m_Seen[i + 3]);
            World[at + 2] = World[at + 1] * X(-m_Seen[i + 4]);
        }

        // ---- Signature movements ----
        static float[] P(params (Dof, float)[] set)
        {
            var pose = new float[k_Count];
            foreach (var (dof, value) in set)
                pose[(int)dof] = value;
            return pose;
        }

        // A shot, a full-blooded right-foot strike: a long last step, the leg cocked behind, hips then knee, and a follow
        // through that lifts the player off the grass.
        public static readonly Act Strike = new()
        {
            Name = "strike", At = new[] { -0.50f, -0.32f, -0.17f, -0.07f, 0f, 0.09f, 0.24f, 0.42f, 0.62f },
            LeftDown = new Vector2(-0.19f, 0.10f), RightDown = new Vector2(0.38f, 0.6f),
            Pose = new[]
            {
                P((Dof.Lean, 8f), (Dof.HipYaw, 6f), (Dof.ChestYaw, -14f), (Dof.LHip, 44f), (Dof.LKnee, 62f), (Dof.RHip, -16f), (Dof.RKnee, 24f), (Dof.RAnkle, -24f), (Dof.LArm, -24f), (Dof.LArmOut, 26f), (Dof.LElbow, 50f), (Dof.RArm, 34f), (Dof.RArmOut, 20f), (Dof.RElbow, 62f)),
                P((Dof.Lean, -4f), (Dof.HipYaw, 26f), (Dof.HipRoll, -6f), (Dof.ChestYaw, -34f), (Dof.LHip, 56f), (Dof.LKnee, 34f), (Dof.LAnkle, 8f), (Dof.RHip, -26f), (Dof.RKnee, 70f), (Dof.RAnkle, -30f), (Dof.ROut, 14f), (Dof.LArm, 34f), (Dof.LArmOut, 74f), (Dof.LElbow, 24f), (Dof.RArm, -34f), (Dof.RArmOut, 34f), (Dof.RElbow, 42f), (Dof.NeckPitch, 12f)),
                P((Dof.Bank, 13f), (Dof.Lean, -12f), (Dof.HipYaw, 38f), (Dof.HipRoll, -9f), (Dof.ChestYaw, -52f), (Dof.ChestPitch, -8f), (Dof.LHip, 24f), (Dof.LKnee, 30f), (Dof.LAnkle, 4f), (Dof.RHip, -44f), (Dof.RKnee, 112f), (Dof.RAnkle, -38f), (Dof.ROut, 24f), (Dof.LArm, 20f), (Dof.LArmOut, 104f), (Dof.LElbow, 16f), (Dof.RArm, -58f), (Dof.RArmOut, 38f), (Dof.RElbow, 34f), (Dof.NeckPitch, 26f)),
                P((Dof.Bank, 17f), (Dof.Lean, -6f), (Dof.HipYaw, 4f), (Dof.HipRoll, -10f), (Dof.ChestYaw, -26f), (Dof.ChestPitch, 6f), (Dof.LHip, 6f), (Dof.LKnee, 30f), (Dof.LAnkle, 14f), (Dof.RHip, 8f), (Dof.RKnee, 104f), (Dof.RAnkle, -42f), (Dof.ROut, 20f), (Dof.LArm, 30f), (Dof.LArmOut, 88f), (Dof.LElbow, 20f), (Dof.RArm, -52f), (Dof.RArmOut, 40f), (Dof.RElbow, 26f), (Dof.NeckPitch, 30f)),
                P((Dof.Bank, 16f), (Dof.Lean, 4f), (Dof.HipYaw, -22f), (Dof.HipRoll, -8f), (Dof.ChestYaw, 8f), (Dof.ChestPitch, 16f), (Dof.LHip, -4f), (Dof.LKnee, 18f), (Dof.LAnkle, 10f), (Dof.RHip, 42f), (Dof.RKnee, 26f), (Dof.RAnkle, -42f), (Dof.ROut, 12f), (Dof.LArm, 52f), (Dof.LArmOut, 52f), (Dof.LElbow, 34f), (Dof.RArm, -62f), (Dof.RArmOut, 34f), (Dof.RElbow, 20f), (Dof.NeckPitch, 26f)),
                P((Dof.Rise, 0.04f), (Dof.Bank, 10f), (Dof.Lean, 6f), (Dof.HipYaw, -42f), (Dof.ChestYaw, 36f), (Dof.ChestPitch, 22f), (Dof.LHip, -16f), (Dof.LKnee, 10f), (Dof.LAnkle, -26f), (Dof.RHip, 84f), (Dof.RKnee, 6f), (Dof.RAnkle, -36f), (Dof.ROut, 2f), (Dof.LArm, 64f), (Dof.LArmOut, 14f), (Dof.LElbow, 58f), (Dof.RArm, -70f), (Dof.RArmOut, 30f), (Dof.RElbow, 16f), (Dof.NeckPitch, 6f)),
                P((Dof.Rise, 0.17f), (Dof.Bank, 2f), (Dof.Lean, 8f), (Dof.HipYaw, -54f), (Dof.ChestYaw, 46f), (Dof.ChestPitch, 18f), (Dof.LHip, -26f), (Dof.LKnee, 58f), (Dof.LAnkle, -34f), (Dof.RHip, 96f), (Dof.RKnee, 20f), (Dof.RAnkle, -26f), (Dof.ROut, -8f), (Dof.LArm, 48f), (Dof.LArmOut, 18f), (Dof.LElbow, 72f), (Dof.RArm, -50f), (Dof.RArmOut, 36f), (Dof.RElbow, 30f), (Dof.NeckPitch, -4f)),
                P((Dof.Lean, 14f), (Dof.HipYaw, -26f), (Dof.ChestYaw, 26f), (Dof.ChestPitch, 8f), (Dof.LHip, 10f), (Dof.LKnee, 88f), (Dof.LAnkle, -20f), (Dof.RHip, 34f), (Dof.RKnee, 36f), (Dof.RAnkle, 6f), (Dof.LArm, 10f), (Dof.LArmOut, 28f), (Dof.LElbow, 60f), (Dof.RArm, 6f), (Dof.RArmOut, 34f), (Dof.RElbow, 50f)),
                P((Dof.Lean, 10f), (Dof.ChestPitch, 4f), (Dof.LHip, 36f), (Dof.LKnee, 60f), (Dof.RHip, 2f), (Dof.RKnee, 22f), (Dof.LArm, -10f), (Dof.LArmOut, 18f), (Dof.LElbow, 70f), (Dof.RArm, 20f), (Dof.RArmOut, 18f), (Dof.RElbow, 70f)),
            },
        };

        // A pass: the inside of the foot, a short swing, the body quiet over the ball. Nothing leaves the ground.
        public static readonly Act Pass = new()
        {
            Name = "pass", At = new[] { -0.3f, -0.13f, 0f, 0.13f, 0.36f }, Turns = 0f,
            LeftDown = new Vector2(-0.16f, 0.16f), RightDown = new Vector2(0.3f, 0.4f),
            Pose = new[]
            {
                P((Dof.Lean, 8f), (Dof.LHip, 34f), (Dof.LKnee, 44f), (Dof.RHip, -10f), (Dof.RKnee, 26f), (Dof.HipYaw, 6f), (Dof.LArmOut, 20f), (Dof.LElbow, 52f), (Dof.RArmOut, 16f), (Dof.RElbow, 56f), (Dof.LArm, -10f), (Dof.RArm, 18f)),
                P((Dof.Lean, 6f), (Dof.ChestPitch, 8f), (Dof.NeckPitch, 20f), (Dof.HipYaw, 14f), (Dof.ChestYaw, -18f), (Dof.LHip, 8f), (Dof.LKnee, 24f), (Dof.LAnkle, 8f), (Dof.RHip, -22f), (Dof.RKnee, 44f), (Dof.RTurn, 46f), (Dof.ROut, 8f), (Dof.LArmOut, 38f), (Dof.LElbow, 30f), (Dof.RArmOut, 24f), (Dof.RElbow, 40f), (Dof.LArm, 10f), (Dof.RArm, -18f)),
                P((Dof.Lean, 6f), (Dof.ChestPitch, 12f), (Dof.NeckPitch, 22f), (Dof.HipYaw, -4f), (Dof.ChestYaw, -4f), (Dof.LHip, -2f), (Dof.LKnee, 24f), (Dof.LAnkle, 12f), (Dof.RHip, 20f), (Dof.RKnee, 20f), (Dof.RTurn, 76f), (Dof.RAnkle, 14f), (Dof.ROut, 4f), (Dof.LArmOut, 40f), (Dof.LElbow, 28f), (Dof.RArmOut, 26f), (Dof.RElbow, 34f), (Dof.LArm, 20f), (Dof.RArm, -24f)),
                P((Dof.Lean, 7f), (Dof.ChestPitch, 8f), (Dof.NeckPitch, 8f), (Dof.HipYaw, -14f), (Dof.ChestYaw, 10f), (Dof.LHip, -10f), (Dof.LKnee, 20f), (Dof.LAnkle, 4f), (Dof.RHip, 44f), (Dof.RKnee, 8f), (Dof.RTurn, 66f), (Dof.RAnkle, 12f), (Dof.LArmOut, 30f), (Dof.LElbow, 34f), (Dof.RArmOut, 24f), (Dof.RElbow, 36f), (Dof.LArm, 26f), (Dof.RArm, -26f)),
                P((Dof.Lean, 9f), (Dof.LHip, 10f), (Dof.LKnee, 56f), (Dof.RHip, 24f), (Dof.RKnee, 26f), (Dof.RTurn, 12f), (Dof.LArmOut, 18f), (Dof.LElbow, 60f), (Dof.RArmOut, 16f), (Dof.RElbow, 60f), (Dof.LArm, 4f), (Dof.RArm, 2f)),
            },
        };

        // A through ball: leaning back under it with arms wide like wings, a long high swing, and the eyes follow it up.
        public static readonly Act Through = new()
        {
            Name = "through ball", At = new[] { -0.48f, -0.24f, -0.07f, 0f, 0.13f, 0.3f, 0.56f }, Turns = 0f,
            LeftDown = new Vector2(-0.2f, 0.4f), RightDown = new Vector2(0.48f, 0.6f),
            Pose = new[]
            {
                P((Dof.Lean, 8f), (Dof.LHip, 40f), (Dof.LKnee, 54f), (Dof.RHip, -14f), (Dof.RKnee, 24f), (Dof.HipYaw, 8f), (Dof.LArmOut, 26f), (Dof.LElbow, 46f), (Dof.RArmOut, 18f), (Dof.RElbow, 58f), (Dof.LArm, -14f), (Dof.RArm, 24f)),
                P((Dof.Lean, -8f), (Dof.HipYaw, 30f), (Dof.ChestYaw, -34f), (Dof.HipRoll, -6f), (Dof.LHip, 38f), (Dof.LKnee, 26f), (Dof.RHip, -32f), (Dof.RKnee, 78f), (Dof.RAnkle, -26f), (Dof.ROut, 20f), (Dof.NeckPitch, 10f), (Dof.LArmOut, 82f), (Dof.LElbow, 14f), (Dof.RArmOut, 34f), (Dof.RElbow, 30f), (Dof.LArm, 14f), (Dof.RArm, -40f)),
                P((Dof.Bank, 12f), (Dof.Lean, -14f), (Dof.ChestPitch, -6f), (Dof.HipYaw, 8f), (Dof.ChestYaw, -24f), (Dof.HipRoll, -8f), (Dof.LHip, 6f), (Dof.LKnee, 26f), (Dof.LAnkle, 10f), (Dof.RHip, 2f), (Dof.RKnee, 78f), (Dof.RAnkle, -30f), (Dof.ROut, 20f), (Dof.RTurn, 16f), (Dof.NeckPitch, 26f), (Dof.LArmOut, 92f), (Dof.LElbow, 12f), (Dof.RArmOut, 40f), (Dof.RElbow, 24f), (Dof.LArm, 18f), (Dof.RArm, -44f)),
                P((Dof.Bank, 13f), (Dof.Lean, -16f), (Dof.ChestPitch, -4f), (Dof.HipYaw, -12f), (Dof.ChestYaw, -4f), (Dof.HipRoll, -8f), (Dof.LHip, -6f), (Dof.LKnee, 16f), (Dof.LAnkle, 6f), (Dof.RHip, 34f), (Dof.RKnee, 24f), (Dof.RAnkle, -22f), (Dof.ROut, 14f), (Dof.RTurn, 20f), (Dof.NeckPitch, 24f), (Dof.LArmOut, 88f), (Dof.LElbow, 12f), (Dof.RArmOut, 42f), (Dof.RElbow, 20f), (Dof.LArm, 24f), (Dof.RArm, -46f)),
                P((Dof.Bank, 9f), (Dof.Lean, -14f), (Dof.ChestPitch, -8f), (Dof.HipYaw, -30f), (Dof.ChestYaw, 20f), (Dof.LHip, -12f), (Dof.LKnee, 8f), (Dof.LAnkle, -16f), (Dof.RHip, 74f), (Dof.RKnee, 6f), (Dof.RAnkle, -16f), (Dof.ROut, 2f), (Dof.RTurn, 14f), (Dof.NeckPitch, -8f), (Dof.LArmOut, 74f), (Dof.LElbow, 14f), (Dof.RArmOut, 46f), (Dof.RElbow, 18f), (Dof.LArm, 30f), (Dof.RArm, -40f)),
                P((Dof.Bank, 4f), (Dof.Lean, -8f), (Dof.ChestPitch, -6f), (Dof.HipYaw, -36f), (Dof.ChestYaw, 28f), (Dof.LHip, -8f), (Dof.LKnee, 12f), (Dof.LAnkle, -14f), (Dof.RHip, 70f), (Dof.RKnee, 22f), (Dof.RAnkle, -10f), (Dof.ROut, -8f), (Dof.NeckPitch, -14f), (Dof.LArmOut, 58f), (Dof.LElbow, 20f), (Dof.RArmOut, 44f), (Dof.RElbow, 24f), (Dof.LArm, 24f), (Dof.RArm, -26f)),
                P((Dof.Lean, 8f), (Dof.LHip, 0f), (Dof.LKnee, 26f), (Dof.RHip, 30f), (Dof.RKnee, 30f), (Dof.HipYaw, -10f), (Dof.ChestYaw, 10f), (Dof.LArmOut, 24f), (Dof.LElbow, 48f), (Dof.RArmOut, 22f), (Dof.RElbow, 48f), (Dof.LArm, 6f), (Dof.RArm, 4f)),
            },
        };

        // A skill, the step-over: the foot circles the ball, a shoulder sells one way, and the hips burst the other.
        public static readonly Act StepOver = new()
        {
            Name = "step-over", At = new[] { 0f, 0.13f, 0.27f, 0.4f, 0.54f, 0.74f }, Turns = 0f,
            LeftDown = new Vector2(0f, 0.44f), RightDown = new Vector2(0.36f, 0.6f),
            Pose = new[]
            {
                P((Dof.Lean, 12f), (Dof.LHip, 20f), (Dof.LKnee, 34f), (Dof.RHip, 20f), (Dof.RKnee, 40f), (Dof.LArmOut, 26f), (Dof.LElbow, 56f), (Dof.RArmOut, 26f), (Dof.RElbow, 56f), (Dof.LArm, 0f), (Dof.RArm, 0f)),
                P((Dof.Lean, 16f), (Dof.Bank, 9f), (Dof.ChestPitch, 10f), (Dof.NeckPitch, 20f), (Dof.LHip, 16f), (Dof.LKnee, 40f), (Dof.LAnkle, 12f), (Dof.RHip, 50f), (Dof.RKnee, 62f), (Dof.ROut, -16f), (Dof.RAnkle, 6f), (Dof.ChestYaw, 16f), (Dof.LArmOut, 52f), (Dof.LElbow, 44f), (Dof.RArmOut, 36f), (Dof.RElbow, 54f), (Dof.LArm, 16f), (Dof.RArm, -10f)),
                P((Dof.Lean, 18f), (Dof.Bank, -4f), (Dof.ChestPitch, 10f), (Dof.NeckPitch, 22f), (Dof.LHip, 20f), (Dof.LKnee, 46f), (Dof.LAnkle, 14f), (Dof.RHip, 58f), (Dof.RKnee, 48f), (Dof.ROut, 18f), (Dof.HipYaw, -10f), (Dof.ChestYaw, 4f), (Dof.LArmOut, 44f), (Dof.LElbow, 46f), (Dof.RArmOut, 50f), (Dof.RElbow, 42f), (Dof.LArm, 4f), (Dof.RArm, 8f)),
                P((Dof.Lean, 20f), (Dof.Bank, -17f), (Dof.HipRoll, 6f), (Dof.ChestPitch, 12f), (Dof.ChestRoll, -10f), (Dof.LHip, 16f), (Dof.LKnee, 38f), (Dof.LOut, 20f), (Dof.RHip, 36f), (Dof.RKnee, 52f), (Dof.RAnkle, 16f), (Dof.ROut, 34f), (Dof.HipYaw, -6f), (Dof.ChestYaw, -14f), (Dof.LArmOut, 62f), (Dof.LElbow, 34f), (Dof.RArmOut, 34f), (Dof.RElbow, 54f), (Dof.LArm, -12f), (Dof.RArm, 20f)),
                P((Dof.Lean, 24f), (Dof.Bank, 20f), (Dof.ChestPitch, 10f), (Dof.LHip, 50f), (Dof.LKnee, 58f), (Dof.LOut, 20f), (Dof.RHip, -14f), (Dof.RKnee, 22f), (Dof.RAnkle, -26f), (Dof.ROut, 26f), (Dof.HipYaw, 16f), (Dof.ChestYaw, -26f), (Dof.LArmOut, 30f), (Dof.LElbow, 72f), (Dof.RArmOut, 46f), (Dof.RElbow, 48f), (Dof.LArm, -30f), (Dof.RArm, 36f)),
                P((Dof.Lean, 20f), (Dof.Bank, 10f), (Dof.LHip, 0f), (Dof.LKnee, 26f), (Dof.RHip, 54f), (Dof.RKnee, 84f), (Dof.ChestYaw, 20f), (Dof.HipYaw, -10f), (Dof.LArmOut, 18f), (Dof.LElbow, 84f), (Dof.RArmOut, 20f), (Dof.RElbow, 84f), (Dof.LArm, 34f), (Dof.RArm, -30f)),
            },
        };

        // A skill, the roulette: a foot on the ball and a whole turn round it.
        public static readonly Act Roulette = new()
        {
            Name = "roulette", At = new[] { 0f, 0.16f, 0.34f, 0.52f, 0.7f, 0.88f }, Turns = -360f,
            LeftDown = new Vector2(0f, 0.38f), RightDown = new Vector2(0.4f, 0.62f),
            Pose = new[]
            {
                P((Dof.Lean, 10f), (Dof.LHip, 30f), (Dof.LKnee, 40f), (Dof.RHip, 10f), (Dof.RKnee, 40f), (Dof.LArmOut, 24f), (Dof.LElbow, 56f), (Dof.RArmOut, 24f), (Dof.RElbow, 56f), (Dof.LArm, 0f), (Dof.RArm, 0f)),
                P((Dof.Spin, -30f), (Dof.Lean, 8f), (Dof.ChestPitch, 8f), (Dof.NeckPitch, 26f), (Dof.LHip, 6f), (Dof.LKnee, 30f), (Dof.RHip, 56f), (Dof.RKnee, 66f), (Dof.RAnkle, 14f), (Dof.LArmOut, 60f), (Dof.LElbow, 28f), (Dof.RArmOut, 50f), (Dof.RElbow, 34f), (Dof.LArm, 10f), (Dof.RArm, -6f)),
                P((Dof.Spin, -140f), (Dof.Lean, 6f), (Dof.Bank, 6f), (Dof.ChestPitch, 4f), (Dof.LHip, 12f), (Dof.LKnee, 34f), (Dof.LOut, 10f), (Dof.RHip, 28f), (Dof.RKnee, 44f), (Dof.ROut, 14f), (Dof.ChestYaw, -24f), (Dof.LArmOut, 76f), (Dof.LElbow, 18f), (Dof.RArmOut, 40f), (Dof.RElbow, 40f), (Dof.LArm, -10f), (Dof.RArm, 10f)),
                P((Dof.Spin, -245f), (Dof.Lean, 8f), (Dof.Bank, -6f), (Dof.ChestPitch, 6f), (Dof.LHip, 48f), (Dof.LKnee, 62f), (Dof.LOut, 12f), (Dof.RHip, 6f), (Dof.RKnee, 32f), (Dof.RAnkle, 8f), (Dof.ChestYaw, -22f), (Dof.LArmOut, 44f), (Dof.LElbow, 50f), (Dof.RArmOut, 66f), (Dof.RElbow, 24f), (Dof.LArm, 14f), (Dof.RArm, -12f)),
                P((Dof.Spin, -340f), (Dof.Lean, 16f), (Dof.ChestPitch, 6f), (Dof.LHip, 8f), (Dof.LKnee, 30f), (Dof.RHip, 34f), (Dof.RKnee, 50f), (Dof.ChestYaw, -8f), (Dof.LArmOut, 26f), (Dof.LElbow, 66f), (Dof.RArmOut, 40f), (Dof.RElbow, 50f), (Dof.LArm, -12f), (Dof.RArm, 16f)),
                P((Dof.Spin, -360f), (Dof.Lean, 18f), (Dof.LHip, 48f), (Dof.LKnee, 74f), (Dof.RHip, -12f), (Dof.RKnee, 22f), (Dof.RAnkle, -22f), (Dof.LArmOut, 16f), (Dof.LElbow, 84f), (Dof.RArmOut, 20f), (Dof.RElbow, 80f), (Dof.LArm, -26f), (Dof.RArm, 30f)),
            },
        };

        // A standing tackle: the body drops, one knee bends deep and the other leg blocks the ball. The tackler stays up.
        public static readonly Act Tackle = new()
        {
            Name = "tackle", At = new[] { -0.34f, -0.14f, 0f, 0.12f, 0.4f }, Turns = 0f,
            LeftDown = new Vector2(-0.24f, 0.24f), RightDown = new Vector2(-0.02f, 0.16f),
            Pose = new[]
            {
                P((Dof.Lean, 20f), (Dof.ChestPitch, 10f), (Dof.LHip, 42f), (Dof.LKnee, 52f), (Dof.RHip, 20f), (Dof.RKnee, 46f), (Dof.LOut, 10f), (Dof.ROut, 10f), (Dof.LArmOut, 44f), (Dof.LElbow, 50f), (Dof.RArmOut, 44f), (Dof.RElbow, 50f), (Dof.LArm, 0f), (Dof.RArm, 0f)),
                P((Dof.Lean, 22f), (Dof.ChestPitch, 8f), (Dof.HipYaw, 12f), (Dof.ChestYaw, -18f), (Dof.LHip, 48f), (Dof.LKnee, 82f), (Dof.LAnkle, 24f), (Dof.LOut, 12f), (Dof.RHip, 22f), (Dof.RKnee, 42f), (Dof.ROut, 12f), (Dof.LArmOut, 58f), (Dof.LElbow, 38f), (Dof.RArmOut, 36f), (Dof.RElbow, 54f), (Dof.LArm, 14f), (Dof.RArm, -20f)),
                P((Dof.Lean, 10f), (Dof.Bank, 8f), (Dof.ChestPitch, 14f), (Dof.HipYaw, -16f), (Dof.ChestYaw, 10f), (Dof.LHip, 42f), (Dof.LKnee, 98f), (Dof.LAnkle, 30f), (Dof.LOut, 14f), (Dof.RHip, 52f), (Dof.RKnee, 14f), (Dof.RAnkle, 18f), (Dof.RTurn, 44f), (Dof.NeckPitch, 14f), (Dof.LArmOut, 66f), (Dof.LElbow, 30f), (Dof.RArmOut, 34f), (Dof.RElbow, 48f), (Dof.LArm, 26f), (Dof.RArm, -34f)),
                P((Dof.Lean, 12f), (Dof.Bank, 6f), (Dof.ChestPitch, 16f), (Dof.HipYaw, -20f), (Dof.ChestYaw, 14f), (Dof.LHip, 40f), (Dof.LKnee, 94f), (Dof.LAnkle, 28f), (Dof.LOut, 14f), (Dof.RHip, 50f), (Dof.RKnee, 8f), (Dof.RAnkle, 20f), (Dof.RTurn, 40f), (Dof.NeckPitch, 16f), (Dof.LArmOut, 60f), (Dof.LElbow, 34f), (Dof.RArmOut, 34f), (Dof.RElbow, 46f), (Dof.LArm, 30f), (Dof.RArm, -34f)),
                P((Dof.Lean, 20f), (Dof.LHip, 14f), (Dof.LKnee, 44f), (Dof.RHip, 30f), (Dof.RKnee, 44f), (Dof.ChestYaw, 6f), (Dof.LArmOut, 26f), (Dof.LElbow, 64f), (Dof.RArmOut, 24f), (Dof.RElbow, 64f), (Dof.LArm, 10f), (Dof.RArm, -8f)),
            },
        };

        // A sliding tackle: down on one folded leg and a hand, the other leg straight through the ball, and back up in one movement.
        public static readonly Act Slide = new()
        {
            Name = "sliding tackle", At = new[] { -0.46f, -0.28f, -0.12f, 0f, 0.26f, 0.52f, 0.82f }, Turns = 0f,
            LeftDown = new Vector2(9f, 9f), RightDown = new Vector2(9f, 9f),
            Pose = new[]
            {
                P((Dof.Lean, 14f), (Dof.LHip, 40f), (Dof.LKnee, 62f), (Dof.RHip, -16f), (Dof.RKnee, 26f), (Dof.LArmOut, 24f), (Dof.LElbow, 66f), (Dof.RArmOut, 20f), (Dof.RElbow, 70f), (Dof.LArm, -20f), (Dof.RArm, 26f)),
                P((Dof.Rise, -0.3f), (Dof.Tumble, -20f), (Dof.Lean, 6f), (Dof.LHip, 58f), (Dof.LKnee, 104f), (Dof.LOut, 10f), (Dof.RHip, 46f), (Dof.RKnee, 36f), (Dof.HipYaw, 8f), (Dof.LArmOut, 50f), (Dof.LElbow, 40f), (Dof.RArmOut, 34f), (Dof.RElbow, 60f), (Dof.LArm, -20f), (Dof.RArm, 20f)),
                P((Dof.Rise, -0.66f), (Dof.Tumble, -46f), (Dof.Bank, 18f), (Dof.Lean, 6f), (Dof.ChestPitch, 14f), (Dof.LHip, 66f), (Dof.LKnee, 128f), (Dof.LOut, 26f), (Dof.RHip, 50f), (Dof.RKnee, 12f), (Dof.RAnkle, 8f), (Dof.LArmOut, 58f), (Dof.LElbow, 14f), (Dof.RArmOut, 36f), (Dof.RElbow, 46f), (Dof.LArm, -46f), (Dof.RArm, 16f), (Dof.NeckPitch, 20f)),
                P((Dof.Rise, -0.74f), (Dof.Tumble, -56f), (Dof.Bank, 22f), (Dof.Lean, 6f), (Dof.ChestPitch, 20f), (Dof.LHip, 70f), (Dof.LKnee, 134f), (Dof.LOut, 28f), (Dof.RHip, 42f), (Dof.RKnee, 2f), (Dof.RAnkle, 16f), (Dof.RTurn, 16f), (Dof.LArmOut, 64f), (Dof.LElbow, 8f), (Dof.RArmOut, 40f), (Dof.RElbow, 36f), (Dof.LArm, -52f), (Dof.RArm, 30f), (Dof.NeckPitch, 28f)),
                P((Dof.Rise, -0.74f), (Dof.Tumble, -54f), (Dof.Bank, 20f), (Dof.Lean, 8f), (Dof.ChestPitch, 22f), (Dof.LHip, 70f), (Dof.LKnee, 132f), (Dof.LOut, 28f), (Dof.RHip, 44f), (Dof.RKnee, 8f), (Dof.RAnkle, 12f), (Dof.LArmOut, 62f), (Dof.LElbow, 10f), (Dof.RArmOut, 44f), (Dof.RElbow, 34f), (Dof.LArm, -50f), (Dof.RArm, 24f), (Dof.NeckPitch, 26f)),
                P((Dof.Rise, -0.4f), (Dof.Tumble, -20f), (Dof.Bank, 10f), (Dof.Lean, 26f), (Dof.ChestPitch, 20f), (Dof.LHip, 74f), (Dof.LKnee, 120f), (Dof.LOut, 16f), (Dof.RHip, 52f), (Dof.RKnee, 62f), (Dof.RAnkle, 16f), (Dof.LArmOut, 44f), (Dof.LElbow, 24f), (Dof.RArmOut, 30f), (Dof.RElbow, 60f), (Dof.LArm, -20f), (Dof.RArm, 20f)),
                P((Dof.Lean, 18f), (Dof.LHip, 20f), (Dof.LKnee, 60f), (Dof.RHip, 30f), (Dof.RKnee, 42f), (Dof.LArmOut, 22f), (Dof.LElbow, 70f), (Dof.RArmOut, 22f), (Dof.RElbow, 70f), (Dof.LArm, 16f), (Dof.RArm, -10f)),
            },
        };

        // Monsoon Dive, a Pulse shot: up with the ball in a full twist, struck from the sky lying across the air, a crouched landing. Its rise and fall are gravity's.
        public static readonly Act Monsoon = new()
        {
            Name = "monsoon dive", At = new[] { -1.0f, -0.7f, -0.5f, -0.32f, -0.14f, 0f, 0.14f, 0.34f, 0.52f, 0.86f, 1.2f }, Turns = -360f,
            LeftDown = new Vector2(-0.86f, -0.52f), RightDown = new Vector2(-0.86f, -0.6f),
            Pose = new[]
            {
                P((Dof.Lean, 10f), (Dof.LHip, 34f), (Dof.LKnee, 46f), (Dof.RHip, 0f), (Dof.RKnee, 30f), (Dof.LArmOut, 20f), (Dof.LElbow, 60f), (Dof.RArmOut, 20f), (Dof.RElbow, 60f), (Dof.LArm, 0f), (Dof.RArm, 0f)),
                P((Dof.Rise, -0.14f), (Dof.Lean, 30f), (Dof.ChestPitch, 16f), (Dof.HipYaw, 16f), (Dof.ChestYaw, 24f), (Dof.LHip, 62f), (Dof.LKnee, 92f), (Dof.LAnkle, 28f), (Dof.RHip, 38f), (Dof.RKnee, 86f), (Dof.RAnkle, 20f), (Dof.NeckPitch, -16f), (Dof.LArmOut, 30f), (Dof.LElbow, 24f), (Dof.RArmOut, 30f), (Dof.RElbow, 24f), (Dof.LArm, -62f), (Dof.RArm, -62f)),
                P((Dof.Spin, -20f), (Dof.Rise, 0f), (Dof.Lean, 0f), (Dof.ChestPitch, -14f), (Dof.LHip, -14f), (Dof.LKnee, 6f), (Dof.LAnkle, -34f), (Dof.RHip, 66f), (Dof.RKnee, 92f), (Dof.NeckPitch, -26f), (Dof.LArmOut, 28f), (Dof.LElbow, 26f), (Dof.RArmOut, 28f), (Dof.RElbow, 26f), (Dof.LArm, 136f), (Dof.RArm, 130f)),
                P((Dof.Spin, -130f), (Dof.Rise, 0.718f), (Dof.Bank, 24f), (Dof.Lean, -4f), (Dof.ChestPitch, -10f), (Dof.LHip, 44f), (Dof.LKnee, 84f), (Dof.RHip, 30f), (Dof.RKnee, 100f), (Dof.ROut, 16f), (Dof.ChestYaw, -26f), (Dof.LArmOut, 66f), (Dof.LElbow, 44f), (Dof.RArmOut, 54f), (Dof.RElbow, 56f), (Dof.LArm, 40f), (Dof.RArm, 20f)),
                P((Dof.Spin, -268f), (Dof.Rise, 1.124f), (Dof.Bank, 62f), (Dof.Lean, -10f), (Dof.ChestPitch, -6f), (Dof.HipYaw, 30f), (Dof.ChestYaw, -46f), (Dof.LHip, 50f), (Dof.LKnee, 78f), (Dof.RHip, -34f), (Dof.RKnee, 116f), (Dof.RAnkle, -36f), (Dof.ROut, 26f), (Dof.LArmOut, 98f), (Dof.LElbow, 14f), (Dof.RArmOut, 50f), (Dof.RElbow, 26f), (Dof.LArm, 10f), (Dof.RArm, -56f)),
                P((Dof.Spin, -338f), (Dof.Rise, 1.22f), (Dof.Bank, 74f), (Dof.Lean, 0f), (Dof.ChestPitch, 12f), (Dof.HipYaw, -14f), (Dof.ChestYaw, 6f), (Dof.LHip, 10f), (Dof.LKnee, 70f), (Dof.RHip, 56f), (Dof.RKnee, 10f), (Dof.RAnkle, -40f), (Dof.ROut, 16f), (Dof.LArmOut, 80f), (Dof.LElbow, 16f), (Dof.RArmOut, 44f), (Dof.RElbow, 16f), (Dof.LArm, 40f), (Dof.RArm, -66f)),
                P((Dof.Spin, -392f), (Dof.Rise, 1.124f), (Dof.Bank, 54f), (Dof.Lean, 8f), (Dof.ChestPitch, 18f), (Dof.HipYaw, -44f), (Dof.ChestYaw, 40f), (Dof.LHip, -6f), (Dof.LKnee, 74f), (Dof.RHip, 96f), (Dof.RKnee, 6f), (Dof.RAnkle, -34f), (Dof.LArmOut, 30f), (Dof.LElbow, 44f), (Dof.RArmOut, 44f), (Dof.RElbow, 18f), (Dof.LArm, 54f), (Dof.RArm, -66f)),
                P((Dof.Spin, -360f), (Dof.Rise, 0.653f), (Dof.Bank, 18f), (Dof.Lean, 12f), (Dof.ChestPitch, 10f), (Dof.HipYaw, -20f), (Dof.ChestYaw, 20f), (Dof.LHip, 34f), (Dof.LKnee, 52f), (Dof.LAnkle, -10f), (Dof.RHip, 54f), (Dof.RKnee, 66f), (Dof.LArmOut, 60f), (Dof.LElbow, 28f), (Dof.RArmOut, 60f), (Dof.RElbow, 28f), (Dof.LArm, 16f), (Dof.RArm, -20f)),
                P((Dof.Spin, -360f), (Dof.Rise, -0.06f), (Dof.Lean, 30f), (Dof.ChestPitch, 20f), (Dof.LHip, 66f), (Dof.LKnee, 100f), (Dof.LAnkle, 30f), (Dof.LOut, 14f), (Dof.RHip, 50f), (Dof.RKnee, 92f), (Dof.RAnkle, 24f), (Dof.ROut, 20f), (Dof.NeckPitch, -16f), (Dof.LArmOut, 50f), (Dof.LElbow, 24f), (Dof.RArmOut, 64f), (Dof.RElbow, 20f), (Dof.LArm, 24f), (Dof.RArm, -40f)),
                P((Dof.Spin, -360f), (Dof.Lean, 22f), (Dof.ChestPitch, 12f), (Dof.LHip, 54f), (Dof.LKnee, 78f), (Dof.LAnkle, 22f), (Dof.LOut, 14f), (Dof.RHip, 30f), (Dof.RKnee, 74f), (Dof.ROut, 18f), (Dof.NeckPitch, -16f), (Dof.LArmOut, 34f), (Dof.LElbow, 40f), (Dof.RArmOut, 46f), (Dof.RElbow, 30f), (Dof.LArm, 20f), (Dof.RArm, -30f)),
                P((Dof.Spin, -360f), (Dof.Lean, 6f), (Dof.LHip, 14f), (Dof.LKnee, 26f), (Dof.RHip, 8f), (Dof.RKnee, 22f), (Dof.LOut, 8f), (Dof.ROut, 8f), (Dof.LArmOut, 18f), (Dof.LElbow, 30f), (Dof.RArmOut, 18f), (Dof.RElbow, 30f), (Dof.LArm, 0f), (Dof.RArm, 0f)),
            },
        };

        // A header: up off one leg, the body drawn back like a bow, then the forehead through the ball.
        public static readonly Act Header = new()
        {
            Name = "header", At = new[] { -0.62f, -0.42f, -0.28f, -0.12f, 0f, 0.14f, 0.3f, 0.44f, 0.72f },
            LeftDown = new Vector2(-0.52f, -0.34f), RightDown = new Vector2(0.42f, 0.72f),
            Pose = new[]
            {
                P((Dof.Lean, 12f), (Dof.LHip, 36f), (Dof.LKnee, 50f), (Dof.RHip, -6f), (Dof.RKnee, 28f), (Dof.LArmOut, 18f), (Dof.LElbow, 64f), (Dof.RArmOut, 18f), (Dof.RElbow, 64f), (Dof.LArm, -16f), (Dof.RArm, 20f)),
                P((Dof.Rise, -0.06f), (Dof.Lean, 20f), (Dof.ChestPitch, 10f), (Dof.NeckPitch, -22f), (Dof.LHip, 44f), (Dof.LKnee, 68f), (Dof.LAnkle, 20f), (Dof.RHip, 20f), (Dof.RKnee, 60f), (Dof.LArmOut, 26f), (Dof.LElbow, 30f), (Dof.RArmOut, 26f), (Dof.RElbow, 30f), (Dof.LArm, -52f), (Dof.RArm, -52f)),
                P((Dof.Rise, 0.135f), (Dof.Lean, -4f), (Dof.ChestPitch, -14f), (Dof.NeckPitch, -10f), (Dof.LHip, -8f), (Dof.LKnee, 16f), (Dof.LAnkle, -34f), (Dof.RHip, 46f), (Dof.RKnee, 84f), (Dof.LArmOut, 46f), (Dof.LElbow, 50f), (Dof.RArmOut, 46f), (Dof.RElbow, 50f), (Dof.LArm, 60f), (Dof.RArm, 60f)),
                P((Dof.Rise, 0.449f), (Dof.Lean, -14f), (Dof.ChestPitch, -26f), (Dof.NeckPitch, -16f), (Dof.LHip, -18f), (Dof.LKnee, 62f), (Dof.LAnkle, -30f), (Dof.RHip, 6f), (Dof.RKnee, 78f), (Dof.LArmOut, 70f), (Dof.LElbow, 56f), (Dof.RArmOut, 70f), (Dof.RElbow, 56f), (Dof.LArm, 34f), (Dof.RArm, 34f)),
                P((Dof.Rise, 0.52f), (Dof.Lean, 14f), (Dof.ChestPitch, 20f), (Dof.NeckPitch, 12f), (Dof.LHip, 16f), (Dof.LKnee, 48f), (Dof.LAnkle, -24f), (Dof.RHip, 30f), (Dof.RKnee, 52f), (Dof.LArmOut, 58f), (Dof.LElbow, 76f), (Dof.RArmOut, 58f), (Dof.RElbow, 76f), (Dof.LArm, -34f), (Dof.RArm, -34f)),
                P((Dof.Rise, 0.424f), (Dof.Lean, 22f), (Dof.ChestPitch, 26f), (Dof.NeckPitch, 20f), (Dof.LHip, 30f), (Dof.LKnee, 40f), (Dof.LAnkle, -20f), (Dof.RHip, 34f), (Dof.RKnee, 46f), (Dof.LArmOut, 50f), (Dof.LElbow, 60f), (Dof.RArmOut, 50f), (Dof.RElbow, 60f), (Dof.LArm, -46f), (Dof.RArm, -46f)),
                P((Dof.Rise, 0.079f), (Dof.Lean, 12f), (Dof.ChestPitch, 10f), (Dof.LHip, 20f), (Dof.LKnee, 24f), (Dof.LAnkle, -18f), (Dof.RHip, 14f), (Dof.RKnee, 30f), (Dof.LArmOut, 44f), (Dof.LElbow, 40f), (Dof.RArmOut, 44f), (Dof.RElbow, 40f), (Dof.LArm, -10f), (Dof.RArm, -10f)),
                P((Dof.Rise, -0.04f), (Dof.Lean, 22f), (Dof.ChestPitch, 10f), (Dof.LHip, 50f), (Dof.LKnee, 72f), (Dof.LAnkle, 22f), (Dof.RHip, 38f), (Dof.RKnee, 66f), (Dof.RAnkle, 18f), (Dof.LArmOut, 36f), (Dof.LElbow, 40f), (Dof.RArmOut, 36f), (Dof.RElbow, 40f), (Dof.LArm, 10f), (Dof.RArm, 10f)),
                P((Dof.Lean, 10f), (Dof.LHip, 22f), (Dof.LKnee, 36f), (Dof.RHip, 10f), (Dof.RKnee, 30f), (Dof.LArmOut, 18f), (Dof.LElbow, 56f), (Dof.RArmOut, 18f), (Dof.RElbow, 56f), (Dof.LArm, 0f), (Dof.RArm, 0f)),
            },
        };

        // A bicycle kick: the left leg leads, the body falls back flat in the air, the legs scissor and the right foot takes the ball overhead. Down on the shoulders with the arms out.
        public static readonly Act Bicycle = new()
        {
            Name = "bicycle kick", At = new[] { -0.8f, -0.52f, -0.34f, -0.16f, 0f, 0.15f, 0.36f, 0.5f, 1.0f },
            LeftDown = new Vector2(-0.72f, -0.42f), RightDown = new Vector2(-0.72f, -0.46f),
            Pose = new[]
            {
                P((Dof.Lean, 6f), (Dof.LHip, 20f), (Dof.LKnee, 34f), (Dof.RHip, 16f), (Dof.RKnee, 32f), (Dof.NeckPitch, -14f), (Dof.LArmOut, 22f), (Dof.LElbow, 46f), (Dof.RArmOut, 22f), (Dof.RElbow, 46f), (Dof.LArm, 0f), (Dof.RArm, 0f)),
                P((Dof.Rise, -0.1f), (Dof.Lean, 4f), (Dof.Tumble, -10f), (Dof.NeckPitch, -24f), (Dof.LHip, 54f), (Dof.LKnee, 86f), (Dof.LAnkle, 26f), (Dof.RHip, 42f), (Dof.RKnee, 84f), (Dof.RAnkle, 24f), (Dof.LArmOut, 34f), (Dof.LElbow, 26f), (Dof.RArmOut, 34f), (Dof.RElbow, 26f), (Dof.LArm, -44f), (Dof.RArm, -44f)),
                P((Dof.Rise, 0.079f), (Dof.Tumble, -34f), (Dof.ChestPitch, -10f), (Dof.LHip, 70f), (Dof.LKnee, 80f), (Dof.RHip, -10f), (Dof.RKnee, 26f), (Dof.RAnkle, -34f), (Dof.NeckPitch, 6f), (Dof.LArmOut, 70f), (Dof.LElbow, 28f), (Dof.RArmOut, 70f), (Dof.RElbow, 28f), (Dof.LArm, 40f), (Dof.RArm, 40f)),
                P((Dof.Rise, 0.424f), (Dof.Tumble, -78f), (Dof.ChestPitch, 6f), (Dof.LHip, 112f), (Dof.LKnee, 44f), (Dof.RHip, 26f), (Dof.RKnee, 100f), (Dof.RAnkle, -30f), (Dof.NeckPitch, 22f), (Dof.LArmOut, 86f), (Dof.LElbow, 20f), (Dof.RArmOut, 86f), (Dof.RElbow, 20f), (Dof.LArm, 10f), (Dof.RArm, 10f)),
                P((Dof.Rise, 0.55f), (Dof.Tumble, -104f), (Dof.ChestPitch, 14f), (Dof.HipRoll, 6f), (Dof.LHip, 34f), (Dof.LKnee, 70f), (Dof.RHip, 96f), (Dof.RKnee, 6f), (Dof.RAnkle, -34f), (Dof.NeckPitch, 26f), (Dof.LArmOut, 94f), (Dof.LElbow, 14f), (Dof.RArmOut, 80f), (Dof.RElbow, 18f), (Dof.LArm, -20f), (Dof.RArm, -20f)),
                P((Dof.Rise, 0.44f), (Dof.Tumble, -112f), (Dof.ChestPitch, 18f), (Dof.LHip, 22f), (Dof.LKnee, 84f), (Dof.RHip, 124f), (Dof.RKnee, 14f), (Dof.RAnkle, -26f), (Dof.NeckPitch, 28f), (Dof.LArmOut, 84f), (Dof.LElbow, 20f), (Dof.RArmOut, 78f), (Dof.RElbow, 20f), (Dof.LArm, -44f), (Dof.RArm, -44f)),
                P((Dof.Rise, -0.42f), (Dof.Tumble, -98f), (Dof.ChestPitch, 20f), (Dof.LHip, 48f), (Dof.LKnee, 80f), (Dof.RHip, 92f), (Dof.RKnee, 44f), (Dof.NeckPitch, 30f), (Dof.LArmOut, 60f), (Dof.LElbow, 34f), (Dof.RArmOut, 60f), (Dof.RElbow, 34f), (Dof.LArm, -50f), (Dof.RArm, -50f)),
                P((Dof.Rise, -0.78f), (Dof.Tumble, -88f), (Dof.ChestPitch, 14f), (Dof.LHip, 58f), (Dof.LKnee, 92f), (Dof.RHip, 74f), (Dof.RKnee, 70f), (Dof.NeckPitch, 26f), (Dof.LArmOut, 56f), (Dof.LElbow, 40f), (Dof.RArmOut, 56f), (Dof.RElbow, 40f), (Dof.LArm, -28f), (Dof.RArm, -28f)),
                P((Dof.Rise, -0.78f), (Dof.Tumble, -84f), (Dof.ChestPitch, 18f), (Dof.LHip, 50f), (Dof.LKnee, 88f), (Dof.RHip, 40f), (Dof.RKnee, 66f), (Dof.NeckPitch, 30f), (Dof.LArmOut, 48f), (Dof.LElbow, 40f), (Dof.RArmOut, 48f), (Dof.RElbow, 40f), (Dof.LArm, -10f), (Dof.RArm, -10f)),
            },
        };

        // Fouled: a clipped heel, hands out to save the fall, down on the chest and over onto a shoulder.
        public static readonly Act Fouled = new()
        {
            Name = "fouled", At = new[] { -0.1f, 0.06f, 0.24f, 0.42f, 0.7f, 1.05f, 1.4f },
            LeftDown = new Vector2(9f, 9f), RightDown = new Vector2(9f, 9f),
            Pose = new[]
            {
                P((Dof.Lean, 16f), (Dof.LHip, 50f), (Dof.LKnee, 70f), (Dof.RHip, -10f), (Dof.RKnee, 30f), (Dof.LArmOut, 20f), (Dof.LElbow, 70f), (Dof.RArmOut, 20f), (Dof.RElbow, 70f), (Dof.LArm, -26f), (Dof.RArm, 30f)),
                P((Dof.Tumble, 16f), (Dof.Lean, 20f), (Dof.ChestPitch, 10f), (Dof.LHip, 10f), (Dof.LKnee, 60f), (Dof.LAnkle, -30f), (Dof.RHip, -24f), (Dof.RKnee, 74f), (Dof.RAnkle, -30f), (Dof.NeckPitch, -20f), (Dof.LArmOut, 50f), (Dof.LElbow, 30f), (Dof.RArmOut, 50f), (Dof.RElbow, 30f), (Dof.LArm, 60f), (Dof.RArm, 60f)),
                P((Dof.Rise, -0.22f), (Dof.Tumble, 58f), (Dof.Bank, -10f), (Dof.Lean, 8f), (Dof.LHip, -12f), (Dof.LKnee, 50f), (Dof.LAnkle, -34f), (Dof.RHip, -16f), (Dof.RKnee, 66f), (Dof.RAnkle, -34f), (Dof.NeckPitch, -34f), (Dof.LArmOut, 44f), (Dof.LElbow, 24f), (Dof.RArmOut, 44f), (Dof.RElbow, 24f), (Dof.LArm, 116f), (Dof.RArm, 110f)),
                P((Dof.Rise, -0.74f), (Dof.Tumble, 82f), (Dof.Bank, -24f), (Dof.Lean, 0f), (Dof.LHip, 6f), (Dof.LKnee, 40f), (Dof.LAnkle, -30f), (Dof.RHip, 20f), (Dof.RKnee, 50f), (Dof.RAnkle, -30f), (Dof.NeckPitch, -26f), (Dof.LArmOut, 60f), (Dof.LElbow, 70f), (Dof.RArmOut, 60f), (Dof.RElbow, 70f), (Dof.LArm, 96f), (Dof.RArm, 90f)),
                P((Dof.Rise, -0.74f), (Dof.Tumble, 70f), (Dof.Bank, -62f), (Dof.Lean, 22f), (Dof.ChestPitch, 20f), (Dof.LHip, 52f), (Dof.LKnee, 74f), (Dof.RHip, 70f), (Dof.RKnee, 96f), (Dof.LArmOut, 30f), (Dof.LElbow, 80f), (Dof.RArmOut, 20f), (Dof.RElbow, 70f), (Dof.LArm, 50f), (Dof.RArm, 60f)),
                P((Dof.Rise, -0.74f), (Dof.Tumble, 40f), (Dof.Bank, -80f), (Dof.Lean, 34f), (Dof.ChestPitch, 30f), (Dof.LHip, 60f), (Dof.LKnee, 70f), (Dof.RHip, 92f), (Dof.RKnee, 110f), (Dof.NeckPitch, 20f), (Dof.LArmOut, 14f), (Dof.LElbow, 60f), (Dof.RArmOut, 10f), (Dof.RElbow, 50f), (Dof.LArm, 62f), (Dof.RArm, 74f)),
                P((Dof.Rise, -0.74f), (Dof.Tumble, 40f), (Dof.Bank, -78f), (Dof.Lean, 32f), (Dof.ChestPitch, 28f), (Dof.LHip, 58f), (Dof.LKnee, 72f), (Dof.RHip, 90f), (Dof.RKnee, 110f), (Dof.NeckPitch, 20f), (Dof.LArmOut, 14f), (Dof.LElbow, 60f), (Dof.RArmOut, 10f), (Dof.RElbow, 50f), (Dof.LArm, 62f), (Dof.RArm, 74f)),
            },
        };

        // A goal: a knee slide with the arms thrown wide, then both fists to the roof.
        public static readonly Act KneeSlide = new()
        {
            Name = "goal celebration", At = new[] { -0.3f, 0f, 0.2f, 0.62f, 0.86f, 1.02f, 1.5f },
            LeftDown = new Vector2(9f, 9f), RightDown = new Vector2(9f, 9f),
            Pose = new[]
            {
                P((Dof.Lean, 16f), (Dof.LHip, 52f), (Dof.LKnee, 80f), (Dof.RHip, -12f), (Dof.RKnee, 30f), (Dof.LArmOut, 20f), (Dof.LElbow, 80f), (Dof.RArmOut, 20f), (Dof.RElbow, 80f), (Dof.LArm, -34f), (Dof.RArm, 36f)),
                P((Dof.Rise, -0.24f), (Dof.Lean, -4f), (Dof.ChestPitch, -6f), (Dof.LHip, 34f), (Dof.LKnee, 106f), (Dof.LAnkle, -34f), (Dof.RHip, 20f), (Dof.RKnee, 90f), (Dof.RAnkle, -34f), (Dof.LArmOut, 50f), (Dof.LElbow, 40f), (Dof.RArmOut, 50f), (Dof.RElbow, 40f), (Dof.LArm, 0f), (Dof.RArm, 0f)),
                P((Dof.Rise, -0.47f), (Dof.Tumble, -14f), (Dof.Lean, -6f), (Dof.ChestPitch, -16f), (Dof.NeckPitch, -14f), (Dof.LHip, 16f), (Dof.LKnee, 104f), (Dof.LAnkle, -40f), (Dof.LOut, 14f), (Dof.RHip, 16f), (Dof.RKnee, 104f), (Dof.RAnkle, -40f), (Dof.ROut, 14f), (Dof.LArmOut, 98f), (Dof.LElbow, 12f), (Dof.RArmOut, 98f), (Dof.RElbow, 12f), (Dof.LArm, -14f), (Dof.RArm, -14f)),
                P((Dof.Rise, -0.47f), (Dof.Tumble, -18f), (Dof.Lean, -6f), (Dof.ChestPitch, -22f), (Dof.NeckPitch, -24f), (Dof.LHip, 20f), (Dof.LKnee, 106f), (Dof.LAnkle, -40f), (Dof.LOut, 15f), (Dof.RHip, 20f), (Dof.RKnee, 106f), (Dof.RAnkle, -40f), (Dof.ROut, 15f), (Dof.LArmOut, 122f), (Dof.LElbow, 10f), (Dof.RArmOut, 122f), (Dof.RElbow, 10f), (Dof.LArm, -10f), (Dof.RArm, -10f)),
                P((Dof.Rise, -0.47f), (Dof.Lean, 12f), (Dof.ChestPitch, 12f), (Dof.NeckPitch, 6f), (Dof.LHip, 8f), (Dof.LKnee, 100f), (Dof.LAnkle, -40f), (Dof.LOut, 14f), (Dof.RHip, 8f), (Dof.RKnee, 100f), (Dof.RAnkle, -40f), (Dof.ROut, 14f), (Dof.LArmOut, 20f), (Dof.LElbow, 118f), (Dof.RArmOut, 20f), (Dof.RElbow, 118f), (Dof.LArm, 24f), (Dof.RArm, 24f)),
                P((Dof.Rise, -0.47f), (Dof.Tumble, -8f), (Dof.Lean, -8f), (Dof.ChestPitch, -18f), (Dof.NeckPitch, -18f), (Dof.LHip, 8f), (Dof.LKnee, 98f), (Dof.LAnkle, -40f), (Dof.LOut, 14f), (Dof.RHip, 8f), (Dof.RKnee, 98f), (Dof.RAnkle, -40f), (Dof.ROut, 14f), (Dof.LArmOut, 34f), (Dof.LElbow, 30f), (Dof.RArmOut, 34f), (Dof.RElbow, 30f), (Dof.LArm, 150f), (Dof.RArm, 150f)),
                P((Dof.Rise, -0.47f), (Dof.Tumble, -8f), (Dof.Lean, -8f), (Dof.ChestPitch, -16f), (Dof.NeckPitch, -18f), (Dof.LHip, 8f), (Dof.LKnee, 98f), (Dof.LAnkle, -40f), (Dof.LOut, 14f), (Dof.RHip, 8f), (Dof.RKnee, 98f), (Dof.RAnkle, -40f), (Dof.ROut, 14f), (Dof.LArmOut, 38f), (Dof.LElbow, 26f), (Dof.RArmOut, 38f), (Dof.RElbow, 26f), (Dof.LArm, 152f), (Dof.RArm, 152f)),
            },
        };

        // The Pulse gathered: a drop into the grass, the light drawn in, then the chest thrown open.
        public static readonly Act Gather = new()
        {
            Name = "gather", At = new[] { 0f, 0.30f, 0.75f, 1.0f, 1.18f, 1.6f, 2.1f },
            LeftDown = new Vector2(0.34f, 9f), RightDown = new Vector2(0.34f, 9f),
            Pose = new[]
            {
                P((Dof.LHip, 10f), (Dof.LKnee, 18f), (Dof.RHip, 10f), (Dof.RKnee, 18f), (Dof.LArmOut, 14f), (Dof.RArmOut, 14f), (Dof.LElbow, 30f), (Dof.RElbow, 30f)),
                P((Dof.Lean, 24f), (Dof.ChestPitch, 22f), (Dof.NeckPitch, 24f), (Dof.LHip, 52f), (Dof.LKnee, 74f), (Dof.LAnkle, 20f), (Dof.LOut, 20f), (Dof.LTurn, 14f), (Dof.RHip, 24f), (Dof.RKnee, 70f), (Dof.RAnkle, 16f), (Dof.ROut, 20f), (Dof.RTurn, 14f), (Dof.LArm, 18f), (Dof.LArmOut, 26f), (Dof.LElbow, 74f), (Dof.RArm, 18f), (Dof.RArmOut, 26f), (Dof.RElbow, 74f)),
                P((Dof.Lean, 32f), (Dof.ChestPitch, 28f), (Dof.NeckPitch, 34f), (Dof.LHip, 60f), (Dof.LKnee, 86f), (Dof.LAnkle, 24f), (Dof.LOut, 23f), (Dof.LTurn, 16f), (Dof.RHip, 30f), (Dof.RKnee, 82f), (Dof.RAnkle, 20f), (Dof.ROut, 23f), (Dof.RTurn, 16f), (Dof.LArm, 34f), (Dof.LArmOut, 14f), (Dof.LElbow, 104f), (Dof.RArm, 34f), (Dof.RArmOut, 14f), (Dof.RElbow, 104f)),
                P((Dof.Lean, 26f), (Dof.ChestPitch, 22f), (Dof.NeckPitch, 24f), (Dof.LHip, 54f), (Dof.LKnee, 80f), (Dof.LAnkle, 22f), (Dof.LOut, 23f), (Dof.RHip, 26f), (Dof.RKnee, 76f), (Dof.RAnkle, 18f), (Dof.ROut, 23f), (Dof.LArm, 24f), (Dof.LArmOut, 16f), (Dof.LElbow, 98f), (Dof.RArm, 24f), (Dof.RArmOut, 16f), (Dof.RElbow, 98f)),
                P((Dof.Lean, -8f), (Dof.ChestPitch, -20f), (Dof.NeckPitch, -18f), (Dof.LHip, 22f), (Dof.LKnee, 30f), (Dof.LAnkle, 8f), (Dof.LOut, 22f), (Dof.LTurn, 16f), (Dof.RHip, 2f), (Dof.RKnee, 24f), (Dof.RAnkle, 4f), (Dof.ROut, 22f), (Dof.RTurn, 16f), (Dof.LArm, -30f), (Dof.LArmOut, 62f), (Dof.LElbow, 26f), (Dof.RArm, -30f), (Dof.RArmOut, 62f), (Dof.RElbow, 26f)),
                P((Dof.Lean, -4f), (Dof.ChestPitch, -15f), (Dof.NeckPitch, -8f), (Dof.LHip, 24f), (Dof.LKnee, 34f), (Dof.LAnkle, 9f), (Dof.LOut, 21f), (Dof.LTurn, 16f), (Dof.RHip, 4f), (Dof.RKnee, 27f), (Dof.RAnkle, 5f), (Dof.ROut, 21f), (Dof.RTurn, 16f), (Dof.LArm, -22f), (Dof.LArmOut, 50f), (Dof.LElbow, 36f), (Dof.RArm, -22f), (Dof.RArmOut, 50f), (Dof.RElbow, 36f)),
                P((Dof.Lean, 6f), (Dof.LHip, 26f), (Dof.LKnee, 40f), (Dof.RHip, 0f), (Dof.RKnee, 26f), (Dof.LArmOut, 20f), (Dof.LElbow, 60f), (Dof.RArmOut, 20f), (Dof.RElbow, 60f)),
            },
        };

        // A keeper at full stretch to their left; mirrored for the right.
        public static readonly Act DiveLeft = new()
        {
            Name = "dive left", At = new[] { -0.55f, -0.34f, -0.18f, 0f, 0.22f, 0.42f, 0.9f, 1.3f },
            LeftDown = new Vector2(-0.55f, -0.16f), RightDown = new Vector2(-0.55f, -0.30f),
            Pose = new[]
            {
                P((Dof.Lean, 22f), (Dof.ChestPitch, 10f), (Dof.LHip, 44f), (Dof.LKnee, 58f), (Dof.LAnkle, 14f), (Dof.LOut, 14f), (Dof.RHip, 44f), (Dof.RKnee, 58f), (Dof.RAnkle, 14f), (Dof.ROut, 14f), (Dof.LArm, 26f), (Dof.LArmOut, 40f), (Dof.LElbow, 60f), (Dof.RArm, 26f), (Dof.RArmOut, 40f), (Dof.RElbow, 60f)),
                P((Dof.Bank, 26f), (Dof.Lean, 16f), (Dof.ChestRoll, -8f), (Dof.LHip, 56f), (Dof.LKnee, 80f), (Dof.LAnkle, 20f), (Dof.LOut, 16f), (Dof.RHip, 26f), (Dof.RKnee, 40f), (Dof.ROut, 30f), (Dof.LArm, 6f), (Dof.LArmOut, 50f), (Dof.LElbow, 70f), (Dof.RArm, 10f), (Dof.RArmOut, 40f), (Dof.RElbow, 70f)),
                P((Dof.Rise, 0.10f), (Dof.Bank, 54f), (Dof.Lean, 4f), (Dof.ChestRoll, 6f), (Dof.LHip, 2f), (Dof.LKnee, 10f), (Dof.LAnkle, -34f), (Dof.LOut, 4f), (Dof.RHip, 38f), (Dof.RKnee, 70f), (Dof.ROut, 24f), (Dof.LArm, 90f), (Dof.LArmOut, 50f), (Dof.LElbow, 26f), (Dof.RArm, 100f), (Dof.RArmOut, 10f), (Dof.RElbow, 34f)),
                P((Dof.Rise, 0.22f), (Dof.Bank, 80f), (Dof.Lean, -6f), (Dof.ChestPitch, -8f), (Dof.ChestRoll, 14f), (Dof.LHip, -8f), (Dof.LKnee, 16f), (Dof.LAnkle, -36f), (Dof.RHip, 30f), (Dof.RKnee, 78f), (Dof.ROut, 14f), (Dof.LArm, 156f), (Dof.LArmOut, 16f), (Dof.LElbow, 6f), (Dof.RArm, 160f), (Dof.RArmOut, -4f), (Dof.RElbow, 10f), (Dof.NeckYaw, -16f)),
                P((Dof.Rise, -0.24f), (Dof.Bank, 91f), (Dof.Lean, 2f), (Dof.ChestRoll, 6f), (Dof.LHip, 8f), (Dof.LKnee, 34f), (Dof.LAnkle, -30f), (Dof.RHip, 34f), (Dof.RKnee, 60f), (Dof.ROut, 8f), (Dof.LArm, 150f), (Dof.LArmOut, 12f), (Dof.LElbow, 22f), (Dof.RArm, 150f), (Dof.RArmOut, 0f), (Dof.RElbow, 30f)),
                P((Dof.Rise, -0.72f), (Dof.Bank, 93f), (Dof.Lean, 14f), (Dof.ChestPitch, 10f), (Dof.LHip, 24f), (Dof.LKnee, 54f), (Dof.LAnkle, -20f), (Dof.RHip, 44f), (Dof.RKnee, 74f), (Dof.LArm, 118f), (Dof.LArmOut, 14f), (Dof.LElbow, 70f), (Dof.RArm, 116f), (Dof.RArmOut, 4f), (Dof.RElbow, 74f)),
                P((Dof.Rise, -0.74f), (Dof.Bank, 90f), (Dof.Lean, 22f), (Dof.ChestPitch, 18f), (Dof.LHip, 40f), (Dof.LKnee, 70f), (Dof.RHip, 52f), (Dof.RKnee, 84f), (Dof.LArm, 80f), (Dof.LArmOut, 10f), (Dof.LElbow, 96f), (Dof.RArm, 80f), (Dof.RArmOut, 6f), (Dof.RElbow, 96f)),
                P((Dof.Rise, -0.74f), (Dof.Bank, 88f), (Dof.Lean, 24f), (Dof.ChestPitch, 18f), (Dof.LHip, 44f), (Dof.LKnee, 74f), (Dof.RHip, 54f), (Dof.RKnee, 84f), (Dof.LArm, 76f), (Dof.LArmOut, 10f), (Dof.LElbow, 98f), (Dof.RArm, 76f), (Dof.RArmOut, 6f), (Dof.RElbow, 98f)),
            },
        };

        public static readonly Act DiveRight = Mirror(DiveLeft, "dive right");

        public static Act Mirror(Act act, string name)
        {
            var other = new Act { Name = name, At = act.At, LeftDown = act.RightDown, RightDown = act.LeftDown, Pose = new float[act.Pose.Length][] };
            for (var p = 0; p < act.Pose.Length; p++)
            {
                var from = act.Pose[p];
                var to = other.Pose[p] = (float[])from.Clone();
                foreach (var d in new[] { Dof.Spin, Dof.Bank, Dof.HipYaw, Dof.HipRoll, Dof.ChestYaw, Dof.ChestRoll, Dof.NeckYaw })
                    to[(int)d] = -from[(int)d];
                Array.Copy(from, (int)Dof.LArm, to, (int)Dof.RArm, 4);
                Array.Copy(from, (int)Dof.RArm, to, (int)Dof.LArm, 4);
                Array.Copy(from, (int)Dof.LHip, to, (int)Dof.RHip, 5);
                Array.Copy(from, (int)Dof.RHip, to, (int)Dof.LHip, 5);
            }
            return other;
        }
    }
}
