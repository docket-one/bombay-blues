using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = System.Random;

namespace BombayBlues.Experiences
{
    // A player who isn't a person. It sees, hears and moves by the same rules as you and asks for the same things you can ask
    // for. How clever: how soon it notices, how well it aims, and whether it thinks of its power in time.
    public sealed class HunterBrain
    {
        readonly HunterMatch m_Match;
        readonly HunterPlayer m_Me;
        readonly Random m_Random;
        readonly NavMeshPath m_Path = new();
        readonly Vector3[] m_Corners = new Vector3[48];
        readonly Dictionary<HunterPlayer, float> m_Doubts = new();
        int m_Many, m_Next;
        Vector3 m_Goal, m_Look, m_Was;
        bool m_Going, m_Sprint;
        float m_Think, m_Plan, m_Stuck, m_Wait, m_Notice, m_Press, m_Jump, m_Struggle, m_Bored, m_Run, m_Side, m_Tries, m_Full, m_Aloft, m_Fresh;
        // Whom it is after, or afraid of; where that one was last known to be, and when.
        HunterPlayer m_Mark;
        Vector3 m_Known;
        float m_Lost = 99f;
        float m_Heard;

        public HunterBrain(HunterMatch match, HunterPlayer me, int seed) => (m_Match, m_Me, m_Random) = (match, me, new Random(seed));

        float Any(float from, float to) => from + (to - from) * (float)m_Random.NextDouble();
        Vector3 Astray() => new(Any(-0.7f, 0.7f), Any(-0.7f, 0.7f), Any(-0.7f, 0.7f));
        // How hard the others are is how clever those against you are; those with you are always fair. With nobody playing, it is the monsters.
        bool Hunter(HunterPlayer who) => who.Hunts || who == m_Match.Shifter;
        bool Rival => Hunter(m_Me) != (m_Match.You != null && Hunter(m_Match.You));
        // Night Shift's own get better night by night.
        float Clever => !Rival ? 0.5f : m_Match.Rule.Mode != HunterMode.NightShift ? m_Match.Rule.Clever : Mathf.Clamp01(s_Nights[m_Match.Rule.Night - 1] * (0.5f + m_Match.Rule.Clever));
        // Each building starts over with two at once, so each of those is a little slower to notice.
        static readonly float[] s_Nights = { 0f, 0.15f, 0.35f, 0.5f, 0.1f, 0.2f, 0.3f, 0.35f, 0.1f, 0.2f, 0.3f, 0.35f };
        float Sight => m_Me.Hunts ? Mathf.Lerp(10f, 28f, Clever) : 34f;
        // Everybody can run equally fast; only the cleverest run as fast as they can all the time.
        float Pace => m_Me.Hunts ? Mathf.Lerp(0.84f, 0.92f, Clever) : Mathf.Lerp(0.84f, 1f, Clever);
        HunterMover Mover => m_Me.Mover;
        Vector3 At => m_Me.At;

        // It has somewhere to go.
        public bool Going => m_Going;

        public void Forget() => (m_Mark, m_Lost, m_Going, m_Many, m_Wait, m_Notice, m_Run, m_Heard) = (null, 99f, false, 0, 0f, 0f, 0f, m_Match.Time);

        // Everybody knows for a moment where everybody is.
        public void Learn()
        {
            HunterPlayer best = null;
            foreach (var other in m_Match.Players)
                if (other != m_Me && (m_Me.Hunts ? other.Prey : other.IsBeast) && (best == null || Far(other) < Far(best)))
                    best = other;
            if (best != null)
                Told(best);
            // Sitting still in a place that is known is no use.
            if (!m_Me.Hunts)
                m_Wait = 0f;
        }

        public void Fed() => m_Full = Mathf.Lerp(18f, 7f, Clever);

        public void Told(HunterPlayer of) => (m_Mark, m_Known, m_Lost, m_Plan) = (of, of.At, 0.5f, 0f);

        // Somebody changes. Did I see that?
        public void Witness(HunterPlayer who)
        {
            if (m_Me != who && m_Me.Prey && !m_Me.You && m_Match.Sees(m_Me, who))
                m_Doubts[who] = 3f;
        }

