using UnityEngine;

namespace BombayBlues.Experiences
{
    // The Pulse in a match: how it fills, the six moves of the first version, and what happens when two meet.
    // A move pushes the ball or a body; it never places the ball or decides a result by itself (PulseRules).
    public sealed partial class FootballMatch
    {
        public enum Move_ { MonsoonDive, RedLocal, SideStreet, SpeedBreaker, Shutter, BigDrum }
        public static readonly string[] MoveNames = { "Monsoon Dive", "Red Local", "Side Street", "Speed Breaker", "Shutter", "Big Drum" };
        // The moment the gathered Pulse lets go, in the Gather movement.
        public const float Perfect = 1.18f;
        const float k_Late = 1.95f, k_Flight = 0.92f;
        // From the hips, turned to face goal: where the boot meets a ball in the Monsoon Dive.
        static readonly Vector3 k_Overhead = new(0.25f, 2.15f, 0.75f);

        public float Slow { get; private set; } = 1f;
        public Man Caster => m_Cast;
        public Move_ Casting_ { get; private set; }
        public bool Gathering { get; private set; }
        // 0 to 1 and past: how far to the perfect moment.
        public float Gathered => Gathering ? m_CastFor / Perfect : 0f;
        public float Performed { get; private set; }         // the last one, 0 to 1
        public float Charge => Mathf.Clamp01(m_Charge / 100f);
        public PulseRules.Nature Nature { get; private set; }
        public bool HomeCharge { get; private set; }
        public bool Struggling_ => m_Struggle;
        public float Balance { get; private set; }           // -1 held, +1 through
        public Man Guarding { get; private set; }
        public bool RedLocal;                                // which shot is yours

        Man m_Cast;
        float m_CastFor, m_Charge, m_StruggleFor, m_PumpNow, m_Travelled;
        bool m_Struggle, m_Up;
        readonly float[] m_KeeperStrength = { 1f, 1f };
        Vector3 m_ChargedFrom;

        void Fill(Man man, float by)
        {
            var before = man.Pulse;
            // Yours fills a little faster: there is one of you.
            man.Pulse = Mathf.Min(1f, man.Pulse + by * (man == You ? 1.3f : 0.5f));
            if (before < 1f && man.Pulse >= 1f && man == You)
                Tell(Event.PulseReady, man.At);
        }

        float Glow(Man man)
        {
            if (man == m_Cast)
                return Gathering ? Mathf.Lerp(0.25f, 1f, m_CastFor / Perfect) : 1f;
            if (m_Struggle && man == Guarding || man.Shine > 0.5f && man.Touch > 0f && man.Pulse < 0.05f && Now == Phase.Play)
                return 1f;
            if (Now == Phase.Goal && man == Scorer && m_Wait < 3.8f)
                return 0.5f;
            if (man.Dash > 0f)
                return 1f;
            // Wisps: you are ready.
            return man == You && man.Pulse >= 1f ? 0.14f : 0f;
        }

        void Cast(Man man, Vector2 move)
        {
            if (man.Pulse < 1f || m_Cast != null || m_Struggle || !man.Able || man.Kick != Kick.None || Now != Phase.Play || man.Keeper)
                return;
            if (Holder == man)
            {
                var goal = GoalFor(man);
                if (Far(goal, man.At) < 26f && Mathf.Abs(man.At.x) < 15f && Nearest(man, out _) > 0f && (man.Number < 4 || man == You) && move.sqrMagnitude < 0.9f + (man == You && Far(goal, man.At) < 20f ? 9f : 0f))
                {
                    (m_Cast, m_CastFor, Gathering, m_Up) = (man, 0f, true, false);
                    Casting_ = man == You ? RedLocal ? Move_.RedLocal : Move_.MonsoonDive : man.Number == 0 ? Move_.MonsoonDive : Move_.RedLocal;
                    man.Motion.Stop();
                    man.Motion.Start(FootballMotion.Gather);
                    man.Pulse = 0f;
                    Tell(Event.Gather, man.At);
                    return;
                }
                // Side Street: one long step aside, and gone.
                man.Pulse = 0f;
                Casting_ = Move_.SideStreet;
                var way = move.sqrMagnitude > 0.1f ? new Vector3(move.x, 0f, move.y).normalized : Quaternion.Euler(0f, man.At.x * man.Side > 0f ? -50f : 50f, 0f) * (Vector3.forward * man.Side);
                (man.Dash, man.DashWay, man.SkillFor) = (0.34f, way, 0.8f);
                man.Motion.Heading = Facing(way);
                foreach (var rival in Men)
                    if (rival.Home != man.Home && !rival.Keeper && Far(rival.At, man.At) < 2.8f)
                        rival.Stun = 0.9f;
                Tell(Event.Pulse, man.At, 0.6f);
                return;
            }
            // Speed Breaker: a ridge runs through the grass and pops the ball up.
            if (Holder == null || Holder.Home == man.Home || InHands || Far(Holder.At, man.At) > 6.5f)
                return;
            man.Pulse = 0f;
            Casting_ = Move_.SpeedBreaker;
            man.Shine = 1f;
            var victim = Holder;
            Holder = null;
            Touched(man);
            (victim.Stun, victim.Touch, man.Stun) = (1f, 1f, 0f);
            m_Passer = m_For = null;
            var to = man.At + Ahead(man.Motion.Heading) * 1.2f;
            Ball.Velocity = AimAt(Ball.Position, to + Vector3.up * 0.4f, 0.75f, Vector3.zero, Vector3.zero);
            Tackles[man.Home ? 0 : 1]++;
            Tell(Event.Pulse, man.At, 0.8f);
            Tell(Event.Tackle, victim.At);
        }

