using System.Collections.Generic;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // What the players decide: who goes for the ball, who marks whom, when to pass, dribble, shoot or tackle, how the
    // keepers guard, and how your own hands steer yours. Nobody knows anything a player on the grass couldn't see.
    public sealed partial class FootballMatch
    {
        static readonly Vector2[] k_Places = { new(-4.5f, 3f), new(5f, 4f), new(-8.5f, -7f), new(8.5f, -7f), new(-4.2f, -17f), new(4.2f, -17f), new(0f, -29f) };
        const float k_Ahead = 0.12f;

        readonly Vector3[] m_Path = new Vector3[20];         // where a free ball will be, every k_Ahead seconds
        readonly float[] m_Reach = new float[14];            // when each could be on it
        readonly Man[] m_Chaser = new Man[2];
        float m_ReadIn, m_Called;

        float Top(Man man) => man.Home ? 6.7f : Mathf.Lerp(5.9f, 7.4f, Skill);

        // ---- What everybody sees ----

        void Read(float dt)
        {
            m_Called = Mathf.Max(0f, m_Called - dt);
            m_ReadIn -= dt;
            if (m_ReadIn > 0f)
                return;
            m_ReadIn = 0.1f;
            m_Chaser[0] = m_Chaser[1] = null;
            if (Holder != null)
                return;
            var ball = Ball;
            for (var i = 0; i < m_Path.Length; i++)
            {
                m_Path[i] = ball.Position;
                for (var step = 0; step < 6; step++)
                    ball.Advance(k_Ahead / 6f);
                if (Mathf.Abs(ball.Position.x) > HalfWide + 0.4f)
                    ball.Velocity.x = -Mathf.Sign(ball.Position.x) * Mathf.Abs(ball.Velocity.x) * 0.6f;
            }
            float home = 99f, away = 99f;
            foreach (var man in Men)
            {
                var when = 3.2f + Far(man.At, m_Path[^1]) / Top(man);
                for (var i = 0; i < m_Path.Length; i++)
                    if (m_Path[i].y < 1.4f && Far(man.At, m_Path[i]) < Top(man) * i * k_Ahead * 0.9f + 0.5f)
                    {
                        when = i * k_Ahead;
                        break;
                    }
                m_Reach[man.Index] = when;
                if (!man.Able || man.Keeper || man == You)
                    continue;
                if (man == m_For)
                    when -= 0.5f;
                if (man.Home && when < home)
                    (home, m_Chaser[0]) = (when, man);
                if (!man.Home && when < away)
                    (away, m_Chaser[1]) = (when, man);
            }
            // Yours if you are well ahead of your team-mates to it.
            if (m_For == You || m_Reach[Yours] < home - 0.45f)
                m_Chaser[0] = null;
        }

        // Where this one could first meet the ball.
        Vector3 Meet(Man man) => m_Path[Mathf.Clamp(Mathf.CeilToInt(m_Reach[man.Index] / k_Ahead), 0, m_Path.Length - 1)];

        float Nearest(Man man, out Man who)
        {
            who = null;
            var least = 99f;
            foreach (var other in Men)
                if (other.Home != man.Home && !other.Out && Far(other.At, man.At) < least)
                    (who, least) = (other, Far(other.At, man.At));
            return least;
        }

        // How far the nearest rival is from the line between two places.
        float Open(Vector3 from, Vector3 to, bool home, bool keepers = true)
        {
            var way = Flat(to - from);
            var far = Mathf.Max(way.magnitude, 0.01f);
            var least = 9f;
            foreach (var man in Men)
            {
                if (man.Home == home || man.Out || !keepers && man.Keeper)
                    continue;
                var along = Vector3.Dot(Flat(man.At - from), way / far);
                if (along < 0.3f || along > far + 0.5f)
                    continue;
                // The longer the ball takes to get there, the more ground they can make.
                least = Mathf.Min(least, Far(man.At, from + way * (along / far)) - along * 0.05f);
            }
            return least;
        }

        Vector3 Home(Man man, Vector3 ball, bool attack)
        {
            var place = k_Places[man.Number];
            var deep = place.y + ball.z * man.Side * 0.55f + (attack ? 6.5f : -1.5f);
            return new Vector3(place.x + ball.x * 0.3f, 0f, Mathf.Clamp(deep, -26f, 24f) * man.Side);
        }

        // ---- You ----

        void Buffer(in Controls c, float dt)
        {
            m_LastControls = c;
            m_BufferedFor -= dt;
            if (m_Holding)
                m_ShotHeld += dt;
            if (!c.ShotDown)
                return;
            if (Holder == You || Now == Phase.Restart && Taker == You)
                (m_Holding, m_ShotHeld) = (true, 0f);
            else
                (m_Buffered, m_BufferedFor) = (You, 1.3f);
        }

        Vector3 Way(in Controls c)
        {
            var look = Flat(c.Spot - You.At);
            if (c.Spot != default && look.magnitude > 2.5f)
                return look.normalized;
            return c.Move.sqrMagnitude > 0.06f ? new Vector3(c.Move.x, 0f, c.Move.y).normalized : Ahead(You.Motion.Heading);
        }

        // Where in the goal: where you look, or the way you push the stick. How high is how long you held it.
        Vector3 Aim(Man man, in Controls c)
        {
            var end = man.Side * HalfLong;
            var power = ShotPower;
            var high = power > 0.93f ? 2.6f : Mathf.Lerp(0.35f, 1.8f, power);
            if (c.Look.z * man.Side > 0.2f)
            {
                var across = c.Eye.x + c.Look.x / c.Look.z * (end - c.Eye.z);
                if (Mathf.Abs(across) < 7f)
                    return new Vector3(Mathf.Clamp(across, -2.1f, 2.1f), high, end);
            }
            if (Mathf.Abs(c.Move.x) > 0.25f)
                return new Vector3(Mathf.Sign(c.Move.x) * Mathf.Lerp(1.2f, 2.1f, Mathf.Abs(c.Move.x)), high, end);
            var corner = Corner(man);
            return new Vector3(corner.x, high, end);
        }

        // The team-mate this would go to: shown to you before you pass.
        public Man PassTo { get; private set; }

        void Steer(in Controls c, float dt)
        {
            var man = You;
            var still = Now == Phase.Restart;
            if (man.Out)
                return;
            var mine = Holder == man || still;
            PassTo = mine ? Mate(man, Way(c)) : null;
            if (!still)
            {
                if (man.Pressing)
                    Challenge(man);
                if (Now != Phase.Play)
                    return;
                if (m_Buffered == man && m_BufferedFor > 0f && Rise(man))
                    m_Buffered = null;
            }
            if (mine && man.Kick == Kick.None && man.Stun <= 0f)
            {
                if (c.Pass && PassTo != null)
                    Swing(man, Kick.Pass, Lead(man, PassTo), 0f);
                else if (c.Pass)
                    Swing(man, Kick.Pass, man.At + Way(c) * 9f, 0f);
                else if (c.Through)
                    Swing(man, Kick.Through, PassTo != null ? Into(PassTo) : man.At + Way(c) * 18f, 0f);
                else if (m_Holding && (c.ShotUp || m_ShotHeld > 1.1f))
                {
                    var target = Aim(man, c);
                    var power = ShotPower;
                    m_Holding = false;
                    // Far from goal, a shot button is a clearance: it still goes where it's aimed.
                    Swing(man, Kick.Shot, target, power);
                }
                if (man.Kick is Kick.Pass or Kick.Through)
                    m_For = PassTo;
            }
            if (still)
            {
                man.Motion.Heading = Mathf.LerpAngle(man.Motion.Heading, Facing(Way(c)), 1f - Mathf.Exp(-6f * dt));
                return;
            }
            if (!mine)
            {
                m_Holding = false;
                if (c.Pass && Holder != null && Holder.Home == man.Home)
                    m_Called = 1.6f;
                if (c.Skill)
                    Tackle(man, c.Sprint);
            }
            else if (c.Skill)
                Trick(man, c.Move);
            if (c.Pulse)
                Cast(man, c.Move);

            var move = new Vector3(c.Move.x, 0f, c.Move.y);
            move = Vector3.ClampMagnitude(move, 1f);
            if (Holder == null && move.sqrMagnitude > 0.1f && m_Reach[Yours] < 1.6f)
            {
                // Running at a loose ball, a little help to run at where it will be.
                var to = Flat(Meet(man) - man.At);
                if (to.magnitude < 7f && Vector3.Angle(to, move) < 60f)
                    move = Vector3.Slerp(move, to.normalized * move.magnitude, 0.55f);
            }
            var rival = Holder != null && Holder.Home != man.Home && Far(Holder.At, man.At) < 4f;
            Move(man, dt, move * (c.Sprint ? mine ? 7f : 7.8f : 5.3f), rival && !c.Sprint ? Facing(Holder.At - man.At) : null, rival && !c.Sprint ? 0.8f : 0f);
        }

        // Steered for you: one press does what fits.
        void Taps(in Controls c)
        {
            if (Holder == You && You.Kick == Kick.None)
            {
                if (c.Pass || c.ShotUp)
                {
                    var goal = GoalFor(You);
                    if (Far(goal, You.At) < 17f && (c.Look == default || Vector3.Angle(Flat(c.Look), goal - You.At) < 25f))
                        Swing(You, Kick.Shot, Aim(You, c), 0.6f);
                    else if (Mate(You, Way(c)) is { } mate)
                    {
                        Swing(You, Kick.Pass, Lead(You, mate), 0f);
                        m_For = mate;
                    }
                }
                if (c.Skill)
                    Trick(You, Vector2.zero);
            }
            else if ((c.Pass || c.Skill || c.ShotUp) && Holder != null && Holder.Home != You.Home)
                Tackle(You, false);
            if (c.Pulse)
                Cast(You, c.Move);
        }

        // Over the ball one way and off the other, or a whole turn round it.
        void Trick(Man man, Vector2 move)
        {
            if (man.Rest > 0f || man.Motion.Doing != null)
                return;
            var turn = Mathf.Abs(move.x) < 0.3f && Nearest(man, out _) < 1.7f;
            man.Motion.Start(turn ? FootballMotion.Roulette : FootballMotion.StepOver);
            man.SkillFor = turn ? 0.8f : 0.6f;
            man.Rest = 1.5f;
            Tell(Event.Skill, man.At);
        }

        // ---- Passing ----

        Man Mate(Man man, Vector3 way)
        {
            Man best = null;
            var least = 3.2f;
            foreach (var other in Men)
            {
                if (other.Home != man.Home || other == man || other.Out || other.Keeper && way.z * man.Side > -0.5f)
                    continue;
                var to = Flat(other.At - man.At);
                var cost = Vector3.Angle(to, way) / 22f + Mathf.Abs(to.magnitude - 11f) / 26f;
                if (cost < least)
                    (best, least) = (other, cost);
            }
            return best;
        }

        // Where they will be when it arrives.
        Vector3 Lead(Man from, Man to)
        {
            var at = to.At;
            for (var i = 0; i < 3; i++)
                at = to.At + to.Motion.Velocity * (Far(at, from.At) / 10.5f + 0.17f) * 0.85f;
            return In(at);
        }

        static Vector3 In(Vector3 at) => new(Mathf.Clamp(at.x, -HalfWide + 0.8f, HalfWide - 0.8f), at.y, Mathf.Clamp(at.z, -HalfLong + 1.5f, HalfLong - 1.5f));

        // Over the top, into the grass ahead of them.
        static Vector3 Into(Man to) => In(to.At + to.Motion.Velocity * 0.7f + Vector3.forward * (to.Side * 5f)) + Vector3.up * 0.3f;

        // The corner the keeper has left more of.
        Vector3 Corner(Man man)
        {
            var keeper = Men[man.Home ? 13 : 6];
            var side = keeper.At.x + Spread() * 0.5f > 0f ? -1f : 1f;
            return new Vector3(side * Mathf.Lerp(1.4f, 2.1f, Chance()), Mathf.Lerp(0.3f, 1.7f, Chance()), man.Side * HalfLong);
        }

        // The best pass on, if any is good enough.
        bool Choose(Man man, bool must)
        {
            Man best = null;
            var most = must ? -99f : 2.1f;
            foreach (var mate in Men)
            {
                if (mate.Home != man.Home || mate == man || !mate.Able || mate.Keeper)
                    continue;
                var far = Far(mate.At, man.At);
                if (far < 3.5f || far > 30f)
                    continue;
                var score = Mathf.Min(2.4f, Open(man.At, mate.At, man.Home)) + Mathf.Min(4f, Nearest(mate, out _)) * 0.35f
                    + (mate.At.z - man.At.z) * man.Side * 0.06f - Mathf.Abs(far - 11f) * 0.04f;
                if (mate == You)
                    score += m_Called > 0f ? 2.5f : 0.7f;
                if (score > most)
                    (best, most) = (mate, score);
            }
            if (best == null)
                return false;
            var ahead = (best.At.z - man.At.z) * man.Side;
            var over = Open(man.At, best.At, man.Home) < 1f || ahead > 9f && Nearest(best, out _) > 3f;
            Swing(man, over ? Kick.Through : Kick.Pass, over ? Into(best) : Lead(man, best), 0f);
            m_For = best;
            m_Called = 0f;
            return true;
        }

        // ---- Everybody else ----

        void Mind(Man man, float dt)
        {
            if (man.Keeper)
            {
                Guard(man, dt);
                return;
            }
            if (man.Pressing)
                Challenge(man);
            if (Now != Phase.Play)
                return;
            if (man.Stun > 0f || man.Kick != Kick.None)
            {
                Move(man, dt, man.Motion.Velocity);
                return;
            }
            man.Think -= dt;
            if (Holder == man)
            {
                Drive(man, dt);
                return;
            }
            var goal = GoalFor(man);
            if (Holder == null && (InBox(man.At, man.Side) || InBox(man.At, -man.Side) || man == m_For) && Rise(man))
                return;
            if (man.Think <= 0f)
            {
                man.Think = 0.12f + Chance() * 0.08f;
                Decide(man);
            }
            var way = Flat(man.Wants - man.At);
            var far = way.magnitude;
            var most = man.Hurry ? Top(man) : 4.6f;
            var close = Holder != null && Holder.Home != man.Home && Far(Holder.At, man.At) < 4f;
            Move(man, dt, far < 0.35f ? Vector3.zero : way / far * Mathf.Min(most, far * 2.2f), far < 1f || close ? Facing(Ball.Position - man.At) : null, close ? 0.8f : 0f);
        }

        void Decide(Man man)
        {
            var team = man.Home ? 0 : 1;
            if (Holder == null)
            {
                man.Hurry = m_Chaser[team] == man || m_For == man;
                man.Wants = man.Hurry ? Meet(man) : Home(man, Ball.Position, m_Passer != null && m_Passer.Home == man.Home);
                return;
            }
            if (Holder.Home == man.Home)
            {
                Support(man);
                return;
            }
            // Theirs. The two best placed go to it, one on the ball and one behind; the rest find somebody.
            Man press = null, cover = null;
            float one = 99f, two = 99f;
            var own = -GoalFor(man);
            foreach (var mate in Men)
            {
                if (mate.Home != man.Home || mate.Keeper || !mate.Able || mate == You)
                    continue;
                // Being the wrong side of the ball costs time.
                var cost = Far(mate.At, Holder.At) + Mathf.Max(0f, (mate.At.z - Holder.At.z) * man.Side) * 0.9f + (mate.Number < 2 ? 2.5f : 0f);
                if (cost < one)
                    (cover, two, press, one) = (press, one, mate, cost);
                else if (cost < two)
                    (cover, two) = (mate, cost);
            }
            var toOwn = Flat(own - Holder.At).normalized;
            man.Hurry = true;
            if (man == press)
            {
                var near = Far(man.At, Holder.At);
                man.Wants = Holder.At + Holder.Motion.Velocity * 0.25f + toOwn * (near < 2.4f ? 0.85f : 1.3f);
                var ball = Far(man.At, Ball.Position);
                var behind = Vector3.Dot(Ahead(Holder.Motion.Heading), Flat(man.At - Holder.At).normalized) < -0.35f;
                var eager = Mathf.Lerp(0.05f, 0.20f, SkillOf(man)) * (behind ? 0.45f : 1f);
                if (InBox(Holder.At, -man.Side))
                    eager *= 0.7f;
                if (InHands)
                    man.Wants = Home(man, Ball.Position, false);
                else if (ball < 1.35f && Chance() < eager)
                    Tackle(man, false);
                else if (ball is > 1.4f and < 2.3f && man.Motion.Velocity.magnitude > 5f && Chance() < eager * 0.35f)
                    Tackle(man, true);
                if (man.Pulse >= 1f && near < 6f && Chance() < 0.10f + 0.10f * SkillOf(man))
                    Cast(man, Vector2.zero);
                return;
            }
            if (man == cover)
            {
                man.Wants = Holder.At + toOwn * 4.5f;
                return;
            }
            // Goal side of the nearest one nobody nearer has.
            var place = Home(man, Ball.Position, false);
            man.Hurry = false;
            if (man.Number >= 2)
            {
                Man mark = null;
                var least = 9f;
                foreach (var rival in Men)
                {
                    if (rival.Home == man.Home || rival == Holder || rival.Keeper || rival.Out || Seconds - rival.Marked < 0.25f && m_MarkedBy[rival.Index] != man)
                        continue;
                    var far = Far(rival.At, place) * 0.6f + Far(rival.At, man.At) * 0.4f;
                    if (far < least)
                        (mark, least) = (rival, far);
                }
                if (mark != null)
                {
                    mark.Marked = Seconds;
                    m_MarkedBy[mark.Index] = man;
                    man.Hurry = true;
                    man.Wants = mark.At + Flat(own - mark.At).normalized * 1.5f + Flat(Ball.Position - mark.At).normalized * 0.8f;
                    return;
                }
            }
            man.Wants = place;
        }

        readonly Man[] m_MarkedBy = new Man[14];

        // Ours: find grass nobody is on, with a clear line to the ball.
        void Support(Man man)
        {
            var place = Home(man, Ball.Position, true);
            if (man.Number < 2)
                place.z = man.Side * Mathf.Min(Mathf.Max(place.z * man.Side, Ball.Position.z * man.Side + 6f), HalfLong - 5.5f);
            var best = place;
            var most = float.MinValue;
            var turn = man.Index * 47f + Mathf.Floor(Seconds * 0.7f) * 63f;
            for (var i = 0; i < 6; i++)
            {
                var spot = In(i == 0 ? man.Wants : i == 1 ? place : place + Quaternion.Euler(0f, turn + i * 90f, 0f) * Vector3.forward * 4.5f);
                if (Offsides && spot.z * man.Side > LastLine(man))
                    spot.z = man.Side * LastLine(man);
                var room = 9f;
                foreach (var other in Men)
                    if (other != man && !other.Out)
                        room = Mathf.Min(room, Far(other.At + other.Motion.Velocity * 0.4f, spot) * (other.Home == man.Home ? 0.7f : 1f));
                var score = Mathf.Min(room, 5f) + Mathf.Min(2f, Open(Ball.Position, spot, man.Home)) * 1.3f - Far(spot, place) * 0.35f - (i == 0 ? 0f : 0.5f);
                if (score > most)
                    (best, most) = (spot, score);
            }
            man.Wants = best;
            man.Hurry = Far(best, man.At) > 4f || man.Number < 2 && Ball.Position.z * man.Side > 0f;
        }

        float LastLine(Man man)
        {
            var line = 0f;
            foreach (var rival in Men)
                if (rival.Home != man.Home && !rival.Keeper && !rival.Out)
                    line = Mathf.Max(line, rival.At.z * man.Side);
            return Mathf.Max(line - 0.3f, Ball.Position.z * man.Side);
        }

        // With the ball.
        void Drive(Man man, float dt)
        {
            var goal = GoalFor(man);
            var far = Far(goal, man.At);
            var near = Nearest(man, out var rival);
            var skill = SkillOf(man);
            var held = Seconds - man.Marked;
            if (man.Think <= 0f && man.Motion.Doing == null)
            {
                man.Think = Mathf.Lerp(0.26f, 0.12f, skill);
                var angle = Mathf.Abs(man.At.x) < 2.5f + (HalfLong - Mathf.Abs(man.At.z)) * 0.9f;
                var clear = Open(man.At, goal, man.Home, false);
                if (man.Pulse >= 1f && far < 23f && far > 7f && man.Number < 4 && Chance() < 0.35f)
                {
                    Cast(man, Vector2.zero);
                    return;
                }
                if (angle && (far < 7.5f || far < 17f && clear > 0.7f && Chance() < Mathf.Lerp(0.16f, 0.42f, skill) * Mathf.InverseLerp(19f, 9f, far) + (near < 1.5f ? 0.15f : 0f)))
                {
                    Swing(man, Kick.Shot, Corner(man), Mathf.Lerp(0.35f, 0.8f, Chance()));
                    return;
                }
                var called = man.Home && m_Called > 0f;
                if ((near < 2.3f || called || held > 2.6f || Chance() < 0.10f) && held > 0.35f && Choose(man, held > 5f))
                    return;
                if (rival != null && near < 2.1f && Vector3.Dot(Flat(rival.At - man.At).normalized, Ahead(man.Motion.Heading)) > 0.4f && Chance() < Mathf.Lerp(0.12f, 0.4f, skill))
                {
                    if (man.Pulse >= 1f && Chance() < 0.3f)
                        Cast(man, new Vector2(man.At.x > 0f ? -1f : 1f, 0f));
                    else
                        Trick(man, new Vector2(Chance() < 0.6f ? 1f : 0f, 0f));
                }
            }
            if (m_Cast != null || man.Kick != Kick.None)
                return;
            // Towards goal, round whoever is in the way.
            var way = Flat(goal - man.At).normalized;
            foreach (var other in Men)
            {
                if (other.Home == man.Home || other.Out || other.Keeper)
                    continue;
                var from = Flat(man.At - other.At);
                var gap = from.magnitude;
                if (gap > 5f || gap < 0.01f)
                    continue;
                var across = Vector3.Cross(Vector3.up, way);
                var side = Mathf.Sign(Vector3.Dot(from, across) + (man.At.x * man.Side > 0f ? -0.2f : 0.2f));
                way += (across * side * 0.9f + from / gap * 0.35f) * Mathf.InverseLerp(5f, 1.2f, gap);
            }
            if (Mathf.Abs(man.At.x) > HalfWide - 2.5f)
                way.x -= Mathf.Sign(man.At.x) * 0.8f;
            Move(man, dt, way.normalized * (Top(man) * (man.SkillFor > 0f ? 0.6f : 0.86f)));
        }

        // ---- Keepers ----

        // A shot is on its way and the keeper is dealing with it.
        bool Guards(Man man) => man.Diving || Ball.Velocity.z * -man.Side > 6f && Ball.Position.z * -man.Side > 6f && m_Passer != null && m_Passer.Home != man.Home;

        KeeperMind.Save m_Save;

        void Guard(Man man, float dt)
        {
            var end = -man.Side;
            var home = man.Mind.Place(Ball.Position);
            if (Holder == man)
            {
                // Up with it, a look round, and away. Four seconds at most.
                man.Think -= dt;
                Move(man, dt, m_Hands ? Vector3.forward * (man.Side * 1.6f) : Vector3.zero, man.Side > 0f ? 0f : 180f);
                if (man.Kick == Kick.None && Seconds - man.Marked > (m_Hands ? 1.5f : 0.4f))
                    Choose(man, true);
                return;
            }
            if (man.Diving)
            {
                Reach(man, dt);
                return;
            }
            if (Holder == null)
            {
                var guess = Ball;
                var save = man.Mind.Read(guess, man.At, dt);
                if (Guards(man) && save != KeeperMind.Save.None)
                {
                    m_Save = save;
                    var dive = save is KeeperMind.Save.DiveLeft or KeeperMind.Save.DiveRight || save == KeeperMind.Save.Beaten;
                    if (dive)
                    {
                        var left = (man.Mind.Meet.x - man.At.x) * end > 0f;
                        man.Motion.Start(left ? FootballMotion.DiveLeft : FootballMotion.DiveRight, -Mathf.Clamp(man.Mind.In, 0.16f, 0.5f));
                    }
                    man.Diving = true;
                    Reach(man, dt);
                    return;
                }
                // A loose ball in the box that is theirs to come for.
                if (InBox(Ball.Position, end) && Ball.Velocity.magnitude < 9f && Now == Phase.Play && m_Charge <= 5f)
                {
                    var rivals = 99f;
                    foreach (var other in Men)
                        if (other.Home != man.Home && !other.Out)
                            rivals = Mathf.Min(rivals, Far(other.At, Ball.Position));
                    var mine = Far(man.At, Ball.Position);
                    if (mine < rivals)
                    {
                        Move(man, dt, Flat(Ball.Position - man.At).normalized * 6f, null, 0.4f);
                        if (mine < 0.95f && Ball.Position.y < 2f && man.Touch <= 0f)
                        {
                            // A team-mate's pass goes to the feet, by the rule.
                            var back = m_Passer != null && m_Passer.Home == man.Home && !m_Passer.Keeper;
                            Take(man, !back);
                            if (Holder == man)
                                Tell(Event.Catch, Ball.Position, 0.5f);
                        }
                        return;
                    }
                }
            }
            // One against one: out to make the goal small, and to take it off their feet.
            if (Holder != null && Holder.Home != man.Home && Far(Holder.At, man.At) < 1.5f && man.Able && man.Touch <= 0f && !Holder.Skilled && Chance() < dt * 2.2f)
            {
                var from = Holder;
                Holder = null;
                from.Touch = 0.8f;
                Take(man, true);
                Saves[man.Home ? 0 : 1]++;
                Tell(Event.Catch, Ball.Position);
                return;
            }
            var way = home - man.At;
            way.y = 0f;
            Move(man, dt, Vector3.ClampMagnitude(way * 3f, 5f), Facing(Ball.Position - man.At), Mathf.Abs(Ball.Position.z - end * HalfLong) < 26f ? 0.9f : 0.2f);
        }

        // Going for it: the body travels, and the hands have to be where the ball is.
        void Reach(Man man, float dt)
        {
            var mind = man.Mind;
            var end = -man.Side;
            var across = mind.Meet.x - man.At.x;
            var dive = man.Motion.Doing == FootballMotion.DiveLeft || man.Motion.Doing == FootballMotion.DiveRight;
            // Arms and body cover most of it; the legs must do the rest.
            var need = Mathf.Sign(across) * Mathf.Max(0f, Mathf.Abs(across) - (dive ? 1.35f : 0.1f));
            var speed = Mathf.Clamp(need * 7f, -mind.Spring, mind.Spring);
            if (Now == Phase.Play && man.Motion.DoingTime < 0.2f)
                man.Motion.Velocity = new Vector3(Mathf.MoveTowards(man.Motion.Velocity.x, speed, dt * 26f), 0f, 0f);
            Move(man, dt, new Vector3(speed, 0f, 0f), end > 0f ? 180f : 0f);
            var over = man.Motion.Doing == null && (Ball.Velocity.z * end < 3f || Ball.Position.z * end > man.At.z * end + 0.8f);
            if (over)
            {
                man.Diving = false;
                return;
            }
            if (Holder != null || Now != Phase.Play || man.Touch > 0f || Mathf.Abs(Ball.Position.z - man.At.z) > 0.55f)
                return;
            var off = (Ball.Position.x - man.At.x) * Mathf.Sign(across);
            var stretched = dive ? Mathf.Clamp01((man.Motion.DoingTime + 0.36f) / 0.3f) : 0f;
            // From behind the shoulder to the fingertips; low or high is a shorter reach than waist height.
            var reach = Mathf.Lerp(0.62f, 1.95f - Mathf.Abs(Ball.Position.y - 1f) * 0.35f, stretched);
            if (off < -0.55f || off > reach || Ball.Position.y > (dive ? 2.1f : 2.45f))
                return;
            if (m_Charge > 5f)
            {
                Meeting(man, true);
                return;
            }
            man.Touch = 0.5f;
            Saves[man.Home ? 0 : 1]++;
            Fill(man, 0.25f);
            if (m_Shooter != null)
                Fill(m_Shooter, 0.06f);
            // Fingertips turn it away; two hands behind it hold it.
            if (Ball.Velocity.magnitude < 24f && off < reach - 0.45f)
            {
                Take(man, true);
                Tell(Event.Catch, Ball.Position);
                return;
            }
            Touched(man);
            m_Passer = man;
            var hard = Ball.Velocity.magnitude;
            Ball.Velocity = new Vector3(Mathf.Sign(across) * (3f + hard * 0.18f), 2.6f + Chance() * 1.6f, off > reach - 0.22f ? Ball.Velocity.z * 0.45f : -Ball.Velocity.z * 0.22f);
            Ball.Push = Vector3.zero;
            Tell(Event.Parry, Ball.Position);
            Tell(Event.Ooh, Ball.Position);
        }
    }
}