        // Whom it votes for; null if it has no idea.
        public HunterPlayer Accuse()
        {
            HunterPlayer best = null;
            var most = m_Me == m_Match.Shifter ? -1f : 0.55f;
            foreach (var other in m_Match.Players)
            {
                if (other == m_Me || !other.Prey || other.Fake)
                    continue;
                var doubt = (m_Me == m_Match.Shifter ? 0f : m_Doubts.GetValueOrDefault(other)) + Any(0f, 0.6f);
                if (doubt > most)
                    (best, most) = (other, doubt);
            }
            return best;
        }

        public void Run(Vector3 way) => (m_Run, m_Look, m_Going, m_Plan) = (6f, way, false, 0f);

        float Far(HunterPlayer other) => Vector3.Distance(other.At, At);

        public HunterAsk Think(float dt)
        {
            m_Lost += dt;
            m_Plan -= dt;
            m_Wait -= dt;
            m_Press -= dt;
            m_Jump -= dt;
            m_Bored += dt;
            var ask = new HunterAsk();
            if (Mover.Now == HunterMover.State.Held)
                return Struggle(dt);
            m_Struggle = 0f;
            if ((m_Think -= dt) < 0f)
            {
                m_Think = 0.12f;
                Look(0.12f);
            }
            if (m_Match.Now is HunterMatch.Phase.Gather)
                Mill(ref ask);
            else if (m_Me.Fake || m_Run > 0f)
                Bolt(ref ask, dt);
            else if (m_Me.IsBeast)
                Hunt(ref ask, dt);
            else if (m_Me.Helper)
                Help(ref ask);
            else if (!m_Me.Ghost)
                Live(ref ask, dt);
            Walk(ref ask, dt);
            return ask;
        }

        HunterAsk Struggle(float dt)
        {
            m_Struggle += dt;
            // It isn't sure of getting free: the cleverer, the surer.
            return new HunterAsk { Move = new HunterMover.Wish { Look = m_Look }, Shake = m_Struggle > 1.05f - 0.4f * Clever && m_Struggle < 1.3f && (m_Me.Number * 37 % 10) < 3 + 6 * Clever };
        }

        // ---- What it knows ----

        void Look(float dt)
        {
            HunterPlayer seen = null;
            foreach (var other in m_Match.Players)
            {
                if (other == m_Me || !other.Free || (m_Me.Hunts ? !other.Prey : !other.Hunts))
                    continue;
                // Very close, it is felt.
                var plain = Far(other) < 2.5f && other.Faded < 0.6f;
                if ((plain || other.Marked > 0f && m_Me.Hunts || Far(other) < Sight && m_Match.Sees(m_Me, other)) && (seen == null || Far(other) < Far(seen) - (other == m_Mark ? 2f : 0f)))
                    seen = other;
            }
            if (seen != null)
            {
                m_Notice += dt;
                if (m_Notice > Mathf.Lerp(0.8f, 0.12f, Clever) || m_Mark == seen && m_Lost < 3f)
                    (m_Mark, m_Known, m_Lost) = (seen, seen.At, 0f);
            }
            else
                m_Notice = Mathf.Max(0f, m_Notice - dt);
            Listen();
        }

        void Listen()
        {
            var ears = (m_Me.Kind == "Screamer" && m_Me.IsBeast ? 2f : 1f) * (m_Me.Hunts ? Mathf.Lerp(0.3f, 0.8f, Clever) : 1f);
            HunterMatch.Noise best = default;
            var near = 0f;
            foreach (var noise in m_Match.Noises)
            {
                if (noise.When <= m_Heard || noise.By == m_Me || noise.By != null && noise.By.Hunts == m_Me.Hunts)
                    continue;
                // A floor between is like seven more metres.
                var far = Vector3.Distance(noise.At, At) + (Mathf.Abs(noise.At.y - At.y) > 2.6f ? 7f : 0f);
                if (far < noise.Far * ears && (best.Far <= 0f || (m_Me.Kind == "Bhalu" ? noise.Far > best.Far : far < near)))
                    (best, near) = (noise, far);
            }
            m_Heard = m_Match.Time;
            if (best.Far <= 0f || m_Lost < 0.6f || m_Me.Hunts && m_Me.Kind == "Chhota" && m_Random.NextDouble() < 0.5)
                return;
            // Roughly from there.
            m_Known = best.At + new Vector3(Any(-1f, 1f), 0f, Any(-1f, 1f)) * Vector3.Distance(best.At, At) * 0.12f;
            (m_Mark, m_Lost, m_Plan) = (best.By, Mathf.Max(1f, 0f), Mathf.Min(m_Plan, 0.1f));
        }