        // True while somebody is in the middle of a named shot. They move at their own time, everyone else at the slow one.
        bool Casting(float dt, in Controls c)
        {
            if (m_Cast == null)
                return false;
            var man = m_Cast;
            m_CastFor += dt;
            var goal = GoalFor(man);
            Move(man, dt, Vector3.zero, Facing(goal - man.At));
            if (Gathering)
            {
                var yours = man == You && !c.Auto;
                // Press again as the light closes, or let go of a held button.
                var now = yours ? (c.Pulse || c.PulseUp) && m_CastFor > 0.35f : m_CastFor >= Perfect + 0.08f;
                if (!now && m_CastFor < k_Late)
                    return true;
                Performed = yours ? Mathf.Clamp01(1f - Mathf.Abs(m_CastFor - Perfect) / 0.55f) : Mathf.Lerp(0.35f, 0.85f, SkillOf(man));
                Gathering = false;
                Tell(Event.Release, man.At, 0.4f + 0.6f * Performed);
                man.Motion.Stop();
                var dive = Casting_ == Move_.MonsoonDive;
                man.Motion.Start(dive ? FootballMotion.Monsoon : FootballMotion.Strike);
                m_CastFor = dive ? -1f : -0.5f;
                if (dive)
                {
                    // Up goes the ball; its own weight brings it to the boot.
                    Holder = null;
                    Ball.Velocity = AimAt(Ball.Position, man.At + Quaternion.Euler(0f, Facing(goal - man.At), 0f) * k_Overhead, 1f, Vector3.zero, Vector3.zero);
                    m_Up = true;
                }
                return true;
            }
            if (m_Up)
            {
                // Everyone else is slow, but the ball belongs to this move.
                Ball.Advance(Mathf.Max(0f, dt - dt * Slow));
                Ball.Spin = new Vector3(9f, 0f, 0f);
            }
            if (m_CastFor < 0f)
                return true;
            Strike_(man);
            return false;
        }

        void Strike_(Man man)
        {
            var goal = man == You ? Aim(man, m_LastControls) : Corner(man);
            goal.y = Mathf.Clamp(goal.y, 0.6f, 1.75f);
            if (goal.y < 1f && man == You)
                goal.y = 1.35f;
            Holder = null;
            m_Up = false;
            m_Cast = null;
            var from = Ball.Position;
            var far = Vector3.Distance(from, goal);
            if (Casting_ == Move_.MonsoonDive)
            {
                // Climbs, then heavy top spin and the Pulse drag it down under the bar.
                Nature = PulseRules.Nature.Tide;
                var time = k_Flight * Mathf.Lerp(0.75f, 1.15f, Mathf.InverseLerp(10f, 26f, far));
                Ball.Push = Vector3.down * 9f;
                Ball.Spin = new Vector3(34f * man.Side, Mathf.Sign(goal.x) * 26f * man.Side, 0f);
                Ball.Velocity = AimAt(from, goal, time, Ball.Spin, Ball.Push);
            }
            else
            {
                Nature = PulseRules.Nature.Ember;
                Ball.Spin = Vector3.zero;
                Ball.Push = Vector3.zero;
                Ball.Velocity = AimAt(from, goal, far / 37f, Vector3.zero, Vector3.zero);
            }
            m_Charge = 100f * PulseRules.Performed(Performed);
            HomeCharge = man.Home;
            m_ChargedFrom = from;
            m_Travelled = 0f;
            Last = m_Shooter = m_Passer = man;
            man.Touch = 0.8f;
            man.Kick = Kick.None;
            m_For = null;
            Shots[man.Home ? 0 : 1]++;
            Tell(Event.Pulse, from);
            Flags(man);
        }

