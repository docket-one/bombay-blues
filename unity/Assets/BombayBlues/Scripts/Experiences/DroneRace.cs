using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // One pilot's race: how the drone flies, what it hits, gates, laps, stunts and boost. Stepped at a fixed
    // rate, so the same flying gives the same race at any frame rate. Knows nothing of cameras or input devices.
    public sealed class DroneRace
    {
        public struct Sticks
        {
            // Turn (right +) and climb (up +), -1..1; brake 0..1.
            public float Turn, Climb, Brake;
            public bool Boost;
        }

        public enum Trick { None, RollLeft, RollRight, FlipForward, FlipBack }
        public enum Event { Gate, Missed, Lap, Finished, Trick, Scrape, Crash, Back, NearMiss, StuntGate, Edge }

        public const float Radius = 0.45f;
        public const int Laps = 3;
        public const float TrickSeconds = 0.62f;
        public const float MissedPenalty = 1f;
        const float k_Step = 1f / 120f;
        const float k_Cruise = 31f, k_BoostExtra = 17f, k_Slowest = 9f;
        const float k_TurnRate = 105f, k_ClimbAngle = 62f;
        // How quickly the drone's travel swings round to where it points (per second): low is slidey.
        const float k_Grip = 3.4f;
        const float k_CrashSpeed = 13f, k_CrashSeconds = 1.1f;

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
        float m_Owed, m_TurnNow, m_ClimbNow, m_NearFor, m_TrickAt, m_Down;

        public Vector3 Position { get; private set; }
        public Vector3 Velocity { get; private set; }
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public float Bank { get; private set; }
        public float Boost { get; private set; } = 0.35f;
        public bool Boosting { get; private set; }
        public Trick Doing { get; private set; }
        // 0..1 through the current trick.
        public float TrickDone => Doing == Trick.None ? 0f : m_TrickAt / TrickSeconds;
        public int Tricks { get; private set; }
        public int Score { get; private set; }
        public int Chain { get; private set; }
        public int Lap { get; private set; }
        public int NextGate { get; private set; }
        public float Seconds { get; private set; }
        public float Penalty { get; private set; }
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

        void Place(float at)
        {
            At = Mathf.Repeat(at, m_Course.Length);
            Position = m_Course.Point(at);
            var along = m_Course.Along(at);
            Yaw = m_Course.Facing(at);
            Pitch = Mathf.Asin(along.y) * Mathf.Rad2Deg;
            Velocity = along * k_Slowest;
            Bank = m_TurnNow = m_ClimbNow = 0f;
            Doing = Trick.None;
        }

        public bool Start(Trick trick)
        {
            if (Finished || Crashed || Doing != Trick.None || trick == Trick.None)
                return false;
            Doing = trick;
            m_TrickAt = 0f;
            return true;
        }

        // Back where you last had room, a moment before the crash, facing whichever way is open.
        void PlaceSafe()
        {
            Position = m_Safer;
            Yaw = m_SaferYaw;
            foreach (var turn in new[] { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f })
            {
                var way = Quaternion.Euler(0f, m_SaferYaw + turn, 0f) * Vector3.forward;
                var open = true;
                for (var d = 4f; open && d <= 32f; d += 4f)
                    open = m_Course.Clear(Position + way * d, 2f, out _) > 0f;
                if (!open)
                    continue;
                Yaw = Mathf.Repeat(m_SaferYaw + turn, 360f);
                break;
            }
            Velocity = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward * 2f;
            Pitch = Bank = m_TurnNow = m_ClimbNow = 0f;
            Doing = Trick.None;
            (m_Safe, m_SafeYaw, m_SafeFor) = (m_Safer, m_SaferYaw, 0f);
        }

        // Flight help in freestyle: your sticks, leaning away from what you are about to hit. Never steers otherwise.
        public Sticks Guard(Sticks sticks)
        {
            var speed = Velocity.magnitude;
            if (speed < 2f)
                return sticks;
            var way = Velocity / speed;
            var near = float.MaxValue;
            for (var t = 0.25f; t <= 0.76f; t += 0.25f)
                near = Mathf.Min(near, m_Course.Clear(Position + Velocity * t, Radius, out _) + t * 1.5f);
            var worry = Mathf.InverseLerp(2.4f, 0.4f, near);
            if (worry <= 0f)
                return sticks;
            float Room(Quaternion aside) => m_Course.Clear(Position + aside * way * (speed * 0.6f), Radius, out _);
            float left = Room(Quaternion.Euler(0f, -40f, 0f)), right = Room(Quaternion.Euler(0f, 40f, 0f));
            var across = Vector3.Cross(Vector3.up, way).normalized;
            float above = Room(Quaternion.AngleAxis(-35f, across)), below = Room(Quaternion.AngleAxis(35f, across));
            var most = Mathf.Max(left, right, above, below);
            sticks.Turn = Mathf.Lerp(sticks.Turn, most == left ? -1f : most == right ? 1f : sticks.Turn, worry * 0.8f);
            sticks.Climb = Mathf.Lerp(sticks.Climb, most == above ? 1f : most == below ? -1f : sticks.Climb, worry * 0.8f);
            sticks.Brake = Mathf.Max(sticks.Brake, worry * 0.6f);
            return sticks;
        }

        // The sticks a good pilot would hold here: used by exhibition flying and the assist.
        public Sticks Pilot(float aside = 0f)
        {
            var speed = Velocity.magnitude;
            var ahead = At + 6f + speed * 0.36f;
            var line = m_Course.Along(ahead);
            var aim = m_Course.Point(ahead) + Vector3.Cross(Vector3.up, line).normalized * aside - Position;
            // Lean back toward the line when wide of it.
            aim += (m_Course.Point(At) - Position) * 0.8f;
            var turn = Mathf.DeltaAngle(Yaw, Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg);
            var climb = Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg;
            // Slow for what the line does next, not for what it is doing now.
            var bend = Vector3.Angle(m_Course.Along(At + speed * 0.35f), m_Course.Along(At + 12f + speed * 1.0f));
            return new Sticks { Turn = Mathf.Clamp(turn / 22f, -1f, 1f), Climb = Mathf.Clamp(climb / k_ClimbAngle, -1f, 1f), Brake = Mathf.Clamp01((bend - 30f) / 52f) };
        }

        public void Advance(float seconds, Sticks sticks)
        {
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
            if (m_Down > 0f)
            {
                m_Down -= dt;
                if (m_Down <= 0f)
                {
                    m_Down = 0f;
                    if (Free)
                        PlaceSafe();
                    else
                        Place(NextGate == 0 ? 2f : m_Course.Gates[NextGate - 1].At + 2f);
                    Happened?.Invoke(Event.Back);
                }
                return;
            }

            var tricking = Doing != Trick.None;
            m_SinceTrick = tricking ? 0f : m_SinceTrick + dt;
            // Motors take a moment to answer; in a trick the drone mostly carries on where it was going.
            m_TurnNow = Mathf.MoveTowards(m_TurnNow, Clean(sticks.Turn) * (tricking ? 0.35f : 1f), dt * 6.5f);
            m_ClimbNow = Mathf.MoveTowards(m_ClimbNow, Clean(sticks.Climb) * (tricking ? 0.5f : 1f), dt * 5f);
            var speed = Velocity.magnitude;
            Yaw = Mathf.Repeat(Yaw + m_TurnNow * k_TurnRate * Mathf.Lerp(1f, 0.72f, Mathf.InverseLerp(20f, 48f, speed)) * dt, 360f);
            Pitch = Mathf.Lerp(Pitch, m_ClimbNow * k_ClimbAngle, 1f - Mathf.Exp(-5f * dt));
            Bank = Mathf.Lerp(Bank, -m_TurnNow * 52f, 1f - Mathf.Exp(-7f * dt));

            if (Free)
                Contain(dt);
            Boosting = sticks.Boost && Boost > 0f;
            if (Boosting)
                Boost = Mathf.Max(0f, Boost - dt * 0.42f);
            else if (Free)
                Boost = Mathf.Min(1f, Boost + dt * 0.12f);
            var nose = Quaternion.Euler(-Pitch, Yaw, 0f) * Vector3.forward;
            // Diving gains speed and climbing costs it.
            var brake = Mathf.Clamp01(sticks.Brake);
            var want = Mathf.Lerp(Free ? k_FreeCruise : k_Cruise, Free ? 0f : k_Slowest, brake) + (Boosting ? k_BoostExtra : 0f) - nose.y * 13f * (Free ? 1f - brake : 1f);
            want = Mathf.Max(want, 0f);
            speed = Mathf.Lerp(speed, want, 1f - Mathf.Exp(-(Boosting ? 2.6f : 1.5f) * dt));
            var way = Vector3.Slerp(Velocity.normalized, nose, 1f - Mathf.Exp(-k_Grip * dt)).normalized;
            Velocity = way * speed;
            var before = Position;
            Position += Velocity * dt;
            // Stopped, the climb stick lifts straight up and down.
            if (Free)
                Position += Vector3.up * (m_ClimbNow * k_FreeLift * brake * dt);
            Position = new Vector3(Position.x, Mathf.Min(Position.y, 170f), Position.z);

            Hit();
            if (m_Down > 0f)
                return;
            if (tricking)
            {
                m_TrickAt += dt;
                if (m_TrickAt >= TrickSeconds)
                {
                    Doing = Trick.None;
                    Tricks++;
                    Chain = Mathf.Min(Chain + 1, 5);
                    Score += 100 * Chain;
                    Boost = Mathf.Min(1f, Boost + 0.16f + 0.03f * Chain);
                    Happened?.Invoke(Event.Trick);
                }
            }
            if (Free)
                return;
            At = m_Course.Nearest(Position, At, 8f);
            Gates(before);
        }

        // Past the edge of the place the drone is swung round toward the middle, harder the further out it is.
        void Contain(float dt)
        {
            var home = m_Course.Middle - Position;
            home.y = 0f;
            var past = home.magnitude - m_Course.Reach;
            var outside = past > 0f;
            if (outside && !m_Outside)
                Happened?.Invoke(Event.Edge);
            m_Outside = outside;
            if (outside)
                Yaw = Mathf.MoveTowardsAngle(Yaw, Mathf.Atan2(home.x, home.z) * Mathf.Rad2Deg, Mathf.Lerp(60f, 220f, past / 40f) * dt);
        }

        void Hit()
        {
            var clear = m_Course.Clear(Position, Radius, out var away);
            // Past a wall within arm's reach, flat out: worth something, once each.
            m_NearFor = clear < 1.3f && clear > 0f && Velocity.magnitude > 24f ? m_NearFor + k_Step : 0f;
            if (m_NearFor >= 0.05f && m_NearFor < 0.05f + k_Step)
            {
                Score += 25;
                Boost = Mathf.Min(1f, Boost + 0.04f);
                Happened?.Invoke(Event.NearMiss);
            }
            if (Free)
            {
                m_SafeFor += k_Step;
                if (m_SafeFor > 0.6f && clear > 2.5f)
                {
                    (m_Safer, m_SaferYaw) = (m_Safe, m_SafeYaw);
                    (m_Safe, m_SafeYaw, m_SafeFor) = (Position, Yaw, 0f);
                }
            }
            if (clear >= 0f)
                return;
            Position -= away * clear;
            // In a corner, coming out of one wall can push into the next.
            for (var i = 0; i < 3; i++)
            {
                var again = m_Course.Clear(Position, Radius, out var other);
                if (again >= 0f)
                    break;
                Position -= other * again;
            }
            var into = -Vector3.Dot(Velocity, away);
            if (into <= 0f)
                return;
            Chain = 0;
            if (into > k_CrashSpeed || Doing != Trick.None)
            {
                Velocity = Vector3.zero;
                Doing = Trick.None;
                Boosting = false;
                m_Down = k_CrashSeconds;
                Happened?.Invoke(Event.Crash);
                return;
            }
            Velocity = (Velocity + away * (into * 1.35f)) * 0.86f;
            Yaw = Mathf.MoveTowardsAngle(Yaw, Mathf.Atan2(Velocity.x, Velocity.z) * Mathf.Rad2Deg, 25f);
            Happened?.Invoke(Event.Scrape);
        }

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
            var made = through.magnitude <= DroneCourse.GateRadius;
            var stunt = made && gate.Stunt && m_SinceTrick <= k_StuntGrace;
            if (made)
                Boost = Mathf.Min(1f, Boost + (stunt ? 0.12f : 0.018f));
            else
            {
                Penalty += MissedPenalty;
                Chain = 0;
            }
            NextGate++;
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
            if (FinishedAt <= 0f && Travelled >= m_Course.Length * DroneRace.Laps)
                FinishedAt = seconds;
            Set(seconds);
        }

        void Set(float seconds)
        {
            var line = m_Course.Along(Travelled);
            var aside = Vector3.Cross(Vector3.up, line).normalized;
            Position = m_Course.Point(Travelled) + aside * (1.9f * Mathf.Sin(m_Seed * 2f + Travelled * 0.011f)) + Vector3.up * (0.9f * Mathf.Sin(m_Seed + Travelled * 0.017f));
            var bend = Vector3.SignedAngle(line, m_Course.Along(Travelled + 14f), Vector3.up);
            Facing = Quaternion.LookRotation(line) * Quaternion.Euler(12f, 0f, Mathf.Clamp(-bend * 1.6f, -65f, 65f));
        }
    }
}
