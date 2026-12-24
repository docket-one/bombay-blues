using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // How a monkey or a monster gets about. One solid body with speed and weight, carried by two arms that work as
    // springs: each hand plants on a real surface, stays exactly there while the body passes over it, peels off and
    // swings to the next. The same two hands climb walls, run along them, hang, catch and throw. Knocked hard enough, it
    // lets go and tumbles.
    public sealed class HunterMover
    {
        // What the player, the bot or the test asks for.
        public struct Wish
        {
            // Along the ground, up to 1 long, in the map's own space.
            public Vector3 Way;
            public Vector3 Look;
            public bool Sprint, Jump, Grab, Throw;
        }

        public enum State { Ground, Air, Climb, WallRun, Tumble, Held }
        public enum Sound { Slap, Jump, Land, Knock, Grab, Throw, Free }

        const float k_Gravity = 13f;
        // The map and loose things are on the layer that pointers ignore, so menus never hit them.
        public const int Layer = 2, Solid = 1 << Layer;

        struct Hand
        {
            public Vector3 At, From, Goal, Up, FromUp, GoalUp, Point;
            public bool Down;
            // Through the swing, 0..1, and how long the swing takes. Down: how long it has lain there.
            public float Part, Time;
            // Comes from the air, not from a step: straight to its place, taking the body's speed with it.
            public bool Fresh;
            public HunterSpring Loose;
        }

        readonly HunterBody m_Body;
        readonly Hand[] m_Hands = new Hand[2];
        readonly float m_Size;
        Vector3 m_Up = Vector3.up, m_Wall, m_Push, m_Spin, m_LastSpeed, m_LeanBy, m_Ledge;
        float m_Yaw, m_YawSpeed, m_Crouch, m_Coyote, m_Hold, m_Dizzy, m_AirTime, m_WallTime, m_WallRest, m_Beat, m_Windup, m_MantleTime, m_Knocks;
        bool m_Jumped, m_WasGrab, m_WasThrow, m_Leap;
        HunterDial m_Height;
        Rigidbody m_Thing;
        HunterMover m_Holder;

        public Vector3 At, Speed;
        public State Now = State.Ground;
        public float Top, Gain, JumpHigh, Weight;
        // Whom this one has in its hand.
        public HunterMover Victim { get; private set; }
        public Rigidbody Thing => m_Thing;
        public HunterBody Body => m_Body;
        public float Yaw => m_Yaw;
        public event Action<Sound, Vector3, float> Heard;

        float Radius => 0.165f * m_Size;

        public HunterMover(HunterBody body, Vector3 floor, float yaw)
        {
            body.Ready();
            m_Body = body;
            m_Size = body.Size;
            (Top, Gain, JumpHigh, Weight) = body.Heavy ? (7.4f, 15f, 2.6f, 420f) : (6.8f, 26f, 2.5f, 32f);
            Put(floor, yaw);
        }

        public void Put(Vector3 floor, float yaw)
        {
            m_Yaw = yaw;
            At = floor + Vector3.up * m_Body.Stand;
            Speed = Vector3.zero;
            Now = State.Ground;
            for (var side = 0; side < 2; side++)
            {
                var home = Home(side, Vector3.zero);
                m_Hands[side] = new Hand { At = new Vector3(home.x, floor.y, home.z), Up = Vector3.up, Point = Facing * Vector3.forward, Down = true };
                m_Hands[side].Loose.At = m_Hands[side].At;
            }
            m_Body.Chest = At;
            m_Body.Facing = yaw;
            m_Body.Look = Facing;
            m_Body.Place();
        }

        Quaternion Facing => Quaternion.Euler(0f, m_Yaw, 0f);
        static bool Ray(Vector3 from, Vector3 way, float far, out RaycastHit hit) => Physics.Raycast(from, way, out hit, far, Solid, QueryTriggerInteraction.Ignore);

        // Where a hand would stand under its shoulder, a little ahead; your own further, so you see them work.
        Vector3 Home(int side, Vector3 ahead) => At + Facing * new Vector3((side == 0 ? -0.33f : 0.33f) * m_Size, 0f, (m_Body.Own ? 0.44f : 0.20f) * m_Size) + ahead;

        // ---- Each step ----

        public void Step(in Wish wish, float dt)
        {
            if (dt <= 0f)
                return;
            var parts = Mathf.Clamp(Mathf.CeilToInt(dt / 0.0125f), 1, 4);
            for (var i = 0; i < parts; i++)
                Move(wish, dt / parts);
            if (m_Flung != null && (m_FlungTime -= dt) <= 0f)
            {
                m_Flung.gameObject.layer = Layer;
                m_Flung = null;
            }
            Hands(wish, dt);
            Give(wish, dt);
        }

        void Move(in Wish wish, float dt)
        {
            m_LastSpeed = Speed;
            var way = Vector3.ProjectOnPlane(wish.Way, Vector3.up);
            var want = Vector3.ClampMagnitude(way, 1f) * (Top * (wish.Sprint ? 1f : 0.55f) * (m_Thing != null || Victim != null ? 0.88f : 1f));
            m_WallRest -= dt;
            m_Coyote -= dt;
            // A press just before landing still counts.
            m_Hold = wish.Jump ? (m_Jumped ? m_Hold - dt : 0.14f) : 0f;
            m_Jumped = wish.Jump;

            var look = Vector3.ProjectOnPlane(wish.Look, Vector3.up);
            // The body turns to where it goes, but never far from where it looks.
            var goal = look.sqrMagnitude > 0.01f ? Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg : m_Yaw;
            var flat = Vector3.ProjectOnPlane(Speed, Vector3.up);
            if (flat.magnitude > 1f)
                goal += Mathf.Clamp(Mathf.DeltaAngle(goal, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg), -40f, 40f) * 0.6f;
            m_Yaw = Mathf.SmoothDampAngle(m_Yaw, goal, ref m_YawSpeed, 0.09f * Mathf.Sqrt(m_Size), 900f, dt);

            switch (Now)
            {
                case State.Held:
                    Hang(dt);
                    return;
                case State.Tumble:
                    Roll(dt);
                    return;
                case State.Climb:
                    Climb(want, wish, dt);
                    break;
                case State.WallRun:
                    RunWall(want, wish, dt);
                    break;
                default:
                    Stand(want, wish, dt);
                    break;
            }
            Slide(Speed * dt);
        }

        void Stand(Vector3 want, in Wish wish, float dt)
        {
            var stand = m_Body.Stand;
            // Feel for the ground with something as wide as the body, so edges and steps are smooth.
            var found = Physics.SphereCast(At + Vector3.up * 0.05f, Radius * 0.7f, Vector3.down, out var hit, stand * 1.6f, Solid, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.55f;
            var under = found ? At.y - hit.point.y : 99f;
            var flat = Vector3.ProjectOnPlane(Speed, Vector3.up);
            var on = found && (Now == State.Ground || Speed.y < 2.5f) && under < stand * (Now == State.Ground ? 1.22f : 1.0f);
            if (on)
            {
                if (Now == State.Air && m_AirTime > 0.12f)
                {
                    var fall = Mathf.Max(0f, -Speed.y);
                    m_Body.Thump(Mathf.Clamp(fall * 0.075f, 0.05f, 0.75f));
                    Heard?.Invoke(Sound.Land, hit.point, Mathf.Clamp01(fall / 9f));
                }
                Now = State.Ground;
                m_AirTime = 0f;
                m_Coyote = 0.10f;
                // The arms are springs: they give when it lands and push it back up.
                var stride = Mathf.Clamp01(flat.magnitude / Top);
                var bob = Mathf.Sin(m_Beat * 2f * Mathf.PI) * 0.045f * m_Size * stride;
                var high = stand * (1f - 0.10f * stride - 0.24f * m_Crouch) + bob;
                float w = 2f * Mathf.PI * 3.3f * Mathf.Pow(m_Size, -0.35f);
                Speed.y += (w * w * (high - under) - 2f * 0.62f * w * Speed.y) * dt;
                Speed.y = Mathf.Clamp(Speed.y, -14f, 6f);
                // Each push speeds it up a little more than the glide between.
                var push = Gain * (0.8f + 0.4f * Mathf.Abs(Mathf.Sin(m_Beat * Mathf.PI)));
                var gain = Vector3.Dot(want, flat) < 0f || want.sqrMagnitude < 0.01f ? Gain * 1.25f : push;
                flat = Vector3.MoveTowards(flat, want, gain * dt);
            }
            else
            {
                if (Now != State.Air)
                    m_AirTime = 0f;
                Now = State.Air;
                m_AirTime += dt;
                // Holding on rises higher; falling is a little quicker than rising.
                Speed.y -= k_Gravity * (Speed.y < 0f ? 1.25f : wish.Jump ? 0.82f : 1.35f) * dt;
                Speed.y = Mathf.Max(Speed.y, -22f);
                flat = Vector3.MoveTowards(flat, want.sqrMagnitude > 0.01f ? want.normalized * Mathf.Max(want.magnitude, flat.magnitude) : flat, Gain * 0.34f * dt);
            }
            m_MantleTime -= dt;
            Speed = new Vector3(flat.x, Speed.y, flat.z);

            // Jump: a short crouch, then both arms throw it up.
            if (m_Leap)
            {
                m_Crouch = Mathf.MoveTowards(m_Crouch, 1f, dt / 0.07f);
                if (m_Crouch >= 1f)
                {
                    m_Leap = false;
                    m_Coyote = 0f;
                    Speed.y = Mathf.Sqrt(2f * k_Gravity * 0.82f * JumpHigh);
                    Speed += Vector3.ClampMagnitude(want, 1f) * 1.2f;
                    Now = State.Air;
                    m_AirTime = 0f;
                    m_Body.Thump(-0.35f);
                    Heard?.Invoke(Sound.Jump, At, 1f);
                }
            }
            else
            {
                m_Crouch = Mathf.MoveTowards(m_Crouch, 0f, dt / 0.16f);
                if (m_Hold > 0f && m_Coyote > 0f)
                    (m_Leap, m_Hold) = (true, 0f);
            }

            // A wall in the way: up it, or along it.
            if (m_WallRest > 0f || want.sqrMagnitude < 0.05f)
                return;
            var ahead = want.normalized;
            if (Wall(ahead, 0.62f * m_Size, out var front) && Vector3.Dot(ahead, -front.normal) > 0.72f)
            {
                // Low things are stepped over by the spring; only what is above the chest is climbed.
                if (Ray(At + Vector3.up * 0.25f * m_Size, -front.normal, 0.8f * m_Size, out _))
                    Hold(State.Climb, front);
            }
            else if (wish.Sprint && Now == State.Air && flat.magnitude > Top * 0.5f)
                for (var side = -1; side <= 1; side += 2)
                    if (Wall(Vector3.Cross(Vector3.up, flat.normalized) * side, 0.75f * m_Size, out var beside))
                    {
                        Hold(State.WallRun, beside);
                        break;
                    }
        }

        bool Wall(Vector3 way, float far, out RaycastHit hit) =>
            Physics.SphereCast(At - way * 0.05f, Radius * 0.6f, way, out hit, far, Solid, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.35f && hit.rigidbody == null;

        void Hold(State state, in RaycastHit wall)
        {
            Now = state;
            m_Wall = Vector3.ProjectOnPlane(wall.normal, Vector3.up).normalized;
            m_WallTime = 0f;
            // A hand on its way to the floor turns for the wall from where it is.
            for (var side = 0; side < 2; side++)
                if (!m_Hands[side].Down)
                    (m_Hands[side].From, m_Hands[side].FromUp, m_Hands[side].Part, m_Hands[side].Time, m_Hands[side].Fresh) = (m_Hands[side].At, m_Hands[side].Up, 0f, 0.13f * Mathf.Sqrt(m_Size), true);
            m_Leap = false;
            m_Crouch = 0f;
        }

        void Let(float rest)
        {
            Now = State.Air;
            m_AirTime = 0.05f;
            m_WallRest = rest;
        }

        void Climb(Vector3 want, in Wish wish, float dt)
        {
            m_WallTime += dt;
            var away = 0.36f * m_Size;
            if (!Physics.SphereCast(At, Radius * 0.6f, -m_Wall, out var hit, away * 2.4f, Solid, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.normal.y) > 0.4f)
            {
                // Over the top: both hands push down on the edge.
                var up = Mathf.Sqrt(2f * k_Gravity * 0.62f * m_Size);
                Speed = Vector3.up * up - m_Wall * 2.6f * Mathf.Sqrt(m_Size);
                m_MantleTime = 0.4f;
                Let(0.35f);
                Heard?.Invoke(Sound.Jump, At, 0.4f);
                return;
            }
            m_Wall = Vector3.Slerp(m_Wall, Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized, 14f * dt);
            if (m_Hold > 0f && m_WallTime > 0.12f)
            {
                // Off the wall, where you look if that is away from it.
                var look = Vector3.ProjectOnPlane(wish.Look, Vector3.up).normalized;
                var off = Vector3.Dot(look, m_Wall) > 0f ? look : m_Wall;
                Speed = off * 5.2f + Vector3.up * 6.4f;
                m_Hold = 0f;
                Let(0.3f);
                m_Body.Thump(-0.3f);
                Heard?.Invoke(Sound.Jump, At, 0.8f);
                return;
            }
            var into = Vector3.Dot(want, -m_Wall) / Top;
            var side = Vector3.ProjectOnPlane(want, m_Wall) * 0.6f;
            // In pulls, hand over hand; run at a wall and you go up it faster at first.
            var pull = 0.72f + 0.42f * Mathf.Abs(Mathf.Sin(m_Beat * Mathf.PI));
            var rush = 1f + 0.8f * Mathf.Exp(-m_WallTime * 2.2f);
            var goal = side + Vector3.up * (into > 0.1f ? (wish.Sprint ? 4.6f : 3.0f) * pull * rush : into < -0.1f ? -3f : 0f);
            Speed = Vector3.Lerp(Speed, goal, 1f - Mathf.Exp(-13f * dt));
            Speed += m_Wall * ((away - (hit.distance + Radius * 0.6f)) * 90f * dt * 6f - Vector3.Dot(Speed, m_Wall) * 0.5f);
            // Down to the floor.
            if (into < -0.1f && Ray(At, Vector3.down, m_Body.Stand * 1.05f, out _))
                Let(0.4f);
        }

        void RunWall(Vector3 want, in Wish wish, float dt)
        {
            m_WallTime += dt;
            var along = Vector3.ProjectOnPlane(want, m_Wall);
            if (!Physics.SphereCast(At, Radius * 0.6f, -m_Wall, out var hit, 0.9f * m_Size, Solid, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.normal.y) > 0.35f || along.magnitude < 1.5f || m_WallTime > 2.2f)
            {
                Let(0.35f);
                return;
            }
            m_Wall = Vector3.Slerp(m_Wall, Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized, 14f * dt);
            if (m_Hold > 0f)
            {
                Speed = along.normalized * Mathf.Max(5f, along.magnitude) + m_Wall * 4.4f + Vector3.up * 6.2f;
                m_Hold = 0f;
                Let(0.3f);
                m_Body.Thump(-0.3f);
                Heard?.Invoke(Sound.Jump, At, 0.8f);
                return;
            }
            var flat = Vector3.MoveTowards(Vector3.ProjectOnPlane(Speed, Vector3.up), along.normalized * Top * 1.08f, Gain * dt);
            // Rises at first, then sinks: an arc along the wall.
            var up = Mathf.Lerp(Speed.y, Mathf.Lerp(2.6f, -2.4f, m_WallTime / 1.7f), 1f - Mathf.Exp(-7f * dt));
            Speed = new Vector3(flat.x, up, flat.z);
            Speed += m_Wall * ((0.42f * m_Size - (hit.distance + Radius * 0.6f)) * 90f * dt * 6f - Vector3.Dot(Speed, m_Wall) * 0.5f);
            if (Speed.y < 0f && Ray(At, Vector3.down, m_Body.Stand, out _))
                Let(0.2f);
        }

        // Moves the solid body, sliding along whatever is in its way.
        void Slide(Vector3 by)
        {
            var low = Mathf.Max(0f, m_Body.Stand * 0.42f - 0.02f);
            for (var i = 0; i < 4 && by.sqrMagnitude > 1e-9f; i++)
            {
                var far = by.magnitude;
                var way = by / far;
                Vector3 a = At + Vector3.up * 0.16f * m_Size, b = At - Vector3.up * low;
                if (!Physics.CapsuleCast(a, b, Radius, way, out var hit, far + 0.012f, Solid, QueryTriggerInteraction.Ignore) || hit.rigidbody != null && hit.rigidbody == m_Thing)
                {
                    At += by;
                    break;
                }
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                    hit.rigidbody.AddForceAtPosition(way * (Mathf.Min(Weight, hit.rigidbody.mass * 3f) * 0.05f * Speed.magnitude), hit.point, ForceMode.Impulse);
                var go = Mathf.Max(0f, hit.distance - 0.012f);
                At += way * go;
                by = Vector3.ProjectOnPlane(way * (far - go), hit.normal);
                var into = Vector3.Dot(Speed, hit.normal);
                if (into < 0f)
                {
                    if (Now == State.Tumble)
                    {
                        Bounce(hit, into);
                        by = Vector3.zero;
                    }
                    else
                        Speed -= hit.normal * into;
                }
            }
            // Pushed out of anything it still ended up in.
            var count = Physics.OverlapCapsuleNonAlloc(At + Vector3.up * 0.16f * m_Size, At - Vector3.up * low, Radius, s_Near, Solid, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (s_Near[i].attachedRigidbody != null)
                    continue;
                var near = s_Near[i] is MeshCollider { convex: false } ? At : s_Near[i].ClosestPoint(At);
                var out_ = At - near;
                if (out_.sqrMagnitude > 1e-8f && out_.magnitude < Radius)
                    At += out_.normalized * (Radius - out_.magnitude);
            }
        }

        static readonly Collider[] s_Near = new Collider[12];

        // ---- Knocked about ----

        // Something hit it: speed times weight, where. Light bodies fly; heavy ones flinch.
        public void Struck(Vector3 momentum, Vector3 where)
        {
            var kick = momentum / Weight;
            var force = kick.magnitude;
            if (force < 0.05f)
                return;
            m_Body.Thump(Mathf.Clamp(force * 0.12f, 0.08f, 0.8f));
            Heard?.Invoke(Sound.Knock, where, Mathf.Clamp01(force / 8f));
            Speed += kick;
            m_Push += kick;
            if (force < 2.6f || Now == State.Held)
                return;
            LetGo(false);
            Now = State.Tumble;
            m_Dizzy = Mathf.Clamp(0.45f + force * 0.09f, 0.6f, 1.6f);
            Speed += Vector3.up * Mathf.Min(3.4f, force * 0.45f);
            m_Spin = Vector3.Cross(Vector3.up, kick.normalized) * Mathf.Min(620f, 90f + force * 60f) + UnityEngine.Random.insideUnitSphere * 60f;
            for (var i = 0; i < 2; i++)
            {
                m_Hands[i].Down = false;
                m_Hands[i].Loose = new HunterSpring { At = m_Hands[i].At, Speed = Speed * 0.4f };
            }
        }

        void Bounce(in RaycastHit hit, float into)
        {
            Speed -= hit.normal * into * 1.42f;
            Speed = Vector3.Lerp(Speed, Vector3.ProjectOnPlane(Speed, hit.normal) * 0.72f + hit.normal * Vector3.Dot(Speed, hit.normal), 0.9f);
            // Rolling, not skidding: the spin takes after the ground going by.
            m_Spin = Vector3.Lerp(m_Spin, Vector3.Cross(hit.normal, Speed) / (Radius * 1.8f) * Mathf.Rad2Deg * 0.5f, 0.6f);
            var force = Mathf.Clamp01(-into / 9f);
            if (force > 0.12f)
            {
                m_Body.Thump(force * 0.8f);
                Heard?.Invoke(Sound.Knock, hit.point, force);
            }
        }

        void Roll(float dt)
        {
            m_Dizzy -= dt;
            Speed.y -= k_Gravity * dt;
            m_Up = Quaternion.AngleAxis(m_Spin.magnitude * dt, m_Spin.normalized) * m_Up;
            m_Spin *= Mathf.Exp(-0.7f * dt);
            Slide(Speed * dt);
            var near = Ray(At, Vector3.down, m_Body.Stand * 0.75f, out _);
            if (near)
            {
                var flat = Vector3.MoveTowards(Vector3.ProjectOnPlane(Speed, Vector3.up), Vector3.zero, 5f * dt);
                Speed = new Vector3(flat.x, Speed.y, flat.z);
            }
            if (m_Dizzy < 0f && near && Speed.magnitude < 3.2f)
            {
                Now = State.Ground;
                m_Coyote = 0f;
                m_Knocks = 1f;
            }
        }

        // ---- In somebody's hand ----

        public void Caught(HunterMover by)
        {
            LetGo(false);
            m_Holder = by;
            Now = State.Held;
            m_Swing = new HunterSpring { At = At, Speed = Speed };
            for (var i = 0; i < 2; i++)
            {
                m_Hands[i].Down = false;
                m_Hands[i].Loose = new HunterSpring { At = m_Hands[i].At, Speed = Speed };
            }
            Heard?.Invoke(Sound.Grab, At, 1f);
        }

        public void Freed(Vector3 speed)
        {
            m_Holder = null;
            m_Body.Stretch = 1f;
            Now = State.Air;
            m_AirTime = 0f;
            Speed = speed;
        }

        HunterSpring m_Swing;

        void Hang(float dt)
        {
            // Held round the chest; the rest swings below the fist, and stretches when it is swung hard.
            var fist = m_Holder.Grip(out var turn);
            m_Swing.Follow(fist + turn * new Vector3(0f, -0.06f, 0.10f) * m_Holder.m_Size, m_Holder.Speed, 9f, 0.6f, dt);
            Speed = m_Swing.Speed;
            At = m_Swing.At;
            m_Up = Vector3.Slerp(m_Up, (Vector3.up - Vector3.ClampMagnitude(Speed - m_Holder.Speed, 6f) * 0.10f).normalized, 1f - Mathf.Exp(-9f * dt));
            m_Body.Stretch = Mathf.Lerp(m_Body.Stretch, 1.12f + Mathf.Min(0.5f, (Speed - m_Holder.Speed).magnitude * 0.06f), 1f - Mathf.Exp(-8f * dt));
        }

        // The right palm, and how the hand is turned.
        public Vector3 Grip(out Quaternion turn)
        {
            var palm = m_Body.Hands[1];
            turn = Quaternion.LookRotation(palm.Point, palm.Up);
            return palm.At;
        }

        // ---- Hands ----

        void Hands(in Wish wish, float dt)
        {
            var speed = Speed.magnitude;
            var onWall = Now is State.Climb or State.WallRun;
            var planting = Now == State.Ground || onWall;
            // How often a hand comes down: faster and longer strides together.
            var stride = Mathf.Lerp(0.62f, 1.45f, Mathf.Clamp01(speed / Top)) * m_Size;
            m_Beat += speed * dt / stride;
            var busy = m_Thing != null || Victim != null || m_Windup > 0f;
            for (var side = 0; side < 2; side++)
            {
                ref var hand = ref m_Hands[side];
                ref var other = ref m_Hands[1 - side];
                if (side == 1 && (busy || m_Reach > 0f))
                {
                    hand.Down = false;
                    continue;
                }
                if (!planting)
                {
                    if (hand.Down)
                        hand = Loosen(hand);
                    Free(ref hand, side, wish, dt);
                    continue;
                }
                var normal = onWall ? m_Wall : Vector3.up;
                var shoulder = m_Body.Shoulder(side);
                var going = Vector3.ProjectOnPlane(Speed, normal);
                var pace = going.magnitude;
                var way = pace > 0.2f ? going / pace : Vector3.zero;
                if (hand.Down)
                {
                    hand.Time += dt;
                    var home = onWall ? WallHome(side) : Home(side, Vector3.zero);
                    var off = Vector3.ProjectOnPlane(hand.At - home, normal);
                    var behind = -Vector3.Dot(off, way);
                    var limit = pace > 0.6f ? (0.20f + 0.055f * Mathf.Min(pace, 7f) / Mathf.Sqrt(m_Size)) * m_Size : 0.15f * m_Size;
                    var late = pace > 0.6f ? behind > limit : off.magnitude > limit;
                    var far = Vector3.Distance(hand.At, shoulder) > m_Body.Reach * 1.10f;
                    // One hand stays down unless it is running flat out or can't reach.
                    if (late && (other.Down || other.Part > 0.62f || busy) || far)
                    {
                        hand.Down = false;
                        (hand.From, hand.FromUp, hand.Part, hand.Fresh) = (hand.At, hand.Up, 0f, false);
                        hand.Time = Mathf.Clamp(0.27f - 0.022f * pace / Mathf.Sqrt(m_Size), 0.105f, 0.27f) * Mathf.Sqrt(m_Size);
                    }
                }
                if (!hand.Down)
                {
                    hand.Part += dt / Mathf.Max(0.05f, hand.Time);
                    // Aim ahead: where the shoulder will be when it lands, and half a push further.
                    var left = Mathf.Max(0f, 1f - hand.Part) * hand.Time;
                    var ahead = going * left + way * ((0.17f + 0.045f * Mathf.Min(pace, 7f) / Mathf.Sqrt(m_Size)) * m_Size);
                    var from = (onWall ? WallHome(side) : Home(side, Vector3.zero)) + ahead;
                    if (Ray(from + normal * 0.55f * m_Size, -normal, 1.7f * m_Size, out var hit) && Vector3.Dot(hit.normal, normal) > 0.45f)
                        (hand.Goal, hand.GoalUp) = (hit.point, hit.normal);
                    else if (Ray(At, from - At, Vector3.Distance(from, At) + 0.2f, out hit))
                        (hand.Goal, hand.GoalUp) = (hit.point, hit.normal);
                    else
                        (hand.Goal, hand.GoalUp) = (from - normal * 0.1f * m_Size, normal);
                    var t = Mathf.Clamp01(hand.Part);
                    if (hand.Fresh)
                        hand.From += Speed * dt;
                    // Leaves slowly, arrives fast: a slap, not a glide.
                    var s = t * t * (3f - 2f * t);
                    s = Mathf.Lerp(s, t * t, 0.25f);
                    var lift = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.85f)) * ((0.13f + 0.018f * pace) * m_Size * (hand.Fresh ? 0f : 1f));
                    var outward = Facing * new Vector3(side == 0 ? -1f : 1f, 0f, 0f) * (hand.Fresh ? 0f : Mathf.Sin(Mathf.PI * t) * 0.07f * m_Size);
                    hand.At = Vector3.Lerp(hand.From, hand.Goal, s) + normal * lift + outward;
                    // Peels heel first, comes down with the fingers up.
                    var roll = hand.Fresh ? 0f : t < 0.45f ? Mathf.Sin(t / 0.45f * Mathf.PI) * 48f : -Mathf.Sin((t - 0.45f) / 0.55f * Mathf.PI) * 24f;
                    var up = Vector3.Slerp(hand.FromUp, hand.GoalUp, s);
                    var point = Point(up, side);
                    var tip = Quaternion.AngleAxis(roll, Vector3.Cross(up, point));
                    (hand.Up, hand.Point) = (tip * up, tip * point);
                    if (hand.Part >= 1f)
                    {
                        hand.Down = true;
                        hand.Time = 0f;
                        (hand.At, hand.Up) = (hand.Goal, hand.GoalUp);
                        hand.Point = Point(hand.Up, side);
                        Heard?.Invoke(Sound.Slap, hand.At, Mathf.Clamp01(0.15f + pace / Top));
                    }
                    hand.Loose.At = hand.At;
                    hand.Loose.Speed = going;
                }
            }
            Carry(wish, dt);
        }

        static Hand Loosen(Hand hand)
        {
            hand.Down = false;
            hand.Loose = new HunterSpring { At = hand.At };
            return hand;
        }

        Vector3 WallHome(int side)
        {
            // Above the shoulders when climbing; when running along, the near hand works lower and the far one reaches over.
            var right = Vector3.Cross(Vector3.up, -m_Wall);
            var high = Now == State.Climb ? 0.34f : 0.16f;
            return At - m_Wall * 0.3f * m_Size + right * ((side == 0 ? -0.24f : 0.24f) * m_Size) + Vector3.up * high * m_Size;
        }

        Vector3 Point(Vector3 up, int side)
        {
            var ahead = Now is State.Climb or State.WallRun ? Vector3.up + Vector3.ProjectOnPlane(Speed, m_Wall) * 0.06f : Facing * new Vector3(side == 0 ? 0.10f : -0.10f, 0f, 1f);
            var point = Vector3.ProjectOnPlane(ahead, up);
            return point.sqrMagnitude > 1e-4f ? point.normalized : Vector3.ProjectOnPlane(Facing * Vector3.forward + Vector3.up * 0.1f, up).normalized;
        }

        // Nothing to push on: in the air, tumbling, or held.
        void Free(ref Hand hand, int side, in Wish wish, float dt)
        {
            var out_ = side == 0 ? -1f : 1f;
            var shoulder = m_Body.Shoulder(side);
            var body = Quaternion.FromToRotation(Vector3.up, m_Up) * Facing;
            Vector3 goal, up, point;
            float hertz = 4.2f, damping = 0.55f;
            var reach = m_Body.Reach;
            if (Now == State.Air)
            {
                // Thrown back and down by the push, wide at the top, reaching for the ground before it comes.
                var rise = Mathf.Clamp(Speed.y / 6f, -1f, 1f);
                var ahead = Vector3.ProjectOnPlane(Speed, Vector3.up) * 0.05f;
                goal = shoulder + body * new Vector3(out_ * (0.34f + 0.16f * (1f - Mathf.Abs(rise))), -0.42f + 0.34f * (1f - Mathf.Abs(rise)), rise > 0f ? -0.30f * rise + 0.06f : -0.34f * rise + 0.06f) * m_Size + ahead;
                if (m_MantleTime > 0f)
                    goal = shoulder + body * new Vector3(out_ * 0.22f, -0.62f, 0.12f) * m_Size;
                if (Speed.y < 0f && Ray(goal + Vector3.up * 0.3f * m_Size, Vector3.down, 0.3f * m_Size - Speed.y * 0.22f + 0.4f * m_Size, out var floor))
                {
                    var near = Mathf.Clamp01(1f - (At.y - floor.point.y - m_Body.Stand) / Mathf.Max(0.2f, -Speed.y * 0.22f));
                    goal = Vector3.Lerp(goal, new Vector3(goal.x, Mathf.Max(floor.point.y, shoulder.y - reach), goal.z), near);
                }
                (up, point) = (body * new Vector3(out_ * 0.25f, 1f, 0.1f), body * new Vector3(out_ * 0.25f, -0.25f - 0.3f * rise, 1f));
                (hertz, damping) = (5f, 0.6f);
            }
            else if (Now == State.Held)
            {
                // One hand hauls at the fist that holds it, the other beats the air.
                var fist = m_Holder.Grip(out _);
                m_Flail += dt * 8.5f;
                goal = side == 0 ? fist + Vector3.up * 0.16f + body * new Vector3(-0.10f, 0f, 0.05f) : shoulder + body * new Vector3(0.42f + 0.14f * Mathf.Sin(m_Flail), 0.18f * Mathf.Cos(m_Flail * 1.3f), 0.22f * Mathf.Sin(m_Flail * 0.7f + 1f)) * m_Size;
                (up, point) = (body * new Vector3(out_ * 0.5f, 0.8f, -0.2f), body * new Vector3(out_ * 0.4f, 0.2f, 1f));
                (hertz, damping) = (5.5f, 0.45f);
            }
            else
            {
                // Limp: thrown outward by the spin, dragged by its own weight.
                goal = shoulder + (m_Up * -0.35f + body * Vector3.right * out_ * 0.8f).normalized * reach * 0.86f + Vector3.down * 0.18f * m_Size;
                (up, point) = (body * new Vector3(out_ * 0.6f, 0.7f, 0f), goal - shoulder);
                (hertz, damping) = (2.4f, 0.28f);
            }
            hand.Loose.Follow(goal, Speed, hertz / Mathf.Pow(m_Size, 0.35f), damping, dt);
            var from = hand.Loose.At - shoulder;
            if (from.magnitude > reach * 1.06f)
            {
                hand.Loose.At = shoulder + from.normalized * reach * 1.06f;
                hand.Loose.Speed -= from.normalized * Mathf.Max(0f, Vector3.Dot(hand.Loose.Speed - Speed, from.normalized));
            }
            // Hands don't go through walls either.
            if (Ray(shoulder, hand.Loose.At - shoulder, Vector3.Distance(shoulder, hand.Loose.At), out var hit) && hit.rigidbody == null)
            {
                hand.Loose.At = hit.point + hit.normal * 0.01f;
                hand.Loose.Speed = Vector3.ProjectOnPlane(hand.Loose.Speed, hit.normal);
                up = Vector3.Lerp(up.normalized, hit.normal, 0.8f);
            }
            hand.At = hand.Loose.At;
            var ease = 1f - Mathf.Exp(-14f * dt);
            hand.Up = Vector3.Slerp(hand.Up, up.normalized, ease);
            hand.Point = Vector3.Slerp(hand.Point, Vector3.ProjectOnPlane(point, hand.Up).normalized, ease);
            // When it next finds ground, the hand swings in from here.
            (hand.From, hand.FromUp, hand.Part, hand.Time) = (hand.At, hand.Up, 0f, 0.11f * Mathf.Sqrt(m_Size));
            hand.Fresh = true;
        }

        float m_Flail, m_Reach;
        // Just thrown: solid again once it is clear of whoever threw it.
        Rigidbody m_Flung;
        float m_FlungTime;
        Rigidbody m_Wanted;
        HunterMover m_Prey;

        // What the right hand takes, holds and throws.
        void Carry(in Wish wish, float dt)
        {
            ref var hand = ref m_Hands[1];
            var press = wish.Grab && !m_WasGrab;
            var toss = wish.Throw && !m_WasThrow;
            (m_WasGrab, m_WasThrow) = (wish.Grab, wish.Throw);
            if (Now is State.Tumble or State.Held)
                return;
            var shoulder = m_Body.Shoulder(1);
            var look = Quaternion.LookRotation(wish.Look, Vector3.up);
            if (press && m_Thing == null && Victim == null && m_Reach <= 0f)
                (m_Wanted, m_Prey, m_Reach) = (Nearest(wish.Look), Near?.Invoke(this, wish.Look), 0.30f);
            var goal = Vector3.zero;
            var holding = true;
            var grip = 0f;
            if (m_Reach > 0f)
            {
                // Lunges at it, open; closes on it, or on air.
                m_Reach -= dt;
                goal = m_Prey != null ? m_Prey.At : m_Wanted != null ? m_Wanted.worldCenterOfMass : shoulder + look * new Vector3(-0.1f, -0.05f, 0.85f) * m_Size;
                hand.Loose.Follow(shoulder + Vector3.ClampMagnitude(goal - shoulder, m_Body.Reach * 1.12f), Speed, 8f / Mathf.Pow(m_Size, 0.25f), 0.8f, dt);
                var close = Vector3.Distance(hand.Loose.At, goal);
                if (m_Prey != null && close < 0.42f * m_Size)
                {
                    Victim = m_Prey;
                    m_Prey.Caught(this);
                    m_Reach = 0f;
                }
                else if (m_Prey == null && m_Wanted != null && close < 0.36f * m_Size)
                {
                    m_Thing = m_Wanted;
                    m_Thing.isKinematic = true;
                    m_Thing.gameObject.layer = 0;
                    m_Reach = 0f;
                    Heard?.Invoke(Sound.Grab, hand.Loose.At, 0.5f);
                }
                if (m_Reach <= 0f)
                    (m_Wanted, m_Prey) = (null, null);
            }
            else if (m_Thing != null || Victim != null || m_Windup > 0f)
            {
                grip = 0.9f;
                if (toss && m_Windup <= 0f)
                    m_Windup = 0.50f;
                if (m_Windup > 0f)
                {
                    // Back over the shoulder, then through: it leaves the hand as the arm passes the ear.
                    var was = m_Windup;
                    m_Windup -= dt;
                    var through = Mathf.SmoothStep(0f, 1f, (0.28f - m_Windup) / 0.22f);
                    // An arc over the top, not a straight line past the head.
                    goal = shoulder + look * (Vector3.Lerp(new Vector3(0.26f, 0.48f, -0.44f), new Vector3(-0.10f, 0.10f, 0.98f), through) + Vector3.up * (0.22f * Mathf.Sin(Mathf.PI * through))) * m_Size;
                    hand.Loose.Follow(goal, Speed, Mathf.Lerp(5f, 9f, through) / Mathf.Pow(m_Size, 0.2f), 0.85f, dt);
                    if (was > 0.13f && m_Windup <= 0.13f)
                        Toss(wish.Look);
                    if (m_Windup <= 0.13f)
                        grip = 0f;
                }
                else
                {
                    goal = shoulder + look * (Victim != null ? new Vector3(-0.16f, 0.12f, 0.80f) : new Vector3(0.10f, -0.16f, 0.52f)) * m_Size;
                    hand.Loose.Follow(goal, Speed, 4.6f / Mathf.Pow(m_Size, 0.3f), 0.62f, dt);
                }
            }
            else
                holding = false;
            m_GripNow = Mathf.MoveTowards(m_GripNow, m_Reach > 0f ? -0.15f : grip, dt * 9f);
            if (!holding)
                return;
            hand.Down = false;
            hand.At = hand.Loose.At;
            var ease = 1f - Mathf.Exp(-16f * dt);
            var along = (hand.At - shoulder).normalized;
            hand.Up = Vector3.Slerp(hand.Up, Vector3.ProjectOnPlane(Vector3.up + look * Vector3.right * 0.7f, along).normalized, ease);
            hand.Point = Vector3.Slerp(hand.Point, Vector3.ProjectOnPlane(along, hand.Up).normalized, ease);
            (hand.From, hand.FromUp, hand.Part, hand.Time) = (hand.At, hand.Up, 0f, 0.18f * Mathf.Sqrt(m_Size));
            hand.Fresh = true;
            if (m_Thing != null)
                m_Thing.transform.SetPositionAndRotation(hand.At + Quaternion.LookRotation(hand.Point, hand.Up) * new Vector3(0f, -0.10f, 0.07f) * m_Size, Quaternion.LookRotation(hand.Point, hand.Up));
        }

        float m_GripNow;

        // Finds somebody in reach to take hold of; set by the game.
        public Func<HunterMover, Vector3, HunterMover> Near;

        Rigidbody Nearest(Vector3 look)
        {
            var count = Physics.OverlapSphereNonAlloc(At + look * 0.4f * m_Size, m_Body.Reach * 1.25f, s_Near, Solid, QueryTriggerInteraction.Ignore);
            Rigidbody best = null;
            var most = 0.1f;
            for (var i = 0; i < count; i++)
            {
                var thing = s_Near[i].attachedRigidbody;
                if (thing == null || thing.isKinematic || thing.mass > Weight * 0.6f)
                    continue;
                var to = thing.worldCenterOfMass - At;
                var score = (1.2f + Vector3.Dot(to.normalized, look)) / (0.6f + to.magnitude);
                if (score > most)
                    (best, most) = (thing, score);
            }
            return best;
        }

        void Toss(Vector3 look)
        {
            // Lighter things go faster; a monster throws a monkey across the hall.
            var way = (look + Vector3.up * 0.16f).normalized;
            if (Victim != null)
            {
                var victim = Victim;
                Victim = null;
                victim.Freed(Speed * 0.4f);
                victim.Struck(way * 11.5f * victim.Weight, victim.At);
            }
            else if (m_Thing != null)
            {
                var speed = Mathf.Lerp(15f, 8f, Mathf.Clamp01(m_Thing.mass / (Weight * 0.5f)));
                m_Thing.isKinematic = false;
                m_Thing.linearVelocity = way * speed + Speed * 0.6f;
                m_Thing.angularVelocity = UnityEngine.Random.insideUnitSphere * 9f;
                (m_Flung, m_FlungTime) = (m_Thing, 0.15f);
                Thrown?.Invoke(this, m_Thing);
                m_Thing = null;
            }
            // The body follows its arm.
            m_Push += look * 1.6f;
            Heard?.Invoke(Sound.Throw, At, 1f);
        }

        public event Action<HunterMover, Rigidbody> Thrown;

        public void LetGo(bool gently)
        {
            if (m_Thing != null)
            {
                m_Thing.isKinematic = false;
                m_Thing.linearVelocity = Speed;
                m_Thing.gameObject.layer = Layer;
                m_Thing = null;
            }
            if (Victim != null)
            {
                var victim = Victim;
                Victim = null;
                victim.Freed(Speed + Vector3.up * (gently ? 0.5f : 2.5f));
            }
            (m_Windup, m_Reach) = (0f, 0f);
        }

        // ---- To the body ----

        void Give(in Wish wish, float dt)
        {
            var body = m_Body;
            // Weight stays behind (founder, 25 December): it leans back as it speeds up and runs, forward as it stops,
            // outward in a turn, and a little toward the hand it is on.
            var gained = Vector3.ClampMagnitude((Speed - m_LastGiven) / dt, 30f);
            m_LastGiven = Speed;
            gained.y = 0f;
            var flat = Vector3.ProjectOnPlane(Speed, Vector3.up);
            var goal = Vector3.up;
            switch (Now)
            {
                case State.Ground:
                    var sway = (m_Hands[1].Down ? 1f : 0f) - (m_Hands[0].Down ? 1f : 0f);
                    goal = Vector3.up - gained * 0.020f - flat * 0.034f + Facing * Vector3.right * (sway * 0.07f * Mathf.Clamp01(flat.magnitude / 3f));
                    break;
                case State.Air:
                    goal = Vector3.up - flat * 0.030f - flat.normalized * (Mathf.Clamp(Speed.y, -4f, 6f) * 0.03f);
                    break;
                case State.Climb:
                    var swing = Vector3.Cross(Vector3.up, m_Wall) * (Mathf.Sin(m_Beat * Mathf.PI) * 0.16f * Mathf.Clamp01(Speed.magnitude));
                    goal = Vector3.up + m_Wall * 0.12f + swing;
                    break;
                case State.WallRun:
                    goal = Vector3.up + m_Wall * 0.62f - flat * 0.030f;
                    break;
            }
            m_Push = Vector3.Lerp(m_Push, Vector3.zero, 1f - Mathf.Exp(-6f * dt));
            m_Knocks = Mathf.MoveTowards(m_Knocks, 0f, dt / 0.7f);
            if (Now is not (State.Tumble or State.Held))
                m_Up = Vector3.Slerp(m_Up, (goal + m_Push * 0.10f).normalized, 1f - Mathf.Exp(-Mathf.Lerp(9f, 4.5f, m_Knocks) * dt / Mathf.Pow(m_Size, 0.3f)));
            body.Chest = At;
            body.Speed = Speed;
            body.Up = m_Up;
            body.Facing = m_Yaw;
            var look = Quaternion.LookRotation(wish.Look, Vector3.up);
            // The neck turns so far; past that the body has to. Knocked about, the head goes with the body.
            var ahead = Quaternion.FromToRotation(Vector3.up, m_Up) * Facing;
            body.Look = Now == State.Tumble ? Quaternion.Slerp(look, ahead, 0.85f) : Quaternion.RotateTowards(Facing, look, 78f);
            for (var side = 0; side < 2; side++)
            {
                ref var hand = ref m_Hands[side];
                body.Hands[side] = new HunterBody.Palm { At = hand.At, Up = hand.Up, Point = hand.Point, Down = hand.Down, Grip = side == 1 ? Mathf.Max(0f, m_GripNow) : Now == State.Held ? 0.8f : 0f };
            }
        }

        Vector3 m_LastGiven;
    }
}