        // ---- Hunting ----

        void Hunt(ref HunterAsk ask, float dt)
        {
            var patience = m_Me.Kind == "Chhota" ? 1.5f : Mathf.Lerp(1.5f, 5f, Clever);
            m_Sprint = true;
            // It wants monkeys. What it took by mistake is thrown away, or it would carry the last piece about all night.
            if (Mover.Thing != null && m_Press <= 0f)
                (ask.Move.Throw, m_Press) = (true, 1f);
            if (m_Full > 0f)
            {
                // It has just had one. It strolls, and the others get away.
                (m_Full, m_Mark, m_Lost, m_Sprint) = (m_Full - dt, null, 99f, false);
                Wander(true);
                return;
            }
            if (m_Mark != null && (!m_Mark.Prey || m_Mark.Busy))
                (m_Mark, m_Lost) = (null, 99f);
            if (Mover.Victim != null)
            {
                m_Going = false;
                return;
            }
            if (m_Lost > patience || m_Mark == null && m_Lost > 4f)
            {
                Wander(true);
                m_Sprint = m_Random.NextDouble() < 0.02 ? !m_Sprint : m_Bored % 20f > 9f;
                if (m_Me.Kind == "Climber" && m_Bored > 14f && m_Me.Rest <= 0f)
                    (ask.Power, m_Bored) = (true, 0f);
                return;
            }
            var seen = m_Mark != null && m_Lost < 0.3f;
            // Where it will be in a moment, not where it is.
            var lead = seen ? m_Mark.Mover.Speed * (0.25f * Clever) : Vector3.zero;
            if (m_Plan <= 0f)
            {
                Go((seen ? m_Mark.At : m_Known) + lead);
                m_Plan = 0.25f;
            }
            if (!seen)
            {
                if (Vector3.Distance(Flat(m_Known), Flat(At)) < 1.6f && Mathf.Abs(m_Known.y - At.y) < 2.5f)
                    // Not here. Looks round, then goes on.
                    (m_Lost, m_Look) = (Mathf.Max(m_Lost, patience - 1.2f), Quaternion.Euler(0f, Mathf.Sin(m_Match.Time * 3f) * 70f, 0f) * Quaternion.Euler(0f, Mover.Yaw, 0f) * Vector3.forward);
                return;
            }
            var to = m_Mark.At - At;
            var far = to.magnitude;
            var level = Mathf.Abs(to.y) < 1.6f;
            if (far < 7f && level && m_Match.Clear(At, m_Mark.At) && !Gap(m_Mark.At))
                Straight(m_Mark.At + lead);
            m_Look = to + Astray() * ((1f - Clever) * 0.12f * far);
            var reach = Mover.Body.Reach * 1.25f + 0.35f;
            if (far < reach * 0.95f && m_Press <= 0f)
            {
                // A swing or a grab, by turns.
                var strike = Mover.Body.Tool != HunterBody.Carries.Nothing && m_Random.NextDouble() < 0.5;
                (ask.Move.Grab, ask.Move.Strike) = (!strike, strike);
                m_Press = Mathf.Lerp(2.2f, 0.8f, Clever);
            }
            if (m_Me.Rest <= 0f && m_Random.NextDouble() < dt * Mathf.Lerp(0.5f, 2.5f, Clever))
                ask.Power = m_Me.Kind switch
                {
                    "Grinner" => m_Match.Rule.Mode != HunterMode.Shapeshifter && far is > 3f and < 7f && level && m_Match.Clear(At, m_Mark.At),
                    "Tinker" => far < 9f, "Crusher" => far < 4.6f && level, "Hook" => far is > 4f and < 13f && m_Match.Clear(At, m_Mark.At),
                    "Climber" => Mover.Now == HunterMover.State.Ceiling ? far < 4f : to.y > 2.5f && far < 8f, "Bellows" => far < 7f, _ => false,
                };
        }