        // A charged ball loses its light with distance, and meets whoever has light to spare.
        void Meetings()
        {
            if (m_Charge <= 0f)
                return;
            var far = Vector3.Distance(Ball.Position, m_ChargedFrom);
            m_Charge = PulseRules.AfterDistance(m_Charge, far - m_Travelled);
            m_Travelled = far;
            if (Ball.Velocity.magnitude < 9f)
            {
                m_Charge = 0f;
                Ball.Push = Vector3.zero;
                return;
            }
            // Shutter: a defender in the way drops a wall of light.
            foreach (var man in Men)
            {
                if (man.Home == HomeCharge || man.Keeper || !man.Able || man.Pulse < 0.55f || man == You && man.Pulse < 1f || Ball.Position.y > 2.6f)
                    continue;
                if (Far(man.At, Ball.Position) > 1.7f || Vector3.Dot(Flat(man.At - Ball.Position), Ball.Velocity) < 0f)
                    continue;
                Meeting(man, false);
                return;
            }
        }

        void Meeting(Man man, bool keeper)
        {
            var team = man.Home ? 0 : 1;
            var strength = keeper ? Mathf.Lerp(74f, 112f, SkillOf(man)) * m_KeeperStrength[team] * (man.Pulse >= 0.5f ? 1.15f : 1f) : 48f * Mathf.Lerp(0.7f, 1f, man.Pulse);
            Casting_ = keeper ? Move_.BigDrum : Move_.Shutter;
            // A keeper's strength wears down with each one, and comes back slowly.
            if (keeper)
                m_KeeperStrength[team] = Mathf.Max(0.55f, m_KeeperStrength[team] - 0.15f);
            man.Pulse = 0f;
            man.Shine = 1f;
            man.Touch = 0.9f;
            Guarding = man;
            var result = PulseRules.Meet(m_Charge, Nature, strength, keeper ? PulseRules.Nature.Ember : PulseRules.Nature.Tide);
            Tell(Event.Meet, Ball.Position);
            if (result.Meeting == PulseRules.Meeting.Struggle)
            {
                (m_Struggle, m_StruggleFor, Balance, m_PumpNow) = (true, 0f, 0f, 0f);
                Tell(Event.Struggle, Ball.Position);
                return;
            }
            Settle(man, result, keeper);
        }

        void Settle(Man man, PulseRules.Result result, bool keeper)
        {
            switch (result.Meeting)
            {
                case PulseRules.Meeting.Through:
                    m_Charge = result.Charge;
                    Ball.Velocity *= Mathf.Max(0.5f, result.Speed);
                    m_ChargedFrom = Ball.Position;
                    m_Travelled = 0f;
                    break;
                case PulseRules.Meeting.Loose:
                    m_Charge = 0f;
                    Ball.Push = Vector3.zero;
                    Touched(man);
                    m_Passer = man;
                    Ball.Velocity = new Vector3(Spread() * 5f + Mathf.Sign(Ball.Position.x) * 3f, 5f, -Ball.Velocity.z * 0.22f);
                    Saves[man.Home ? 0 : 1] += keeper ? 1 : 0;
                    Tell(Event.Parry, Ball.Position);
                    Tell(Event.Ooh, Ball.Position);
                    break;
                default:
                    m_Charge = 0f;
                    Ball.Push = Vector3.zero;
                    Saves[man.Home ? 0 : 1] += keeper ? 1 : 0;
                    Take(man, keeper);
                    Tell(Event.Catch, Ball.Position);
                    break;
            }
        }

        // Ball and guard hold, light pouring off both, until one gives: up to a second and a half.
        void Struggling(float dt, in Controls c)
        {
            m_StruggleFor += dt;
            m_PumpNow = Mathf.Max(0f, m_PumpNow - dt * 3f);
            if (c.Pump)
                m_PumpNow = Mathf.Min(1f, m_PumpNow + 0.42f);
            // You push for your side, whichever that is.
            var mine = c.Auto ? 0.55f : m_PumpNow;
            var theirs = Mathf.Lerp(0.35f, 0.75f, Skill);
            Balance = HomeCharge ? PulseRules.Struggle(Balance, mine, theirs, dt * 1.6f) : PulseRules.Struggle(Balance, theirs, mine, dt * 1.6f);
            foreach (var man in Men)
                if (!man.Out)
                    Move(man, dt * (man == Guarding ? 0.02f : Slow), Vector3.zero);
            if (m_StruggleFor < 1.5f && Mathf.Abs(Balance) < 1f)
                return;
            m_Struggle = false;
            Settle(Guarding, Balance > 0f
                ? new PulseRules.Result { Meeting = PulseRules.Meeting.Through, Charge = m_Charge * 0.45f, Speed = 0.7f }
                : new PulseRules.Result { Meeting = PulseRules.Meeting.Loose, Speed = 0.4f }, Guarding.Keeper);
        }
    }
}
