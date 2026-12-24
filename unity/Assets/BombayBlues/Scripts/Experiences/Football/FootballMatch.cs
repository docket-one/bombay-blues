using System;
using System.Collections.Generic;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // A whole match of GFC, with nothing to see: fourteen players, the ball, the referee and the clock. The rules are
    // in docs/references/gfc.md. Home attacks +z throughout; the stadium turns round at half-time instead.
    // FootballMatch.Players.cs has what the players decide, FootballMatch.Pulse.cs the special moves.
    public sealed partial class FootballMatch
    {
        public const float HalfWide = 20f, HalfLong = 30f, GoalHalf = 2.5f, GoalHigh = 2.2f, BoxDeep = 9f, BoxHalf = 8f, Spot = 7f;
        public const float SinBin = 60f;
        const float k_Step = 1f / 60f, k_Post = 0.17f;

        public enum Phase { Restart, Play, Goal, HalfTime, FullTime }
        public enum Restart { KickOff, FreeKick, Corner, GoalKick, Penalty }
        public enum Kick { None, Pass, Through, Shot, Header, Bicycle, Pulse }
        public enum Event
        {
            Whistle, LongWhistle, Kick, Strike, Bounce, Wall, Post, Net, Goal, Catch, Parry, Header, Tackle, Slide, Foul, Handball, Offside,
            Corner, GoalKick, FreeKick, Penalty, SinBin, Skill, PulseReady, Gather, Release, Pulse, Meet, Struggle, Ooh, Cut, HalfTime, FullTime,
        }

        // What you ask of your player. Directions are the match's own: x right, z up the pitch.
        public struct Controls
        {
            public Vector2 Move;
            public bool Sprint, Pass, Through, ShotDown, ShotUp, Skill, Pulse, PulseUp, Pump;
            // Where your eyes are and look, for aiming; zero when you aren't aiming with them.
            public Vector3 Eye, Look;
            // Nobody is steering: your player looks after themselves and you only choose when to kick.
            public bool Auto;
            // The spot on the grass you look at, for passing; the middle of the world when there is none.
            public Vector3 Spot;
        }

        public sealed class Man
        {
            public readonly int Index;
            public readonly bool Home;
            public readonly int Number;                      // 0, 1 strikers; 2, 3 midfield; 4, 5 defence; 6 keeper
            public FootballMotion Motion;
            public float Pulse, Shine;                       // how full, and how brightly it shows
            public float Stun, Rest, Touch, Off, Dash;       // seconds left of each
            public int Fouls;
            internal Kick Kick;
            internal Vector3 Target;
            internal float Power, Think, SkillFor, Marked;
            internal Vector3 Wants, DashWay;
            internal bool Hurry, Pressing;
            internal KeeperMind Mind;
            internal bool Diving;

            public Man(int index)
            {
                Index = index;
                Home = index < 7;
                Number = index % 7;
                Motion = new FootballMotion(index + 1);
            }

            public bool Keeper => Number == 6;
            public float Side => Home ? 1f : -1f;
            public Vector3 At => Motion.Position;
            public bool Out => Off > 0f;
            public bool Able => Stun <= 0f && Off <= 0f;
            internal bool Skilled => SkillFor > 0f || Dash > 0f;
        }

        public readonly Man[] Men = new Man[14];
        public BallFlight Ball = BallFlight.At(new Vector3(0f, BallFlight.Radius, 0f), Vector3.zero);
        public Man Holder { get; private set; }
        public Man Last { get; private set; }                // who touched it last
        public Phase Now { get; private set; } = Phase.Restart;
        public Restart Kind { get; private set; }
        public Man Taker { get; private set; }
        public int HomeGoals { get; private set; }
        public int AwayGoals { get; private set; }
        public int Half { get; private set; } = 1;           // 3: level after two, and the next goal wins
        public float Clock { get; private set; }             // seconds of this half
        public float Cheer { get; private set; } = 0.25f;
        public string Said { get; private set; } = "";
        public Man Scorer { get; private set; }
        public float Seconds { get; private set; }
        public readonly float HalfSeconds, Skill;
        public readonly bool Offsides;
        public Man You => Men[Yours];
        public readonly int Yours;
        // For the numbers at the end.
        public readonly int[] Shots = new int[2], Saves = new int[2], Tackles = new int[2], FoulsBy = new int[2], Passes = new int[2];
        public readonly float[] Held = new float[2];

        public event Action<Event, Vector3, float> Happened;

        readonly System.Random m_Random;
        float m_Wait, m_NoGo, m_Air;
        bool m_Placed, m_HomeKicks, m_FoulInBox;
        Vector3 m_Mark;
        Man m_Passer, m_For;
        int m_Offside;                                       // who was off when the ball was played, one bit each
        Man m_Buffered;
        float m_BufferedFor, m_ShotHeld;
        bool m_Holding;
        // The players are about to be moved to their places: time to go dark.
        public bool Moving => Now == Phase.Restart && !m_Placed && m_Wait < 0.22f;
        public float ShotPower => m_Holding ? Mathf.Clamp01(m_ShotHeld / 0.75f) : 0f;

        // skill 0 to 1 is how good the rivals are; your own team is always middling and a little better than them early on.
        public FootballMatch(int seed, float skill, float halfSeconds = 180f, bool offsides = false, int yours = 0)
        {
            m_Random = new System.Random(seed);
            (Skill, HalfSeconds, Offsides, Yours) = (skill, halfSeconds, offsides, yours);
            for (var i = 0; i < Men.Length; i++)
            {
                Men[i] = new Man(i) { Think = i * 0.013f, Pulse = i % 7 * 0.05f };
                if (Men[i].Keeper)
                    Men[i].Mind = new KeeperMind(Men[i].Home ? 0.7f : 0.35f + 0.65f * skill, -Men[i].Side * HalfLong);
            }
            Begin(Restart.KickOff, true, Vector3.zero, 0f);
        }

        float Chance() => (float)m_Random.NextDouble();
        float Spread() => Chance() + Chance() - 1f;
        void Tell(Event what, Vector3 at, float strong = 1f) => Happened?.Invoke(what, at, strong);
        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
        static float Far(Vector3 a, Vector3 b) => Flat(a - b).magnitude;
        static Vector3 Ahead(float heading) => Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
        static float Facing(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        float SkillOf(Man man) => man.Home ? 0.5f : Skill;
        static Vector3 GoalFor(Man man) => new(0f, 0f, man.Side * HalfLong);
        public static bool InBox(Vector3 at, float side) => at.z * side > HalfLong - BoxDeep && Mathf.Abs(at.x) < BoxHalf;

        public void Advance(float seconds, Controls controls)
        {
            for (var left = seconds; left > 1e-5f; left -= k_Step)
            {
                One(Mathf.Min(left, k_Step), ref controls);
                // A press is one press however many steps the frame takes.
                controls.Pass = controls.Through = controls.ShotDown = controls.ShotUp = controls.Skill = controls.Pulse = controls.PulseUp = controls.Pump = false;
            }
        }

        void One(float real, ref Controls c)
        {
            // While someone gathers their Pulse, everybody else nearly stops.
            Slow = Mathf.MoveTowards(Slow, m_Cast != null || m_Struggle ? 0.18f : 1f, real * 3.5f);
            var dt = real * Slow;
            Seconds += real;
            Cheer = Mathf.MoveTowards(Cheer, Excitement(), real * (Cheer > Excitement() ? 0.12f : 0.6f));
            Buffer(c, real);
            foreach (var man in Men)
                Tick(man, man == m_Cast ? real : dt);
            switch (Now)
            {
                case Phase.Restart: Wait(real, c); break;
                case Phase.Play: Play(real, dt, c); break;
                case Phase.Goal: Celebrate(real); break;
                case Phase.HalfTime:
                case Phase.FullTime:
                    foreach (var man in Men)
                        Move(man, dt, Vector3.zero);
                    break;
            }
            if (!m_Struggle)
                Roll(dt);
            Apart();
        }

        float Excitement()
        {
            if (Now == Phase.Goal || m_Cast != null || m_Struggle)
                return 1f;
            return 0.22f + 0.38f * Mathf.InverseLerp(8f, 27f, Mathf.Abs(Ball.Position.z));
        }

        void Tick(Man man, float dt)
        {
            man.Stun = Mathf.Max(0f, man.Stun - dt);
            man.Rest = Mathf.Max(0f, man.Rest - dt);
            man.Touch = Mathf.Max(0f, man.Touch - dt);
            man.Dash = Mathf.Max(0f, man.Dash - dt);
            man.SkillFor = Mathf.Max(0f, man.SkillFor - dt);
            if (Now == Phase.Play && man.Off > 0f && (man.Off = Mathf.Max(0f, man.Off - dt)) <= 0f)
                man.Motion.Position = new Vector3(HalfWide - 0.5f, 0f, 0f);
            if (Now == Phase.Play && !man.Out)
                Fill(man, dt * 0.006f);
            man.Shine = Mathf.MoveTowards(man.Shine, Glow(man), dt * 3f);
        }

        // ---- Stopping and starting ----

        void Begin(Restart kind, bool home, Vector3 at, float wait = 1.1f)
        {
            (Now, Kind, m_HomeKicks, m_Mark, m_Wait, m_Placed) = (Phase.Restart, kind, home, at, wait, false);
            Taker = null;
            Calm();
        }

        void Calm()
        {
            m_Cast = null;
            m_Struggle = m_Holding = false;
            m_Buffered = m_Passer = m_For = null;
            m_Offside = 0;
            m_Charge = 0f;
            Ball.Push = Vector3.zero;
            foreach (var man in Men)
                (man.Kick, man.Diving, man.Pressing) = (Kick.None, false, false);
        }

        void Wait(float dt, in Controls c)
        {
            m_Wait -= dt;
            if (!m_Placed)
            {
                foreach (var man in Men)
                    Move(man, dt, Vector3.zero);
                if (m_Wait > 0f)
                    return;
                Place();
                m_Placed = true;
                m_Wait = Taker == You && !c.Auto ? 9f : Kind == Restart.Penalty ? 1.8f : 1.1f;
                Tell(Event.Cut, m_Mark);
                if (Kind is Restart.KickOff or Restart.Penalty)
                    Tell(Event.Whistle, m_Mark);
                return;
            }
            var goal = GoalFor(Taker);
            foreach (var man in Men)
            {
                if (man.Out)
                    continue;
                if (man == Taker)
                    Move(man, dt, Vector3.zero, Taker.Keeper || Kind != Restart.KickOff ? Facing((Kind == Restart.Corner ? goal - Vector3.forward * (6f * Taker.Side) : Kind == Restart.GoalKick ? Vector3.zero : goal) - man.At) : man.Side > 0f ? 0f : 180f);
                else
                    Move(man, dt, Vector3.zero, Facing(m_Mark - man.At), man.Keeper ? 1f : 0.3f);
            }
            if (Taker.Kick != Kick.None)
            {
                if (Taker.Motion.Doing != null && Taker.Motion.DoingTime >= 0f)
                {
                    Now = Phase.Play;
                    m_NoGo = 0.3f;
                    Holder = Taker;
                    Loose(Taker);
                }
                return;
            }
            if (Taker == You && !c.Auto)
            {
                Steer(c, dt);
                if (Taker.Kick != Kick.None || m_Wait > 0f)
                    return;
            }
            if (m_Wait <= 0f)
                Take(Taker);
        }

        // Everyone to their places, all at once; the picture is dark for a moment meanwhile.
        void Place()
        {
            foreach (var man in Men)
            {
                man.Motion.Stop();
                man.Motion.Velocity = Vector3.zero;
                man.Stun = 0f;
                man.Motion.Position = Home(man, Vector3.zero, false);
                if (man.Keeper)
                    man.Motion.Position = new Vector3(0f, 0f, -man.Side * (HalfLong - 1f));
                if (man.Out)
                    man.Motion.Position = new Vector3(HalfWide + 2.2f, 0f, man.Side * -3f);
            }
            var side = m_HomeKicks ? 1f : -1f;
            Man Team(int number) => Men[(m_HomeKicks ? 0 : 7) + number];
            Man Theirs(int number) => Men[(m_HomeKicks ? 7 : 0) + number];
            void Put(Man man, float x, float z)
            {
                if (!man.Out)
                    man.Motion.Position = new Vector3(Mathf.Clamp(x, -HalfWide + 0.4f, HalfWide - 0.4f), 0f, Mathf.Clamp(z, -HalfLong + 0.3f, HalfLong - 0.3f));
            }
            Man First(params int[] numbers)
            {
                foreach (var number in numbers)
                    if (!Team(number).Out)
                        return Team(number);
                return Team(6);
            }
            var away = Vector3.zero;
            switch (Kind)
            {
                case Restart.KickOff:
                    // Everybody in their own half.
                    foreach (var man in Men)
                        if (!man.Out && man.At.z * man.Side > -1f)
                            Put(man, man.At.x, -man.Side * (man.Number < 2 ? 5.5f : 9f));
                    Taker = First(0, 1, 2);
                    Put(Team(1), 3.4f, -side * 1.2f);
                    m_Mark = Vector3.zero;
                    away = Vector3.back * side;
                    break;
                case Restart.FreeKick:
                    Taker = First(0, 1, 2, 3);
                    m_Mark.x = Mathf.Clamp(m_Mark.x, -HalfWide + 1f, HalfWide - 1f);
                    m_Mark.z = side * Mathf.Min(m_Mark.z * side, HalfLong - BoxDeep - 0.5f);
                    var goal = new Vector3(0f, 0f, side * HalfLong);
                    var toGoal = (goal - m_Mark).normalized;
                    foreach (var man in Men)
                        if (man.Home != m_HomeKicks && !man.Keeper && Far(man.At, m_Mark) < 6f)
                            Put(man, man.At.x, man.At.z + side * 6f);
                    // Two in the wall when it's within range.
                    if (Far(m_Mark, goal) < 24f)
                        for (var i = 0; i < 2; i++)
                        {
                            var spot = m_Mark + toGoal * 5.5f + Vector3.Cross(Vector3.up, toGoal) * (i * 0.75f - 0.35f);
                            Put(Theirs(2 + i), spot.x, spot.z);
                        }
                    Put(Team(1), m_Mark.x * 0.3f + 4f, side * (HalfLong - 9f));
                    Put(Team(3), -5f, side * (HalfLong - 11f));
                    away = -toGoal;
                    break;
                case Restart.Corner:
                    // A team-mate takes it, so that you are there for the header.
                    Taker = First(3, 2, 1, 0);
                    m_Mark = new Vector3(Mathf.Sign(m_Mark.x) * (HalfWide - 0.4f), 0f, side * (HalfLong - 0.4f));
                    away = new Vector3(Mathf.Sign(m_Mark.x) * 0.5f, 0f, side * 0.5f);
                    Put(Team(0), -Mathf.Sign(m_Mark.x) * 1.2f, side * (HalfLong - 8f));
                    Put(Team(1), Mathf.Sign(m_Mark.x) * 2.5f, side * (HalfLong - 6f));
                    Put(Team(2), 0f, side * (HalfLong - 12f));
                    Put(Theirs(4), 1.4f, side * (HalfLong - 5f));
                    Put(Theirs(5), -1.8f, side * (HalfLong - 6.4f));
                    Put(Theirs(2), Mathf.Sign(m_Mark.x) * 4.5f, side * (HalfLong - 8f));
                    Put(Theirs(3), 1.5f, side * (HalfLong - 11f));
                    break;
                case Restart.GoalKick:
                    Taker = Team(6);
                    m_Mark = new Vector3(Mathf.Sign(m_Mark.x) * 2.5f, 0f, -side * (HalfLong - 4.5f));
                    away = Vector3.back * side;
                    foreach (var man in Men)
                        if (man.Home != m_HomeKicks && !man.Keeper && InBox(man.At, -side))
                            Put(man, man.At.x, -side * (HalfLong - BoxDeep - 4f));
                    break;
                case Restart.Penalty:
                    Taker = First(0, 1, 2);
                    m_Mark = new Vector3(0f, 0f, side * (HalfLong - Spot));
                    away = Vector3.back * side;
                    foreach (var man in Men)
                        if (!man.Keeper && man != Taker)
                            Put(man, -12f + man.Index * 1.9f, side * (HalfLong - BoxDeep - 6f - man.Index % 2 * 1.3f));
                    break;
            }
            Taker.Motion.Position = m_Mark + away * 0.72f;
            Taker.Motion.Position = new Vector3(Mathf.Clamp(Taker.At.x, -HalfWide - 0.4f, HalfWide + 0.4f), 0f, Taker.At.z);
            Taker.Motion.Heading = Facing(m_Mark - Taker.At);
            Ball = BallFlight.At(new Vector3(m_Mark.x, BallFlight.Radius, m_Mark.z), Vector3.zero);
            Holder = null;
            foreach (var man in Men)
            {
                if (man != Taker)
                    man.Motion.Heading = Facing(m_Mark - man.At);
                man.Wants = man.At;
            }
        }

        // A restart taken by the game itself.
        void Take(Man man)
        {
            switch (Kind)
            {
                case Restart.Penalty:
                    Swing(man, Kick.Shot, Corner(man), 0.55f + Chance() * 0.3f);
                    break;
                case Restart.FreeKick when Far(man.At, GoalFor(man)) < 21f && Mathf.Abs(man.At.x) < 12f:
                    Swing(man, Kick.Shot, Corner(man), 0.6f + Chance() * 0.25f);
                    break;
                case Restart.Corner:
                    var target = Men[(man.Home ? 0 : 7) + (Chance() < 0.6f ? 0 : 1)];
                    if (target.Out || target == man)
                        target = Men[(man.Home ? 0 : 7) + 2];
                    m_For = target;
                    var spot = target.At + new Vector3(0f, 0f, man.Side * 1.6f);
                    Swing(man, Kick.Through, new Vector3(spot.x, 1.95f, spot.z), 0f);
                    break;
                default:
                    Choose(man, true);
                    if (man.Kick == Kick.None)
                        Swing(man, Kick.Pass, man.At + Vector3.forward * (man.Side * -8f), 0f);
                    break;
            }
        }

        void Celebrate(float dt)
        {
            m_Wait -= dt;
            foreach (var man in Men)
            {
                if (man.Out)
                    continue;
                if (man == Scorer)
                {
                    // Off to the corner, and down on the knees.
                    var run = m_Wait > 4.2f;
                    var corner = new Vector3(Mathf.Sign(man.At.x + 0.01f) * 12f, 0f, man.Side * 24f);
                    if (!run && man.Motion.Doing == null && m_Wait > 3.9f)
                        man.Motion.Start(FootballMotion.KneeSlide);
                    Move(man, dt, run ? (corner - man.At).normalized * 6.5f : Vector3.forward * 0f);
                    man.Shine = Mathf.MoveTowards(man.Shine, run ? 0f : 0.5f, dt * 2f);
                }
                else if (Scorer != null && man.Home == Scorer.Home && !man.Keeper)
                    Move(man, dt, Vector3.ClampMagnitude(Scorer.At + Quaternion.Euler(0f, man.Index * 60f, 0f) * Vector3.forward * 1.8f - man.At, 5f));
                else
                    Move(man, dt, Vector3.zero);
            }
            if (m_Wait > 0f)
                return;
            if (Half == 3)
                End();
            else
                Begin(Restart.KickOff, Scorer == null || !m_HomeScored, Vector3.zero, 0f);
        }

        bool m_HomeScored;

        public void SkipCelebration()
        {
            if (Now == Phase.Goal)
                m_Wait = 0f;
        }

        void Scored(bool home)
        {
            // Whoever sent it there last, on the side that gains by it.
            Scorer = Last != null && Last.Home == home ? Last : m_Shooter != null && m_Shooter.Home == home ? m_Shooter : null;
            m_HomeScored = home;
            if (home)
                HomeGoals++;
            else
                AwayGoals++;
            Holder = null;
            var strong = m_Charge;
            Calm();
            m_Charge = strong * 0.4f;
            Now = Phase.Goal;
            m_Wait = 6f;
            Cheer = 1f;
            Tell(Event.Net, Ball.Position);
            Tell(Event.Goal, Ball.Position, home ? 1f : 0f);
        }

        // Back to a match left after half-time.
        public void Resume(int home, int away)
        {
            (HomeGoals, AwayGoals, Half, Clock) = (home, away, 2, 0f);
            Begin(Restart.KickOff, false, Vector3.zero, 0f);
        }

        // Your answer at half-time.
        public void SecondHalf()
        {
            if (Now != Phase.HalfTime)
                return;
            Half = 2;
            Clock = 0f;
            Begin(Restart.KickOff, false, Vector3.zero, 0f);
        }

        void End()
        {
            Now = Phase.FullTime;
            Calm();
            Tell(Event.LongWhistle, Vector3.zero);
            Tell(Event.FullTime, Vector3.zero);
        }

        // ---- Play ----

        Man m_Shooter;

        void Play(float real, float dt, in Controls c)
        {
            m_NoGo = Mathf.Max(0f, m_NoGo - dt);
            Clock += dt;
            // The whistle waits while somebody is about to score, but not for ever.
            if (Half < 3 && Clock >= HalfSeconds && (Mathf.Abs(Ball.Position.z) < 17f || Clock > HalfSeconds + 12f) && m_Cast == null && !m_Struggle && m_Charge <= 0f)
            {
                if (Half == 1)
                {
                    Now = Phase.HalfTime;
                    Calm();
                    Holder = null;
                    Tell(Event.LongWhistle, Vector3.zero);
                    Tell(Event.HalfTime, Vector3.zero);
                }
                else if (HomeGoals != AwayGoals)
                    End();
                else
                {
                    Half = 3;
                    Clock = 0f;
                    Tell(Event.Whistle, Vector3.zero);
                    Begin(Restart.KickOff, Chance() < 0.5f, Vector3.zero, 0.8f);
                }
                return;
            }
            if (Holder != null)
                Held[Holder.Home ? 0 : 1] += dt;
            if (m_Struggle)
            {
                Struggling(real, c);
                return;
            }
            if (Casting(real, c))
                foreach (var man in Men)
                    if (man != m_Cast && !man.Out)
                        Move(man, dt, man.Motion.Velocity);
            if (m_Cast == null)
            {
                Read(dt);
                foreach (var man in Men)
                {
                    if (man.Out)
                    {
                        Move(man, dt, Vector3.zero, -90f);
                        continue;
                    }
                    if (man == You && !c.Auto && !man.Keeper)
                        Steer(c, dt);
                    else
                    {
                        if (man == You)
                            Taps(c);
                        Mind(man, dt);
                    }
                    if (Now != Phase.Play)
                        return;
                }
            }
            // A foot reaches the ball.
            foreach (var man in Men)
            {
                if (man.Kick == Kick.None || man.Kick == Kick.Pulse)
                    continue;
                if (man.Motion.Doing == null || man.Stun > 0f)
                    man.Kick = Kick.None;
                else if (man.Motion.DoingTime >= 0f)
                    Loose(man);
            }
            Carry(dt);
        }

        // One step for one player: weight and turning are the movement engine's.
        void Move(Man man, float dt, Vector3 wanted, float? face = null, float low = 0f)
        {
            var motion = man.Motion;
            motion.Low = Mathf.MoveTowards(motion.Low, low, dt * 4f);
            motion.LookAt = Ball.Position;
            if (man.Stun > 0f)
                wanted *= motion.Doing == FootballMotion.Fouled ? 0f : 0.25f;
            else if (motion.Doing == FootballMotion.Slide)
                wanted = Ahead(motion.Heading) * Mathf.Lerp(7f, 0.5f, (motion.DoingTime + 0.2f) / 0.6f);
            else if (motion.Doing == FootballMotion.Tackle)
                wanted *= 0.55f;
            else if (man.Kick is Kick.Shot or Kick.Through)
                wanted *= 0.55f;
            else if (motion.Doing == FootballMotion.Bicycle)
                wanted *= 0.1f;
            if (man.Dash > 0f)
            {
                motion.Velocity = man.DashWay * 11f;
                wanted = motion.Velocity;
            }
            var heading = face ?? (wanted.sqrMagnitude > 0.3f ? Facing(wanted) : motion.Heading);
            if (man.Kick != Kick.None && man.Kick != Kick.Bicycle && motion.DoingTime < 0f)
                heading = Facing(man.Target - man.At);
            motion.Step(dt, wanted, heading);
            var at = motion.Position;
            var edge = man.Out ? 3f : man == Taker && Now == Phase.Restart ? 0.6f : -0.2f;
            motion.Position = new Vector3(Mathf.Clamp(at.x, -HalfWide - edge, HalfWide + edge), 0f, Mathf.Clamp(at.z, -HalfLong - 0.3f, HalfLong + 0.3f));
        }

        // Nobody stands in anybody.
        void Apart()
        {
            for (var a = 0; a < Men.Length; a++)
                for (var b = a + 1; b < Men.Length; b++)
                {
                    var between = Flat(Men[b].At - Men[a].At);
                    var near = between.magnitude;
                    if (near is >= 0.62f or < 1e-4f)
                        continue;
                    var push = between / near * ((0.62f - near) * 0.5f);
                    Men[a].Motion.Position -= push;
                    Men[b].Motion.Position += push;
                }
        }

        // ---- The ball ----

        // At somebody's feet: knocked on with the stride and caught up with.
        void Carry(float dt)
        {
            if (Holder == null)
                return;
            var motion = Holder.Motion;
            if (Holder.Keeper && m_Hands)
            {
                Ball.Position = Vector3.Lerp(Ball.Position, motion.Position + Ahead(motion.Heading) * 0.42f + Vector3.up * 1.15f, 1f - Mathf.Exp(-20f * dt));
                Ball.Velocity = motion.Velocity;
                return;
            }
            m_Air += dt;
            var speed = motion.Velocity.magnitude;
            var touch = 0.5f - 0.5f * Mathf.Cos(m_Air * 11f);
            var reach = 0.60f + 0.42f * touch * Mathf.Clamp01(speed / 6f);
            // In a skill the ball stays close; in a roulette it is rolled round the body.
            if (Holder.SkillFor > 0f)
                reach = 0.5f;
            var at = motion.Position + Ahead(motion.Heading) * reach + Quaternion.Euler(0f, motion.Heading, 0f) * Vector3.right * 0.10f;
            at.y = Mathf.Max(BallFlight.Radius, Ball.Position.y - 6f * dt);
            var before = Ball.Position;
            Ball.Position = Vector3.Lerp(Ball.Position, at, 1f - Mathf.Exp(-16f * dt));
            Ball.Position.x = Mathf.Clamp(Ball.Position.x, -HalfWide - 0.3f, HalfWide + 0.3f);
            if (dt > 1e-5f)
                Ball.Velocity = (Ball.Position - before) / dt;
            Ball.Spin = Vector3.zero;
            // Run over the line with it, and it's out or in like any other ball.
            Lines();
        }

        void Roll(float dt)
        {
            if (Holder != null || Now is Phase.Restart or Phase.HalfTime or Phase.FullTime)
                return;
            var fell = Ball.Velocity.y;
            for (var left = dt; left > 1e-6f; left -= BallFlight.Step)
            {
                Ball.Advance(Mathf.Min(left, BallFlight.Step));
                Frame();
                // Light walls down both sides send it back.
                if (Mathf.Abs(Ball.Position.x) > HalfWide + 0.4f && Ball.Position.x * Ball.Velocity.x > 0f)
                {
                    Ball.Bounce(new Vector3(-Mathf.Sign(Ball.Position.x), 0f, 0f), Mathf.Min(0f, HalfWide + 0.4f - Mathf.Abs(Ball.Position.x)));
                    Tell(Event.Wall, Ball.Position, Mathf.Clamp01(Mathf.Abs(Ball.Velocity.x) / 12f));
                }
                Net();
                if (Now == Phase.Play && Lines())
                    return;
            }
            if (fell < -2.5f && Ball.Velocity.y > 0.3f && Ball.Position.y < 0.4f)
                Tell(Event.Bounce, Ball.Position, Mathf.Clamp01(-fell / 12f));
            if (Now == Phase.Play)
                Reaches(dt);
        }

        // Posts and bar.
        void Frame()
        {
            var end = Mathf.Sign(Ball.Position.z) * HalfLong;
            if (Mathf.Abs(Ball.Position.z - end) > 0.4f || Mathf.Abs(Ball.Position.x) > GoalHalf + 0.4f || Ball.Position.y > GoalHigh + 0.4f)
                return;
            var post = new Vector3(Mathf.Sign(Ball.Position.x) * GoalHalf, Mathf.Clamp(Ball.Position.y, 0f, GoalHigh), end);
            var bar = new Vector3(Mathf.Clamp(Ball.Position.x, -GoalHalf, GoalHalf), GoalHigh, end);
            foreach (var near in new[] { post, bar })
            {
                var away = Ball.Position - near;
                var deep = away.magnitude;
                if (deep is >= k_Post or < 1e-4f || Vector3.Dot(away, Ball.Velocity) >= 0f)
                    continue;
                Tell(Event.Post, Ball.Position, Mathf.Clamp01(Ball.Velocity.magnitude / 18f));
                Tell(Event.Ooh, Ball.Position);
                Ball.Bounce(away / deep, deep - k_Post);
            }
        }

        void Net()
        {
            var past = Mathf.Abs(Ball.Position.z) - HalfLong;
            // Once it's in, the netting has it on every side.
            if (Now == Phase.Goal && past > 0.15f)
            {
                if (Mathf.Abs(Ball.Position.x) > GoalHalf - 0.12f)
                    (Ball.Position.x, Ball.Velocity.x) = (Mathf.Sign(Ball.Position.x) * (GoalHalf - 0.12f), Ball.Velocity.x * -0.1f);
                if (Ball.Position.y > GoalHigh - 0.12f)
                    (Ball.Position.y, Ball.Velocity.y) = (GoalHigh - 0.12f, Mathf.Min(0f, Ball.Velocity.y));
            }
            if (past < 1.05f || Ball.Velocity.z * Ball.Position.z <= 0f || past > 2f && Now != Phase.Goal || Mathf.Abs(Ball.Position.x) > GoalHalf || Ball.Position.y > GoalHigh)
                return;
            Ball.Position.z = Mathf.Sign(Ball.Position.z) * (HalfLong + 1.05f);
            Ball.Velocity = new Vector3(Ball.Velocity.x * 0.2f, Ball.Velocity.y * 0.4f, -Ball.Velocity.z * 0.06f);
            Ball.Push = Vector3.zero;
        }

        // Over a goal line: a goal, a corner or a goal kick.
        bool Lines()
        {
            if (Mathf.Abs(Ball.Position.z) < HalfLong + BallFlight.Radius)
                return false;
            var home = Ball.Position.z > 0f;
            if (Mathf.Abs(Ball.Position.x) < GoalHalf && Ball.Position.y < GoalHigh)
            {
                Scored(home);
                return true;
            }
            var defended = Last != null && Last.Home != home;
            var close = Mathf.Abs(Ball.Position.x) < 7f && Ball.Velocity.magnitude > 9f;
            Holder = null;
            if (close)
                Tell(Event.Ooh, Ball.Position);
            Tell(defended ? Event.Corner : Event.GoalKick, Ball.Position);
            var at = Ball.Position;
            Begin(defended ? Restart.Corner : Restart.GoalKick, defended == home, at);
            return true;
        }

        // Who can get a body part to a free ball.
        void Reaches(float dt)
        {
            Meetings();
            if (Holder != null || Now != Phase.Play || m_Struggle)
                return;
            var speed = Ball.Velocity.magnitude;
            Man best = null;
            var least = 0.85f;
            foreach (var man in Men)
            {
                if (man.Touch > 0f || !man.Able || man.Keeper && Guards(man) || man.Kick is Kick.Header or Kick.Bicycle)
                    continue;
                var far = Far(man.At, Ball.Position);
                // A charged ball goes through anyone without light of their own.
                if (m_Charge > 5f || Ball.Position.y > 1.35f || far >= least)
                    continue;
                (best, least) = (man, far);
            }
            if (best == null)
                return;
            var receiver = best == m_For || m_Passer != null && best.Home == m_Passer.Home;
            var into = Vector3.Dot(Ball.Velocity, Flat(best.At - Ball.Position).normalized);
            // Too hard to control for somebody in the way: it comes off them.
            if (!receiver && speed > 15f)
            {
                if (into < 0f || least > 0.5f)
                    return;
                var arms = best.Motion.Doing != null && (best.Motion.Doing == FootballMotion.Slide || best.Motion.Doing == FootballMotion.Header) && least > 0.33f && Ball.Position.y > 0.35f;
                best.Touch = 0.35f;
                if (arms && m_Passer != null && m_Passer.Home != best.Home)
                {
                    Foul(best, null, best.At, true);
                    return;
                }
                Touched(best);
                var away = Flat(Ball.Position - best.At).normalized;
                Ball.Velocity = Vector3.Reflect(Ball.Velocity, away) * 0.32f + Vector3.up * 1.5f;
                Tell(Event.Tackle, Ball.Position, 0.5f);
                return;
            }
            Take(best, false);
        }

        void Touched(Man man)
        {
            Last = man;
            // Offside is given when the player who was off actually plays it.
            if (m_Offside != 0 && m_Passer != null && m_Passer != man)
            {
                var off = man.Home == m_Passer.Home && (m_Offside >> man.Index & 1) == 1;
                m_Offside = 0;
                if (off)
                {
                    Tell(Event.Offside, man.At);
                    Tell(Event.Whistle, man.At, 0.7f);
                    Begin(Restart.FreeKick, !man.Home, man.At);
                }
            }
        }

        void Take(Man man, bool hands)
        {
            Touched(man);
            if (Now != Phase.Play)
                return;
            if (m_Passer != null && m_Passer != man && m_Passer.Home == man.Home)
            {
                Passes[man.Home ? 0 : 1]++;
                Fill(m_Passer, 0.07f);
                Fill(man, 0.03f);
            }
            (Holder, m_Passer, m_For, m_Hands) = (man, null, null, hands);
            m_Charge = 0f;
            Ball.Push = Vector3.zero;
            man.Think = 0.12f;
            man.Marked = Seconds;
            // Asked for before it arrived: hit it first time.
            if (m_Buffered == man && m_BufferedFor > 0f && !man.Keeper)
            {
                m_Buffered = null;
                Swing(man, Kick.Shot, Aim(man, m_LastControls), 0.45f, 0.16f);
            }
        }

        bool m_Hands;
        public bool InHands => Holder != null && Holder.Keeper && m_Hands;
        Controls m_LastControls;

        // ---- Kicking ----

        // Starts the movement; the ball leaves when the foot gets there.
        void Swing(Man man, Kick kick, Vector3 target, float power, float quick = 0f)
        {
            if (man.Kick != Kick.None)
                return;
            (man.Kick, man.Target, man.Power) = (kick, target, power);
            var (act, before) = kick switch
            {
                Kick.Pass => (FootballMotion.Pass, 0.17f),
                Kick.Through => (FootballMotion.Through, 0.30f),
                _ => (FootballMotion.Strike, 0.30f),
            };
            man.Motion.Start(act, -(quick > 0f ? quick : before));
        }

        void Loose(Man man)
        {
            var kick = man.Kick;
            man.Kick = Kick.None;
            if (kick is Kick.Header or Kick.Bicycle)
            {
                InAir(man, kick);
                return;
            }
            if (Holder != man)
                return;
            Holder = null;
            m_Hands = false;
            m_Passer = man;
            m_Shooter = kick == Kick.Shot ? man : null;
            man.Touch = 0.45f;
            Last = man;
            var from = Ball.Position = new Vector3(Ball.Position.x, Mathf.Max(BallFlight.Radius, Mathf.Min(Ball.Position.y, 1.2f)), Ball.Position.z);
            var way = Flat(man.Target - from);
            var far = Mathf.Max(way.magnitude, 0.5f);
            // Rushed, off balance or under a boot, and it isn't as true. Nothing else is left to luck.
            var hurried = Mathf.InverseLerp(5f, 8f, man.Motion.Velocity.magnitude) * 0.4f + Mathf.InverseLerp(2.2f, 0.8f, Nearest(man, out _)) * 0.6f;
            Ball.Push = Vector3.zero;
            switch (kick)
            {
                case Kick.Pass:
                    var pace = Mathf.Min(Mathf.Sqrt(64f + 5.6f * far), 19f);
                    way = Quaternion.Euler(0f, Spread() * hurried * 7f, 0f) * way;
                    Ball.Velocity = way / far * pace + Vector3.up * 0.3f;
                    Ball.Spin = Vector3.Cross(Vector3.up, way / far) * 60f;
                    Tell(Event.Kick, from, 0.45f);
                    break;
                case Kick.Through:
                    var time = 0.72f + far * 0.031f;
                    Ball.Spin = Vector3.Cross(Vector3.up, way / far) * -30f;
                    var spot = man.Target + new Vector3(Spread(), 0f, Spread()) * (hurried * 1.8f);
                    spot.y = Mathf.Max(spot.y, 0.3f);
                    Ball.Velocity = AimAt(from, spot, time, Ball.Spin, Vector3.zero);
                    Tell(Event.Kick, from, 0.8f);
                    break;
                default:
                    var speed = Mathf.Lerp(20f, 29f, man.Power);
                    var wild = (0.25f + hurried) * Mathf.Lerp(0.5f, 1.1f, man.Power) * (man == You ? 0.5f : 1.15f);
                    var goal = man.Target + new Vector3(Spread() * wild * 1.3f, Mathf.Abs(Spread()) * wild * 0.8f, 0f);
                    Ball.Spin = new Vector3(-8f, Mathf.Clamp(goal.x - from.x, -4f, 4f) * -6f * man.Side, 0f);
                    Ball.Velocity = AimAt(from, goal, Mathf.Max(0.22f, Vector3.Distance(from, goal) / speed), Ball.Spin, Vector3.zero);
                    Shots[man.Home ? 0 : 1]++;
                    Fill(man, 0.12f);
                    Tell(Event.Strike, from, Mathf.Lerp(0.6f, 1f, man.Power));
                    break;
            }
            Flags(man);
        }

        // Who is off as the ball is played: past the second last rival, past the ball, and in their half.
        void Flags(Man passer)
        {
            m_Offside = 0;
            if (!Offsides)
                return;
            float last = -99f, second = -99f;
            foreach (var man in Men)
            {
                if (man.Home == passer.Home || man.Out)
                    continue;
                var deep = man.At.z * passer.Side;
                if (deep > last)
                    (last, second) = (deep, last);
                else if (deep > second)
                    second = deep;
            }
            var line = Mathf.Max(second, Mathf.Max(0f, Ball.Position.z * passer.Side));
            foreach (var man in Men)
                if (man.Home == passer.Home && man != passer && !man.Out && man.At.z * passer.Side > line + 0.15f)
                    m_Offside |= 1 << man.Index;
        }

        // The speed that sends a ball through a place in real air: tried, measured and corrected.
        public static Vector3 AimAt(Vector3 from, Vector3 to, float seconds, Vector3 spin, Vector3 push)
        {
            var speed = (to - from) / seconds + Vector3.up * (4.9f * seconds);
            for (var i = 0; i < 9; i++)
            {
                var ball = BallFlight.At(from, speed, spin);
                ball.Push = push;
                // Coarse on purpose: a few of these at once must not cost a frame.
                for (var left = seconds; left > 1e-5f; left -= BallFlight.Step * 2f)
                    ball.Advance(Mathf.Min(left, BallFlight.Step * 2f));
                speed += (to - ball.Position) / seconds * 0.85f;
            }
            return speed;
        }

        // ---- In the air ----

        // Up for it, when it's going to be there: forehead if you face where it should go, over your head if not.
        bool Rise(Man man)
        {
            if (Holder != null || man.Motion.Doing != null || !man.Able || Ball.Velocity.sqrMagnitude < 4f || man.Touch > 0f)
                return false;
            Vector3 Then(float t) => Ball.Position + Ball.Velocity * t + Vector3.down * (4.9f * t * t);
            var goal = GoalFor(man) - man.At;
            var back = Vector3.Dot(Ahead(man.Motion.Heading), goal.normalized) < -0.1f && goal.magnitude < 14f;
            var need = back ? 0.42f : 0.30f;
            var there = Then(need);
            if (there.y < 1.55f || there.y > 2.6f || Far(there, man.At + man.Motion.Velocity * need) > 0.95f)
                return false;
            man.Kick = back ? Kick.Bicycle : Kick.Header;
            man.Motion.Start(back ? FootballMotion.Bicycle : FootballMotion.Header, -need);
            return true;
        }

        void InAir(Man man, Kick kick)
        {
            if (Holder != null || Far(Ball.Position, man.At) > 1.25f || Ball.Position.y is < 1.1f or > 2.9f || m_Charge > 5f)
                return;
            Touched(man);
            if (Now != Phase.Play)
                return;
            man.Touch = 0.6f;
            m_Passer = man;
            m_For = null;
            var goal = GoalFor(man);
            var far = Far(goal, man.At);
            var attack = far < 15f;
            Vector3 to;
            if (attack)
            {
                to = man == You ? Aim(man, m_LastControls) : Corner(man) + new Vector3(Spread() * 0.7f, 0f, 0f);
                m_Shooter = man;
                Shots[man.Home ? 0 : 1]++;
            }
            else
            {
                // Out of danger, or to somebody.
                var mate = Mate(man, goal - man.At);
                to = mate != null ? mate.At + Vector3.up * 0.4f : man.At + Vector3.forward * (man.Side * 14f);
            }
            var speed = kick == Kick.Bicycle ? 22f : 14.5f;
            Ball.Spin = Vector3.zero;
            Ball.Velocity = AimAt(Ball.Position, to, Mathf.Max(0.25f, Vector3.Distance(Ball.Position, to) / speed), Vector3.zero, Vector3.zero);
            Fill(man, kick == Kick.Bicycle ? 0.35f : 0.12f);
            Tell(kick == Kick.Bicycle ? Event.Strike : Event.Header, Ball.Position);
            Flags(man);
        }

        // ---- Tackles and fouls ----

        void Tackle(Man man, bool slide)
        {
            if (man.Rest > 0f || man.Motion.Doing != null || !man.Able)
                return;
            man.Rest = slide ? 1.7f : 0.9f;
            man.Motion.Start(slide ? FootballMotion.Slide : FootballMotion.Tackle, slide ? -0.30f : -0.18f);
            man.Pressing = true;
            Tell(slide ? Event.Slide : Event.Skill, man.At, slide ? 1f : 0.3f);
        }

        // Called while a tackle is on. The ball first is a tackle; the player first is a foul.
        void Challenge(Man man)
        {
            var doing = man.Motion.Doing;
            var slide = doing == FootballMotion.Slide;
            if (!slide && doing != FootballMotion.Tackle)
            {
                man.Pressing = false;
                return;
            }
            if (man.Motion.DoingTime < -0.04f)
                return;
            if (man.Motion.DoingTime > (slide ? 0.30f : 0.10f))
            {
                man.Pressing = false;
                return;
            }
            var reach = slide ? 1.25f : 1.0f;
            var toe = man.At + Ahead(man.Motion.Heading) * (slide ? 0.85f : 0.55f);
            if (Holder == null || Holder.Home == man.Home || InHands)
            {
                if (Holder == null && Far(toe, Ball.Position) < 0.8f && Ball.Position.y < 0.6f && Ball.Velocity.magnitude < 18f && m_Charge <= 5f)
                {
                    man.Pressing = false;
                    Take(man, false);
                }
                return;
            }
            var ball = Far(toe, Ball.Position);
            var body = Far(man.At, Holder.At);
            var behind = Vector3.Dot(Ahead(Holder.Motion.Heading), Flat(man.At - Holder.At).normalized) < -0.45f;
            if (Holder.Skilled && Mathf.Min(ball, body) < reach + 0.3f)
            {
                // Sold: past you, and it takes a moment to turn.
                man.Stun = 0.75f;
                man.Pressing = false;
                Fill(Holder, 0.18f);
                Tell(Event.Ooh, man.At, 0.5f);
                return;
            }
            if (behind && body < (slide ? 1.05f : 0.8f) && ball > 0.62f)
            {
                Foul(man, Holder, Holder.At, false);
                return;
            }
            if (ball > reach - 0.2f)
                return;
            var victim = Holder;
            man.Pressing = false;
            Holder = null;
            Touched(man);
            Tackles[man.Home ? 0 : 1]++;
            Fill(man, 0.2f);
            victim.Touch = 0.7f;
            victim.Stun = 0.35f;
            Tell(Event.Tackle, Ball.Position);
            if (slide)
            {
                Ball.Velocity = Ahead(man.Motion.Heading + Spread() * 25f) * 6.5f + Vector3.up * 1.6f;
                man.Touch = 0.5f;
            }
            else
                Take(man, false);
        }

        void Foul(Man by, Man on, Vector3 at, bool handball)
        {
            by.Pressing = false;
            by.Pulse = 0f;
            by.Fouls++;
            FoulsBy[by.Home ? 0 : 1]++;
            if (on != null)
            {
                on.Motion.Start(FootballMotion.Fouled);
                on.Stun = 1.4f;
            }
            Holder = null;
            Ball.Velocity *= 0.4f;
            Tell(handball ? Event.Handball : Event.Foul, at);
            Tell(Event.Whistle, at);
            if (by.Fouls % 2 == 0 && !by.Keeper)
            {
                by.Off = SinBin;
                Tell(Event.SinBin, at, by.Index);
            }
            var penalty = InBox(at, -by.Side);
            Tell(penalty ? Event.Penalty : Event.FreeKick, at);
            Begin(penalty ? Restart.Penalty : Restart.FreeKick, !by.Home, at, 1.7f);
        }
    }
}