        void Help(ref HunterAsk ask)
        {
            m_Sprint = true;
            if (m_Mark == null || !m_Mark.Prey || m_Lost > 6f)
            {
                Wander(true);
                return;
            }
            if (m_Plan <= 0f)
            {
                Go(m_Known);
                m_Plan = 0.3f;
            }
            m_Look = m_Known - At;
            if (m_Lost > 0.4f || m_Me.Rest > 0f)
                return;
            if (Far(m_Mark) < 1.7f && m_Press <= 0f)
                (ask.Move.Grab, m_Press) = (true, 0.8f);
            else if (Far(m_Mark) > 4f && m_Random.NextDouble() < 0.02)
                ask.Power = true;
        }

        // ---- Staying alive ----

        void Live(ref HunterAsk ask, float dt)
        {
            if (m_Me.Wet > 0f)
            {
                m_Sprint = true;
                if (m_Plan <= 0f)
                {
                    m_Plan = 0.3f;
                    Straight(Ashore());
                }
                return;
            }
            foreach (var other in m_Match.Players)
                if (other.On == m_Me)
                    ask.Shake = m_Random.NextDouble() < 0.04 + 0.06 * Clever;
            var afraid = m_Mark != null && m_Mark.Hunts && m_Lost < 5f;
            var threat = afraid ? Vector3.Distance(m_Known, At) : 99f;
            Rescue(ref ask);
            // The later in the night, the nearer it lets them come: what it only hears far off no longer keeps it from the last pieces.
            var late = m_Match.Rule.Mode == HunterMode.NightShift ? Mathf.InverseLerp(180f, 420f, m_Match.Time) : 0f;
            if (afraid && threat < Mathf.Lerp(20f, 7f, late))
            {
                Flee(ref ask, threat, dt);
                return;
            }
            // Something useful: whole again, a thing to throw.
            if (Mover.Thing == null && m_Press <= 0f && m_Match.Touches(m_Me) is { } what && (what == "Medicine" || what == m_Match.Place.Piece || what == "Take" && m_Me.Power == HunterPower.StrongArm && m_Random.NextDouble() < 0.02))
            {
                (ask.Move.Grab, m_Press) = (true, 0.9f);
                return;
            }
            switch (m_Match.Rule.Mode)
            {
                case HunterMode.NightShift: Work(ref ask); break;
                case HunterMode.Shapeshifter: Mingle(ref ask, dt); break;
                default: Hide(ref ask); break;
            }
        }

        // The nearest floor that isn't under the water and leads somewhere; past the far edge of the sea there is ground nobody gets to.
        Vector3 Ashore()
        {
            var water = m_Match.Place.Water;
            for (var far = 1.5f; far < 24f; far *= 1.35f)
                for (var i = 0; i < 16; i++)
                {
                    var at = At + Quaternion.Euler(0f, 22.5f * i, 0f) * Vector3.forward * far;
                    if (NavMesh.SamplePosition(new Vector3(at.x, m_Match.Place.WaterLevel + 0.4f, at.z), out var hit, 1.2f, NavMesh.AllAreas) && (hit.position.y > m_Match.Place.WaterLevel - 0.1f || !water.Contains(hit.position)) && HunterPlace.Way(hit.position + Vector3.up * 0.3f, m_Match.Place.Gather, m_Path) && m_Path.status == NavMeshPathStatus.PathComplete)
                        return hit.position;
                }
            return HunterPlace.Floor(At);
        }

        void Rescue(ref HunterAsk ask)
        {
            if (m_Me.Rest > 0f || m_Me.Power != HunterPower.Medic || m_Me == m_Match.Shifter)
                return;
            foreach (var other in m_Match.Players)
                if (other != m_Me && other.Held > 1.1f - 0.7f * Clever && Far(other) < 10f)
                    ask.Power = true;
        }

