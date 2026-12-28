using System;
using System.Collections.Generic;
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
            // Swing the tool; both arms up.
            public bool Strike, Raise;
            // Too afraid to run: down on the floor, hands to its cheeks.
            public bool Cower;
            // Struck by a real arm: the raising was yours, so the blow comes at once.
            public bool Swung;
            // Your own hands, when a camera sees them. The arms do what they do, and no more.
            public Real Left, Right;
            // Nothing but your own hands is shown: an arm the camera doesn't see isn't there for you.
            public bool Yours;
        }

        public struct Real
        {
            // Seen now; closed; and drawing the floor towards you.
            public bool Seen, Fist, Pull;
            // From your eyes, in metres: right, up, ahead of where you look. The back of the hand, and where the fingers go.
            public Vector3 At, Up, Point;
            // How far your thumb, your index finger and the others are closed, 0..1.
            public Vector3 Fingers;
        }

        public enum State { Ground, Air, Wall, Ceiling, Tumble, Held, Posed }

        // Somebody else moves it: where the chest and the hands go, in the map. See HunterDeaths.
        public sealed class Pose
        {
            public Vector3 At, Up = Vector3.up, Look = Vector3.forward;
            public float Yaw, Hertz = 7f, Damping = 0.72f;
            public readonly Hold[] Hands = new Hold[2];
            // A hand nobody moves beats the air, this hard; at nought it hangs.
            public float Panic = 1f;
            // How far the neck lets the head turn, degrees.
            public float Neck = 100f;
        }
        public struct Hold
        {
            public bool Set, Down;
            public Vector3 At, Up, Point;
            public float Grip, Hertz;
        }
        public enum Sound { Step, Jump, Land, Knock, Grab, Throw, Free, Swing, Strike }

        const float k_Gravity = 13f;
        // The map and loose things are on the layer that pointers ignore, so menus never hit them.
        public const int Layer = 2, Solid = 1 << Layer;

        struct Hand
        {
            public Vector3 At, From, Goal, Up, FromUp, GoalUp, Point;
            public bool Down;
            // Through the swing, 0..1, and how long the swing takes. Down: how long it has lain there.
            public float Part, Time;
            // The beat it lands on: one whole beat after the other hand.
            public float Due;
            // Comes from the air, not from a step: straight to its place, taking the body's speed with it.
            public bool Fresh;
            public HunterSpring Loose;
        }

        readonly HunterBody m_Body;
        readonly Hand[] m_Hands = new Hand[2];
        readonly float m_Size;
        // The hand that takes and throws: the right, or the left if the right arm has a tool. `m_Out`: its side.
        int m_Catch;
        float m_Out;
        public int Catch => m_Catch;
        // Pushes off walls since it last stood on something, and which hand gives the next.
        const int k_Hops = 7;
        int m_Hops, m_Side;
        Vector3 m_Slap;
        Vector3 m_Up = Vector3.up, m_Wall, m_Push, m_Spin, m_LastSpeed, m_LeanBy, m_Ledge;
        float m_Yaw, m_YawSpeed, m_Crouch, m_Coyote, m_Hold, m_Dizzy, m_AirTime, m_WallTime, m_WallRest, m_NearWall, m_Beat, m_Windup, m_MantleTime, m_Knocks, m_LastDue;
        bool m_Jumped, m_WasGrab, m_WasThrow, m_Leap;
        HunterDial m_Height;
        Rigidbody m_Thing;
        HunterMover m_Holder;

        public Vector3 At, Speed;
        // Wading, or somebody hanging on to it: this much of its speed is left.
        public float Slowed = 1f;
        // The tool runs without being swung.
        public bool Working;
        // Hands put down so far, for measuring.
        public int Steps { get; private set; }
        public State Now = State.Ground;
        public float Top, Gain, JumpHigh, Weight;
        // Whom this one has in its hand.
        public HunterMover Victim { get; private set; }
        // What it can take, and what is left of it.
        public HunterLife Life;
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
            // Hunter and hunted are equally fast (founder, 25 December): you get away by where you go, not by being quicker.
            (Top, Gain, JumpHigh, Weight) = (9.6f, 30f, 2.5f, body.Heavy ? 420f : 32f);
            (m_Catch, m_Out) = body.Tool == HunterBody.Carries.Nothing ? (1, 1f) : (0, -1f);
            Put(floor, yaw);
        }

        public void Put(Vector3 floor, float yaw)
        {
            m_Yaw = yaw;
            m_Sure = At = floor + Vector3.up * m_Body.Stand;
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
            (m_Limp, m_Posed, m_Up, m_Spin, m_Swung, m_Stun, Slowed, Working, m_Hops) = (false, null, Vector3.up, Vector3.zero, 0f, 0f, 1f, false, 0);
        }

        Quaternion Facing => Quaternion.Euler(0f, m_Yaw, 0f);
        static bool Ray(Vector3 from, Vector3 way, float far, out RaycastHit hit) => Physics.Raycast(from, way, out hit, far, Solid, QueryTriggerInteraction.Ignore);

        // Where a hand would stand under its shoulder, a little ahead; your own further, so you see them work.
        Vector3 Home(int side, Vector3 ahead) => At + Facing * new Vector3((side == 0 ? -0.36f : 0.36f) * m_Size, 0f, (m_Body.Own ? 0.54f : 0.14f) * m_Size) + ahead;

        // ---- Each step ----

        public void Step(in Wish wish, float dt)
        {
            if (dt <= 0f)
                return;
            if ((m_FlungTime -= dt) <= 0f)
                Clear();
            if (Now == State.Posed)
            {
                Perform(dt);
                if (Open(m_Sure, At))
                    m_Sure = At;
                Give(wish, dt);
                return;
            }
            var parts = Mathf.Clamp(Mathf.CeilToInt(dt / 0.0125f), 1, 4);
            var (put, was) = (m_Back, At);
            for (var i = 0; i < parts; i++)
                Move(wish, dt / parts);
            // Wedged, and put back to the same point again and again, or falling and not getting anywhere, as in the corner under
            // a flight of stairs: out, onto the nearest floor.
            m_Wedged = (m_Back > put || Now == State.Air && (At - was).sqrMagnitude < 1e-5f) && Now is not (State.Held or State.Posed) ? m_Wedged + dt : Mathf.Max(0f, m_Wedged - 3f * dt);
            if (m_Wedged > 0.7f)
            {
                m_Wedged = 0f;
                (At, Speed) = (HunterPlace.Floor(At + Vector3.down * m_Body.Stand) + Vector3.up * m_Body.Stand, Vector3.zero);
                m_Sure = At;
            }
            Hands(wish, dt);
            Give(wish, dt);
        }

        void Move(in Wish wish, float dt)
        {
            m_LastSpeed = Speed;
            var way = Vector3.ProjectOnPlane(wish.Way, Vector3.up);
            m_Stun -= dt;
            var want = Vector3.ClampMagnitude(way, 1f) * (Top * (wish.Sprint ? 1f : 0.55f) * (m_Thing != null || Victim != null ? 0.88f : 1f) * (m_Stun > 0f ? 0.15f : Slowed));
            // Both arms up: nothing holds the torso, so it comes to rest on the floor and stays there.
            m_Raised = (wish.Raise || wish.Cower) && Now == State.Ground && m_Thing == null && Victim == null && m_Windup <= 0f && m_Swung <= 0f;
            m_Rest = Mathf.MoveTowards(m_Rest, m_Raised ? 1f : 0f, dt / (m_Raised ? 0.16f : 0.22f));
            if (m_Raised)
                want = Vector3.zero;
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
                    Within();
                    return;
                case State.Tumble:
                    Roll(dt);
                    Within();
                    return;
                case State.Wall:
                    Push(want, wish, dt);
                    break;
                case State.Ceiling:
                    Dangle(want, dt);
                    break;
                default:
                    Stand(want, wish, dt);
                    break;
            }
            Slide(Speed * dt);
            Within();
        }

        // Where it last was with nothing but air between there and here: never through a wall, however it was thrown or let go.
        Vector3 m_Sure;
        int m_Back;
        float m_Wedged;

        void Within()
        {
            // Carried along a wall it is pressed against it, not into it.
            if (Now == State.Held && Physics.Linecast(m_Holder.m_Sure, At, out var hit, Solid, QueryTriggerInteraction.Ignore) && hit.rigidbody == null)
                At = Vector3.MoveTowards(hit.point, m_Holder.m_Sure, Radius);
            if (Open(Now == State.Held ? m_Holder.m_Sure : m_Sure, At))
                m_Sure = At;
            else if (Now == State.Held)
                At = m_Sure = m_Holder.m_Sure;
            else
                (At, Speed, m_Back) = (m_Sure, Vector3.ClampMagnitude(Speed, 2f), m_Back + 1);
        }

        // Nothing solid between the two, nor round the second.
        static bool Open(Vector3 from, Vector3 to)
        {
            if (Blocked(from, to))
                return false;
            var count = Physics.OverlapSphereNonAlloc(to, 0.02f, s_Near, Solid, QueryTriggerInteraction.Ignore);
            return !Fixed(count);
        }

        public static bool Blocked(Vector3 from, Vector3 to) => Physics.Linecast(from, to, out var hit, Solid, QueryTriggerInteraction.Ignore) && hit.rigidbody == null;

        static bool Fixed(int count)
        {
            for (var i = 0; i < count; i++)
                if (s_Near[i].attachedRigidbody == null)
                    return true;
            return false;
        }

        // ---- Under a ceiling, hand over hand ----

        // Up to whatever is overhead, and along it; again to let go. False: nothing to hold on to up there.
        public bool Cling(bool on)
        {
            if (!on)
            {
                if (Now == State.Ceiling)
                    (Now, m_AirTime) = (State.Air, 0f);
                return true;
            }
            if (Now is not (State.Ground or State.Air or State.Wall) || m_Stun > 0f || !Above(out _))
                return false;
            LetGo(true);
            (Now, m_Leap, m_Crouch) = (State.Ceiling, false, 0f);
            m_Body.Thump(-0.4f);
            Heard?.Invoke(Sound.Jump, At, 1f);
            return true;
        }

        const float k_Overhead = 14f;
        bool Above(out RaycastHit hit) => Physics.SphereCast(At, Radius * 0.6f, Vector3.up, out hit, k_Overhead, Solid, QueryTriggerInteraction.Ignore) && hit.normal.y < -0.45f && hit.rigidbody == null;
        // Close enough for its hands.
        bool m_Hung;

        void Dangle(Vector3 want, float dt)
        {
            if (!Above(out var hit) || m_Jumped && m_Hold > 0f && m_Hung)
            {
                m_Hold = 0f;
                Cling(false);
                return;
            }
            var over = hit.point.y - At.y;
            var stand = m_Body.Stand;
            m_Hung = over < stand * 1.25f;
            var flat = Vector3.ProjectOnPlane(Speed, Vector3.up);
            if (m_Hung)
            {
                // Hangs from two springs, and swings a little lower at speed.
                var w = 2f * Mathf.PI * 3.4f * Mathf.Pow(m_Size, -0.35f);
                Speed.y += (w * w * (over - stand * 0.96f) - 1.3f * w * Speed.y) * dt;
                flat = Vector3.MoveTowards(flat, want * 0.85f, Gain * dt);
            }
            else
            {
                Speed.y = Mathf.MoveTowards(Speed.y, 11f, 60f * dt);
                flat = Vector3.MoveTowards(flat, want * 0.6f, Gain * 0.5f * dt);
            }
            Speed = new Vector3(flat.x, Mathf.Clamp(Speed.y, -9f, 11f), flat.z);
            m_Hops = 0;
        }

        // Thrown by its own arms: a pounce, a leap, a rope.
        public void Launch(Vector3 speed)
        {
            if (Now is State.Tumble or State.Held or State.Posed)
                return;
            (Speed, Now, m_AirTime, m_Coyote, m_Leap, m_Crouch, m_Hops) = (speed, State.Air, 0f, 0f, false, 0f, 0);
            m_Body.Thump(-0.4f);
            Heard?.Invoke(Sound.Jump, At, 1f);
        }

        float m_Stun;
        public bool Stunned => m_Stun > 0f;

        // Too heavy to fall over, but it lets go and stands there.
        public void Stagger(float seconds)
        {
            if (Now is State.Held or State.Posed)
                return;
            LetGo(true);
            m_Stun = Mathf.Max(m_Stun, seconds);
            m_Swung = 0f;
            m_Body.Thump(0.5f);
            m_Body.Face.Jolt(0.8f);
            if (Now == State.Ceiling)
                Cling(false);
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
                    m_Body.Thump(Mathf.Clamp(fall * 0.105f, 0.05f, 0.95f));
                    Heard?.Invoke(Sound.Land, hit.point, Mathf.Clamp01(fall / 9f));
                }
                Now = State.Ground;
                m_AirTime = 0f;
                m_Hops = 0;
                m_Coyote = 0.10f;
                // The arms are springs: they give when it lands and push it back up.
                var stride = Mathf.Clamp01(flat.magnitude / Top);
                // Thrown up by each hand and floating to the next: lowest as one lands, highest half way.
                var since = Mathf.Repeat(m_Beat - Mathf.Max(m_Hands[0].Down ? m_Hands[0].Due : -1e6f, m_Hands[1].Down ? m_Hands[1].Due : -1e6f, m_LastDue), 1f);
                // As high as something thrown up that often would go; half of it from inside, where it is your own eyes that bounce.
                var bob = (4f * since * (1f - since) - 0.6f) * (m_Body.Own ? 0.075f : 0.17f) * m_Size * stride;
                var high = Mathf.Lerp(Mathf.Max(m_Body.Sit, stand * (1f - 0.04f * stride - 0.13f * m_Crouch) + bob), m_Body.Sit, m_Rest);
                float w = 2f * Mathf.PI * Mathf.Lerp(m_Body.Own ? 3.3f : 2.9f, 5f, stride) * Mathf.Pow(m_Size, -0.35f);
                Speed.y += (w * w * (high - under) - 2f * Mathf.Lerp(m_Body.Own ? 0.62f : 0.40f, 0.75f, m_Rest) * w * Speed.y) * dt;
                Speed.y = Mathf.Clamp(Speed.y, -14f, 6f);
                // Each push speeds it up a little more than the glide between.
                var push = Gain * (0.8f + 0.4f * Mathf.Clamp01(1f - since * 1.6f));
                var gain = Vector3.Dot(want, flat) < 0f || want.sqrMagnitude < 0.01f ? Gain * (m_Raised ? 0.4f : 1.25f) : push;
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
                if (m_Hold > 0f && m_Coyote > 0f && !m_Raised)
                    (m_Leap, m_Hold) = (true, 0f);
            }

            // Nobody climbs (founder, 25 December): a wall is slapped and jumped off, again and again, along it or up it.
            m_NearWall = 0f;
            if (want.sqrMagnitude < 0.05f)
                return;
            var ahead = want.normalized;
            // Nearly over the top: both hands push down on the edge.
            if (Now == State.Air && m_Hops > 0 && m_MantleTime <= 0f && Ray(At - Vector3.up * 0.38f * m_Size, ahead, 0.75f * m_Size, out _) && !Ray(At + Vector3.up * 0.10f * m_Size, ahead, 0.95f * m_Size, out _))
            {
                Speed.y = Mathf.Max(Speed.y, Mathf.Sqrt(2f * k_Gravity * 0.60f * m_Size));
                Speed += ahead * 1.4f;
                m_MantleTime = 0.4f;
                m_WallRest = 0.3f;
                Heard?.Invoke(Sound.Jump, At, 0.4f);
                return;
            }
            if (m_Hops >= k_Hops || m_MantleTime > 0f)
                return;
            // Feels for walls as far ahead as it gets in a quarter of a second, so the hand is out in time.
            var far = 0.62f * m_Size + (Now == State.Air ? flat.magnitude * 0.25f : 0f);
            if (Wall(ahead, far, out var wall) && Vector3.Dot(ahead, -wall.normal) > 0.35f)
            {
                // Low things are stepped over by the spring; only what is above the chest is a wall.
                if (Ray(At + Vector3.up * 0.25f * m_Size, -wall.normal, far + 0.3f * m_Size, out _))
                    Meet(wall, far);
            }
            else if (Now == State.Air && flat.magnitude > Top * 0.4f)
                for (var side = -1; side <= 1; side += 2)
                    if (Wall(Vector3.Cross(Vector3.up, flat.normalized) * side, 0.95f * m_Size, out var beside))
                    {
                        // Skimming along it: drawn in a little, as somebody reaching for it would be.
                        if (m_WallRest <= 0f)
                            Speed -= Vector3.ProjectOnPlane(beside.normal, Vector3.up).normalized * (7f * dt);
                        Meet(beside, 0.95f * m_Size);
                        break;
                    }
        }

        void Meet(in RaycastHit wall, float far)
        {
            var normal = Vector3.ProjectOnPlane(wall.normal, Vector3.up).normalized;
            // The hand on the wall's side; facing it, left and right by turns.
            var beside = Vector3.Dot(Facing * Vector3.right, -normal);
            var side = Mathf.Abs(beside) > 0.40f ? (beside > 0f ? 1 : 0) : m_Hops % 2;
            if (m_Thing != null || Victim != null || m_Windup > 0f)
                side = 1 - m_Catch;
            var right = Vector3.Cross(Vector3.up, -normal);
            var along = Vector3.ProjectOnPlane(Speed, normal);
            var spot = At + right * ((side == 0 ? -0.20f : 0.20f) * m_Size) + Vector3.up * (0.24f * m_Size) + new Vector3(along.x, 0f, along.z) * 0.05f;
            m_Slap = Ray(spot + normal * 0.1f, -normal, far + 0.8f * m_Size, out var there) ? there.point : wall.point;
            (m_NearWall, m_Wall) = (1f, normal);
            if (m_WallRest <= 0f && wall.distance < 0.34f * m_Size)
            {
                Now = State.Wall;
                m_Side = side;
                m_WallTime = 0f;
                m_Leap = false;
                m_Crouch = 0f;
                m_Hops++;
            }
            else if (m_WallRest <= 0f)
                m_Side = side;
            else
                m_NearWall = 0f;
        }

        bool Wall(Vector3 way, float far, out RaycastHit hit) =>
            Physics.SphereCast(At - way * 0.05f, Radius * 0.6f, way, out hit, far, Solid, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.35f && hit.rigidbody == null;

        void Let(float rest)
        {
            Now = State.Air;
            m_AirTime = 0.05f;
            m_WallRest = rest;
        }

        // On the wall for a tenth of a second: the arm gives, then throws the body on.
        void Push(Vector3 want, in Wish wish, float dt)
        {
            m_WallTime += dt;
            var along = Vector3.ProjectOnPlane(want, m_Wall);
            var into = Mathf.Max(0f, Vector3.Dot(want, -m_Wall)) / Top;
            var goal = along * 0.85f + Vector3.up * Mathf.Max(0f, Speed.y * 0.6f);
            Speed = Vector3.Lerp(Speed, goal, 1f - Mathf.Exp(-13f * dt));
            if (m_WallTime < 0.10f * Mathf.Sqrt(m_Size))
                return;
            // Each push lifts a little less than the last, until the floor gives the arms a rest.
            var tired = 1f - 0.06f * (m_Hops - 1);
            var look = Vector3.ProjectOnPlane(wish.Look, Vector3.up).normalized;
            if (m_Hold > 0f && Vector3.Dot(look, m_Wall) > 0.2f)
            {
                // Looking away and jumping: right across to the other side.
                Speed = look * (Top * 0.95f) + Vector3.up * 6.4f;
                m_Hold = 0f;
                Let(0.25f);
            }
            else
            {
                // Straight at it goes up; along it goes far.
                var up = (wish.Sprint ? 4.6f : 3.8f) + 1.5f * into + (m_Hold > 0f ? 0.8f : 0f);
                Speed = along * 1.06f + Vector3.up * (up * tired * Mathf.Pow(m_Size, 0.25f)) + m_Wall * (1.5f * Mathf.Sqrt(m_Size));
                m_Hold = 0f;
                Let(0.12f);
            }
            m_Body.Thump(-0.28f);
            Heard?.Invoke(Sound.Jump, At, 0.6f);
        }

        // Moves the solid body, sliding along whatever is in its way.
        void Slide(Vector3 by)
        {
            // Its low end is this far off the floor when standing, so it goes up a step without catching on it.
            var low = m_Limp ? 0f : Mathf.Max(0f, m_Body.Stand - 0.365f * m_Size);
            var top = m_Limp ? 0.01f : 0.16f * m_Size;
            for (var i = 0; i < 4 && by.sqrMagnitude > 1e-9f; i++)
            {
                var far = by.magnitude;
                var way = by / far;
                Vector3 a = At + Vector3.up * top, b = At - Vector3.up * low;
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
            var count = Physics.OverlapCapsuleNonAlloc(At + Vector3.up * top, At - Vector3.up * low, Radius, s_Near, Solid, QueryTriggerInteraction.Ignore);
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

        // Two bodies can't be in one place: each gives way a little.
        public void Part(HunterMover other)
        {
            var off = Vector3.ProjectOnPlane(At - other.At, Vector3.up);
            var room = (Radius + other.Radius) * 1.7f;
            if (off.magnitude >= room || Mathf.Abs(At.y - other.At.y) > 0.6f * (m_Size + other.m_Size) * 0.5f)
                return;
            var way = off.sqrMagnitude > 1e-6f ? off.normalized : Facing * Vector3.right;
            var push = way * Mathf.Min(0.05f, room - off.magnitude);
            var mine = other.Weight / (Weight + other.Weight);
            Slide(push * mine);
            Within();
            other.Slide(-push * (1f - mine));
            other.Within();
        }

        static readonly Collider[] s_Near = new Collider[12];
        // A furnished corner alone is a dozen: what you reach for must not be crowded out by it.
        static readonly Collider[] s_Reach = new Collider[96];

        // ---- Moved by somebody else ----

        Pose m_Posed;

        // Follows `pose` from now on; null lets go of it.
        public void Take(Pose pose)
        {
            if (pose == null)
            {
                if (Now == State.Posed)
                    (Now, m_AirTime) = (State.Air, 0f);
                m_Posed = null;
                return;
            }
            LetGo(true);
            m_Posed = pose;
            Now = State.Posed;
            m_Swing = new HunterSpring { At = At, Speed = Speed };
            for (var i = 0; i < 2; i++)
            {
                m_Hands[i].Down = false;
                m_Hands[i].Loose = new HunterSpring { At = m_Hands[i].At, Speed = Speed };
            }
        }

        void Perform(float dt)
        {
            var pose = m_Posed;
            m_Swing.Follow(pose.At, Vector3.zero, pose.Hertz, pose.Damping, dt);
            // However a scene is played, it stays on this side of a wall.
            if (Physics.Linecast(m_Sure, m_Swing.At, out var wall, Solid, QueryTriggerInteraction.Ignore) && wall.rigidbody == null && Mathf.Abs(wall.normal.y) < 0.3f)
                m_Swing.At = Vector3.MoveTowards(wall.point, m_Sure, 0.06f);
            (At, Speed) = (m_Swing.At, m_Swing.Speed);
            m_Up = Vector3.Slerp(m_Up, pose.Up.normalized, 1f - Mathf.Exp(-pose.Hertz * 2.2f * dt)).normalized;
            m_Yaw = Mathf.LerpAngle(m_Yaw, pose.Yaw, 1f - Mathf.Exp(-pose.Hertz * 1.6f * dt));
            m_Flail += dt * 9f;
            var body = Quaternion.FromToRotation(Vector3.up, m_Up) * Facing;
            for (var side = 0; side < 2; side++)
            {
                ref var hand = ref m_Hands[side];
                var hold = pose.Hands[side];
                var shoulder = m_Body.Shoulder(side);
                var out_ = side == 0 ? -1f : 1f;
                if (!hold.Set)
                {
                    var wild = pose.Panic;
                    hold.At = shoulder + (body * new Vector3(out_ * (0.30f + 0.34f * wild + 0.18f * wild * Mathf.Sin(m_Flail + side * 2f)), 0.30f * wild * Mathf.Cos(m_Flail * 1.3f + side), 0.12f + 0.26f * wild * Mathf.Sin(m_Flail * 0.7f + side * 3f)) + Vector3.down * (0.42f * (1f - wild))) * m_Size;
                    (hold.Up, hold.Point, hold.Hertz) = (body * new Vector3(out_ * 0.5f, 0.8f, -0.2f), hold.At - shoulder, Mathf.Lerp(2.6f, 5f, wild));
                }
                hand.Loose.Follow(hold.At, Vector3.zero, hold.Hertz > 0f ? hold.Hertz : pose.Hertz, 0.75f, dt);
                hand.At = hand.Loose.At;
                hand.Down = hold.Down && Vector3.Distance(hand.At, hold.At) < 0.05f * m_Size;
                var ease = 1f - Mathf.Exp(-16f * dt);
                if (hold.Up.sqrMagnitude > 1e-4f)
                    hand.Up = Vector3.Slerp(hand.Up, hold.Up.normalized, ease);
                var point = Vector3.ProjectOnPlane(hold.Point, hand.Up);
                if (point.sqrMagnitude > 1e-4f)
                    hand.Point = Vector3.Slerp(hand.Point, point.normalized, ease);
                m_PosedGrip[side] = Mathf.MoveTowards(m_PosedGrip[side], hold.Grip, dt * 9f);
                (hand.From, hand.FromUp, hand.Part, hand.Time, hand.Fresh) = (hand.At, hand.Up, 0f, 0.2f, true);
            }
        }

        readonly float[] m_PosedGrip = new float[2];

        // Nobody is in it any more: falls the way it goes, and stays lying.
        public void Die(Vector3 speed)
        {
            LetGo(false);
            m_Posed = null;
            m_Holder = null;
            (m_Limp, Now, m_Dizzy, Speed) = (true, State.Tumble, 0f, speed);
            m_Spin = Vector3.Cross(Vector3.up, speed.sqrMagnitude > 0.01f ? speed.normalized : Facing * Vector3.back) * Mathf.Clamp(speed.magnitude * 45f, 50f, 420f);
            for (var i = 0; i < 2; i++)
            {
                m_Hands[i].Down = false;
                m_Hands[i].Loose = new HunterSpring { At = m_Hands[i].At, Speed = speed * 0.6f };
            }
        }

        bool m_Limp;
        public bool Limp => m_Limp;
        // Lies still.
        public bool Settled => m_Limp && Speed.magnitude < 0.25f;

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
            if (force < 2.6f || Now is State.Held or State.Posed)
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
                Life?.Slammed(hit.point, hit.normal, force);
            }
        }

        void Roll(float dt)
        {
            m_Dizzy -= dt;
            Speed.y -= k_Gravity * dt;
            m_Up = Quaternion.AngleAxis(m_Spin.magnitude * dt, m_Spin.normalized) * m_Up;
            if (m_Limp && Ray(At, Vector3.down, Radius * 1.9f, out var bed))
            {
                // A block doesn't stand on its end for long: over it goes, on to its back or its face.
                var flat_ = Vector3.ProjectOnPlane(m_Up, bed.normal);
                m_Up = Vector3.Slerp(m_Up, (flat_.sqrMagnitude > 0.01f ? flat_.normalized : Facing * Vector3.back) + bed.normal * 0.06f, 1f - Mathf.Exp(-9f * dt)).normalized;
                m_Spin *= Mathf.Exp(-9f * dt);
            }
            m_Spin *= Mathf.Exp(-0.7f * dt);
            Slide(Speed * dt);
            var near = Ray(At, Vector3.down, m_Body.Stand * 0.75f, out _);
            if (near)
            {
                var flat = Vector3.MoveTowards(Vector3.ProjectOnPlane(Speed, Vector3.up), Vector3.zero, 5f * dt);
                Speed = new Vector3(flat.x, Speed.y, flat.z);
            }
            if (!m_Limp && m_Dizzy < 0f && near && Speed.magnitude < 3.2f)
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

        // Straight into its hand, from a pounce or a rope.
        public void Seize(HunterMover prey)
        {
            if (Now is State.Tumble or State.Held or State.Posed || prey.Now is State.Held or State.Posed)
                return;
            LetGo(true);
            Victim = prey;
            m_Hands[m_Catch].Loose = new HunterSpring { At = m_Hands[m_Catch].At, Speed = Speed };
            prey.Caught(this);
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

        // The palm that holds, and how the hand is turned.
        public Vector3 Grip(out Quaternion turn)
        {
            var palm = m_Body.Hands[m_Catch];
            turn = Quaternion.LookRotation(palm.Point, palm.Up);
            return palm.At;
        }

        // ---- Hands ----

        void Hands(in Wish wish, float dt)
        {
            var speed = Speed.magnitude;
            var planting = Now == State.Ground || Now == State.Ceiling && m_Hung;
            // The pushing arm stays on the wall until the body has flown out of its reach.
            var pushing = Now == State.Wall || Now == State.Air && m_Hops > 0 && m_AirTime < 0.17f && m_WallRest > 0f;
            // Long bounds, few of them (founder, 25 December: "the stride is longer with less steps"): flat out a hand comes
            // down about three times a second, and nothing touches the floor in between.
            var stride = Mathf.Lerp(0.60f, 2.55f, Mathf.Clamp01(speed / Top)) * Mathf.Pow(m_Size, 0.7f);
            m_Beat += speed * dt / stride;
            var busy = m_Thing != null || Victim != null || m_Windup > 0f;
            for (var side = 0; side < 2; side++)
            {
                ref var hand = ref m_Hands[side];
                ref var other = ref m_Hands[1 - side];
                var aimed = m_Aimed[side];
                m_Aimed[side] = false;
                if (side == m_Catch && (busy || m_Reach > 0f) || side != m_Catch && m_Swung > 0f)
                {
                    hand.Down = false;
                    continue;
                }
                if (pushing && side == m_Side && m_Slap != Vector3.zero)
                {
                    if (!hand.Down)
                    {
                        var ease = 1f - Mathf.Exp(-34f * dt);
                        hand.At = Vector3.MoveTowards(Vector3.Lerp(hand.At, m_Slap, ease), m_Slap, 2.5f * dt);
                        hand.Up = Vector3.Slerp(hand.Up, m_Wall, ease);
                        hand.Point = Vector3.Slerp(hand.Point, Point(m_Wall, side), ease).normalized;
                        hand.Loose = new HunterSpring { At = hand.At, Speed = Speed };
                        if (Now == State.Wall && Vector3.Distance(hand.At, m_Slap) < 0.05f * m_Size)
                        {
                            hand.Down = true;
                            (hand.At, hand.Up, hand.Point, hand.Time) = (m_Slap, m_Wall, Point(m_Wall, side), 0f);
                            Heard?.Invoke(Sound.Step, hand.At, 1f);
                        }
                        continue;
                    }
                    if (Vector3.Distance(hand.At, m_Body.Shoulder(side)) < m_Body.Reach * 1.10f)
                        continue;
                }
                var real = side == 0 ? wish.Left : wish.Right;
                m_Planted[side] -= dt;
                m_Unseen[side] |= wish.Yours && !real.Seen;
                // In a jump as well, but there is no floor to pull at.
                if (real.Seen && (Now == State.Ground || Now == State.Air && wish.Yours) && !m_Raised)
                {
                    real.Pull &= Now == State.Ground;
                    Yours(ref hand, side, real, wish, aimed, dt);
                    continue;
                }
                if (!planting || m_Raised)
                {
                    if (hand.Down)
                        hand = Loosen(hand);
                    Free(ref hand, side, wish, dt);
                    continue;
                }
                var normal = Now == State.Ceiling ? Vector3.down : Vector3.up;
                var shoulder = m_Body.Shoulder(side);
                var going = Vector3.ProjectOnPlane(Speed, normal);
                var pace = going.magnitude;
                var way = pace > 0.2f ? going / pace : Vector3.zero;
                if (hand.Down)
                {
                    hand.Time += dt;
                    var home = Home(side, Vector3.zero);
                    var off = Vector3.ProjectOnPlane(hand.At - home, normal);
                    var behind = -Vector3.Dot(off, way);
                    var limit = pace > 0.6f ? (0.20f + 0.048f * Mathf.Min(pace, 10f) / Mathf.Sqrt(m_Size)) * m_Size : 0.15f * m_Size;
                    var late = pace > 0.6f ? behind > limit : off.magnitude > limit;
                    var far = Vector3.Distance(hand.At, shoulder) > m_Body.Reach * (behind > 0f || pace < 0.6f ? 1.10f : 1.30f);
                    // One hand stays down unless it is running flat out or can't reach.
                    if (late && (other.Down || other.Part > 0.62f || busy || pace > Top * 0.45f) || far)
                    {
                        hand.Down = false;
                        (hand.From, hand.FromUp, hand.Part, hand.Fresh) = (hand.At, hand.Up, 0f, false);
                        hand.Due = Mathf.Clamp(busy ? m_Beat + 1f : other.Due + 1f, m_Beat + 0.3f, m_Beat + 1.75f);
                        hand.Time = pace < 0.8f ? 0.24f * Mathf.Sqrt(m_Size) : Mathf.Clamp((hand.Due - m_Beat) * stride / pace, 0.12f * Mathf.Sqrt(m_Size), 0.60f * Mathf.Sqrt(m_Size));
                    }
                }
                if (!hand.Down)
                {
                    hand.Part += dt / Mathf.Max(0.05f, hand.Time);
                    // Aim ahead: where the shoulder will be when it lands, and half a push further.
                    var left = Mathf.Max(0f, 1f - hand.Part) * hand.Time;
                    var ahead = going * left + way * ((0.17f + 0.042f * Mathf.Min(pace, 10f) / Mathf.Sqrt(m_Size)) * m_Size);
                    // Never further than the arm is long when it comes down.
                    var drop = Mathf.Max(0f, Now == State.Ceiling ? At.y + m_Body.Stand - shoulder.y : shoulder.y - (At.y - m_Body.Stand));
                    var longest = Mathf.Sqrt(Mathf.Max(0.01f, m_Body.Reach * m_Body.Reach * 1.10f - drop * drop));
                    ahead = going * left + Vector3.ClampMagnitude(ahead - going * left, longest);
                    var from = Home(side, Vector3.zero) + ahead;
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
                    var lift = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.85f)) * ((m_Body.Own ? 0.56f + 0.010f * pace : 0.13f + 0.018f * pace) * m_Size * (hand.Fresh ? 0f : 1f));   // your own come up into your view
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
                        hand.Due = m_LastDue = m_Beat;
                        Steps++;
                        (hand.At, hand.Up) = (hand.Goal, hand.GoalUp);
                        hand.Point = Point(hand.Up, side);
                        Heard?.Invoke(Sound.Step, hand.At, Mathf.Clamp01(0.15f + pace / Top));
                    }
                    hand.Loose.At = hand.At;
                    hand.Loose.Speed = going;
                }
            }
            Carry(wish, dt);
        }

        readonly bool[] m_Unseen = new bool[2];
        // Your own hand from the chest, not in the building: however fast the body goes, it stays where you hold it.
        readonly HunterSpring[] m_Aim = new HunterSpring[2];
        readonly bool[] m_Aimed = new bool[2];
        readonly float[] m_Planted = new float[2];
        // One pull, one footfall.
        readonly bool[] m_Drew = new bool[2];

        // Where your own hand is: exactly in the direction you hold it, so that it covers it, and as far off as these longer arms
        // take it; never nearer than most of an arm's length, or it would fill the view.
        Vector3 Reaching(int side, in Real real, Vector3 look)
        {
            var flat = Vector3.ProjectOnPlane(look, Vector3.up);
            var turn = flat.sqrMagnitude > 1e-3f ? Quaternion.LookRotation(flat) : Facing;
            var (shoulder, reach, way) = (m_Body.Shoulder(side), m_Body.Reach, turn * real.At.normalized);
            // Along that line until the arm is at its full length.
            var from = m_Body.EyesAt - shoulder;
            var along = Vector3.Dot(from, way);
            var end = Mathf.Sqrt(Mathf.Max(0f, along * along - from.sqrMagnitude + reach * reach * 1.1f)) - along;
            var goal = m_Body.EyesAt + way * Mathf.Min(Mathf.Clamp(real.At.magnitude * reach / 0.52f, 0.7f * reach, 1.3f * reach), end);
            return Ray(shoulder, goal - shoulder, Vector3.Distance(shoulder, goal), out var hit) && hit.rigidbody == null ? hit.point + hit.normal * 0.02f : goal;
        }

        // A hand that is really there: it goes where yours goes, and while you pull it stands on the floor and the body goes past it.
        void Yours(ref Hand hand, int side, in Real real, in Wish wish, bool aimed, float dt)
        {
            var goal = Reaching(side, real, wish.Look);
            var shoulder = m_Body.Shoulder(side);
            // Just come into the camera's view: there at once, not flying in from where the body had it.
            if (m_Unseen[side])
                hand.Down = false;
            if (m_Unseen[side] || !aimed)
                m_Aim[side] = new HunterSpring { At = m_Unseen[side] ? goal - m_Body.Chest : hand.At - At };
            (m_Unseen[side], m_Aimed[side]) = (false, true);
            m_Aim[side].Follow(goal - m_Body.Chest, Vector3.zero, 16f / Mathf.Pow(m_Size, 0.2f), 0.9f, dt);
            hand.Loose = new HunterSpring { At = At + m_Aim[side].At, Speed = Speed + m_Aim[side].Speed };
            // The floor counts for the body only: you go on seeing it where your own hand is.
            if (hand.Down && (!real.Pull || Vector3.Distance(hand.At, shoulder) > m_Body.Reach * 1.3f))
                (hand.Down, hand.At) = (false, hand.Loose.At);
            m_Drew[side] &= real.Pull;
            // Never further off than the arm is long when it comes down.
            var drop = shoulder.y - (At.y - m_Body.Stand);
            var out_ = shoulder + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(goal - shoulder, Vector3.up), Mathf.Sqrt(Mathf.Max(0.02f, m_Body.Reach * m_Body.Reach * 1.10f - drop * drop)));
            if (!hand.Down && real.Pull && !m_Drew[side] && m_Planted[side] <= 0f && Ray(out_, Vector3.down, 1.7f * m_Size, out var floor) && floor.normal.y > 0.45f)
            {
                m_Drew[side] = true;
                (hand.Down, hand.Time, hand.At, hand.Up, m_Planted[side]) = (true, 0f, floor.point, floor.normal, 0.24f);
                hand.Point = Point(floor.normal, side);
                hand.Due = m_LastDue = m_Beat;
                Steps++;
                Heard?.Invoke(Sound.Step, hand.At, Mathf.Clamp01(0.35f + Vector3.ProjectOnPlane(Speed, Vector3.up).magnitude / Top));
            }
            if (hand.Down)
            {
                hand.Time += dt;
                return;
            }
            hand.At = hand.Loose.At;
            var turn = Quaternion.Euler(0f, Mathf.Atan2(wish.Look.x, wish.Look.z) * Mathf.Rad2Deg, 0f);
            var ease = 1f - Mathf.Exp(-30f * dt);
            hand.Up = Vector3.Slerp(hand.Up, turn * real.Up, ease).normalized;
            hand.Point = Vector3.Slerp(hand.Point, Vector3.ProjectOnPlane(turn * real.Point, hand.Up).normalized, ease);
            // If the camera loses it, the body takes over from here.
            (hand.From, hand.FromUp, hand.Part, hand.Time, hand.Fresh) = (hand.At, hand.Up, 0f, 0.11f * Mathf.Sqrt(m_Size), true);
        }

        Hand Loosen(Hand hand)
        {
            hand.Down = false;
            hand.Loose = new HunterSpring { At = hand.At, Speed = Speed };
            return hand;
        }

        Vector3 Point(Vector3 up, int side)
        {
            var ahead = Mathf.Abs(up.y) < 0.5f ? Vector3.up + Vector3.ProjectOnPlane(Speed, m_Wall) * 0.05f : Facing * new Vector3(side == 0 ? 0.10f : -0.10f, 0f, 1f);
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
            if (m_Raised && wish.Cower)
            {
                var head = m_Body.HeadTurn;
                goal = m_Body.HeadAt + head * new Vector3(out_ * 0.165f, -0.075f + 0.02f * Mathf.Sin(m_Flail += dt * 6f), 0.085f) * m_Size;
                (up, point) = (head * new Vector3(out_, 0.1f, 0.25f), head * new Vector3(out_ * -0.12f, 1f, 0.05f));
                (hertz, damping) = (4.6f, 0.65f);
            }
            else if (m_Raised)
            {
                // Straight up, palms ahead, never quite still.
                m_Flail += dt * 2.5f;
                goal = shoulder + body * new Vector3(out_ * (0.16f + 0.03f * Mathf.Sin(m_Flail)), 0.86f, 0.10f + 0.03f * Mathf.Cos(m_Flail * 1.3f)).normalized * reach * 0.94f;
                (up, point) = (body * new Vector3(out_ * 0.1f, 0.15f, -1f), body * new Vector3(out_ * 0.15f, 1f, 0.1f));
                (hertz, damping) = (3.6f, 0.5f);
            }
            else if (Now == State.Air && m_NearWall > 0f && side == m_Side)
            {
                // Out to the wall before the body gets there.
                (goal, up, point) = (m_Slap + m_Wall * 0.05f * m_Size, m_Wall, Vector3.up);
                (hertz, damping) = (6.5f, 0.75f);
            }
            else if (Now is State.Air or State.Wall or State.Ceiling)
            {
                // Thrown back and down by the push, wide at the top, reaching for the ground before it comes.
                var rise = Mathf.Clamp(Speed.y / 6f, -1f, 1f);
                var ahead = Vector3.ProjectOnPlane(Speed, Vector3.up) * 0.05f;
                goal = shoulder + body * new Vector3(out_ * (0.34f + 0.16f * (1f - Mathf.Abs(rise))), -0.42f + 0.34f * (1f - Mathf.Abs(rise)), rise > 0f ? -0.30f * rise + 0.06f : -0.34f * rise + 0.06f) * m_Size + ahead;
                if (m_Hops > 0 && m_MantleTime <= 0f && Speed.y > -2f)
                {
                    // Between pushes the other arm swings through, back to front.
                    var swing = Mathf.SmoothStep(-1f, 1f, m_AirTime / 0.28f);
                    goal += body * new Vector3(out_ * -0.06f, 0.10f + 0.16f * swing, 0.30f * swing) * m_Size;
                }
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
                goal = shoulder + (m_Up * -0.35f + body * Vector3.right * out_ * 0.8f).normalized * reach * 0.86f + Vector3.down * (m_Limp ? 0.5f : 0.18f) * m_Size;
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

        // What the catching hand takes, holds and throws.
        void Carry(in Wish wish, float dt)
        {
            // Finished off by somebody else, or gone: nothing hangs from this hand any more.
            if (Victim != null && (Victim.m_Holder != this || Victim.Now != State.Held))
                Victim = null;
            Swing(wish, dt);
            var press = wish.Grab && !m_WasGrab && m_Stun <= 0f;
            // With no tool in the way, whichever fist you close is the one that takes.
            if (press && wish.Left.Fist != wish.Right.Fist)
                Lead(wish.Left.Fist ? 0 : 1);
            var toss = wish.Throw && !m_WasThrow;
            (m_WasGrab, m_WasThrow) = (wish.Grab, wish.Throw);
            if (Now is State.Tumble or State.Held)
                return;
            ref var hand = ref m_Hands[m_Catch];
            var shoulder = m_Body.Shoulder(m_Catch);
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
                goal = m_Prey != null ? m_Prey.At : m_Wanted != null ? m_Wanted.worldCenterOfMass : shoulder + look * new Vector3(-0.1f * m_Out, -0.05f, 0.85f) * m_Size;
                hand.Loose.Follow(shoulder + Vector3.ClampMagnitude(goal - shoulder, m_Body.Reach * 1.12f), Speed, 8f / Mathf.Pow(m_Size, 0.25f), 0.8f, dt);
                var close = Vector3.Distance(hand.Loose.At, goal);
                // Somebody else may have been quicker: one thing or one monkey, one hand.
                if (m_Prey != null && m_Prey.Now is State.Held or State.Posed || m_Prey == null && m_Wanted != null && m_Wanted.isKinematic)
                    (m_Prey, m_Wanted, m_Reach) = (null, null, 0f);
                else if (m_Prey != null && close < 0.42f * m_Size)
                {
                    Victim = m_Prey;
                    m_Prey.Caught(this);
                    m_Reach = 0f;
                }
                // What was offered can be had, also when the arm is a little short: at the end of its reach it has it.
                else if (m_Prey == null && m_Wanted != null && (close < 0.36f * m_Size || m_Reach <= 0f && Vector3.Distance(m_Wanted.worldCenterOfMass, At) < m_Body.Reach * 1.25f + 0.9f * m_Size))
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
                    goal = shoulder + look * (Vector3.Lerp(new Vector3(0.26f * m_Out, 0.40f, -0.36f), new Vector3(-0.10f * m_Out, 0.10f, 0.86f), through) + Vector3.up * (0.22f * Mathf.Sin(Mathf.PI * through))) * m_Size;
                    hand.Loose.Follow(goal, Speed, Mathf.Lerp(5f, 9f, through) / Mathf.Pow(m_Size, 0.2f), 0.85f, dt);
                    if (was > 0.13f && m_Windup <= 0.13f)
                        Toss(wish.Look);
                    if (m_Windup <= 0.13f)
                        grip = 0f;
                }
                else if ((m_Catch == 0 ? wish.Left : wish.Right) is { Seen: true } real)
                    // It hangs from your own fist.
                    hand.Loose.Follow(Reaching(m_Catch, real, wish.Look), Speed, 14f / Mathf.Pow(m_Size, 0.2f), 0.8f, dt);
                else
                {
                    goal = shoulder + look * (Victim != null ? new Vector3(-0.10f * m_Out, 0.10f, 0.62f) : new Vector3(0.10f * m_Out, -0.12f, 0.42f)) * m_Size;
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
            hand.Up = Vector3.Slerp(hand.Up, Vector3.ProjectOnPlane(Vector3.up + look * Vector3.right * (0.7f * m_Out), along).normalized, ease);
            hand.Point = Vector3.Slerp(hand.Point, Vector3.ProjectOnPlane(along, hand.Up).normalized, ease);
            (hand.From, hand.FromUp, hand.Part, hand.Time) = (hand.At, hand.Up, 0f, 0.18f * Mathf.Sqrt(m_Size));
            hand.Fresh = true;
            if (m_Thing != null)
                m_Thing.transform.SetPositionAndRotation(hand.At + Quaternion.LookRotation(hand.Point, hand.Up) * new Vector3(0f, -0.10f, 0.07f) * m_Size, Quaternion.LookRotation(hand.Point, hand.Up));
        }

        float m_GripNow;

        void Lead(int side)
        {
            if (m_Body.Tool != HunterBody.Carries.Nothing || side == m_Catch || m_Thing != null || Victim != null || m_Windup > 0f || m_Reach > 0f || m_Swung > 0f)
                return;
            (m_Catch, m_Out) = (side, side == 0 ? -1f : 1f);
            m_Hands[side].Loose = new HunterSpring { At = m_Hands[side].At, Speed = Speed };
        }

        // ---- The tool ----

        // Seconds the tool is over its head before it falls: the time you have to get out of its way.
        const float k_Tell = 0.42f, k_Blow = 0.16f, k_Back = 0.30f;
        float m_Swung;
        bool m_WasStrike, m_Hit;
        // Whom the tool may hit, near a place; set by the game.
        public Func<HunterMover, Vector3, HunterMover> Under;

        void Swing(in Wish wish, float dt)
        {
            var press = wish.Strike && !m_WasStrike && m_Stun <= 0f && !Working;
            m_WasStrike = wish.Strike;
            m_Body.Work = Mathf.MoveTowards(m_Body.Work, m_Swung > 0f || wish.Strike || Working ? 1f : 0f, dt * (Working ? 1f : 4f));
            if (Now is State.Tumble or State.Held || m_Body.Tool == HunterBody.Carries.Nothing && !wish.Swung && m_Swung <= 0f)
            {
                m_Swung = 0f;
                return;
            }
            const float whole = k_Tell + k_Blow + k_Back;
            if (press && m_Swung <= 0f)
            {
                // A bare fist: the one that isn't open.
                if (wish.Swung && wish.Left.Fist != wish.Right.Fist)
                    Lead(wish.Left.Fist ? 1 : 0);
                (m_Swung, m_Hit) = (wish.Swung ? k_Blow + k_Back + 0.05f : whole, false);
                Heard?.Invoke(Sound.Swing, At, 1f);
            }
            if (m_Swung <= 0f)
                return;
            m_Swung -= dt;
            var side = 1 - m_Catch;
            ref var hand = ref m_Hands[side];
            var shoulder = m_Body.Shoulder(side);
            var look = Quaternion.LookRotation(wish.Look, Vector3.up);
            var past = whole - m_Swung - k_Tell;
            // Up and back, down in front in an arc over the top, then left lying for a moment.
            var through = Mathf.Clamp01(past / k_Blow);
            through *= through;
            var angle = Mathf.Lerp(112f, -42f, through) * Mathf.Deg2Rad;
            var arm = look * new Vector3(0.10f * -m_Out, Mathf.Sin(angle), Mathf.Cos(angle)).normalized;
            hand.Loose.Follow(shoulder + arm * (m_Body.Reach * 0.98f), Speed, past < 0f ? 3.4f : 11f, 0.75f, dt);
            if (Ray(shoulder, hand.Loose.At - shoulder, Vector3.Distance(shoulder, hand.Loose.At), out var stop) && stop.rigidbody == null)
                (hand.Loose.At, hand.Loose.Speed) = (stop.point + stop.normal * 0.02f, Vector3.zero);
            if (!m_Hit && past >= k_Blow)
            {
                m_Hit = true;
                Heard?.Invoke(Sound.Strike, hand.Loose.At, 1f);
                m_Body.Thump(0.12f);
                // Knocked flat and away from the blow.
                var struck = Under?.Invoke(this, hand.Loose.At);
                if (struck != null)
                    struck.Life?.Hit(this, hand.Loose.At);
                if (struck != null)
                    struck.Struck((Vector3.ProjectOnPlane(struck.At - At, Vector3.up).normalized + Vector3.up * 0.35f) * (8f * struck.Weight), hand.Loose.At);
            }
            hand.Down = false;
            hand.At = hand.Loose.At;
            var ease = 1f - Mathf.Exp(-22f * dt);
            var along = (hand.At - shoulder).normalized;
            hand.Up = Vector3.Slerp(hand.Up, Vector3.ProjectOnPlane(Quaternion.AngleAxis(-90f, look * Vector3.right) * along, along).normalized, ease);
            hand.Point = Vector3.Slerp(hand.Point, Vector3.ProjectOnPlane(along, hand.Up).normalized, ease);
            (hand.From, hand.FromUp, hand.Part, hand.Time) = (hand.At, hand.Up, 0f, 0.18f * Mathf.Sqrt(m_Size));
            hand.Fresh = true;
        }

        // Both arms up, and how far down the torso has come.
        bool m_Raised;
        float m_Rest;

        // Finds somebody in reach to take hold of; set by the game.
        public Func<HunterMover, Vector3, HunterMover> Near;

        // What it is looking for: before anything else that lies there. Set by the game.
        public Func<Rigidbody, bool> Seeks;
        // Everything that can be picked up in the building. The physics engine now and then doesn't find one that is there: the hand was
        // 12 cm from it, and a search 78 cm wide came back empty.
        public List<Rigidbody> Lying;

        // What it would pick up now.
        public Rigidbody Nearest(Vector3 look)
        {
            var (from, far) = (At + look * 0.4f * m_Size, m_Body.Reach * 1.25f);
            var count = Physics.OverlapSphereNonAlloc(from, far, s_Reach, Solid, QueryTriggerInteraction.Ignore);
            Rigidbody best = null;
            var most = 0.1f;
            void Try(Rigidbody thing)
            {
                if (thing == null || thing.isKinematic || thing.mass > Weight * 0.6f)
                    return;
                var to = thing.worldCenterOfMass - At;
                var ahead = Vector3.Dot(to.normalized, look);
                var score = (1.2f + ahead) / (0.6f + to.magnitude) + (ahead > -0.2f && Seeks != null && Seeks(thing) ? 10f : 0f);
                if (score > most)
                    (best, most) = (thing, score);
            }
            for (var i = 0; i < count; i++)
                Try(s_Reach[i].attachedRigidbody);
            if (Lying != null)
                foreach (var thing in Lying)
                    if (thing != null && thing.gameObject.activeInHierarchy && (thing.position - from).sqrMagnitude < far * far)
                        Try(thing);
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
                Clear();
                (m_Flung, m_FlungTime) = (m_Thing, 0.15f);
                Thrown?.Invoke(this, m_Thing);
                m_Thing = null;
            }
            // The body follows its arm.
            m_Push += look * 1.6f;
            Heard?.Invoke(Sound.Throw, At, 1f);
        }

        public event Action<HunterMover, Rigidbody> Thrown;

        void Clear()
        {
            if (m_Flung != null && m_Flung != m_Thing)
                m_Flung.gameObject.layer = Layer;
            m_Flung = null;
        }

        public void LetGo(bool gently)
        {
            Clear();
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
            // The torso is one block, nearly upright; its low end is dragged after it (HunterBody's trail).
            var gained = Vector3.ClampMagnitude((Speed - m_LastGiven) / dt, 30f);
            m_LastGiven = Speed;
            gained.y = 0f;
            var flat = Vector3.ProjectOnPlane(Speed, Vector3.up);
            var full = m_Thing != null || Victim != null || m_Windup > 0f || m_Swung > 0f || m_Raised;
            var goal = Vector3.up;
            switch (Now)
            {
                case State.Ground:
                    // From hand to hand; with one hand full it stays up straight rather than hang off the other.
                    var sway = full ? 0f : (m_Hands[1].Down ? 1f : 0f) - (m_Hands[0].Down ? 1f : 0f);
                    goal = Vector3.up + flat * 0.012f + Facing * Vector3.right * (sway * (m_Body.Own ? 0.07f : 0.16f) * Mathf.Clamp01(flat.magnitude / 3f));
                    break;
                case State.Air:
                    goal = Vector3.up + flat * 0.012f;
                    break;
                case State.Ceiling:
                    // Its own weight swings behind.
                    goal = Vector3.up + flat * 0.045f;
                    break;
                case State.Wall:
                    goal = Vector3.up + m_Wall * 0.30f + flat * 0.012f;
                    break;
            }
            m_Push = Vector3.Lerp(m_Push, Vector3.zero, 1f - Mathf.Exp(-6f * dt));
            m_Knocks = Mathf.MoveTowards(m_Knocks, 0f, dt / 0.7f);
            if (Now is not (State.Tumble or State.Held or State.Posed))
                m_Up = Vector3.Slerp(m_Up, (goal + m_Push * 0.10f).normalized, 1f - Mathf.Exp(-Mathf.Lerp(9f, 4.5f, m_Knocks) * dt / Mathf.Pow(m_Size, 0.3f)));
            body.Chest = At;
            body.Speed = Speed;
            body.Up = m_Up;
            body.Facing = m_Yaw;
            // The shoulder goes with the hand: the one that reaches comes forward.
            var apart = Now is State.Ground or State.Air or State.Wall or State.Ceiling ? Vector3.Dot(m_Hands[0].At - m_Hands[1].At, Facing * Vector3.forward) / m_Size : 0f;
            body.Swivel = Mathf.Lerp(body.Swivel, Mathf.Clamp(apart * 26f, -22f, 22f) * (full ? 0.4f : 1f), 1f - Mathf.Exp(-16f * dt));
            body.Wall = m_NearWall > 0f || Now == State.Wall || m_Hops > 0 && m_WallRest > 0f ? m_Wall : Vector3.zero;
            var look = Quaternion.LookRotation(Now == State.Posed ? m_Posed.Look : wish.Look, Vector3.up);
            // The neck turns so far; past that the body has to. Knocked about, the head goes with the body.
            var ahead = Quaternion.FromToRotation(Vector3.up, m_Up) * Facing;
            body.Look = m_Limp ? ahead * Quaternion.Euler(18f, 0f, 14f) : Now == State.Tumble ? Quaternion.Slerp(look, ahead, 0.85f) : Now == State.Posed ? Quaternion.RotateTowards(ahead, look, m_Posed.Neck) : Quaternion.RotateTowards(Facing, look, 78f);
            for (var side = 0; side < 2; side++)
            {
                ref var hand = ref m_Hands[side];
                var real = side == 0 ? wish.Left : wish.Right;
                var busy = side == m_Catch ? m_Thing != null || Victim != null || m_Reach > 0f || m_Windup > 0f : m_Swung > 0f;
                body.Unseen[side] = wish.Yours && !real.Seen && !busy && Now != State.Posed;
                var (at, up, point, down) = (hand.At, hand.Up, hand.Point, hand.Down);
                if (m_Aimed[side] && real.Seen)
                {
                    var turn = Quaternion.Euler(0f, Mathf.Atan2(wish.Look.x, wish.Look.z) * Mathf.Rad2Deg, 0f);
                    (at, up, down) = (At + m_Aim[side].At, turn * real.Up, false);
                    point = Vector3.ProjectOnPlane(turn * real.Point, up).normalized;
                }
                body.Hands[side] = new HunterBody.Palm { Yours = real.Seen, Fingers = real.Seen ? real.Fingers : Vector3.zero, At = at, Up = up, Point = point, Down = down, Grip = Now == State.Posed ? m_PosedGrip[side] : m_Limp ? 0.35f : side == m_Catch ? Mathf.Max(0f, m_GripNow) : Now == State.Held ? 0.8f : 0f };
            }
        }

        Vector3 m_LastGiven;
    }
}
