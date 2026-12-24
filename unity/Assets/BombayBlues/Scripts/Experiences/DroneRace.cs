using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // One pilot's race: the flight controller between the sticks and the drone's motors (DroneBody), what it hits,
    // gates, laps, stunts and boost. Stepped at a fixed rate, so the same flying gives the same race at any frame
    // rate. Knows nothing of cameras or input devices.
    public sealed class DroneRace
    {
        // Level: the right stick is how far to tilt, and let go it levels out. Acro: the right stick is how fast to
        // roll and pitch, and it stays as you leave it. Both leave the throttle, and so your height, to you.
        // Easy: you say where to go and the controller tilts and throttles the same drone to get there.
        public enum Style { Easy, Level, Acro }

        public struct Sticks
        {
            public Style Style;
            // Easy: turn (right +) and climb (up +), -1..1; brake 0..1.
            public float Turn, Climb, Brake;
            // Easy with an accelerator: how far it is pressed, 0..1. Without one, the drone holds its cruise by itself.
            public bool Throttled;
            public float Gas;
            // Easy in a race: how far it flies the racing line for you, 0..1, and how wide of it (m, right +).
            public float Follow, Aside;
            // Easy in freestyle: a push away from what it is about to hit (m/s2), from Guard.
            public Vector3 Away;
            // Level and Acro, -1..1: throttle (0 just carries a level drone), yaw (right +), pitch (forward +), roll (right +).
            public float Throttle, Yaw, Pitch, Roll;
            public bool Boost;
        }

        public enum Trick { None, RollLeft, RollRight, FlipForward, FlipBack }
        public enum Event { Gate, Missed, Lap, Finished, Trick, Scrape, Crash, Back, NearMiss, StuntGate, Edge }

        public const float Radius = 0.45f;
        public const int Laps = 3;
        public const float MissedPenalty = 5f;
        const float k_Step = 1f / 240f;
        const float k_Cruise = 31f, k_BoostExtra = 15f, k_Slowest = 9f;
        // Easy's accelerator: let go it slows to a crawl, or a hover in freestyle; full, it builds to a race drone's pace.
        const float k_Crawl = 7f, k_Top = 40f, k_Gain = 13f, k_Fade = 11f;
        const float k_TurnRate = 110f, k_ClimbAngle = 62f, k_TurnPull = 40f;
        const float k_Tilt = 65f, k_YawRate = 220f;
        // How fast a stunt asked for by a button or a flick goes round (rad/s).
        const float k_TrickRate = 11.5f;
        const float k_CrashSpeed = 13f, k_CrashSeconds = 1.3f;
        // The rings themselves, as drawn: half a band's width, and its depth along the way through.
        const float k_RimIn = 4.6f, k_RimOut = 5.05f, k_RimDeep = 0.45f;

        // Freestyle: slower to cruise, so there is time to look about, and able to stop.
        const float k_FreeCruise = 24f, k_FreeLift = 7f;

        readonly DroneCourse m_Course;
        // Freestyle has no gates, laps, clock or finish: just the place, stunts and boost that refills.
        public bool Free { get; }
        Vector3 m_Safe, m_Safer;
        float m_SafeYaw, m_SaferYaw, m_SafeFor;
        bool m_Outside;
        // How long after a stunt a stunt gate still counts it.
        const float k_StuntGrace = 0.5f;
        float m_SinceTrick = 9f;
        public int StuntGates { get; private set; }
        float m_Owed, m_NearFor, m_Down, m_Heading, m_Spun, m_Room, m_SinceKnock = 9f, m_Stuck, m_Yaw;
        Vector2 m_Round;
        readonly DroneBody m_Body = new();

        public DroneBody Body => m_Body;
        public Vector3 Position => m_Body.Position;
        public Vector3 Velocity => m_Body.Velocity;
        public Quaternion Attitude => m_Body.Attitude;
        // Which way it faces on the map, whatever its tilt; it holds while the drone stands on its side.
        public float Yaw
        {
            get
            {
                var q = m_Body.Attitude;
                return q.y * q.y + q.w * q.w < 0.01f ? m_Yaw : m_Yaw = Mathf.Repeat(2f * Mathf.Atan2(q.y, q.w) * Mathf.Rad2Deg, 360f);
            }
        }
        public float Boost { get; private set; } = 0.35f;
        public bool Boosting { get; private set; }
        public Trick Doing { get; private set; }
        public int Tricks { get; private set; }
        public int Score { get; private set; }
        public int Chain { get; private set; }
        public int Lap { get; private set; }
        public int NextGate { get; private set; }
        public float Seconds { get; private set; }
        public float Penalty { get; private set; }
        // What the last missed checkpoint or short cut cost (s).
        public float LastPenalty { get; private set; }
        public float LapStarted { get; private set; }
        public float BestLap { get; private set; }
        public bool Finished { get; private set; }
        public bool Crashed => m_Down > 0f;
        public float At { get; private set; }
        public float Time => Seconds + Penalty;
        // The whole race, in metres.
        public float Travelled => Lap * m_Course.Length + (At > m_Course.Length * 0.75f && NextGate == 0 ? At - m_Course.Length : At);
        public event Action<Event> Happened;

        public DroneRace(DroneCourse course, bool free = false)
        {
            m_Course = course;
            Free = free;
            Place(0f);
            m_Safe = m_Safer = Position;
            m_SafeYaw = m_SaferYaw = Yaw;
        }

        // Hovering, level, on the line.
        void Place(float at)
        {
            At = Mathf.Repeat(at, m_Course.Length);
            Settle(m_Course.Point(at), m_Course.Facing(at));
        }

        void Settle(Vector3 position, float yaw)
        {
            m_Body.Rest(position, yaw);
            m_Heading = yaw;
            m_Room = m_Stuck = 0f;
            m_Round = default;
            Doing = Trick.None;
        }

        // Give up on this one: back to where you would be after a crash.
        public void GiveUp()
        {
            if (!Finished && !Crashed)
                Break();
        }

        void Break()
        {
            Doing = Trick.None;
            Boosting = false;
            Chain = 0;
            m_Down = k_CrashSeconds;
            Happened?.Invoke(Event.Crash);
        }

        public bool Start(Trick trick)
        {
            if (Finished || Crashed || Doing != Trick.None || trick == Trick.None)
                return false;
            Doing = trick;
            m_Spun = 0f;
            return true;
        }

        // Back where you last had room, a moment before the crash, facing whichever way is open.
        void PlaceSafe()
        {
            var position = m_Safer;
            var yaw = m_SaferYaw;
            foreach (var turn in new[] { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f })
            {
                var way = Quaternion.Euler(0f, m_SaferYaw + turn, 0f) * Vector3.forward;
                var open = true;
                for (var d = 4f; open && d <= 32f; d += 4f)
                    open = m_Course.Clear(position + way * d, 2f, out _) > 0f;
                if (!open)
                    continue;
                yaw = Mathf.Repeat(m_SaferYaw + turn, 360f);
                break;
            }
            Settle(position, yaw);
            (m_Safe, m_SafeYaw, m_SafeFor) = (m_Safer, m_SaferYaw, 0f);
        }

        // Easy flying in freestyle: your sticks, leaning away from what you are about to hit. Never steers otherwise.
        public Sticks Guard(Sticks sticks)
        {
            var speed = Velocity.magnitude;
            if (speed < 2f)
                return sticks;
            var way = Velocity / speed;
            // It has weight now, so it has to look as far ahead as it takes to stop.
            var near = float.MaxValue;
            var away = Vector3.up;
            for (var t = 0.15f; t <= 1.36f; t += 0.2f)
            {
                var gap = m_Course.Clear(Position + Velocity * t, Radius, out var out3) + t * 1.5f;
                if (gap < near)
                    (near, away) = (gap, out3);
            }
            var worry = Mathf.InverseLerp(3.4f, 1f, near);
            if (worry <= 0f)
                return sticks;
            float Room(Quaternion aside) => m_Course.Clear(Position + aside * way * (speed * 0.6f), Radius, out _);
            float left = Room(Quaternion.Euler(0f, -40f, 0f)), right = Room(Quaternion.Euler(0f, 40f, 0f));
            var across = Vector3.Cross(Vector3.up, way).normalized;
            float above = Room(Quaternion.AngleAxis(-35f, across)), below = Room(Quaternion.AngleAxis(35f, across));
            var most = Mathf.Max(left, right, above, below);
            sticks.Turn = Mathf.Lerp(sticks.Turn, most == left ? -1f : most == right ? 1f : sticks.Turn, worry * 0.8f);
            sticks.Climb = Mathf.Lerp(sticks.Climb, most == above ? 1f : most == below ? -1f : sticks.Climb, worry * 0.8f);
            sticks.Brake = Mathf.Max(sticks.Brake, worry * 0.85f);
            sticks.Boost &= worry < 0.3f;
            sticks.Away = away * (worry * 24f);
            return sticks;
        }

        // A good pilot's lap: used by easy flying and the tests.
        public Sticks Pilot(float aside = 0f) => new()
        {
            Turn = Mathf.Clamp(Mathf.DeltaAngle(m_Heading, m_Course.Facing(At + 4f + Velocity.magnitude * 0.25f)) / 22f, -1f, 1f),
            Follow = 1f, Aside = aside,
        };

        // How the line bends here: its direction's change for each metre along it.
        Vector3 Bend(float at) => (m_Course.Along(at + 4f) - m_Course.Along(at - 4f)) / 8f;

        // The push (m/s2) that flies the racing line: slow enough for what is coming, leaning into each bend as
        // it comes and back toward the line when wide of it.
        Vector3 Line(Sticks easy, bool byHand)
        {
            var speed = Velocity.magnitude;
            var at = At + speed * 0.12f;
            var along = m_Course.Along(at);
            var want = Mathf.Lerp(Pace(easy), Mathf.Min(Pace(easy), k_Slowest), Mathf.Clamp01(easy.Brake)) + (easy.Boost ? k_BoostExtra : 0f) - along.y * 10f;
            for (var d = 0f; d < 72f; d += 6f)
            {
                var bend = Bend(at + d);
                // Sideways and up, the propellers do the work; over a crest there is only gravity to bring it down.
                var most = (easy.Boost ? 1.3f : 1f) * Mathf.Min(25f / Mathf.Max(new Vector2(bend.x, bend.z).magnitude, 1e-4f), (bend.y >= 0f ? 15f : byHand ? 3f : 6f) / Mathf.Max(Mathf.Abs(bend.y), 1e-4f));
                want = Mathf.Min(want, Mathf.Sqrt(most + 2f * 8f * d));
            }
            want = Mathf.Max(want, 7f);
            var off = m_Course.Point(At) + Vector3.Cross(Vector3.up, along).normalized * easy.Aside - Position;
            off -= along * Vector3.Dot(off, along);
            var forward = Vector3.Dot(Velocity, along);
            var aside = Velocity - along * forward;
            return Vector3.ClampMagnitude(along * Mathf.Clamp((want - forward) * 2.6f, -16f, 30f) + Vector3.ClampMagnitude(off, 4f) * 6f - aside * 4.2f + Bend(at) * (forward * forward), 38f);
        }

        // The same intentions as Level sticks: what your own hands would have to do with throttle, tilt and yaw.
        public Sticks ByHand(Sticks easy)
        {
            var push = Demand(easy, Yaw + easy.Turn * 24f, true);
            var up = Quaternion.Inverse(Quaternion.Euler(0f, Yaw, 0f)) * Point(push).normalized;
            var tilt = new Vector2(up.x, up.z);
            tilt = tilt.normalized * Mathf.Min(1f, Mathf.Acos(Mathf.Clamp(up.y, -1f, 1f)) * Mathf.Rad2Deg / k_Tilt);
            var share = m_Body.ShareFor(Vector3.Dot(push, m_Body.Up));
            float low = -1f, high = 1f;
            for (var i = 0; i < 12; i++)
            {
                var middle = (low + high) / 2f;
                (low, high) = Throttle(middle, easy.Boost) < share ? (middle, high) : (low, middle);
            }
            return new Sticks { Style = Style.Level, Throttle = low, Yaw = easy.Turn * 0.6f, Pitch = tilt.y, Roll = tilt.x, Boost = easy.Boost };
        }

        // Half stick just carries a level drone, all the way down is nothing, and most of the power is near the top.
        static float Throttle(float stick, bool boost) => stick < 0f
            ? DroneBody.Hover * (1f + stick)
            : Mathf.Lerp(DroneBody.Hover, boost ? 1f : DroneBody.Usual, 0.3f * stick + 0.7f * stick * stick);

        float m_Pace;

        // The speed Easy aims for, before hills and boost.
        float Pace(Sticks easy) => easy.Throttled ? m_Pace : Free ? k_FreeCruise : k_Cruise;

        // Speed is built up and lost, never set at once: that is what you feel as acceleration.
        void Press(Sticks easy, float seconds)
        {
            var want = Mathf.Lerp(Free ? 0f : k_Crawl, k_Top, Mathf.Clamp01(easy.Gas));
            // After a corner it builds again from the speed you came out with.
            var now = Mathf.Min(m_Pace, Velocity.magnitude + 7f);
            m_Pace = Mathf.MoveTowards(now, want, seconds * (want > now ? k_Gain : k_Fade));
        }

        // The push (m/s2) that brings the drone to the speed and direction asked for, against gravity and the air.
        Vector3 Demand(Sticks easy, float heading, bool byHand = false)
        {
            var brake = Mathf.Clamp01(easy.Brake);
            var nose = Quaternion.Euler(-Clean(easy.Climb) * k_ClimbAngle, heading, 0f) * Vector3.forward;
            // Diving gains speed and climbing costs it.
            var want = Mathf.Lerp(Pace(easy), Free ? 0f : Mathf.Min(Pace(easy), k_Slowest), brake) + (easy.Boost ? k_BoostExtra : 0f) - nose.y * 13f * (Free ? 1f - brake : 1f);
            var going = nose * Mathf.Max(want, 0f);
            // Stopped, the climb stick lifts straight up and down.
            if (Free)
                going += Vector3.up * (Clean(easy.Climb) * k_FreeLift * brake);
            var push = Vector3.ClampMagnitude((going - Velocity) * 2.6f, easy.Boost ? 60f : 45f);
            if (easy.Follow > 0f && !Free)
                push = Vector3.Lerp(push, Line(easy, byHand), easy.Follow);
            push += easy.Away + Vector3.up * DroneBody.Gravity - DroneBody.Drag(Velocity - m_Body.Wind, Attitude);
            // Diving, it noses right over and pulls itself down, as racers do; Level's sticks can't tilt that far.
            // Wanting only to fall, it flies flatter: leaning, the wind on its underside would hold it up.
            var steepest = Mathf.Tan(k_Tilt * Mathf.Deg2Rad) * Mathf.Lerp(0.15f, 1f, Mathf.InverseLerp(-4f, 4f, push.y));
            push.y = Mathf.Max(push.y, byHand ? 2.5f : -8f);
            // Asked for more than the propellers have, height comes first and speed gets what is left.
            var most = m_Body.Most(easy.Boost);
            push.y = Mathf.Min(push.y, most);
            var across = Mathf.Sqrt(most * most - push.y * push.y);
            var flat = Vector2.ClampMagnitude(new Vector2(push.x, push.z), byHand ? Mathf.Min(across, push.y * steepest) : across);
            return new Vector3(flat.x, push.y, flat.y);
        }

        // Where to point the propellers for a push. Hardly pushing, it hardly matters, so it stays about as it is.
        Vector3 Point(Vector3 push) => push + m_Body.Up * 3f;

        public void Advance(float seconds, Sticks sticks)
        {
            if (sticks.Throttled)
                Press(sticks, seconds);
            if (!(seconds > 0f) || Finished)
                return;
            m_Owed = Mathf.Min(m_Owed + seconds, 0.25f);
            while (m_Owed >= k_Step && !Finished)
            {
                m_Owed -= k_Step;
                Step(sticks);
            }
        }

        static float Clean(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : Mathf.Clamp(value, -1f, 1f);

        void Step(Sticks sticks)
        {
            const float dt = k_Step;
            Seconds += dt;
            // The wind: steady, with gusts that come and go.
            var gust = 0.6f * Mathf.Sin(Seconds * 0.9f) + 0.4f * Mathf.Sin(Seconds * 2.3f + 1.7f);
            m_Body.Wind = s_Wind[(int)m_Course.Place] * (1f + 0.9f * gust) + new Vector3(0f, 0.8f * Mathf.Sin(Seconds * 1.7f), 0f);
            m_SinceKnock += dt;
            var before = Position;
            if (m_Down > 0f)
            {
                // The motors are dead: it tumbles and falls like the lump of carbon it is.
                m_Down -= dt;
                m_Body.Step(dt, 0f, Vector3.zero, false, true, Vector3.zero);
                Touch(false);
                if (m_Down <= 0f)
                {
                    m_Down = 0f;
                    if (Free)
                        PlaceSafe();
                    else
                        // On the line, just short of where it went wrong.
                        Place(Mathf.Max(At - 6f, NextGate == 0 ? 0f : m_Course.Gates[NextGate - 1].At + 2f));
                    Happened?.Invoke(Event.Back);
                }
                return;
            }

            Boosting = sticks.Boost && Boost > 0f;
            sticks.Boost = Boosting;
            if (Boosting)
                Boost = Mathf.Max(0f, Boost - dt * 0.42f);
            else
                Boost = Mathf.Min(1f, Boost + dt * (Free ? 0.12f : 0.03f));

            var edge = Free ? Edge() : Vector3.zero;
            // Thin air: nothing flies above the clouds.
            edge += Vector3.down * Mathf.Max(0f, (Position.y - 155f) * 2f);
            var share = Fly(sticks, dt, out var turning);
            m_Body.Step(dt, share, turning, Boosting, false, edge);
            Stunting(dt);
            Touch(true);
            if (m_Down > 0f || Free)
                return;
            At = m_Course.Nearest(Position, At, 8f);
            Gates(before);
        }

        static readonly Vector3[] s_Wind = { new(2.6f, 0f, -1.6f), new(1.4f, 0f, 1f), new(1f, 0f, 1.6f) };

        // The flight controller: sticks in; out, how hard to push and how fast to turn.
        float Fly(Sticks sticks, float dt, out Vector3 turning)
        {
            float share;
            Quaternion wanted;
            var yawing = 0f;
            if (sticks.Style == Style.Easy)
            {
                // No faster round than the propellers can hold at this speed.
                var most = Mathf.Min(k_TurnRate, k_TurnPull / Mathf.Max(Velocity.magnitude, 1f) * Mathf.Rad2Deg);
                yawing = Clean(sticks.Turn) * most * Mathf.Deg2Rad;
                m_Heading = Mathf.Repeat(m_Heading + yawing * Mathf.Rad2Deg * dt, 360f);
                var push = Demand(sticks, m_Heading);
                wanted = DroneBody.Facing(Point(push), m_Heading);
                share = m_Body.ShareFor(Vector3.Dot(push, m_Body.Up));
            }
            else
            {
                m_Heading = Yaw;
                yawing = Curve(sticks.Yaw) * k_YawRate * Mathf.Deg2Rad;
                share = Throttle(Clean(sticks.Throttle), sticks.Boost);
                var tilt = Vector2.ClampMagnitude(new Vector2(Clean(sticks.Roll), Clean(sticks.Pitch)), 1f);
                wanted = Quaternion.Euler(0f, Yaw, 0f) * Quaternion.AngleAxis(tilt.magnitude * k_Tilt, new Vector3(tilt.y, 0f, -tilt.x).normalized);
            }

            if (Doing != Trick.None)
            {
                // Push while the right way up, hardly at all while not, or it would throw itself at the ground.
                share = m_Body.Up.y > 0.3f ? DroneBody.Hover * 1.9f : 0.02f;
                turning = Doing switch
                {
                    Trick.RollLeft => new Vector3(0f, 0f, k_TrickRate),
                    Trick.RollRight => new Vector3(0f, 0f, -k_TrickRate),
                    Trick.FlipForward => new Vector3(k_TrickRate, 0f, 0f),
                    _ => new Vector3(-k_TrickRate, 0f, 0f),
                };
            }
            else if (sticks.Style == Style.Acro)
                turning = new Vector3(Rate(sticks.Pitch), yawing, -Rate(sticks.Roll));
            else
            {
                // Swing the propellers round to where they should point by the shortest way, which is what holds it
                // up; the nose follows in its own time.
                var own = Quaternion.Inverse(Attitude);
                var up = own * (wanted * Vector3.up);
                var axis = Vector3.Cross(Vector3.up, up);
                var angle = Mathf.Atan2(axis.magnitude, up.y);
                axis = axis.sqrMagnitude > 1e-8f ? axis.normalized : Vector3.right;
                turning = axis * Mathf.Min(angle * 8f, 11f);
                var rest = Quaternion.Inverse(Attitude * Quaternion.FromToRotation(Vector3.up, up)) * wanted;
                var nose = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(rest.y, rest.w) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                turning.y += nose * 4f * Mathf.Clamp01(up.y);
                turning += own * new Vector3(0f, yawing, 0f);
            }
            return share;
        }

        static float Curve(float stick) => Clean(stick) * (0.45f + 0.55f * Clean(stick) * Clean(stick));

        // Acro's roll and pitch (rad/s): 200 degrees a second near the middle, 640 at the end.
        static float Rate(float stick)
        {
            stick = Clean(stick);
            return stick * (200f + 440f * stick * stick) * Mathf.Deg2Rad;
        }

        // Going right round counts, whoever did it: a stunt you asked for or one you flew yourself.
        void Stunting(float dt)
        {
            var spin = m_Body.Spin;
            var over = Doing != Trick.None;
            if (over)
            {
                m_Spun += Mathf.Abs(Doing is Trick.RollLeft or Trick.RollRight ? spin.z : spin.x) * dt;
                over = m_Spun < 5.9f;
            }
            else
            {
                m_Round.x = Mathf.Abs(spin.x) > 2.4f && m_SinceKnock > 0.8f ? m_Round.x + spin.x * dt : 0f;
                m_Round.y = Mathf.Abs(spin.z) > 2.4f && m_SinceKnock > 0.8f ? m_Round.y + spin.z * dt : 0f;
            }
            var round = Mathf.Max(Mathf.Abs(m_Round.x), Mathf.Abs(m_Round.y));
            m_SinceTrick = over || round > 3.2f ? 0f : m_SinceTrick + dt;
            if (over || (Doing == Trick.None && round < 5.8f))
                return;
            Doing = Trick.None;
            m_Round = default;
            Tricks++;
            Chain = Mathf.Min(Chain + 1, 5);
            Score += 100 * Chain;
            Boost = Mathf.Min(1f, Boost + 0.16f + 0.03f * Chain);
            Happened?.Invoke(Event.Trick);
        }

        // Past the edge of the place the wind gets up and blows you back, harder the further out you are.
        Vector3 Edge()
        {
            var home = m_Course.Middle - Position;
            home.y = 0f;
            var past = home.magnitude - m_Course.Reach;
            var outside = past > 0f;
            if (outside && !m_Outside)
                Happened?.Invoke(Event.Edge);
            m_Outside = outside;
            if (!outside)
                return Vector3.zero;
            // Easy flying turns for home as well.
            m_Heading = Mathf.MoveTowardsAngle(m_Heading, Mathf.Atan2(home.x, home.z) * Mathf.Rad2Deg, Mathf.Lerp(60f, 220f, past / 40f) * k_Step);
            return home.normalized * (6f + past);
        }

        // The nearest solid thing: walls, the ground and, in a race, the rings themselves.
        float Near(Vector3 p, out Vector3 away)
        {
            var best = m_Course.Clear(p, 0f, out away);
            if (Free)
                return best;
            for (var i = -1; i <= 0; i++)
            {
                var gate = m_Course.Gates[(NextGate + i + m_Course.Gates.Count) % m_Course.Gates.Count];
                var d = p - gate.Centre;
                if (d.sqrMagnitude > 144f)
                    continue;
                var through = Vector3.Dot(d, gate.Forward);
                var out3 = d - gate.Forward * through;
                var wide = out3.magnitude;
                if (wide < 0.1f)
                    continue;
                out3 /= wide;
                // The band, seen end on, is a small rectangle.
                float x = wide - (k_RimIn + k_RimOut) / 2f, dx = Mathf.Abs(x) - (k_RimOut - k_RimIn) / 2f, dz = Mathf.Abs(through) - k_RimDeep;
                var far = dx < 0f && dz < 0f ? Mathf.Max(dx, dz) : new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dz, 0f)).magnitude;
                if (far >= best)
                    continue;
                best = far;
                away = (dx < 0f && dz < 0f ? dx > dz ? out3 * Mathf.Sign(x) : gate.Forward * Mathf.Sign(through)
                    : out3 * (Mathf.Sign(x) * Mathf.Max(dx, 0f)) + gate.Forward * (Mathf.Sign(through) * Mathf.Max(dz, 0f))).normalized;
            }
            return best;
        }

        void Touch(bool flying)
        {
            // Nothing can be nearer than it was, less how far we have come since: no need to look every step.
            m_Room -= Velocity.magnitude * k_Step;
            var clear = 9f;
            if (m_Room <= 0f)
            {
                clear = Near(Position, out _);
                m_Room = Mathf.Min(clear, 6f) - 2f;
            }
            if (flying)
            {
                // Past a wall within arm's reach, flat out: worth something, once each.
                m_NearFor = clear < 1.75f && clear > Radius && Velocity.magnitude > 24f ? m_NearFor + k_Step : 0f;
                if (m_NearFor >= 0.05f && m_NearFor < 0.05f + k_Step)
                {
                    Score += 25;
                    Boost = Mathf.Min(1f, Boost + 0.04f);
                    Happened?.Invoke(Event.NearMiss);
                }
                m_SafeFor += k_Step;
                if (Free && m_SafeFor > 0.6f && clear > 3f)
                {
                    (m_Safer, m_SaferYaw) = (m_Safe, m_SafeYaw);
                    (m_Safe, m_SafeYaw, m_SafeFor) = (Position, Yaw, 0f);
                }
            }
            if (clear > 0.6f)
                return;
            var struck = 0f;
            var speed = Velocity;
            for (var pass = 0; pass < 3; pass++)
            {
                var touching = false;
                for (var i = 0; i < DroneBody.Parts; i++)
                {
                    var part = m_Body.Part(i, out var radius);
                    var gap = Near(part, out var away) - radius;
                    if (gap >= 0f)
                        continue;
                    touching = true;
                    if (m_Body.Knock(part, radius, away, -gap) > 0f)
                        struck = Mathf.Max(struck, -Vector3.Dot(speed, away));
                }
                if (!touching)
                    break;
            }
            if (!flying)
                return;
            // On its back, or wedged: nobody is coming to pick it up.
            m_Stuck = m_Body.Up.y < 0.3f && Velocity.magnitude < 1.5f ? m_Stuck + k_Step : 0f;
            if (struck > k_CrashSpeed || m_Stuck > 1f)
            {
                Break();
                return;
            }
            if (struck < 1.2f)
                return;
            Chain = 0;
            Doing = Trick.None;
            if (m_SinceKnock > 0.2f)
                Happened?.Invoke(Event.Scrape);
            m_SinceKnock = 0f;
        }

        // How far along the route the next checkpoint is. The lap's distance starts again at the finish line, so
        // just over it reads as a little behind, not a whole lap ahead.
        public float ToGate => Mathf.Repeat(m_Course.Gates[NextGate].At - At + 40f, m_Course.Length) - 40f;

        void Gates(Vector3 before)
        {
            var gate = m_Course.Gates[NextGate];
            float from = Vector3.Dot(before - gate.Centre, gate.Forward), to = Vector3.Dot(Position - gate.Centre, gate.Forward);
            if (from >= 0f || to < 0f)
                return;
            var through = Vector3.Lerp(before, Position, from / (from - to)) - gate.Centre;
            // Some other street that happens to cross this gate's plane.
            if (through.magnitude > 45f)
                return;
            // Round the outside costs five seconds; across the city costs what it saved.
            var skipped = ToGate;
            var made = through.magnitude <= DroneCourse.GateRadius && skipped < 80f;
            var stunt = made && gate.Stunt && m_SinceTrick <= k_StuntGrace;
            if (made)
                Boost = Mathf.Min(1f, Boost + (stunt ? 0.5f : 0.3f));
            else
            {
                LastPenalty = Mathf.Max(MissedPenalty, skipped < 80f ? 0f : Mathf.Ceil(skipped / 25f));
                Penalty += LastPenalty;
                Chain = 0;
            }
            NextGate++;
            if (skipped > 0f)
                At = Mathf.Repeat(gate.At, m_Course.Length);
            m_Room = 0f;
            var lapped = NextGate == m_Course.Gates.Count;
            if (lapped)
            {
                NextGate = 0;
                Lap++;
                var lap = Seconds - LapStarted;
                BestLap = BestLap <= 0f ? lap : Mathf.Min(BestLap, lap);
                LapStarted = Seconds;
                Finished = Lap == Laps;
            }
            if (stunt)
            {
                StuntGates++;
                Score += 250 * Mathf.Max(1, Chain);
            }
            Happened?.Invoke(stunt ? Event.StuntGate : made ? Event.Gate : Event.Missed);
            if (lapped)
                Happened?.Invoke(Finished ? Event.Finished : Event.Lap);
        }
    }

    // A rival who flies the line at their own pace. They don't slow down for you, or speed up to stay close.
    public sealed class DroneRival
    {
        readonly DroneCourse m_Course;
        readonly float m_Pace, m_Seed;
        float m_Speed;
        public float Travelled { get; private set; }
        public Vector3 Position { get; private set; }
        public Quaternion Facing { get; private set; } = Quaternion.identity;
        public float FinishedAt { get; private set; }

        public DroneRival(DroneCourse course, int place, float pace)
        {
            m_Course = course;
            m_Pace = pace;
            m_Seed = place * 2.1f;
            Travelled = 5f + place * 3.5f;
            Set(0f);
        }

        public void Advance(float dt, float seconds)
        {
            var speed = m_Pace * (1f + 0.07f * Mathf.Sin(seconds * 0.31f + m_Seed * 3f)) * Mathf.Clamp01(0.3f + seconds * 0.5f);
            // Everyone climbs slower than they dive.
            speed *= 1f - 0.28f * m_Course.Along(Travelled).y;
            Travelled += speed * dt;
            m_Speed = speed;
            if (FinishedAt <= 0f && Travelled >= m_Course.Length * DroneRace.Laps)
                FinishedAt = seconds;
            Set(seconds);
        }

        void Set(float seconds)
        {
            var line = m_Course.Along(Travelled);
            var aside = Vector3.Cross(Vector3.up, line).normalized;
            Position = m_Course.Point(Travelled) + aside * (1.9f * Mathf.Sin(m_Seed * 2f + Travelled * 0.011f)) + Vector3.up * (0.9f * Mathf.Sin(m_Seed + Travelled * 0.017f));
            // Tilted as this speed and this bend make it: rivals obey the same air and gravity.
            var bend = (m_Course.Along(Travelled + 4f) - m_Course.Along(Travelled - 4f)) * (m_Speed * m_Speed / 8f);
            Facing = DroneBody.Lean(Vector3.ClampMagnitude(bend, 45f), line * m_Speed, m_Course.Facing(Travelled));
        }
    }
}