        void Flee(ref HunterAsk ask, float threat, float dt)
        {
            m_Sprint = true;
            m_Wait = 0f;
            var close = m_Lost < 0.5f && threat < 9f;
            if (m_Plan <= 0f || !m_Going)
            {
                m_Plan = Any(0.5f, 0.8f);
                if (!m_Going || Margin(m_Known, m_Next) < 1f)
                    Away(m_Known);
            }
            if (m_Mark != null && Mover.Thing != null && m_Lost < 0.3f && threat < 8f && m_Press <= 0f)
            {
                // Over the shoulder.
                (ask.Move.Throw, m_Press) = (true, 1.5f);
                m_Look = m_Mark.At - At + Astray() * ((1f - Clever) * 0.8f);
            }
            if (close && threat < 4f && m_Jump <= 0f && m_Random.NextDouble() < dt * 1.2f)
                (ask.Move.Jump, m_Jump) = (true, 1.2f);
            // Through the door, and shut it.
            if (m_Lost < 3f && threat > 2.8f && m_Press <= 0f)
                foreach (var door in m_Match.Place.Doors)
                    if (!door.Shut && !door.Broken && Vector3.Distance(door.Middle, At) < 2.3f && Vector3.Dot(door.Middle - At, m_Known - At) > 0f && m_Random.NextDouble() < 0.06 + 0.2 * Clever)
                    {
                        (ask.Move.Grab, m_Look, m_Press) = (true, door.Middle - At, 2.5f);
                        break;
                    }
            if (!close || m_Me.Rest > 0f || m_Me == m_Match.Shifter || m_Random.NextDouble() > dt * Mathf.Lerp(0.3f, 2f, Clever))
                return;
            ask.Power = m_Me.Power switch { HunterPower.Medic => false, HunterPower.StrongArm => Mover.Thing != null, HunterPower.Sticky => threat < 6f, _ => true };
        }

        // Out of sight, quietly, and down on the floor; a while later somewhere else.
        void Hide(ref HunterAsk ask)
        {
            m_Sprint = false;
            if (m_Wait > 0f)
            {
                m_Going = false;
                ask.Move.Cower = m_Lost < 14f;
                return;
            }
            if (m_Going)
                return;
            if (m_Many >= 0 && m_Bored > 3f)
            {
                (m_Bored, m_Wait) = (0f, Any(3f, 9f));
                m_Many = -1;
                return;
            }
            Wander(false);
        }

        void Mingle(ref HunterAsk ask, float dt)
        {
            m_Sprint = m_Bored % 9f > 5f;
            Wander(false);
            // Somebody who has seen it runs for the bell.
            var sure = false;
            foreach (var pair in m_Doubts)
                sure |= pair.Value > 2f && pair.Key.Prey;
            if (sure && m_Match.Bells > 0 && m_Me != m_Match.Shifter)
            {
                m_Sprint = true;
                if (m_Plan <= 0f)
                {
                    Go(m_Match.Place.Bell.position);
                    m_Plan = 1f;
                }
                if (Vector3.Distance(m_Match.Place.Bell.position, At) < 2f && m_Press <= 0f)
                    (ask.Move.Grab, m_Press) = (true, 1f);
            }
            if (m_Me != m_Match.Shifter || m_Me.Rest > 0f || m_Match.Time < 22f)
                return;
            // One friend, and nobody to tell.
            HunterPlayer alone = null;
            var others = 0;
            foreach (var other in m_Match.Players)
            {
                if (other == m_Me || !other.Prey || Far(other) > 16f || !m_Match.Clear(At, other.At))
                    continue;
                others++;
                alone = other;
            }
            if (others != 1)
                return;
            if (m_Plan <= 0f)
            {
                Go(alone.At);
                m_Plan = 0.3f;
            }
            m_Sprint = Far(alone) > 5f;
            m_Look = alone.At - At;
            ask.Power = Far(alone) < 1.8f;
        }

        // Night Shift, as a friend: it stays about, and lends a hand after a while.
        void Work(ref HunterAsk ask)
        {
            var match = m_Match;
            m_Sprint = m_Lost < 12f;
            if (match.Open)
            {
                m_Sprint = true;
                if (m_Plan <= 0f)
                {
                    Go(match.Place.Exit.center);
                    m_Plan = 1f;
                }
                return;
            }
            var carries = match.Brings(m_Me);
            // Took something else with it: away with that.
            if (Mover.Thing != null && !carries && m_Press <= 0f)
                (ask.Move.Throw, m_Press) = (true, 1f);
            if (carries || match.Got == match.Need && !match.Showing && match.You == null)
            {
                if (m_Plan <= 0f)
                {
                    Go(match.Place.Machine.position);
                    m_Plan = 1f;
                }
                if (!carries && Vector3.Distance(match.Place.Machine.position, At) < 2.3f && m_Press <= 0f)
                    (ask.Move.Grab, m_Press) = (true, 1f);
                return;
            }
            // Knows of one when it is in the same room; late in the night, wherever it is.
            foreach (var thing in match.Place.Things)
                if (thing.Kind == HunterThing.Sort.Piece && thing.gameObject.activeSelf && !thing.Solid.isKinematic && (match.Time > 240f || Vector3.Distance(thing.transform.position, At) < 11f && match.Time > 30f * (1f - Clever) && match.Clear(At + Vector3.up * 0.4f, thing.transform.position + Vector3.up * 0.4f)))
                {
                    if (m_Plan <= 0f)
                    {
                        // The last steps right up to it: where a path ends may be an arm's length short.
                        if (Vector3.Distance(thing.transform.position, At) < 2.2f && match.Clear(At, thing.transform.position + Vector3.up * 0.3f))
                            Straight(thing.transform.position);
                        else
                            Go(thing.transform.position);
                        m_Plan = 0.7f;
                    }
                    if (Vector3.Distance(thing.transform.position, At) < 1.6f)
                        m_Look = thing.transform.position - At;
                    return;
                }
            Wander(false);
        }

        // ---- Getting about ----

        void Mill(ref HunterAsk ask)
        {
            m_Sprint = false;
            if (m_Wait > 0f || m_Going)
                return;
            m_Wait = Any(0.6f, 2.2f);
            if (m_Random.NextDouble() < 0.55)
                Go(m_Match.Place.Gather + new Vector3(Any(-3f, 3f), 0f, Any(-3f, 3f)));
            else
                m_Look = m_Match.Players[m_Random.Next(m_Match.Players.Count)].At - At;
            ask.Move.Jump = m_Random.NextDouble() < 0.3;
        }

        void Bolt(ref HunterAsk ask, float dt)
        {
            m_Sprint = true;
            m_Run -= dt;
            if (m_Plan <= 0f || !m_Going)
            {
                m_Plan = 2f;
                Away(At - m_Look.normalized * 4f);
            }
            if (m_Me.Fake && m_Random.NextDouble() < dt * 0.8f)
                m_Match.Sing(m_Me, HunterMatch.Cue.Shriek, 1f, 20f);
        }

        void Wander(bool hunting)
        {
            if (m_Going)
                return;
            var spots = m_Match.Place.Spots;
            var best = spots[m_Random.Next(spots.Length)];
            // Hunters try far places, monkeys the ones near by.
            for (var i = 0; i < 2; i++)
            {
                var other = spots[m_Random.Next(spots.Length)];
                if (Vector3.Distance(other, At) > Vector3.Distance(best, At) == hunting && Vector3.Distance(other, At) > 3f)
                    best = other;
            }
            Go(best);
            m_Bored = Mathf.Min(m_Bored, 3.1f);
        }

        // Somewhere it gets to before the threat could cut it off, out of sight if there is a choice.
        void Away(Vector3 from)
        {
            var spots = m_Match.Place.Spots;
            var (best, most) = (At, -999f);
            for (var i = 0; i < 6; i++)
            {
                var spot = spots[m_Random.Next(spots.Length)];
                if (Flat(spot - At).magnitude < 4f)
                    continue;
                Go(spot);
                if (!m_Going)
                    continue;
                var score = Mathf.Min(Margin(from, 1), 6f) * 2f + 0.25f * Vector3.Distance(spot, from) + (m_Match.Clear(spot + Vector3.up * 0.8f, from) ? 0f : 4f) + Any(0f, 10f) * (1f - Clever);
                if (score > most)
                    (best, most) = (spot, score);
            }
            Go(best);
        }

        // By how many metres it is first at every corner still to come: below nothing, and it runs into somebody's arms.
        float Margin(Vector3 from, int next)
        {
            float least = 99f, far = 0f;
            var at = At;
            for (var i = next; i < m_Many && far < 25f; i++)
            {
                far += Vector3.Distance(at, m_Corners[i]);
                at = m_Corners[i];
                least = Mathf.Min(least, Vector3.Distance(from, at) - far);
            }
            return m_Many > next ? Mathf.Max(least, Vector3.Dot(Flat(m_Corners[next] - At).normalized, Flat(At - from).normalized) * 3f) : -99f;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        // Something to fall into on the way there?
        bool Gap(Vector3 to) => m_Match.Place.Sheet != null && m_Match.Place.Water is var pool && new Bounds(pool.center, new Vector3(pool.size.x + 0.8f, 20f, pool.size.z + 0.8f)) is var wide && wide.IntersectRay(new Ray(At, to - At), out var far) && far < Vector3.Distance(to, At);

        void Straight(Vector3 to) => (m_Corners[0], m_Many, m_Next, m_Going, m_Goal) = (to, 1, 0, true, to);

        void Go(Vector3 to)
        {
            m_Going = HunterPlace.Way(At, to, m_Path);
            (m_Goal, m_Next) = (to, 1);
            m_Many = m_Going ? m_Path.GetCornersNonAlloc(m_Corners) : 0;
            // No way on foot from here, such as out of a box on the wall or off a high ledge: over the edge, to where there is one.
            if ((m_Many < 2 || m_Path.status == NavMeshPathStatus.PathPartial && Flat(m_Corners[m_Many - 1] - At).magnitude < 1f) && Vector3.Distance(to, At) > 2f)
            {
                var off = to;
                for (var i = 0; i < 16; i++)
                {
                    var by = At + Quaternion.Euler(0f, 45f * i, 0f) * Vector3.forward * (i < 8 ? 1.6f : 3f);
                    if (!HunterMover.Blocked(At, by) && HunterPlace.Way(by, to, m_Path) && m_Path.status == NavMeshPathStatus.PathComplete)
                    {
                        off = by;
                        break;
                    }
                }
                (m_Going, m_Many, m_Corners[0], m_Corners[1]) = (true, 2, At, off);
            }
            else if (m_Many < 2)
                (m_Going, m_Many) = (false, 0);
        }

        void Walk(ref HunterAsk ask, float dt)
        {
            var way = Vector3.zero;
            // Knocked, slid or jumped off its way, it would aim through a wall: from where it stands, then, every second.
            var aloft = Mover.Now is HunterMover.State.Air or HunterMover.State.Wall;
            if (m_Going && !aloft && ((m_Fresh -= dt) <= 0f || m_Aloft > 0.5f))
            {
                m_Fresh = 1f;
                Go(m_Goal);
            }
            m_Aloft = aloft ? m_Aloft + dt : 0f;
            if (m_Going)
            {
                while (m_Next < m_Many && Flat(m_Corners[m_Next] - At).magnitude is var off && off < 0.55f && (off < 0.2f || m_Next + 1 >= m_Many || Free(m_Corners[m_Next + 1])) && Mathf.Abs(m_Corners[m_Next].y - At.y) < 2.6f)
                    m_Next++;
                if (m_Next >= m_Many)
                    m_Going = false;
                else
                {
                    way = Flat(m_Corners[m_Next] - At).normalized;
                    // Stuck on something: over it, or round it; or it is a door.
                    m_Stuck = Flat(At - m_Was).magnitude < dt * 0.8f && !Mover.Stunned ? m_Stuck + dt : Mathf.Max(0f, m_Stuck - 2f * dt);
                    if (m_Stuck > 0.45f)
                    {
                        m_Tries = Mathf.Min(m_Tries + 0.4f, 1.6f);
                        (m_Stuck, m_Side) = (0.1f, m_Random.NextDouble() < 0.5 ? -m_Tries : m_Tries);
                        if (!Door(ref ask) && m_Jump <= 0f)
                            (ask.Move.Jump, m_Jump, m_Plan) = (true, 0.7f, Mathf.Min(m_Plan, 0.4f));
                        // Pushed off its way, or fallen a floor: from here, then.
                        if (m_Tries > 0.7f)
                            Go(m_Goal);
                    }
                    m_Tries = Mathf.MoveTowards(m_Tries, 0f, 0.2f * dt);
                    m_Side = Mathf.MoveTowards(m_Side, 0f, 1.5f * dt);
                    way = Quaternion.Euler(0f, 100f * m_Side, 0f) * Through(way, ref ask);
                    // Bouncing up a wall it only wanted to get past: down again, and round.
                    if (m_Aloft > 1.4f)
                        (way, ask.Move.Jump, m_Stuck) = (Vector3.zero, false, 0f);
                }
            }
            m_Was = At;
            if (Mover.Now == HunterMover.State.Ceiling && m_Mark != null && m_Lost < 1f)
                way = Flat(m_Mark.At - At).normalized;
            ask.Move.Way = way * Pace;
            ask.Move.Sprint = m_Sprint;
            var look = way != Vector3.zero && !(m_Me.Hunts && m_Lost < 0.4f) && m_Press < 0.6f ? way : m_Look;
            if (look.sqrMagnitude < 0.01f)
                look = Quaternion.Euler(0f, Mover.Yaw, 0f) * Vector3.forward;
            m_Look = look;
            ask.Move.Look = look.normalized;
        }

        // From here straight on to the corner after the next? If not, half a metre short of the next is too soon to turn: it would
        // climb the side of the stairs, slip off and begin again.
        bool Free(Vector3 to) => !NavMesh.SamplePosition(At + Vector3.down * Mover.Body.Stand, out var from, 0.6f, NavMesh.AllAreas) || !NavMesh.Raycast(from.position, to, out _, NavMesh.AllAreas);

        // Through the middle of a doorway, not along its leaves; a shut one is opened, or broken, on the way.
        Vector3 Through(Vector3 way, ref HunterAsk ask)
        {
            foreach (var door in m_Match.Place.Doors)
            {
                if (Vector3.Distance(door.Middle, At) > 2.6f)
                    continue;
                Vector3 here = door.transform.InverseTransformPoint(At), there = door.transform.InverseTransformPoint(m_Corners[m_Next]);
                if (door.Shut && here.z * there.z < 0f && Mathf.Abs(here.x) < 0.8f && Mathf.Abs(here.z) < 1.3f && m_Press <= 0f)
                    Door(ref ask);
                if (Beside(here, there))
                    return Flat(door.transform.TransformPoint(new Vector3(0f, 0f, here.z * 0.5f)) - At).normalized;
            }
            foreach (var shutter in m_Match.Place.Shutters)
                if (Vector3.Distance(shutter.transform.position, At) < 2.9f && Beside(shutter.transform.InverseTransformPoint(At), shutter.transform.InverseTransformPoint(m_Corners[m_Next])))
                    return Flat(shutter.transform.TransformPoint(new Vector3(0f, 0f, shutter.transform.InverseTransformPoint(At).z * 0.5f)) - At).normalized;
            return way;
        }

        // It wants to the other side, and would run into the frame.
        static bool Beside(Vector3 here, Vector3 there) => here.z * there.z < 0f && Mathf.Abs(here.x) is > 0.45f and < 1.9f;

        // A shut one in the way: opened, or broken.
        bool Door(ref HunterAsk ask)
        {
            foreach (var door in m_Match.Place.Doors)
            {
                if (!door.Shut || Vector3.Distance(door.Middle, At) > 2.6f)
                    continue;
                m_Look = door.Middle - At;
                var strike = m_Me.IsBeast && Mover.Body.Tool != HunterBody.Carries.Nothing;
                (ask.Move.Grab, ask.Move.Strike, m_Press) = (!strike, strike, 0.65f);
                return true;
            }
            return false;
        }
    }
}
