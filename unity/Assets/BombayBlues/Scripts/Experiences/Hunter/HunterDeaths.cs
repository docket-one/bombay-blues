using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mood = BombayBlues.Experiences.HunterFace.Mood;

namespace BombayBlues.Experiences
{
    // Acts out one way to go, step by step: who holds whom, what gives, what flies. It only says where chests and hands
    // go; the bodies' own springs do the rest, so no two are quite alike. The list is in docs/references/gilla.md.
    public sealed class HunterDeaths
    {
        // Everybody and everything a death can need. `Of` dies; the rest depends on the death.
        public sealed class Stage
        {
            public HunterMover By, Of, Other;
            // A door, a shutter or a stick of dynamite.
            public Transform Thing;
            public HunterBeast Beast;
            // The wall to be thrown at: a place on it, and the way out of it. Or a hoop: the middle of its ring, and the way into the court.
            public Vector3 Wall, WallOut;
            // The height of the water.
            public float Water;
            // Somebody becomes a monster: the game gives the new one.
            public Func<Vector3, float, HunterMover> Rise;
            // It went through the ring.
            public Action Through;
        }

        // What each monster can do with the arm it has.
        public static HunterDeath[] For(string monster) => monster switch
        {
            "Tinker" => new[] { HunterDeath.Stabbed, HunterDeath.HeadSawn, HunterDeath.SawnInHalf, HunterDeath.SawInside, HunterDeath.ArmByArm },
            "Crusher" => new[] { HunterDeath.Hammered, HunterDeath.IntoAnother },
            "Hook" => new[] { HunterDeath.Slammed, HunterDeath.ThrownAtWall, HunterDeath.Stabbed },
            "Climber" => new[] { HunterDeath.Skewered, HunterDeath.Stabbed },
            "Whisper" => new[] { HunterDeath.SlicedInAir, HunterDeath.HeadSawn },
            "Bellows" => new[] { HunterDeath.HeadBitten, HunterDeath.Infected },
            _ => new[] { HunterDeath.Punched, HunterDeath.NeckStretched, HunterDeath.Slammed, HunterDeath.HeadBitten, HunterDeath.ThrownAtWall, HunterDeath.ArmsThenKilled, HunterDeath.PulledInHalf, HunterDeath.IntoAnother, HunterDeath.Shutter },
        };

        // Those that belong to a place, a mode or a thing, not to a monster's arm.
        public static readonly HunterDeath[] Others = { HunterDeath.Shapeshifter, HunterDeath.ManyAtOnce, HunterDeath.Shark, HunterDeath.Screamer, HunterDeath.Bear, HunterDeath.LittleOne, HunterDeath.Dynamite, HunterDeath.Statue, HunterDeath.FallingDoor, HunterDeath.Dunked };

        public readonly HunterDeath Kind;
        public readonly List<HunterPiece> Pieces = new();
        public bool Over { get; private set; }

        readonly Stage m_Stage;
        readonly HunterMover m_By, m_Of;
        readonly HunterMover.Pose m_Killer = new(), m_Victim = new() { Hertz = 15f, Damping = 0.8f };
        readonly IEnumerator m_Play;
        readonly List<(HunterBody body, int cells, float left, Vector3 way)> m_Ends = new();
        readonly System.Random m_Random;
        Vector3 m_Floor;
        Quaternion m_Ahead;
        float m_Yaw, m_Dt, m_Clock, m_Scale = 1f;
        Vector3 m_BladeOff;

        public HunterDeaths(HunterDeath kind, Stage stage, int seed = 1)
        {
            (Kind, m_Stage, m_By, m_Of, m_Random) = (kind, stage, stage.By, stage.Of, new System.Random(seed));
            m_Of.Life.Directed = true;
            if (m_By != null)
            {
                Take(m_By, m_Of.At);
                m_By.Life.Directed = true;
            }
            m_Play = kind switch
            {
                HunterDeath.Punched => Punched(), HunterDeath.NeckStretched => NeckStretched(), HunterDeath.Slammed => Slammed(), HunterDeath.Stabbed => Stabbed(), HunterDeath.HeadSawn => HeadSawn(),
                HunterDeath.HeadBitten => HeadBitten(), HunterDeath.Hammered => Hammered(), HunterDeath.ThrownAtWall => ThrownAtWall(), HunterDeath.ArmsThenKilled => ArmsThenKilled(), HunterDeath.PulledInHalf => PulledInHalf(),
                HunterDeath.SawnInHalf => SawnInHalf(), HunterDeath.SawInside => SawInside(), HunterDeath.ArmByArm => ArmByArm(), HunterDeath.SlicedInAir => SlicedInAir(), HunterDeath.Skewered => Skewered(),
                HunterDeath.Infected => Infected(), HunterDeath.Shapeshifter => Shapeshifter(), HunterDeath.IntoAnother => IntoAnother(), HunterDeath.ManyAtOnce => ManyAtOnce(), HunterDeath.Shark => Shark(),
                HunterDeath.Screamer => Screamer(), HunterDeath.Bear => Bear(), HunterDeath.LittleOne => LittleOne(), HunterDeath.Dynamite => stage.Other == null ? Blown() : Dynamite(), HunterDeath.Statue => Statue(),
                HunterDeath.FallingDoor => FallingDoor(), HunterDeath.Dunked => Dunked(), _ => Shutter(),
            };
        }

        // Not a death: somebody grows into the monster it is, where it stands, and leaves its old skin about.
        public static HunterDeaths Turned(HunterMover who, Func<Vector3, float, HunterMover> rise, int seed) => new(who, rise, seed);

        HunterDeaths(HunterMover who, Func<Vector3, float, HunterMover> rise, int seed)
        {
            (Kind, m_Stage, m_Of, m_Random, m_Yaw) = (HunterDeath.Shapeshifter, new Stage { Of = who, Rise = rise }, who, new System.Random(seed), who.Yaw);
            m_Ahead = Quaternion.Euler(0f, m_Yaw, 0f);
            m_Floor = who.At + Vector3.down * who.Body.Stand;
            m_Of.Life.Directed = true;
            m_Play = Turning();
        }

        IEnumerator Turning()
        {
            Seize(0f);
            Plant();
            var at = m_Of.At;
            foreach (var p in For(1.3f))
            {
                m_Victim.At = at + Round() * (0.05f * p);
                m_Victim.Up = (Vector3.up + Round() * (0.3f * p)).normalized;
                m_Victim.Look = (Way(0f, 0.5f * p, 1f) + Round() * (0.5f * p)).normalized;
                Look(m_Of, p < 0.25f ? Mood.Shock : Mood.Strangled, p > 0.3f ? 1f : 0f);
                Body.Paint(Color.Lerp(Color.white, new Color(1f, 0.25f, 0.03f), p * 1.6f), p * 2.4f);
                Body.Grow(1f + 0.25f * p * (1f + 0.3f * Mathf.Sin(m_Clock * 31f)));
                yield return null;
            }
            var risen = m_Stage.Rise(m_Floor, m_Yaw);
            foreach (var _ in Change(m_Of, risen, false))
                yield return null;
            risen.Take(null);
            (risen.Life.Directed, m_Of.Life.Directed) = (false, false);
            m_Of.Take(null);
            Body.Grow(1f);
        }

        // Before the bodies are moved on; false when it is over and everybody still alive is free again.
        public bool Step(float dt)
        {
            (m_Dt, m_Clock) = (dt, m_Clock + dt);
            foreach (var piece in Pieces)
                piece.Step(dt);
            for (var i = m_Ends.Count - 1; i >= 0; i--)
            {
                // In beats, weaker and weaker.
                var (body, cells, left, way) = m_Ends[i];
                var much = Mathf.Clamp01(left / 2.5f) * Mathf.Max(0f, Mathf.Sin(m_Clock * 15f));
                if (much > 0.1f)
                    HunterBlood.Now?.Spray(body.transform.TransformPoint(body.End(cells)), body.TorsoTurn * way * (3.2f * much), much);
                m_Ends[i] = (body, cells, left - dt, way);
                if (left < dt)
                    m_Ends.RemoveAt(i);
            }
            if (Over)
                return false;
            if (m_Play.MoveNext())
                return true;
            Over = true;
            if (m_By != null)
            {
                m_By.Take(null);
                m_By.Life.Directed = false;
            }
            return false;
        }

        // ---- Tools of the trade ----

        void Take(HunterMover killer, Vector3 prey)
        {
            m_Scale = killer.Body.Size / 2.35f;
            var to = Vector3.ProjectOnPlane(prey - killer.At, Vector3.up);
            (m_Floor, m_Yaw) = (killer.At + Vector3.down * killer.Body.Stand, to.sqrMagnitude > 0.01f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : killer.Yaw);
            if (Physics.Raycast(killer.At, Vector3.down, out var hit, 6f, HunterMover.Solid, QueryTriggerInteraction.Ignore))
                m_Floor = hit.point;
            m_Ahead = Quaternion.Euler(0f, m_Yaw, 0f);
            (m_Killer.At, m_Killer.Yaw, m_Killer.Look) = (killer.At, m_Yaw, m_Ahead * Vector3.forward);
            for (var side = 0; side < 2; side++)
                Rest(side);
            killer.Take(m_Killer);
        }

        // A place as the killer sees it: right, up from the floor, ahead; in a monster's metres.
        Vector3 To(float x, float y, float z) => m_Floor + m_Ahead * new Vector3(x, y, z) * m_Scale;
        Vector3 Way(float x, float y, float z) => m_Ahead * new Vector3(x, y, z);
        float Any(float from, float to) => from + (to - from) * (float)m_Random.NextDouble();
        Vector3 Round() => new(Any(-1f, 1f), Any(-1f, 1f), Any(-1f, 1f));
        static float Ease(float p) => p * p * (3f - 2f * p);
        HunterBody Body => m_Of.Body;
        HunterBlood Blood => HunterBlood.Now;

        IEnumerable<float> For(float seconds)
        {
            for (var t = 0f; t < seconds;)
            {
                t += m_Dt;
                yield return Mathf.Clamp01(t / seconds);
            }
        }

        // A hand on the floor, carrying.
        void Rest(int side) => m_Killer.Hands[side] = new HunterMover.Hold { Set = true, Down = true, At = To(side == 0 ? -0.72f : 0.72f, 0f, 0.35f), Up = Vector3.up, Point = m_Ahead * Vector3.forward };

        // With both hands busy it sits on the floor; with one it leans on the other.
        void Hand(int side, Vector3 at, Vector3 up, Vector3 point, float grip = 1f, float hertz = 6f)
        {
            m_Killer.Hands[side] = new HunterMover.Hold { Set = true, At = at, Up = up, Point = point, Grip = grip, Hertz = hertz };
            var free = m_Killer.Hands[1 - side].Down;
            m_Killer.At = To(0f, free ? 1.10f : 0.90f, 0f);
        }

        Vector3 Palm(int side) => m_By.Body.Hands[side].At - m_By.Body.Hands[side].Up * (0.07f * m_Scale);

        // The tool's own end goes to a place, whatever its shape.
        void Blade(Vector3 at, float hertz = 6f)
        {
            m_BladeOff = Vector3.Lerp(m_BladeOff, m_By.Body.Tip - m_By.Body.Hands[1].At, 1f - Mathf.Exp(-10f * m_Dt));
            var from = m_By.Body.Shoulder(1);
            var along = (at - from).normalized;
            Hand(1, at - m_BladeOff, Vector3.ProjectOnPlane(Vector3.up, along), along, 0.8f, hertz);
        }

        void Look(HunterMover who, Mood mood, float voice = 0f)
        {
            who.Body.Face.Now = mood;
            who.Body.Face.Voice = voice <= 0f ? 0f : voice * (0.6f + 0.4f * Mathf.Sin(m_Clock * 23f));
        }

        // Its eyes, and the killer's, on each other.
        void Stare()
        {
            if (m_By == null)
                return;
            m_Killer.Look = (Body.HeadAt - m_By.Body.HeadAt).normalized;
            m_Victim.Look = (m_By.Body.HeadAt - Body.HeadAt).normalized;
        }

        void Seize(float yaw = 180f)
        {
            (m_Victim.At, m_Victim.Yaw) = (m_Of.At, m_Yaw + yaw);
            m_Victim.Look = m_Of.Body.Look * Vector3.forward;
            m_Of.Take(m_Victim);
        }

        // On its own two hands, where it is.
        void Plant()
        {
            var turn = Quaternion.Euler(0f, m_Victim.Yaw, 0f);
            for (var side = 0; side < 2; side++)
                m_Victim.Hands[side] = new HunterMover.Hold { Set = true, Down = true, At = new Vector3(m_Victim.At.x, m_Floor.y, m_Victim.At.z) + turn * new Vector3(side == 0 ? -0.36f : 0.36f, 0f, 0.14f), Up = Vector3.up, Point = turn * Vector3.forward };
        }

        // Hangs by one wrist from the fist on `side`.
        void Dangle(int side, float swing = 0.03f)
        {
            // It faces the killer, so its right wrist is in the killer's left hand.
            var wrist = side == 0 ? 1 : 0;
            var grip = Palm(side);
            var out_ = Way(side == 0 ? 1f : -1f, 0f, 0f);
            m_Victim.Hands[wrist] = new HunterMover.Hold { Set = true, At = grip + Vector3.up * 0.05f, Up = Way(0f, 0f, 1f), Point = Vector3.up, Grip = 0.6f, Hertz = 18f };
            var hang = new Vector3(Mathf.Sin(m_Clock * 5f), 0f, Mathf.Cos(m_Clock * 4.1f)) * swing;
            m_Victim.At = grip + Vector3.down * 0.50f + out_ * 0.15f + hang;
            m_Victim.Up = (grip - m_Victim.At + Vector3.up * 0.6f - out_ * 0.05f).normalized;
        }

        // Reaches for it and lifts it by a wrist to `at`.
        IEnumerable<float> PickUp(int side, Vector3 at)
        {
            Look(m_By, Mood.Hungry);
            Look(m_Of, Mood.Terror, 0.7f);
            var start = m_Of.At;
            foreach (var p in For(0.30f))
            {
                m_By.Life.Directed = true;
                Stare();
                Hand(side, start + Vector3.up * 0.22f + Way(side == 0 ? -0.18f : 0.18f, 0f, -0.05f), Way(0f, 0.6f, -1f), Way(0f, 0.2f, 1f), 0f, 8f);
                yield return p;
            }
            Seize();
            Look(m_Of, Mood.Shock);
            foreach (var p in For(0.55f))
            {
                Stare();
                if (p > 0.45f)
                    Look(m_Of, Mood.Terror, 0.8f);
                Hand(side, Vector3.Lerp(start + Vector3.up * 0.4f, at, Ease(p)), Way(0f, 0.25f, -1f), Way(side == 0 ? 0.3f : -0.3f, 0.3f, 1f), 1f, 7f);
                Dangle(side);
                yield return p;
            }
        }

        // Both wrists, one in each hand, this far apart.
        void Spread(float high, float apart, float ahead, float hertz = 7f)
        {
            for (var side = 0; side < 2; side++)
            {
                var out_ = side == 0 ? -1f : 1f;
                Hand(side, To(out_ * apart, high, ahead), Way(out_ * 0.4f, 0.3f, -1f), Way(-out_ * 0.35f, 0.2f, 1f), 1f, hertz);
            }
            Vector3 left = Palm(0), right = Palm(1), middle = (left + right) / 2f;
            var wide = Vector3.Distance(left, right) / 2f - 0.18f;
            m_Victim.At = middle + Vector3.down * Mathf.Sqrt(Mathf.Max(0.02f, 0.25f - wide * wide)) + Vector3.down * 0.03f;
            m_Victim.Up = Vector3.up;
            for (var side = 0; side < 2; side++)
                m_Victim.Hands[1 - side] = new HunterMover.Hold { Set = true, At = side == 0 ? left : right, Up = Vector3.up, Point = Way(side == 0 ? -1f : 1f, 0.15f, 0f), Grip = 0.6f, Hertz = 18f };
        }

        IEnumerable<float> PickUpBoth(float high, float ahead)
        {
            Look(m_By, Mood.Hungry);
            Look(m_Of, Mood.Terror, 0.7f);
            var start = m_Of.At;
            foreach (var p in For(0.30f))
            {
                Stare();
                for (var side = 0; side < 2; side++)
                    Hand(side, start + Way(side == 0 ? -0.42f : 0.42f, 0.1f, -0.05f), Way(side == 0 ? -1f : 1f, 0.4f, -0.3f), Way(0f, -0.2f, 1f), 0f, 8f);
                yield return p;
            }
            Seize();
            foreach (var p in For(0.5f))
            {
                Stare();
                Look(m_Of, p < 0.5f ? Mood.Shock : Mood.Terror, p < 0.5f ? 0f : 0.8f);
                Spread(Mathf.Lerp(0.6f, high, Ease(p)), 0.30f / m_Scale, ahead);
                yield return p;
            }
        }

        // Comes off: what is left of the body bleeds from there, and so does the piece.
        HunterPiece Sever(HunterBody body, int cells, Vector3 way, Vector3 speed, float amount = 0.7f)
        {
            cells &= body.Cells;
            if (cells == 0)
                return null;
            var piece = body.Part(cells);
            var at = body.transform.TransformPoint(body.End(cells));
            body.Cells &= ~cells;
            Pieces.Add(piece);
            piece.Solid.linearVelocity = speed;
            piece.Solid.angularVelocity = Round() * (2f + speed.magnitude * 1.6f);
            Blood?.Burst(at, body.TorsoTurn * way * 2.8f + speed * 0.3f, amount);
            m_Ends.Add((body, cells, 2.5f, way));
            body.Thump(0.25f);
            m_By?.Life?.Stained(0.7f);
            return piece;
        }

        HunterPiece Sever(int cells, Vector3 way, Vector3 speed, float amount = 0.7f) => Sever(Body, cells, way, speed, amount);

        void Finish(Vector3 speed)
        {
            m_Of.Life.Directed = false;
            Body.Stretch = 1f;
            m_Of.Life.Kill(Kind, speed);
            m_Of.Body.Face.Voice = 0f;
        }

        // Everything at once.
        void Shatter(Vector3 from, float speed)
        {
            foreach (var cells in new[] { HunterBody.Head, HunterBody.ArmL, HunterBody.ArmR, HunterBody.Hips, HunterBody.Trunk })
            {
                if ((Body.Cells & cells) == 0)
                    continue;
                var out_ = (Body.transform.TransformPoint(Body.End(cells)) - from).normalized + Round() * 0.7f + Vector3.up * 0.9f;
                Sever(cells, Vector3.up, out_.normalized * speed * Any(0.7f, 1.2f), 0.5f);
            }
            Blood?.Burst(from, Vector3.up * 4f, 1f, 1.1f);
            Blood?.Pool(from, 1.5f);
            m_Ends.Clear();
            Finish(Vector3.zero);
        }

        // Pleased with itself.
        IEnumerable<float> Gloat(float seconds = 1.1f)
        {
            Look(m_By, Mood.Happy);
            foreach (var p in For(seconds))
            {
                m_By.Body.Face.Voice = 0.5f * Mathf.Abs(Mathf.Sin(m_Clock * 9f));
                yield return p;
            }
            m_By.Body.Face.Voice = 0f;
        }

        // Its own way of flattening: squashed on the floor, spreading as it goes.
        void Flat(float thin)
        {
            var floor = m_Of.At;
            if (Physics.Raycast(m_Of.At + Vector3.up * 0.2f, Vector3.down, out var hit, 3f, HunterMover.Solid, QueryTriggerInteraction.Ignore))
                floor = hit.point;
            var wide = Mathf.Lerp(1.55f, 1f, thin);
            Body.Press(Body.transform.parent == null ? floor : Body.transform.parent.InverseTransformPoint(floor), new Vector3(wide, Mathf.Max(0.07f, thin), wide));
        }

        // ---- 1 to 27 ----

        IEnumerator Punched()
        {
            Seize();
            // Arms up in front of its face: it sits.
            var start = new Vector3(m_Of.At.x, m_Floor.y + Body.Sit + 0.01f, m_Of.At.z);
            for (var blow = 0; blow < 3; blow++)
            {
                var side = 1 - blow % 2;
                float out_ = side == 0 ? -1f : 1f;
                Rest(1 - side);
                Look(m_By, Mood.Angry);
                foreach (var p in For(0.38f))
                {
                    Stare();
                    Hand(side, To(out_ * 0.75f, 1.25f, -0.25f), Way(out_, 0.4f, 0f), Way(0f, 0.1f, 1f), 1f, 6f);
                    if (p > 0.5f)
                        Look(m_Of, blow == 0 ? Mood.Terror : Mood.Cry, 0.6f);
                    m_Victim.At = Vector3.Lerp(m_Victim.At, start, 0.08f);
                    m_Victim.Panic = 0.5f;
                    if (blow == 0)
                        Cover(0.75f);
                    else
                        m_Victim.Hands[0].Set = m_Victim.Hands[1].Set = false;
                    yield return null;
                }
                foreach (var _ in For(0.11f))
                {
                    Hand(side, Body.HeadAt + Way(out_ * 0.05f, 0f, 0.05f), Way(out_ * 0.3f, 1f, 0f), Way(0f, -0.1f, 1f), 1f, 13f);
                    yield return null;
                }
                var at = Body.HeadAt + Way(out_ * 0.09f, 0.02f, -0.10f);
                m_Of.Life.Hurt(HunterLife.Punch, at, Way(-out_ * 0.6f, 0.2f, 1f), 0.2f, HunterDeath.Punched);
                Blood?.Burst(at, Way(-out_ * 2f, 1.5f, 1f), 0.15f + 0.1f * blow);
                if (m_Of.Life.Dead)
                    break;
                Look(m_Of, Mood.Pain);
                m_Victim.At = start + Way(-out_ * 0.30f, -0.05f, 0.35f);
                m_Victim.Up = Way(-out_ * 0.45f, 1f, 0.35f);
                m_Victim.Look = Way(-out_ * 1.2f, 0.3f, 0.6f);
                foreach (var _ in For(0.30f))
                    yield return null;
                m_Victim.Up = Vector3.up;
            }
            m_Of.Life.Directed = false;
            Rest(0);
            Rest(1);
            m_Killer.At = To(0f, 1.15f, 0f);
            foreach (var _ in Gloat())
                yield return null;
        }

        IEnumerator NeckStretched()
        {
            foreach (var _ in PickUpBoth(1.15f, 1.05f))
                yield return null;
            var chest = To(0f, 1.05f, 1.05f);
            var pull = 0f;
            foreach (var p in For(2.3f))
            {
                Stare();
                m_Victim.Hands[0].Set = m_Victim.Hands[1].Set = false;
                m_Victim.Panic = 0.9f;
                m_Victim.At = chest;
                m_Victim.Look = Way(0f, 0.1f, -1f);
                // By fits and starts: it holds, it gives, it holds.
                pull = Mathf.Lerp(pull, Mathf.Max(0f, p - 0.18f) * 0.85f * (0.86f + 0.14f * Mathf.Sin(m_Clock * 9f)), 0.2f);
                Body.Neck = Vector3.up * pull;
                Look(m_Of, p < 0.2f ? Mood.Terror : Mood.Strangled);
                Look(m_By, p < 0.7f ? Mood.Hungry : Mood.Angry);
                Hand(0, chest + Way(-0.02f, -0.10f, -0.17f), Way(-0.2f, 0f, -1f), Way(0.5f, 0.9f, 0f), 0.8f, 9f);
                Hand(1, Body.HeadAt + Vector3.up * 0.20f + Way(0.03f, 0f, -0.05f), Way(0.1f, 1f, -0.15f), Way(-0.2f, 0f, 1f), 0.75f, 12f);
                if (p > 0.55f)
                    Blood?.Spray(Body.transform.TransformPoint(Body.End(HunterBody.Head)) + Vector3.up * pull * 0.3f, Round() * 0.8f, 0.25f);
                yield return null;
            }
            var head = Sever(HunterBody.Head, Vector3.up, Vector3.up, 0.9f);
            Body.Neck = Vector3.zero;
            head.Take(m_By.Body.Joint("HandR"));
            Finish(Way(0f, 0f, 0.6f));
            Rest(0);
            foreach (var _ in Gloat(1.6f))
            {
                // Holds it up and has a look at it; it looks back.
                Hand(1, To(0.35f, 1.75f, 1.0f), Way(0.1f, 1f, -0.15f), Way(-0.3f, 0f, 1f), 0.75f, 5f);
                m_Killer.Look = (Palm(1) - m_By.Body.HeadAt).normalized;
                yield return null;
            }
            head.Drop(Way(1.6f, 2.2f, 2f), Round() * 6f);
            Rest(1);
            foreach (var _ in For(0.8f))
                yield return null;
        }

        int Catch => m_By.Catch;

        IEnumerator Slammed()
        {
            var side = Catch;
            var out_ = side == 0 ? -1f : 1f;
            foreach (var _ in PickUp(side, To(out_ * 0.2f, 1.9f, 0.9f)))
                yield return null;
            for (var blow = 0; blow < 4; blow++)
            {
                var way = blow % 2 == 0 ? out_ : -out_;
                Look(m_By, Mood.Angry, 0.5f);
                var before = Vector3.zero;
                foreach (var p in For(0.42f))
                {
                    // Up over its head, then down with everything it has.
                    var turn = Mathf.Lerp(20f, 160f, p * p) * Mathf.Deg2Rad;
                    var grip = To(way * (0.15f + 1.05f * Mathf.Sin(turn * 0.5f)), 1.15f + 0.95f * Mathf.Cos(turn), 0.95f);
                    Hand(side, new Vector3(grip.x, Mathf.Max(grip.y, m_Floor.y + 0.28f), grip.z), Way(0f, 0.5f, -1f), Way(way, 0.2f, 0.6f), 1f, 12f);
                    Dangle(side);
                    var fist = Palm(side);
                    var flung = before == Vector3.zero ? Vector3.down : Vector3.ClampMagnitude((fist - before) / Mathf.Max(m_Dt, 0.001f) * -0.16f, 1.4f) + (fist - m_By.Body.Chest).normalized;
                    before = fist;
                    // It trails out behind the fist.
                    m_Victim.At = fist + flung.normalized * 0.52f;
                    m_Victim.At.y = Mathf.Max(m_Victim.At.y, m_Floor.y + 0.17f);
                    m_Victim.Up = -flung.normalized;
                    Look(m_Of, blow == 0 ? Mood.Terror : Mood.Pain, 0.9f);
                    yield return null;
                }
                Body.Thump(0.9f);
                var at = Body.Chest;
                Blood?.Burst(at, Vector3.up * 2.2f, 0.25f + 0.15f * blow, 1.2f);
                Blood?.Smear(at, Vector3.down, 0.5f + 0.18f * blow);
                Body.Mark(Body.OnSkin(at + Round() * 0.2f), 0.09f, blow < 2 ? 0.2f : 0.6f);
                Body.Face.Swollen[blow % 2] = 0.7f;
                foreach (var _ in For(0.13f))
                    yield return null;
            }
            Finish(Way(-out_ * 1.4f, 1.2f, 0.4f));
            Rest(side);
            Blood?.Pool(m_Of.At, 1.0f);
            foreach (var _ in Gloat())
                yield return null;
        }

        IEnumerator Stabbed()
        {
            foreach (var _ in PickUp(0, To(-0.30f, 1.75f, 1.05f)))
                yield return null;
            m_By.Body.Work = 1f;
            foreach (var p in For(0.55f))
            {
                Stare();
                Dangle(0);
                Look(m_Of, Mood.Cry, 0.8f);
                m_By.Body.Work = 1f;
                Blade(To(0.75f, 0.95f, 0.35f));
                yield return null;
            }
            foreach (var p in For(0.16f))
            {
                Dangle(0);
                Blade(Body.Chest + Way(0f, -0.06f, 0.05f), 13f);
                yield return null;
            }
            Pierce(1.05f);
            Look(m_Of, Mood.Strangled);
            foreach (var p in For(1.5f))
            {
                Stare();
                Look(m_By, Mood.Happy);
                m_By.Body.Work = 1f;
                m_Victim.Panic = 1f - p;
                // Up in the air on the end of it, shaking.
                m_Victim.Hands[1].Set = false;
                if (p < 0.12f) Dangle(0); else Rest(0);
                var at = To(0.12f, Mathf.Lerp(1.15f, 1.75f, Ease(Mathf.Min(1f, p * 1.8f))), 1.15f);
                Blade(at, 7f);
                m_Victim.At = m_By.Body.Tip + Vector3.up * 0.06f + Round() * 0.018f;
                m_Victim.Up = Way(0f, 1f, 0.25f * p);
                Blood?.Spray(m_By.Body.Tip + Way(0f, 0f, 0.15f), Way(Any(-1f, 1f), 0.8f, 2.6f), 0.7f * (1f - 0.5f * p));
                if (p > 0.7f)
                    Look(m_Of, Mood.Dead);
                yield return null;
            }
            m_By.Body.Work = 0f;
            Finish(Way(0.5f, 0.6f, 2.0f));
            Blood?.Pool(To(0.1f, 0f, 1.4f), 0.9f);
            foreach (var _ in Gloat())
            {
                Rest(1);
                yield return null;
            }
        }

        // Right through: a hole in front, another behind.
        void Pierce(float deep)
        {
            Body.Mark("Waist", new Vector3(0f, 0.05f, 0.14f), 0.085f, deep);
            Body.Mark("Waist", new Vector3(0f, 0.05f, -0.14f), 0.085f, deep);
            Blood?.Burst(Body.Chest, Way(0f, 1f, 3.5f), 0.7f);
            Body.Thump(0.5f);
            m_By.Life.Stained(0.8f);
        }

        IEnumerator HeadSawn()
        {
            foreach (var _ in PickUp(0, To(-0.35f, 1.55f, 1.0f)))
                yield return null;
            foreach (var p in For(0.6f))
            {
                Stare();
                Dangle(0, 0.01f);
                Look(m_Of, Mood.Cry, 0.9f);
                m_By.Body.Work = 1f;
                Blade(Body.transform.TransformPoint(Body.End(HunterBody.Head)) + Way(0.55f, 0.02f, 0f));
                yield return null;
            }
            foreach (var p in For(1.0f))
            {
                Stare();
                Dangle(0, 0.01f);
                m_By.Body.Work = 1f;
                Look(m_Of, Mood.Terror, 1f);
                Look(m_By, Mood.Angry);
                var neck = Body.transform.TransformPoint(Body.End(HunterBody.Head));
                Blade(neck + Way(Mathf.Lerp(0.26f, 0.0f, p), 0.02f, 0f) + Round() * 0.012f, 9f);
                Body.Mark("Neck", new Vector3(-0.09f + 0.12f * p, 0.03f, 0.06f), 0.05f, 0.9f);
                Blood?.Spray(neck + Way(0.08f, 0f, -0.05f), Way(1.8f, Any(0f, 1.8f), Any(-1.6f, 0.6f)), 0.9f);
                yield return null;
            }
            Sever(HunterBody.Head, Vector3.up, Way(-0.7f, 1.9f, -0.7f), 0.9f);
            Look(m_Of, Mood.Shock);
            foreach (var p in For(0.9f))
            {
                // The rest hangs there a moment longer, and the head looks up at it.
                Dangle(0, 0.05f);
                m_Victim.Panic = 0.3f * (1f - p);
                m_By.Body.Work = 1f - p;
                Hand(1, To(0.8f, 0.9f, 0.4f), Way(1f, 0.3f, 0f), Way(0f, 0f, 1f), 0.6f, 4f);
                yield return null;
            }
            Finish(Vector3.zero);
            Rest(0);
            Rest(1);
            foreach (var _ in Gloat())
                yield return null;
        }

        IEnumerator HeadBitten()
        {
            foreach (var _ in PickUpBoth(1.35f, 1.15f))
                yield return null;
            // Squeezed first, till the bones show.
            Body.Mark("Fore2L", Vector3.zero, 0.075f, 1.05f);
            Body.Mark("Fore2R", Vector3.zero, 0.075f, 1.05f);
            Body.Mark("ForeL", Vector3.zero, 0.09f, 0.2f);
            Body.Mark("ForeR", Vector3.zero, 0.09f, 0.2f);
            Vector3 Mouth() => m_By.Body.Joint("Jaw").position + m_By.Body.HeadTurn * new Vector3(0f, 0.02f, 0.26f) * m_Scale;
            foreach (var p in For(0.9f))
            {
                Stare();
                Look(m_Of, Mood.Cry, 1f);
                Look(m_By, Mood.Hungry);
                Spread(1.40f, 0.36f, 1.15f);
                Blood?.Spray(Palm(Any(0f, 1f) < 0.5f ? 0 : 1), Vector3.down * 0.6f, 0.2f);
                yield return null;
            }
            foreach (var p in For(0.55f))
            {
                m_By.Body.Face.Mouth = new HunterVoice.Mouth { Scream = 1f, Loud = 1f, Open = 1f };
                m_Killer.Look = (Body.HeadAt - m_By.Body.HeadAt).normalized;
                Look(m_Of, Mood.Terror, 1f);
                Spread(1.40f, 0.36f, 1.15f);
                // In it goes, face first.
                m_Victim.At = Vector3.Lerp(m_Victim.At, Mouth() + Vector3.down * 0.30f + Way(0f, 0f, 0.10f), Ease(p));
                yield return null;
            }
            m_By.Body.Face.Mouth = default;
            Look(m_By, Mood.Angry);
            Body.Cells &= ~HunterBody.Head;
            Blood?.Burst(Mouth(), Way(0f, 0.8f, 2.4f), 1f, 0.9f);
            m_Ends.Add((Body, HunterBody.Head, 2.5f, Vector3.up));
            m_By.Life.Stained(1f);
            Body.Thump(0.6f);
            foreach (var p in For(1.7f))
            {
                // Chews.
                Look(m_By, Mood.Hungry);
                m_By.Body.Face.Voice = 0.75f * Mathf.Max(0f, Mathf.Sin(m_Clock * 12f));
                m_Killer.Look = Way(0.35f * Mathf.Sin(m_Clock * 2f), 0.1f, 1f);
                Spread(1.05f, 0.36f, 1.15f, 4f);
                m_Victim.Panic = 0f;
                if (Any(0f, 1f) < 0.5f)
                    Blood?.Spray(Mouth(), Way(Any(-0.5f, 0.5f), 0f, 0.7f), 0.5f);
                yield return null;
            }
            Finish(Way(0f, 0f, 0.8f));
            Rest(0);
            Rest(1);
            foreach (var _ in Gloat())
                yield return null;
        }

        IEnumerator Hammered()
        {
            Seize();
            var start = m_Of.At;
            Look(m_By, Mood.Angry);
            foreach (var p in For(0.75f))
            {
                Stare();
                // Both hands over its head, for all the good it does.
                Look(m_Of, p < 0.35f ? Mood.Shock : Mood.Cry, 0.7f);
                Cover(0.9f);
                m_Victim.At = start + Vector3.down * 0.09f;
                Hand(1, To(0.35f, 2.35f, 0.1f), Way(0f, 0.3f, -1f), Way(0f, 1f, 0.2f), 1f, 4f);
                yield return null;
            }
            foreach (var p in For(0.12f))
            {
                Hand(1, start + Vector3.down * 0.25f - Way(0f, 0f, 0.35f), Way(0f, 1f, 0f), Way(0f, -0.15f, 1f), 1f, 16f);
                yield return null;
            }
            Smash(start);
            foreach (var p in For(0.5f))
            {
                Flat(0f);
                yield return null;
            }
            foreach (var p in Gloat(1.7f))
            {
                Flat(0f);
                if (p < 0.6f)
                    Hand(1, To(0.5f, 1.2f, 0.7f), Way(0f, 0.8f, -0.4f), Way(0f, 0f, 1f), 1f, 3f);
                else
                    Rest(1);
                m_Killer.Look = (start - m_By.Body.HeadAt).normalized;
                yield return null;
            }
        }

        // Hands over its own head.
        void Cover(float much)
        {
            for (var side = 0; side < 2; side++)
            {
                var out_ = side == 0 ? -1f : 1f;
                m_Victim.Hands[side] = new HunterMover.Hold { Set = true, At = Body.HeadAt + Body.HeadTurn * new Vector3(out_ * 0.10f, 0.23f, 0.05f) * much, Up = Vector3.up, Point = Body.HeadTurn * new Vector3(-out_, 0.2f, 0.3f), Grip = 0.2f, Hertz = 8f };
            }
        }

        void Smash(Vector3 at)
        {
            Blood?.Burst(at + Vector3.down * 0.35f, Vector3.up * 2.4f, 1f, 1.8f);
            for (var i = 0; i < 9; i++)
                Blood?.Smear(at + Quaternion.Euler(0f, i * 40f, 0f) * Vector3.forward * Any(0.3f, 1.0f), Vector3.down, Any(0.25f, 0.6f));
            Blood?.Pool(at, 1.5f);
            m_By?.Life?.Stained(1f);
            Finish(Vector3.zero);
            Flat(0f);
        }

        // From where it is to `to`, spinning, in this many seconds.
        IEnumerable<float> Fly(Vector3 to, float seconds, float turns, float high)
        {
            var from = m_Of.At;
            var across = Vector3.Cross(Vector3.up, to - from).normalized;
            m_Victim.Hands[0].Set = m_Victim.Hands[1].Set = false;
            (m_Victim.Panic, m_Victim.Hertz) = (1f, 24f);
            foreach (var p in For(seconds))
            {
                m_Victim.At = Vector3.Lerp(from, to, p) + Vector3.up * (4f * high * p * (1f - p));
                m_Victim.Up = Quaternion.AngleAxis(360f * turns * p, across) * Vector3.up;
                m_Victim.Look = Quaternion.AngleAxis(360f * turns * p, across) * (Quaternion.Euler(0f, m_Victim.Yaw, 0f) * Vector3.forward);
                yield return p;
            }
        }

        IEnumerator ThrownAtWall()
        {
            var side = Catch;
            float out_ = side == 0 ? -1f : 1f;
            foreach (var _ in PickUp(side, To(out_ * 0.3f, 1.7f, 0.9f)))
                yield return null;
            // Turns to the wall with it.
            var to = Vector3.ProjectOnPlane(m_Stage.Wall - m_Floor, Vector3.up);
            var goal = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            var from = m_Yaw;
            foreach (var p in For(0.6f))
            {
                m_Yaw = Mathf.LerpAngle(from, goal, Ease(p));
                m_Ahead = Quaternion.Euler(0f, m_Yaw, 0f);
                (m_Killer.Yaw, m_Killer.Look, m_Victim.Yaw) = (m_Yaw, m_Ahead * Vector3.forward, m_Yaw + 180f);
                Rest(1 - side);
                Hand(side, To(out_ * 0.65f, 1.85f, Mathf.Lerp(0.6f, -0.5f, Ease(p))), Way(0f, 0.3f, -1f), Way(0f, 0.6f, 0.4f), 1f, 6f);
                Dangle(side, 0.05f);
                Look(m_By, Mood.Angry);
                yield return null;
            }
            foreach (var _ in For(0.13f))
            {
                Hand(side, To(out_ * 0.15f, 1.6f, 1.3f), Way(0f, 1f, 0f), Way(0f, 0f, 1f), 0f, 13f);
                Dangle(side, 0.05f);
                yield return null;
            }
            var hit = m_Stage.Wall + m_Stage.WallOut * 0.17f;
            foreach (var _ in Fly(hit, Mathf.Clamp(Vector3.Distance(m_Of.At, hit) / 13f, 0.18f, 0.6f), 0.5f, 0.15f))
                yield return null;
            Look(m_Of, Mood.Pain);
            Body.Thump(1f);
            for (var i = 0; i < 6; i++)
                Blood?.Smear(hit + Vector3.ProjectOnPlane(Round(), m_Stage.WallOut) * 0.45f, -m_Stage.WallOut, Any(0.35f, 0.8f));
            Blood?.Smear(hit, -m_Stage.WallOut, 1.2f);
            Blood?.Burst(hit, m_Stage.WallOut * 2.5f + Vector3.up, 0.8f, 1.0f);
            Body.Mark("Waist", new Vector3(0f, 0f, -0.14f), 0.12f, 0.6f);
            Body.Mark("Crown", new Vector3(0f, 0.1f, -0.10f), 0.09f, 0.8f);
            Body.Face.Swollen[0] = 0.8f;
            // Sticks there, then slides.
            var down = Vector3.ProjectOnPlane(-m_Stage.WallOut, Vector3.up);
            (m_Victim.Yaw, m_Victim.Up, m_Victim.Look, m_Victim.Panic) = (Mathf.Atan2(-down.x, -down.z) * Mathf.Rad2Deg, Vector3.up, m_Stage.WallOut + Vector3.down * 0.4f, 0.25f);
            Rest(side);
            var low = Mathf.Max(m_Floor.y + 0.46f, 0f);
            var smear = 0f;
            foreach (var p in For(1.9f))
            {
                Look(m_By, Mood.Happy);
                Look(m_Of, p < 0.35f ? Mood.Dizzy : Mood.Dead);
                m_Victim.At = new Vector3(hit.x, Mathf.Lerp(hit.y, low, Mathf.Pow(Mathf.Clamp01(p * 1.25f - 0.25f), 1.6f)), hit.z);
                if ((smear -= m_Dt) < 0f && p > 0.2f)
                {
                    smear = 0.07f;
                    Blood?.Smear(m_Of.At + Round() * 0.05f, -m_Stage.WallOut, 0.34f);
                }
                yield return null;
            }
            Finish(m_Stage.WallOut * 0.9f);
            Blood?.Pool(m_Of.At + m_Stage.WallOut * 0.2f, 1.1f);
            foreach (var _ in For(1.0f))
                yield return null;
        }

        // Both arms pulled till they come away; it keeps them.
        IEnumerable<float> PullArms(float seconds, HunterPiece[] arms)
        {
            foreach (var p in For(seconds))
            {
                Stare();
                Look(m_Of, p < 0.5f ? Mood.Terror : Mood.Pain, 1f);
                Look(m_By, Mood.Angry);
                Spread(1.45f, 0.30f / m_Scale + 0.42f * p * p + 0.02f * Mathf.Sin(m_Clock * 30f), 1.10f);
                if (p > 0.6f)
                    Blood?.Spray(Body.Shoulder(Any(0f, 1f) < 0.5f ? 0 : 1), Round(), 0.4f);
                yield return p;
            }
            for (var side = 0; side < 2; side++)
            {
                var way = side == 0 ? Vector3.left : Vector3.right;
                arms[side] = Sever(HunterBody.Limb(side), way, Vector3.zero, 0.8f);
                arms[side].Take(m_By.Body.Joint(side == 0 ? "HandR" : "HandL"));
                m_Victim.Hands[side].Set = false;
            }
        }

        IEnumerator ArmsThenKilled()
        {
            foreach (var _ in PickUpBoth(1.45f, 1.10f))
                yield return null;
            var arms = new HunterPiece[2];
            foreach (var _ in PullArms(1.1f, arms))
                yield return null;
            var from = m_Of.At;
            var stand = new Vector3(from.x, m_Floor.y + Body.Sit, from.z);
            foreach (var p in For(1.5f))
            {
                // A bean with a face, on the floor.
                var q = Mathf.Clamp01(p * 5f);
                m_Victim.At = Vector3.Lerp(from, stand, q * q) + (p > 0.2f ? Way(0.05f * Mathf.Sin(m_Clock * 11f), 0f, 0f) : Vector3.zero);
                m_Victim.Up = Way(0.16f * Mathf.Sin(m_Clock * 11f), 1f, 0f);
                Look(m_Of, p < 0.25f ? Mood.Shock : Mood.Cry, 1f);
                Look(m_By, Mood.Happy);
                Hand(0, To(-0.75f, 1.5f, 0.8f), Way(-0.4f, 0.3f, -1f), Way(0.35f, 0.4f, 1f), 1f, 4f);
                Hand(1, To(0.75f, 1.5f, 0.8f), Way(0.4f, 0.3f, -1f), Way(-0.35f, 0.4f, 1f), 1f, 4f);
                Stare();
                yield return null;
            }
            arms[1].Drop(Way(-2.5f, 2f, 1f), Round() * 8f);
            foreach (var p in For(0.35f))
            {
                Hand(1, To(0.3f, 2.3f, 0.3f), Way(0f, 0.5f, -1f), Way(0f, 1f, 0.3f), 1f, 6f);
                yield return null;
            }
            arms[0].Drop(Way(2.5f, 2f, 1f), Round() * 8f);
            foreach (var _ in For(0.12f))
            {
                Hand(1, stand + Vector3.down * 0.2f, Way(0f, 1f, 0f), Way(0f, -0.2f, 1f), 1f, 16f);
                yield return null;
            }
            Smash(stand);
            foreach (var p in Gloat(1.6f))
            {
                Flat(0.12f);
                Rest(0);
                if (p > 0.3f)
                    Rest(1);
                yield return null;
            }
        }

        IEnumerator PulledInHalf()
        {
            foreach (var _ in PickUpBoth(1.35f, 1.05f))
                yield return null;
            var middle = To(0f, 1.25f, 1.10f);
            var pull = 0f;
            foreach (var p in For(1.9f))
            {
                Stare();
                m_Victim.Hands[0].Set = m_Victim.Hands[1].Set = false;
                pull = Mathf.Lerp(pull, Mathf.Max(0f, p - 0.2f) * (0.9f + 0.1f * Mathf.Sin(m_Clock * 11f)), 0.25f);
                Body.Stretch = 1f + 1.1f * pull;
                // Laid across, a hand at each end.
                m_Victim.Up = Vector3.Slerp(Vector3.up, Way(1f, 0.12f, 0f), Ease(Mathf.Clamp01(p * 4f)));
                m_Victim.At = middle + Way(0.12f + 0.12f * pull, 0f, 0f);
                m_Victim.Look = Way(0.2f, 0.1f, -1f);
                Look(m_Of, p < 0.3f ? Mood.Terror : p < 0.7f ? Mood.Strangled : Mood.Pain, 1f);
                Look(m_By, Mood.Angry);
                var hips = Body.transform.TransformPoint(Body.Joint("Hips").localPosition);
                Hand(0, hips + Way(-0.08f, 0.02f, -0.14f), Way(-0.3f, 0.2f, -1f), Way(0.2f, 0.9f, 0f), 0.9f, 12f);
                Hand(1, m_Of.At + Way(0.02f, 0f, -0.16f), Way(0.3f, 0.2f, -1f), Way(-0.2f, 0.9f, 0f), 0.9f, 12f);
                if (p > 0.5f)
                {
                    Body.Mark("Belly", new Vector3(Any(-0.1f, 0.1f), 0.05f, 0.12f), 0.05f, 0.9f);
                    Blood?.Spray((hips + m_Of.At) / 2f, Round() * 1.5f, 0.5f);
                }
                yield return null;
            }
            Body.Stretch = 1.1f;
            var low = Sever(HunterBody.Hips, Vector3.down, Vector3.zero, 1f);
            low.Take(m_By.Body.Joint("HandL"));
            foreach (var p in For(1.2f))
            {
                Hand(0, To(-0.85f, 1.35f, 0.9f), Way(-0.3f, 0.2f, -1f), Way(0.2f, 0.9f, 0f), 0.9f, 8f);
                Hand(1, To(0.75f, 1.45f, 0.9f), Way(0.3f, 0.2f, -1f), Way(-0.2f, 0.9f, 0f), 0.9f, 8f);
                m_Victim.At = Palm(1) + Way(0f, 0f, 0.10f);
                m_Victim.Look = Way(-1f, -0.3f, -0.4f);
                m_Victim.Panic = 0.6f * (1f - p);
                Look(m_Of, p < 0.5f ? Mood.Shock : Mood.Dead);
                Look(m_By, Mood.Happy, 0.4f);
                yield return null;
            }
            low.Drop(Way(-2.2f, 1.5f, 1f), Round() * 5f);
            Finish(Way(1.6f, 1.2f, 0.8f));
            foreach (var _ in Gloat(1.2f))
            {
                Rest(0);
                Rest(1);
                yield return null;
            }
        }

        IEnumerator SawnInHalf()
        {
            foreach (var _ in PickUp(0, To(-0.30f, 1.60f, 1.05f)))
                yield return null;
            foreach (var p in For(0.55f))
            {
                Stare();
                Dangle(0, 0.01f);
                m_By.Body.Work = 1f;
                Look(m_Of, Mood.Cry, 1f);
                Blade(Body.HeadAt + Vector3.up * 0.62f);
                m_Victim.Look = Way(0f, 0.9f, -0.8f);
                yield return null;
            }
            foreach (var p in For(1.5f))
            {
                Dangle(0, 0.008f);
                m_By.Body.Work = 1f;
                m_Victim.Look = Way(0f, 0.2f, -1f);
                Look(m_Of, p < 0.35f ? Mood.Terror : Mood.Strangled, 1f);
                Look(m_By, Mood.Angry);
                var at = Vector3.Lerp(Body.HeadAt + Vector3.up * 0.30f, Body.transform.TransformPoint(Body.Joint("Hips").localPosition), p);
                Blade(at + Way(0f, 0f, -0.06f) + Round() * 0.01f, 9f);
                var rest = Vector3.Lerp(new Vector3(0f, 1.05f, 0.05f), new Vector3(0f, 0.15f, 0.10f), p);
                Body.Mark(rest, 0.055f, 0.95f);
                Blood?.Spray(at, Way(Any(-1.4f, 1.4f), Any(1f, 2.6f), -0.8f), 0.95f);
                yield return null;
            }
            // It hangs by its right wrist: the left half goes.
            Sever(HunterBody.Lefts, Vector3.left, Way(1.0f, 0.6f, 0.3f), 1f);
            foreach (var p in For(1.1f))
            {
                Dangle(0, 0.03f);
                Look(m_Of, p < 0.4f ? Mood.Shock : Mood.Dead);
                Look(m_By, Mood.Happy);
                m_By.Body.Work = 1f - p;
                m_Victim.Panic = 0f;
                Hand(1, To(0.8f, 1.0f, 0.5f), Way(1f, 0.3f, 0f), Way(0f, 0f, 1f), 0.6f, 4f);
                yield return null;
            }
            Finish(Way(-0.6f, 0f, 0.4f));
            Blood?.Pool(To(0f, 0f, 1.1f), 1.2f);
            foreach (var _ in Gloat())
            {
                Rest(0);
                Rest(1);
                yield return null;
            }
        }

        IEnumerator SawInside()
        {
            foreach (var _ in PickUp(0, To(-0.30f, 1.65f, 1.05f)))
                yield return null;
            Vector3 Belly() => Body.transform.TransformPoint(Body.Joint("Belly").localPosition);
            // Nothing turns yet. In it goes, slowly.
            foreach (var p in For(1.2f))
            {
                Stare();
                Dangle(0, 0.01f);
                m_By.Body.Work = 0f;
                Blade(Vector3.Lerp(To(0.5f, 0.9f, 0.55f), Belly(), Ease(Mathf.Clamp01(p * 1.3f))), 6f);
                Look(m_Of, p < 0.6f ? Mood.Scared : Mood.Shock);
                Look(m_By, Mood.Hungry);
                yield return null;
            }
            Pierce(0.95f);
            foreach (var p in For(0.7f))
            {
                // It looks down. It looks up. The monster smiles.
                Dangle(0, 0.004f);
                Blade(Belly(), 10f);
                m_Victim.Look = p < 0.55f ? Way(0f, -1f, -0.5f) : (m_By.Body.HeadAt - Body.HeadAt).normalized;
                Look(m_Of, Mood.Shock);
                Look(m_By, Mood.Happy);
                yield return null;
            }
            foreach (var p in For(1.3f))
            {
                m_By.Body.Work = 1f;
                Dangle(0, 0.01f);
                m_Victim.At += Round() * 0.045f;
                m_Victim.Look = (Way(0f, 0.3f, -1f) + Round() * 0.5f).normalized;
                Blade(Belly() + Round() * 0.02f, 12f);
                Look(m_Of, Mood.Strangled, 1f);
                Body.Mark("Belly", new Vector3(Any(-0.13f, 0.13f), 0.06f, 0.11f), 0.05f, 0.95f);
                Blood?.Spray(Belly(), Round() * 3.2f + Vector3.up, 1f);
                yield return null;
            }
            Sever(HunterBody.Hips, Vector3.down, Way(0.6f, 0.5f, 1.2f), 1f);
            foreach (var p in For(0.9f))
            {
                Dangle(0, 0.05f);
                m_Victim.Panic = 0f;
                m_By.Body.Work = 1f - p;
                Look(m_Of, Mood.Dead);
                Hand(1, To(0.8f, 1.0f, 0.5f), Way(1f, 0.3f, 0f), Way(0f, 0f, 1f), 0.6f, 4f);
                yield return null;
            }
            Finish(Way(-0.6f, 0f, 0.6f));
            foreach (var _ in Gloat())
            {
                Rest(0);
                Rest(1);
                yield return null;
            }
        }

        // Lifted by the top of the head, both arms free: for as long as they last.
        void ByTheHead(Vector3 at)
        {
            Hand(0, at + Vector3.up * 0.30f, Way(-0.2f, 1f, -0.2f), Way(0.3f, -0.1f, 1f), 0.7f, 7f);
            m_Victim.At = Palm(0) + Vector3.down * 0.47f + Way(0.02f, 0f, 0.05f);
            m_Victim.Up = Vector3.up;
        }

        IEnumerator ArmByArm()
        {
            Look(m_By, Mood.Hungry);
            var start = m_Of.At;
            foreach (var p in For(0.3f))
            {
                Stare();
                Look(m_Of, Mood.Terror, 0.8f);
                Hand(0, start + Vector3.up * 0.55f, Way(-0.2f, 1f, -0.2f), Way(0.3f, -0.1f, 1f), 0f, 8f);
                yield return null;
            }
            Seize();
            var at = To(-0.05f, 1.25f, 1.10f);
            foreach (var p in For(0.6f))
            {
                Stare();
                ByTheHead(Vector3.Lerp(start, at, Ease(p)));
                yield return null;
            }
            // Its left arm is on the killer's right.
            for (var turn = 0; turn < 2; turn++)
            {
                var side = turn;
                var way = side == 0 ? 1f : -1f;
                foreach (var p in For(0.55f))
                {
                    Stare();
                    ByTheHead(at);
                    m_By.Body.Work = 1f;
                    Look(m_By, Mood.Happy);
                    Look(m_Of, Mood.Cry, 1f);
                    Blade(Body.Shoulder(side) + Way(way * 0.10f, 0.45f, 0f));
                    yield return null;
                }
                foreach (var p in For(0.75f))
                {
                    ByTheHead(at);
                    m_By.Body.Work = 1f;
                    var shoulder = Body.Shoulder(side);
                    Blade(shoulder + Way(way * 0.05f, Mathf.Lerp(0.20f, -0.05f, p), 0f) + Round() * 0.01f, 9f);
                    m_Victim.Look = Way(way, -0.1f, -0.5f);
                    Look(m_Of, Mood.Terror, 1f);
                    Body.Mark(side == 0 ? "UpL" : "UpR", new Vector3(0f, 0.05f - 0.08f * p, 0.03f), 0.05f, 0.9f);
                    Blood?.Spray(shoulder, Way(way * 1.6f, Any(0f, 2f), Any(-1f, 1f)), 0.9f);
                    yield return null;
                }
                Sever(HunterBody.Limb(side), side == 0 ? Vector3.left : Vector3.right, Way(way * 0.8f, 0.4f, -0.2f), 0.8f);
                Look(m_Of, Mood.Shock);
                foreach (var p in For(0.35f))
                {
                    ByTheHead(at);
                    yield return null;
                }
            }
            var from = m_Of.At;
            var sit = new Vector3(from.x, m_Floor.y + Body.Sit, from.z);
            foreach (var p in For(1.6f))
            {
                // Put down, like something finished. It rocks, and cries, and slows.
                Rest(0);
                Hand(1, To(0.8f, 0.9f, 0.5f), Way(1f, 0.3f, 0f), Way(0f, 0f, 1f), 0.6f, 4f);
                m_By.Body.Work = 0f;
                m_Victim.At = Vector3.Lerp(from, sit, Mathf.Clamp01(p * 5f) * Mathf.Clamp01(p * 5f));
                m_Victim.Up = Way(0.2f * Mathf.Sin(m_Clock * 6f) * (1f - p), 1f, 0f);
                Look(m_Of, p < 0.75f ? Mood.Cry : Mood.Dead, 0.9f * (1f - p));
                Stare();
                Look(m_By, Mood.Happy);
                yield return null;
            }
            Finish(Way(0.5f, 0f, 0.9f));
            Blood?.Pool(sit, 1.2f);
            foreach (var _ in Gloat(0.9f))
            {
                Rest(1);
                yield return null;
            }
        }

        IEnumerator SlicedInAir()
        {
            foreach (var _ in PickUp(0, To(-0.2f, 1.2f, 1.0f)))
                yield return null;
            // Up it goes.
            foreach (var _ in For(0.12f))
            {
                Hand(0, To(-0.1f, 1.9f, 1.05f), Way(0f, 0.2f, -1f), Way(0f, 0.5f, 1f), 0f, 13f);
                Dangle(0);
                yield return null;
            }
            Rest(0);
            var top = To(0f, 2.05f, 1.35f);
            foreach (var p in Fly(top, 0.62f, 0.95f, 0.5f))
            {
                Look(m_Of, Mood.Terror, 1f);
                Look(m_By, Mood.Angry);
                m_Killer.Look = (m_Of.At - m_By.Body.HeadAt).normalized;
                m_By.Body.Work = 1f;
                Hand(1, To(1.05f, 1.75f, 0.1f), Way(0.5f, 0.6f, -0.5f), Way(0.8f, 0.5f, 0.3f), 0f, 6f);
                yield return null;
            }
            foreach (var _ in For(0.09f))
            {
                Hand(1, To(-0.55f, 1.55f, 1.25f), Way(0.2f, 0.9f, 0f), Way(-0.6f, 0f, 1f), 0f, 16f);
                m_Victim.At = top;
                yield return null;
            }
            // Clean through, twice, before any of it has started to fall.
            Look(m_Of, Mood.Shock);
            Sever(HunterBody.Hips, Vector3.down, Way(1.6f, 0.8f, 0.4f), 0.9f);
            Blood?.Burst(top, Way(-3f, 0.5f, 0.6f), 0.8f, 0.4f);
            foreach (var p in For(0.14f))
            {
                m_Victim.At = top + Way(-0.12f, 0.06f, 0f) * p;
                Hand(1, To(0.35f, 2.3f, 1.2f), Way(0.2f, 0.9f, 0f), Way(-0.2f, 0.6f, 1f), 0f, 16f);
                yield return null;
            }
            Sever(HunterBody.Head, Vector3.up, Way(-0.6f, 2.0f, -0.8f), 0.8f);
            Finish(Way(-1.4f, 1.0f, 0.5f));
            Blood?.Burst(top, Way(2f, 2f, 0.4f), 0.6f, 0.6f);
            foreach (var p in Gloat(1.7f))
            {
                if (p > 0.25f)
                    Rest(1);
                yield return null;
            }
        }

        IEnumerator Skewered()
        {
            // A tool in one hand: the arms go one after the other, twisted off.
            foreach (var _ in PickUp(0, To(-0.35f, 1.65f, 1.05f)))
                yield return null;
            var first = 1;
            foreach (var p in For(0.8f))
            {
                Stare();
                Dangle(0, 0.03f);
                m_Victim.At += Vector3.down * (0.35f * p * p);
                Look(m_Of, Mood.Pain, 1f);
                Look(m_By, Mood.Angry);
                Hand(1, m_Of.At + Way(0.18f, 0f, -0.1f), Way(0.6f, 0.2f, -1f), Way(-0.3f, 0.6f, 1f), 1f, 7f);
                yield return null;
            }
            var arm = Sever(HunterBody.Limb(first), Vector3.right, Way(-1.6f, 1.4f, 0.3f), 0.8f);
            m_Victim.Hands[first].Set = false;
            var hold = m_Of.At;
            foreach (var p in For(0.45f))
            {
                // By the scruff, and the other one.
                Look(m_Of, Mood.Shock);
                Hand(0, hold + Vector3.up * 0.42f, Way(-0.2f, 1f, -0.2f), Way(0.3f, -0.1f, 1f), 0.8f, 8f);
                m_Victim.At = hold;
                Hand(1, To(0.85f, 1.35f, 0.7f), Way(1f, 0.3f, 0f), Way(0f, 0f, 1f), 1f, 8f);
                yield return null;
            }
            Sever(HunterBody.Limb(1 - first), Vector3.left, Way(1.8f, 1.2f, 0.4f), 0.8f);
            foreach (var p in For(0.4f))
            {
                Look(m_Of, Mood.Cry, 1f);
                m_Victim.At = hold;
                Blade(hold + Vector3.down * 0.75f + Way(0f, 0f, -0.1f), 7f);
                yield return null;
            }
            foreach (var _ in For(0.12f))
            {
                Blade(hold + Vector3.up * 0.02f, 14f);
                yield return null;
            }
            Pierce(1.05f);
            Rest(0);
            foreach (var p in For(2.6f))
            {
                // Round and round, on the spit.
                m_By.Body.Work = 1f;
                Blade(To(0.15f, 1.55f, 1.1f), 6f);
                m_Victim.At = m_By.Body.Tip + Vector3.up * 0.08f;
                m_Victim.Yaw = m_Yaw + 180f + 720f * p;
                (m_Victim.Look, m_Victim.Panic) = (Quaternion.Euler(0f, m_Victim.Yaw, 0f) * Vector3.forward, 0f);
                m_Victim.Hertz = 24f;
                Look(m_Of, p < 0.35f ? Mood.Strangled : p < 0.6f ? Mood.Dizzy : Mood.Dead);
                Look(m_By, Mood.Hungry, 0.4f);
                m_Killer.Look = (Body.HeadAt - m_By.Body.HeadAt).normalized;
                Blood?.Spray(m_Of.At, Quaternion.Euler(0f, m_Victim.Yaw, 0f) * new Vector3(1.8f, 0.2f, 0f), 0.6f * (1f - p));
                yield return null;
            }
            m_By.Body.Work = 0f;
            Finish(Way(0.6f, 0.4f, 1.6f));
            foreach (var _ in Gloat())
            {
                Rest(1);
                yield return null;
            }
        }

        // Out of the small body comes a large one. Whatever was its head falls off and lies there.
        IEnumerable<float> Change(HunterMover from, HunterMover into, bool keepHead)
        {
            var at = from.At;
            var floor = Physics.Raycast(at, Vector3.down, out var hit, 4f, HunterMover.Solid, QueryTriggerInteraction.Ignore) ? hit.point : at + Vector3.down * from.Body.Stand;
            if (keepHead)
                Sever(from.Body, HunterBody.Head, Vector3.up, Way(0.9f, 2.6f, -0.9f), 0.9f);
            foreach (var arm in new[] { HunterBody.ArmL, HunterBody.ArmR, HunterBody.Hips })
                Sever(from.Body, arm, Vector3.up, (Round() + Vector3.up).normalized * 2.6f, 0.5f);
            from.Body.Cells = 0;
            m_Ends.Clear();
            Blood?.Burst(at, Vector3.up * 3f, 1f, 1.4f);
            Blood?.Pool(at, 1.2f);
            var pose = new HunterMover.Pose { Yaw = into.Yaw, Hertz = 9f, Look = Quaternion.Euler(0f, into.Yaw, 0f) * Vector3.forward };
            into.Life.Directed = true;
            into.Take(pose);
            foreach (var p in For(0.75f))
            {
                // By jerks, limb by limb.
                var size = Mathf.Lerp(0.38f, 1f, Mathf.Clamp01(Ease(p) + 0.08f * Mathf.Sin(m_Clock * 40f) * (1f - p)));
                into.Body.Grow(size);
                pose.At = floor + Vector3.up * (into.Body.Stand * Mathf.Lerp(0.75f, 1f, p));
                var turn = Quaternion.Euler(0f, into.Yaw, 0f);
                for (var side = 0; side < 2; side++)
                    pose.Hands[side] = new HunterMover.Hold { Set = true, Down = p > 0.6f, At = floor + turn * new Vector3(side == 0 ? -0.75f : 0.75f, 0.5f * Mathf.Max(0f, 0.6f - p), 0.35f) * size, Up = Vector3.up, Point = turn * Vector3.forward };
                into.Body.Face.Now = Mood.Angry;
                into.Body.Face.Mouth = new HunterVoice.Mouth { Scream = p, Loud = p, Open = 1f };
                pose.Look = turn * new Vector3(0f, 0.35f * p, 1f);
                into.Life.Stained(0.9f);
                yield return p;
            }
            into.Body.Grow(1f);
            into.Body.Face.Mouth = default;
        }

        IEnumerator Infected()
        {
            foreach (var _ in PickUp(Catch, To(Catch == 0 ? -0.2f : 0.2f, 1.75f, 1.0f)))
                yield return null;
            foreach (var p in For(0.6f))
            {
                // One bite, in the shoulder.
                Dangle(Catch, 0.01f);
                Look(m_By, p < 0.6f ? Mood.Hungry : Mood.Angry, p < 0.6f ? 1f : 0f);
                Look(m_Of, p < 0.6f ? Mood.Terror : Mood.Pain, 1f);
                Hand(Catch, To(Catch == 0 ? -0.15f : 0.15f, 1.85f, Mathf.Lerp(1.0f, 0.78f, Ease(p))), Way(0f, 0.25f, -1f), Way(0.2f, 0.3f, 1f), 1f, 7f);
                m_Killer.Look = (m_Of.At + Vector3.up * 0.1f - m_By.Body.HeadAt).normalized;
                yield return null;
            }
            Body.Mark("ClavL", new Vector3(0f, 0.03f, 0.05f), 0.09f, 1.0f);
            Blood?.Burst(Body.Shoulder(0), Way(0f, 1f, 1.5f), 0.6f);
            m_By.Life.Stained(0.9f);
            Rest(Catch);
            var from = m_Of.At;
            var stand = To(0f, 0f, 1.35f) + Vector3.up * Body.Stand;
            m_Victim.Hands[0].Set = m_Victim.Hands[1].Set = false;
            for (var i = 0; i < 2; i++)
                m_Victim.Hands[i] = new HunterMover.Hold { Set = true, Down = true, At = To(0f, 0f, 1.35f) + Way(i == 0 ? 0.38f : -0.38f, 0f, -0.1f), Up = Vector3.up, Point = Way(0f, 0f, -1f) };
            foreach (var p in For(2.0f))
            {
                // It thinks it got away with that. Then it feels it.
                m_Killer.At = Vector3.Lerp(m_Killer.At, To(0f, 1.15f, -0.9f), 0.04f);
                Look(m_By, Mood.Happy);
                Stare();
                m_Victim.At = Vector3.Lerp(from, stand, Mathf.Clamp01(p * 6f)) + (p > 0.35f ? Round() * (0.05f * p) : Vector3.zero);
                m_Victim.Up = p > 0.35f ? (Vector3.up + Round() * 0.35f * p).normalized : Vector3.up;
                m_Victim.Look = p > 0.35f ? (Way(0f, 0.6f, -1f) + Round() * 0.6f).normalized : Way(0f, 0f, -1f);
                Look(m_Of, p < 0.2f ? Mood.Pain : p < 0.35f ? Mood.Shock : Mood.Strangled, p > 0.35f ? 1f : 0f);
                if (p > 0.45f)
                {
                    Body.Paint(Color.Lerp(Color.white, new Color(1f, 0.25f, 0.03f), (p - 0.45f) * 2f), (p - 0.45f) * 3f);
                    Body.Grow(1f + 0.25f * (p - 0.45f) * (1f + 0.3f * Mathf.Sin(m_Clock * 31f)));
                    if (Any(0f, 1f) < 0.4f)
                        Blood?.Spray(m_Of.At, Round() * 2f, 0.7f);
                }
                yield return null;
            }
            var risen = m_Stage.Rise(To(0f, 0f, 1.35f), m_Yaw + 180f);
            Look(m_Of, Mood.Dead);
            foreach (var _ in Change(m_Of, risen, true))
                yield return null;
            Finish(Vector3.zero);
            Body.Cells = 0;
            foreach (var _ in Gloat(1.3f))
            {
                risen.Body.Face.Now = Mood.Hungry;
                yield return null;
            }
            risen.Take(null);
            risen.Life.Directed = false;
        }

        IEnumerator Shapeshifter()
        {
            // Other: a friend, standing by. By is nobody yet.
            var friend = m_Stage.Other;
            friend.Life.Directed = true;
            Take(friend, m_Of.At);
            m_Scale = 1f;
            for (var side = 0; side < 2; side++)
                m_Killer.Hands[side] = new HunterMover.Hold { Set = true, Down = true, At = To(side == 0 ? -0.38f : 0.38f, 0f, 0.14f), Up = Vector3.up, Point = Way(0f, 0f, 1f) };
            Seize();
            foreach (var p in For(2.4f))
            {
                m_Killer.At = To(0f, friend.Body.Stand, 0f);
                m_Killer.Look = (Body.HeadAt - friend.Body.HeadAt).normalized;
                m_Victim.Look = -m_Killer.Look;
                m_Victim.Hands[0] = new HunterMover.Hold { Set = true, Down = true, At = m_Of.At + Vector3.down * Body.Stand + Way(0.38f, 0f, -0.1f), Up = Vector3.up, Point = Way(0f, 0f, -1f) };
                m_Victim.Hands[1] = new HunterMover.Hold { Set = true, Down = true, At = m_Of.At + Vector3.down * Body.Stand + Way(-0.38f, 0f, -0.1f), Up = Vector3.up, Point = Way(0f, 0f, -1f) };
                // Two friends, laughing. Then one goes on smiling, and its eyes are wrong.
                Look(friend, Mood.Happy, p < 0.4f ? 0.5f : 0f);
                Look(m_Of, p < 0.45f ? Mood.Happy : p < 0.62f ? Mood.Calm : p < 0.8f ? Mood.Shock : Mood.Scared, p < 0.4f ? 0.5f : 0f);
                var wrong = Mathf.Clamp01((p - 0.42f) * 5f);
                friend.Body.Paint(Color.Lerp(Color.white, new Color(1f, 0.25f, 0.03f), wrong), wrong * 2.4f);
                yield return null;
            }
            var risen = m_Stage.Rise(m_Floor, m_Yaw);
            Look(m_Of, Mood.Terror, 1f);
            foreach (var _ in Change(friend, risen, false))
                yield return null;
            // Now it is an ordinary murder.
            Take(risen, m_Of.At);
            m_Risen = risen;
            var start = m_Of.At;
            foreach (var p in For(0.45f))
            {
                for (var side = 0; side < 2; side++)
                    Put(risen, side, Vector3.Lerp(To(side == 0 ? -0.8f : 0.8f, 1.6f, 0.4f), start + Way(side == 0 ? -0.2f : 0.2f, 0.25f, 0f), Ease(p)), Way(side == 0 ? -1f : 1f, 0.2f, -0.2f), Way(0f, 0f, 1f), 0.2f, 10f);
                risen.Body.Face.Now = Mood.Hungry;
                yield return null;
            }
            foreach (var p in For(0.55f))
            {
                // Its head between two hands, up, and round.
                var up = start + Vector3.up * (0.75f * Ease(p));
                m_Victim.At = up;
                m_Victim.Hands[0].Set = m_Victim.Hands[1].Set = false;
                Look(m_Of, Mood.Strangled);
                for (var side = 0; side < 2; side++)
                    Put(risen, side, Body.HeadAt + Way(side == 0 ? -0.19f : 0.19f, 0f, 0f), Way(side == 0 ? -1f : 1f, 0.1f, 0f), Way(0f, 0.4f, 1f), 0.4f, 14f);
                yield return null;
            }
            var head = Sever(HunterBody.Head, Vector3.up, Vector3.up, 1f);
            head.Take(risen.Body.Joint("HandR"));
            risen.Life.Stained(0.8f);
            Finish(Way(0f, 0f, 0.8f));
            risen.Body.Face.Now = Mood.Happy;
            foreach (var p in For(1.5f))
            {
                Put(risen, 1, To(0.45f, 1.7f, 0.9f), Way(1f, 0.1f, 0f), Way(0f, 0.4f, 1f), 0.4f, 5f);
                Put(risen, 0, To(-0.72f, 0f, 0.35f), Vector3.up, Way(0f, 0f, 1f), 0f, 6f);
                m_Killer.Look = (Palm(risen, 1) - risen.Body.HeadAt).normalized;
                risen.Body.Face.Voice = 0.5f * Mathf.Abs(Mathf.Sin(m_Clock * 9f));
                yield return null;
            }
            risen.Body.Face.Voice = 0f;
            head.Drop(Way(1f, 1.5f, 1.5f), Round() * 5f);
            risen.Take(null);
            risen.Life.Directed = false;
        }

        HunterMover m_Risen;
        static Vector3 Palm(HunterMover who, int side) => who.Body.Hands[side].At - who.Body.Hands[side].Up * 0.07f;

        void Put(HunterMover who, int side, Vector3 at, Vector3 up, Vector3 point, float grip, float hertz)
        {
            m_Killer.Hands[side] = new HunterMover.Hold { Set = true, At = at, Up = up, Point = point, Grip = grip, Hertz = hertz };
            m_Killer.At = To(0f, m_Killer.Hands[1 - side].Down ? 1.10f : 0.90f, 0f);
        }

        IEnumerator IntoAnother()
        {
            var friend = m_Stage.Other;
            friend.Life.Directed = true;
            var side = Catch;
            float out_ = side == 0 ? -1f : 1f;
            foreach (var _ in PickUp(side, To(out_ * 0.5f, 1.7f, 0.8f)))
            {
                Look(friend, Mood.Terror, 0.7f);
                yield return null;
            }
            for (var blow = 0; blow < 3; blow++)
            {
                foreach (var p in For(0.45f))
                {
                    // Drawn back, high.
                    Hand(side, To(out_ * 1.15f, 1.9f, 0.2f), Way(0f, 0.3f, -1f), Way(out_, 0.3f, 0.5f), 1f, 6f);
                    Dangle(side, 0.05f);
                    Look(m_By, Mood.Angry);
                    Look(m_Of, blow == 0 ? Mood.Terror : Mood.Pain, 1f);
                    Look(friend, blow == 0 ? Mood.Terror : Mood.Cry, 0.8f);
                    m_Killer.Look = (friend.At - m_By.Body.HeadAt).normalized;
                    yield return null;
                }
                foreach (var p in For(0.16f))
                {
                    var to = friend.At + (To(out_ * 1f, 1.2f, 0.4f) - friend.At).normalized * 0.65f + Vector3.up * 0.15f;
                    Hand(side, to, Way(0f, 0.5f, -1f), (friend.At - m_By.At).normalized, 1f, 15f);
                    Dangle(side);
                    m_Victim.At = Palm(side) + (friend.At - Palm(side)).normalized * 0.50f;
                    m_Victim.Up = (Palm(side) - m_Victim.At).normalized;
                    yield return null;
                }
                var hit = (friend.At + m_Of.At) / 2f;
                Blood?.Burst(hit, Vector3.up * 2.4f, 0.4f + 0.2f * blow, 1.3f);
                Body.Thump(0.9f);
                Body.Mark(Body.OnSkin(hit), 0.10f, 0.6f);
                if (blow < 2)
                    Body.Face.Swollen[blow] = 0.75f;
                m_By.Life.Stained(0.5f);
                friend.Life.Hurt(0.3f, Vector3.Lerp(friend.Body.HeadAt, hit, 0.3f), (friend.At - m_By.At).normalized, 0.2f, HunterDeath.IntoAnother);
                friend.Struck((friend.At - m_By.At).normalized * (1.9f * friend.Weight), hit);
                Look(friend, Mood.Pain);
                foreach (var _ in For(0.12f))
                    yield return null;
            }
            Finish(Way(-out_ * 1.0f, 1.4f, 1.2f));
            Rest(side);
            foreach (var _ in Gloat(1.5f))
            {
                Look(friend, Mood.Cry, 0.6f);
                yield return null;
            }
            friend.Life.Directed = false;
        }

        IEnumerator ManyAtOnce()
        {
            // Other: the second monster, opposite the first. Each has one wrist.
            var second = m_Stage.Other;
            var pose = new HunterMover.Pose { At = second.At, Yaw = m_Yaw + 180f };
            second.Life.Directed = true;
            second.Take(pose);
            Seize(90f);
            var start = m_Of.At;
            var middle = Vector3.Lerp(m_By.At, second.At, 0.5f);
            middle.y = m_Floor.y + 1.15f;
            Vector3 There(float x, float y, float z) => new Vector3(second.At.x, m_Floor.y, second.At.z) + Quaternion.Euler(0f, m_Yaw + 180f, 0f) * new Vector3(x, y, z);
            foreach (var p in For(3.1f))
            {
                var lift = Ease(Mathf.Clamp01(p * 4f));
                var tug = Mathf.Sin(m_Clock * 5.5f) * 0.13f * Mathf.Clamp01(p * 3f - 0.6f);
                var apart = Mathf.Lerp(0.32f, 0.44f, lift) + 0.45f * Mathf.Pow(Mathf.Clamp01(p * 1.6f - 0.6f), 2f);
                var at = Vector3.Lerp(start, middle, lift) + m_Ahead * Vector3.forward * tug;
                Vector3 near = at - m_Ahead * Vector3.forward * apart + Vector3.up * 0.22f, far = at + m_Ahead * Vector3.forward * apart + Vector3.up * 0.22f;
                Hand(1, near, Way(1f, 0.4f, -0.2f), Way(-0.2f, 0f, 1f), 1f, 10f);
                pose.At = There(0f, 1.10f, 0f);
                pose.Look = (Body.HeadAt - second.Body.HeadAt).normalized;
                pose.Hands[0] = new HunterMover.Hold { Set = true, Down = true, At = There(-0.72f, 0f, 0.35f), Up = Vector3.up, Point = -Way(0f, 0f, 1f) };
                pose.Hands[1] = new HunterMover.Hold { Set = true, At = far, Up = Way(-1f, 0.4f, 0.2f), Point = Way(0.2f, 0f, -1f), Grip = 1f, Hertz = 10f };
                m_Killer.Look = (Body.HeadAt - m_By.Body.HeadAt).normalized;
                Vector3 a = Palm(1), b = Palm(second, 1);
                m_Victim.At = (a + b) / 2f + Vector3.down * 0.24f;
                // It faces across, one arm to each of them.
                var left = Vector3.Dot(Quaternion.Euler(0f, m_Victim.Yaw, 0f) * Vector3.left, a - b) > 0f ? 0 : 1;
                m_Victim.Hands[left] = new HunterMover.Hold { Set = true, At = a, Up = Vector3.up, Point = a - m_Victim.At, Grip = 0.6f, Hertz = 18f };
                m_Victim.Hands[1 - left] = new HunterMover.Hold { Set = true, At = b, Up = Vector3.up, Point = b - m_Victim.At, Grip = 0.6f, Hertz = 18f };
                m_Victim.Look = (tug > 0f ? b : a) + Vector3.up * 0.8f - Body.HeadAt;
                Look(m_By, Mood.Angry, 0.3f);
                Look(second, Mood.Angry, 0.3f);
                Look(m_Of, p < 0.25f ? Mood.Shock : p < 0.6f ? Mood.Terror : Mood.Pain, 1f);
                if (p > 0.6f)
                {
                    Body.Mark(new Vector3(0f, Any(0.15f, 0.95f), 0.12f), 0.05f, 0.95f);
                    Blood?.Spray(m_Of.At, Round() * 1.6f, 0.6f);
                }
                yield return null;
            }
            // Down the middle: half each.
            var mine = Vector3.Dot(Quaternion.Euler(0f, m_Victim.Yaw, 0f) * Vector3.left, Palm(1) - Palm(second, 1)) > 0f ? 0 : 1;
            var half = Sever(mine == 0 ? HunterBody.Rights : HunterBody.Lefts, mine == 0 ? Vector3.right : Vector3.left, Vector3.zero, 1f);
            half.Take(second.Body.Joint("HandR"));
            second.Life.Stained(1f);
            Blood?.Pool(middle, 1.5f);
            foreach (var p in For(1.4f))
            {
                Hand(1, To(0.45f, 1.5f, 0.8f), Way(1f, 0.4f, -0.2f), Way(-0.2f, 0f, 1f), 1f, 7f);
                pose.Hands[1].At = There(0.45f, 1.5f, 0.8f);
                pose.Hands[1].Hertz = 7f;
                m_Victim.At = Palm(1) + Vector3.down * 0.42f + Way(0f, 0f, 0.12f);
                m_Victim.Panic = 0f;
                Look(m_Of, p < 0.35f ? Mood.Shock : Mood.Dead);
                Look(m_By, Mood.Happy, 0.5f);
                Look(second, Mood.Happy, 0.5f);
                yield return null;
            }
            half.Drop(Way(1.5f, 1f, 0.8f), Round() * 4f);
            Finish(Way(1.2f, 0.8f, -0.2f));
            Rest(1);
            pose.Hands[1] = new HunterMover.Hold { Set = true, Down = true, At = There(0.72f, 0f, 0.35f), Up = Vector3.up, Point = -Way(0f, 0f, 1f) };
            foreach (var _ in Gloat(0.9f))
                yield return null;
            second.Take(null);
            second.Life.Directed = false;
        }

        IEnumerator Shark()
        {
            var fish = m_Stage.Beast;
            Seize(0f);
            m_Victim.Yaw = m_Of.Yaw;
            var at = m_Of.At;
            var float_ = new Vector3(at.x, m_Stage.Water - 0.02f, at.z);
            void Swim(float fear)
            {
                m_Victim.At = float_ + Vector3.up * (0.03f * Mathf.Sin(m_Clock * 4f));
                for (var side = 0; side < 2; side++)
                    m_Victim.Hands[side] = new HunterMover.Hold { Set = true, At = m_Victim.At + Quaternion.Euler(0f, m_Victim.Yaw, 0f) * new Vector3((side == 0 ? -1f : 1f) * (0.42f + 0.08f * Mathf.Sin(m_Clock * (6f + 8f * fear))), 0.10f + (0.10f + 0.2f * fear) * Mathf.Sin(m_Clock * (6f + 8f * fear) + side * 3f), 0.15f), Up = Vector3.up, Point = Quaternion.Euler(0f, m_Victim.Yaw, 0f) * Vector3.forward, Hertz = 8f };
            }
            foreach (var p in For(3.0f))
            {
                // A fin, going round, closer each time.
                var angle = 360f * 1.35f * p;
                var far = Mathf.Lerp(2.6f, 1.5f, p);
                var place = float_ + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * far;
                fish.transform.SetPositionAndRotation(new Vector3(place.x, m_Stage.Water - 0.42f, place.z), Quaternion.Euler(0f, angle + 90f, 0f));
                (fish.Swim, fish.Open) = (0.5f, 0f);
                fish.Step(m_Dt);
                Swim(p);
                m_Victim.Look = (place - Body.HeadAt).normalized + Vector3.up * 0.1f;
                Look(m_Of, p < 0.22f ? Mood.Calm : p < 0.55f ? Mood.Scared : Mood.Terror, p > 0.55f ? 0.8f : 0f);
                yield return null;
            }
            foreach (var p in For(0.7f))
            {
                // Gone. That is worse.
                fish.transform.position += Vector3.down * (3f * m_Dt);
                fish.Step(m_Dt);
                Swim(0.3f);
                m_Victim.Look = Quaternion.Euler(0f, m_Victim.Yaw + 90f * Mathf.Sin(m_Clock * 7f), 0f) * new Vector3(0f, -0.5f, 1f);
                Look(m_Of, Mood.Scared);
                yield return null;
            }
            var from = float_ + Vector3.down * 2.6f + Vector3.back * 0.5f;
            foreach (var p in For(0.34f))
            {
                // Straight up from below, mouth first.
                fish.transform.SetPositionAndRotation(Vector3.Lerp(from, float_ + Vector3.down * 0.85f, p * p), Quaternion.LookRotation(Vector3.up, Vector3.back));
                (fish.Swim, fish.Open) = (1f, 1f);
                fish.Step(m_Dt);
                Swim(1f);
                Look(m_Of, Mood.Shock);
                yield return null;
            }
            fish.Open = 0.25f;
            Blood?.Burst(float_, Vector3.up * 3.4f, 1f, 0.8f);
            m_Red = 0.2f;
            Look(m_Of, Mood.Pain, 1f);
            Body.Mark("Belly", new Vector3(0f, 0.05f, 0.12f), 0.12f, 1.0f);
            foreach (var p in For(1.5f))
            {
                // Shaken from side to side, then under.
                var shake = Way0(Mathf.Sin(m_Clock * 17f) * 0.38f);
                var down = Mathf.Clamp01(p * 1.7f - 0.7f);
                var hold = float_ + shake + Vector3.up * (0.38f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, p * 1.6f)) - 2.2f * down * down);
                fish.transform.SetPositionAndRotation(hold + Vector3.down * 0.95f, Quaternion.LookRotation((Vector3.up + shake * 0.7f).normalized, Vector3.back));
                fish.Step(m_Dt);
                m_Victim.At = hold + Vector3.up * 0.14f;
                m_Victim.Up = (Vector3.up + shake * 1.2f).normalized;
                m_Victim.Hands[0].Set = m_Victim.Hands[1].Set = false;
                m_Red = Mathf.Lerp(m_Red, 2.3f, 0.03f);
                Look(m_Of, p < 0.6f ? Mood.Terror : Mood.Strangled, 1f);
                Blood?.Spray(hold, Vector3.up * 2f + Round() * 1.6f, 0.9f * (1f - down));
                Tint(float_);
                yield return null;
            }
            // What comes back up.
            foreach (var cells in new[] { HunterBody.Head, HunterBody.ArmL, HunterBody.ArmR })
            {
                var piece = Sever(cells, Vector3.up, Vector3.zero, 0.1f);
                piece.Solid.useGravity = false;
                piece.Solid.linearDamping = 1.5f;
            }
            Finish(Vector3.zero);
            Body.Cells = 0;
            m_Ends.Clear();
            foreach (var p in For(2.4f))
            {
                foreach (var piece in Pieces)
                {
                    var up = m_Stage.Water - 0.03f - piece.transform.position.y;
                    piece.Solid.AddForce(Vector3.up * Mathf.Clamp(up * 9f, -4f, 5f) + Round() * 0.3f, ForceMode.Acceleration);
                }
                m_Red = Mathf.Lerp(m_Red, 3.1f, 0.02f);
                Tint(float_);
                fish.transform.position += Vector3.down * m_Dt;
                fish.Step(m_Dt);
                yield return null;
            }
            // There they stay.
            foreach (var piece in Pieces)
                piece.Solid.isKinematic = true;
        }

        float m_Red;
        MaterialPropertyBlock m_Water;
        static Vector3 Way0(float x) => new(x, 0f, 0f);
        void Tint(Vector3 at)
        {
            if (m_Stage.Thing == null || !m_Stage.Thing.TryGetComponent<Renderer>(out var water))
                return;
            m_Water ??= new MaterialPropertyBlock();
            m_Water.SetVector("_Red", new Vector4(at.x, at.y, at.z, m_Red));
            water.SetPropertyBlock(m_Water);
        }

        IEnumerator Screamer()
        {
            // By: somebody very tall and thin.
            Seize();
            var start = m_Of.At;
            var tall = m_By.Body.Stand;
            Look(m_By, Mood.Angry);
            foreach (var p in For(0.9f))
            {
                // Folds down over it, hands on either side.
                Stare();
                for (var side = 0; side < 2; side++)
                    m_Killer.Hands[side] = new HunterMover.Hold { Set = true, Down = true, At = new Vector3(start.x, m_Floor.y, start.z) + Way(side == 0 ? -0.75f : 0.75f, 0f, 0.1f), Up = Vector3.up, Point = Way(0f, 0f, 1f), Hertz = 7f };
                m_Killer.At = Vector3.Lerp(To(0f, tall, 0f), start + Way(0f, 0.75f, -1.05f), Ease(p));
                m_Killer.Up = Vector3.Slerp(Vector3.up, Way(0f, 1f, 0.8f), Ease(p));
                Look(m_Of, p < 0.3f ? Mood.Shock : Mood.Terror, 0.6f);
                m_Victim.At = start + Vector3.down * (0.08f * p) + Way(0f, 0f, 0.15f * p);
                Cover(p > 0.5f ? 0.75f : 1.2f);
                yield return null;
            }
            foreach (var p in For(1.7f))
            {
                // One breath, all of it, from a hand's width away.
                m_By.Body.Face.Mouth = new HunterVoice.Mouth { Scream = 1f, Loud = 1f, Open = 1f };
                Stare();
                m_Victim.At = start + Vector3.down * 0.08f + Way(0f, 0f, 0.15f + 0.12f * p) + Round() * (0.02f + 0.05f * p);
                m_Victim.Look = (Way(0f, 0.2f, -1f) + Round() * 0.35f * p).normalized;
                Cover(0.75f);
                Look(m_Of, p < 0.35f ? Mood.Cry : Mood.Strangled, 1f);
                Body.Grow(1f + 0.28f * p * p + 0.03f * Mathf.Sin(m_Clock * 50f));
                if (p > 0.35f)
                {
                    // Ears, nose, eyes.
                    Blood?.Spray(Body.HeadAt + Body.HeadTurn * new Vector3(Any(-0.13f, 0.13f), 0f, 0.1f), Way(Any(-1f, 1f), 0.5f, 1.5f), 0.6f * p);
                    Body.Mark("EyeL", new Vector3(0f, -0.02f, 0.04f), 0.05f, -1f);
                    Body.Mark("EyeR", new Vector3(0f, -0.02f, 0.04f), 0.05f, -1f);
                }
                yield return null;
            }
            Shatter(m_Of.At + Vector3.down * 0.1f, 4.6f);
            m_By.Life.Stained(1f);
            foreach (var p in For(0.35f))
                yield return null;
            m_By.Body.Face.Mouth = default;
            m_Killer.Up = Vector3.up;
            foreach (var p in Gloat(1.4f))
            {
                m_Killer.At = Vector3.Lerp(m_Killer.At, To(0f, tall, 0f), 0.08f);
                yield return null;
            }
        }

        IEnumerator Bear()
        {
            // By: big, wide, and very glad to see you.
            Look(m_By, Mood.Happy);
            Seize();
            var start = m_Of.At;
            foreach (var p in For(0.8f))
            {
                Stare();
                Plant();
                Look(m_Of, p < 0.4f ? Mood.Calm : Mood.Scared);
                for (var side = 0; side < 2; side++)
                    Hand(side, To(side == 0 ? -1.05f : 1.05f, 1.15f, 0.75f), Way(side == 0 ? -1f : 1f, 0.2f, 0f), Way(0f, 0.2f, 1f), 0f, 5f);
                yield return null;
            }
            var hug = Vector3.zero;
            m_Victim.Hands[0].Set = m_Victim.Hands[1].Set = false;
            foreach (var p in For(2.9f))
            {
                var close = Ease(Mathf.Clamp01(p * 4f));
                hug = To(0f, 0.95f, 0.80f);
                m_Victim.At = Vector3.Lerp(start, hug, close);
                (m_Victim.Yaw, m_Victim.Up) = (m_Yaw + 180f + 150f * close, Vector3.up);
                m_Victim.Look = Way(0.35f, 0.15f, 1f);
                for (var side = 0; side < 2; side++)
                {
                    var out_ = side == 0 ? -1f : 1f;
                    Hand(side, m_Of.At + Way(out_ * Mathf.Lerp(0.5f, 0.10f, close), out_ * 0.08f, 0.24f - 0.05f * p), Way(out_ * 0.35f, 0f, 1f), Way(-out_, 0.1f, 0.1f), 0.5f, 7f);
                }
                // Tighter. It means well.
                Body.Stretch = 1f + 0.75f * Mathf.Pow(Mathf.Clamp01(p * 1.4f - 0.4f), 1.5f) + 0.03f * Mathf.Sin(m_Clock * 20f) * p;
                m_Victim.Panic = 0.8f;
                Look(m_Of, p < 0.22f ? Mood.Shock : p < 0.45f ? Mood.Scared : Mood.Strangled, 0f);
                Look(m_By, Mood.Happy, 0.3f);
                m_Killer.Look = Way(0.3f * Mathf.Sin(m_Clock * 2f), -0.25f, 1f);
                if (p > 0.7f)
                    Blood?.Spray(Body.HeadAt + Body.HeadTurn * new Vector3(0f, -0.08f, 0.17f), Body.HeadTurn * new Vector3(0f, 0.6f, 1.6f), 0.5f);
                yield return null;
            }
            // Like a cork.
            Sever(HunterBody.Head, Vector3.up, Vector3.up * 5.4f + Way(0.8f, 0f, 0.9f), 1f);
            Body.Stretch = 1.1f;
            Look(m_By, Mood.Shock);
            Look(m_Of, Mood.Shock);
            foreach (var p in For(1.3f))
            {
                // Holds out what is left, and looks at it.
                for (var side = 0; side < 2; side++)
                    Hand(side, To(side == 0 ? -0.24f : 0.24f, 1.15f, 1.25f), Way(side == 0 ? -1f : 1f, 0.2f, 0f), Way(0f, 0.2f, 1f), 0.4f, 5f);
                m_Victim.At = (Palm(0) + Palm(1)) / 2f;
                m_Victim.Panic = 0f;
                m_Killer.Look = (m_Of.At - m_By.Body.HeadAt).normalized;
                if (p > 0.5f)
                    Look(m_By, Mood.Cry);
                yield return null;
            }
            Finish(Way(0f, 0f, 0.4f));
            foreach (var _ in For(1.2f))
            {
                Look(m_By, Mood.Cry, 0.5f);
                Rest(0);
                Rest(1);
                yield return null;
            }
        }

        IEnumerator LittleOne()
        {
            // By: no higher than your knee.
            Seize();
            var start = m_Of.At;
            Look(m_By, Mood.Hungry);
            foreach (var p in For(0.8f))
            {
                // Aww.
                m_Victim.Look = (m_By.Body.HeadAt - Body.HeadAt).normalized;
                m_Killer.Look = -m_Victim.Look;
                m_Killer.At = To(0f, 1.1f - 0.35f * Mathf.Clamp01(p * 2f - 1f), 0f);
                Plant();
                Look(m_Of, p < 0.75f ? Mood.Happy : Mood.Calm);
                yield return null;
            }
            var from = m_By.At;
            Vector3 Face() => Body.HeadAt + Body.HeadTurn * new Vector3(0f, -0.05f, 0.30f);
            void Cling()
            {
                for (var side = 0; side < 2; side++)
                    m_Killer.Hands[side] = new HunterMover.Hold { Set = true, At = Body.HeadAt + Body.HeadTurn * new Vector3((side == 0 ? 1f : -1f) * 0.15f, 0.08f, 0.02f), Up = Body.HeadTurn * new Vector3(side == 0 ? 1f : -1f, 0.2f, 0f), Point = Body.HeadTurn * Vector3.back, Grip = 0.8f, Hertz = 14f };
                m_Killer.Look = (Body.HeadAt - m_By.Body.HeadAt).normalized;
            }
            (m_Killer.Hertz, m_Killer.Damping) = (18f, 0.9f);
            foreach (var p in For(0.30f))
            {
                m_Killer.At = Vector3.Lerp(from, Face(), p) + Vector3.up * (0.7f * p * (1f - p));
                Cling();
                Look(m_By, Mood.Angry, 1f);
                Look(m_Of, Mood.Shock);
                yield return null;
            }
            var bite = 0f;
            foreach (var p in For(2.6f))
            {
                // Round and round, both hands at it, and it does not come off.
                m_Killer.At = Face();
                m_Killer.Yaw = m_Victim.Yaw + 180f;
                Cling();
                m_Victim.Yaw = m_Yaw + 180f + 60f * Mathf.Sin(m_Clock * 4f);
                m_Victim.At = start + new Vector3(Mathf.Sin(m_Clock * 5.3f), 0f, Mathf.Cos(m_Clock * 4.1f)) * 0.22f + Vector3.down * (0.09f * p);
                m_Victim.Up = (Vector3.up + new Vector3(Mathf.Sin(m_Clock * 7f), 0f, Mathf.Cos(m_Clock * 6f)) * 0.25f).normalized;
                m_Victim.Look = Quaternion.Euler(0f, m_Victim.Yaw, 0f) * new Vector3(0f, 0.35f, 1f);
                for (var side = 0; side < 2; side++)
                    m_Victim.Hands[side] = new HunterMover.Hold { Set = true, At = m_By.At + Body.HeadTurn * new Vector3((side == 0 ? -1f : 1f) * (0.17f + 0.03f * Mathf.Sin(m_Clock * 13f)), -0.03f, 0.05f), Up = Body.HeadTurn * new Vector3(side == 0 ? -1f : 1f, 0f, 0.3f), Point = Body.HeadTurn * Vector3.up, Grip = 0.6f, Hertz = 8f };
                Look(m_Of, Mood.Pain, 1f);
                m_By.Body.Face.Voice = Mathf.Max(0f, Mathf.Sin(m_Clock * 16f));
                if ((bite -= m_Dt) < 0f)
                {
                    bite = 0.24f;
                    Blood?.Burst(Face(), Body.HeadTurn * new Vector3(Any(-1f, 1f), 1.4f, 0.6f), 0.35f, 0.9f);
                    Body.Mark("Head", new Vector3(Any(-0.09f, 0.09f), Any(0.02f, 0.22f), 0.15f), 0.055f, Any(0.6f, 1.1f));
                    m_By.Life.Stained(0.9f);
                }
                yield return null;
            }
            m_By.Body.Face.Voice = 0f;
            Finish(Quaternion.Euler(0f, m_Victim.Yaw, 0f) * new Vector3(0f, 0.3f, -1.4f));
            Blood?.Pool(m_Of.At, 1.0f);
            (m_Killer.Hertz, m_Killer.Damping, m_Killer.Up) = (7f, 0.72f, Vector3.up);
            Look(m_By, Mood.Happy);
            var ground = m_Floor.y;
            m_Yaw -= 90f;
            m_Ahead = Quaternion.Euler(0f, m_Yaw, 0f);
            m_Killer.Yaw = m_Yaw;
            foreach (var p in For(1.9f))
            {
                // Stands on it, side-on. Very proud. Then hops down.
                var hop = Mathf.Clamp01(p * 5f - 4f);
                var on = m_Of.At + Vector3.up * 0.10f;
                var off = new Vector3(m_Of.At.x, ground, m_Of.At.z) + Way(0f, 0f, 0.75f);
                m_Floor = Vector3.Lerp(on, off, Ease(hop)) + Vector3.up * (0.8f * hop * (1f - hop));
                Rest(0);
                Rest(1);
                m_Killer.At = To(0f, 1.15f + 0.12f * Mathf.Abs(Mathf.Sin(m_Clock * 9f)), 0f);
                m_Killer.Look = Way(0f, 0.1f, 1f);
                m_By.Body.Face.Voice = 0.6f * Mathf.Abs(Mathf.Sin(m_Clock * 11f));
                yield return null;
            }
            m_By.Body.Face.Voice = 0f;
        }

        IEnumerator Dynamite()
        {
            var friend = m_Stage.Other;
            var stick = m_Stage.Thing;
            friend.Life.Directed = true;
            Take(friend, m_Of.At);
            Seize();
            Vector3 at = m_Of.At, there = friend.At;
            HunterMover.Hold Floor(Vector3 chest, float x, float yaw) => new() { Set = true, Down = true, At = chest + Vector3.down * Body.Stand + Quaternion.Euler(0f, yaw, 0f) * new Vector3(x, 0f, 0.14f), Up = Vector3.up, Point = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward };
            Vector3 Out(HunterMover who) => who.At + Quaternion.Euler(0f, who.Yaw, 0f) * new Vector3(0.06f, 0.08f, 0.40f);
            HunterMover.Hold Show(HunterMover who, float grip) => new() { Set = true, At = Out(who), Up = Quaternion.Euler(0f, who.Yaw, 0f) * new Vector3(1f, 0f, 0f), Point = Quaternion.Euler(0f, who.Yaw, 0f) * new Vector3(-0.2f, 0.5f, 1f), Grip = grip };
            void Carry(HunterMover who)
            {
                var hand = who.Body.Hands[1];
                stick.SetPositionAndRotation(hand.At - hand.Up * 0.05f + Vector3.up * 0.06f, Quaternion.LookRotation(hand.Point, Vector3.up));
            }
            foreach (var p in For(1.3f))
            {
                // A present!
                (m_Killer.At, m_Victim.At) = (there, at);
                m_Killer.Hands[0] = Floor(there, -0.38f, m_Yaw);
                m_Killer.Hands[1] = Show(friend, 0.8f);
                m_Victim.Hands[0] = Floor(at, -0.38f, m_Yaw + 180f);
                m_Victim.Hands[1] = p < 0.5f ? Floor(at, 0.38f, m_Yaw + 180f) : Show(m_Of, 0f);
                m_Killer.Look = (Body.HeadAt - friend.Body.HeadAt).normalized;
                m_Victim.Look = -m_Killer.Look;
                Look(friend, Mood.Happy);
                Look(m_Of, p < 0.4f ? Mood.Calm : Mood.Happy);
                Carry(friend);
                yield return null;
            }
            foreach (var p in For(1.6f))
            {
                // It has it. It is so pleased. It looks down.
                m_Killer.At = Vector3.Lerp(there, there + Way(0f, 0f, -1.4f), Ease(p));
                for (var side = 0; side < 2; side++)
                    m_Killer.Hands[side] = Floor(friend.At, side == 0 ? -0.38f : 0.38f, m_Yaw);
                m_Killer.Hands[0].At.y = m_Killer.Hands[1].At.y = m_Floor.y;
                m_Victim.Hands[1] = Show(m_Of, 0.8f);
                Look(friend, Mood.Happy, 0.6f);
                m_Victim.Look = p < 0.4f ? (friend.Body.HeadAt - Body.HeadAt).normalized : (stick.position - Body.HeadAt).normalized;
                Look(m_Of, p < 0.55f ? Mood.Happy : p < 0.8f ? Mood.Shock : Mood.Terror, p > 0.8f ? 1f : 0f);
                Carry(m_Of);
                yield return null;
            }
            var boom = stick.position;
            stick.gameObject.SetActive(false);
            Shatter(boom, 6.5f);
            Blood?.Burst(boom + Vector3.up * 0.2f, Vector3.up * 5.5f + Round() * 2f, 1f, 1.1f);
            Blood?.Blast(boom, 1f);
            for (var i = 0; i < 12; i++)
                Blood?.Smear(boom + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * Any(0.4f, 1.7f), Vector3.down, Any(0.25f, 0.7f));
            friend.Struck(Way(0f, 0.3f, -1f) * (2.2f * friend.Weight), boom);
            foreach (var cell in new[] { "Head", "Chest", "HandR", "Waist" })
                friend.Body.Mark(cell, new Vector3(Any(-0.05f, 0.05f), 0f, 0.13f), 0.09f, -1f);
            foreach (var p in For(2.0f))
            {
                // That was more than it had in mind.
                Look(friend, p < 0.35f ? Mood.Shock : Mood.Happy, p < 0.35f ? 0f : 0.7f);
                m_Killer.Look = (boom - friend.Body.HeadAt).normalized;
                yield return null;
            }
            friend.Take(null);
            friend.Life.Directed = false;
        }

        // Stood too near one that somebody threw. Wall: where it went off.
        IEnumerator Blown()
        {
            Shatter(m_Stage.Wall, 6.5f);
            Blood?.Burst(m_Of.At, Vector3.up * 5f + Round() * 2f, 0.8f, 1.1f);
            foreach (var _ in For(1f))
                yield return null;
        }

        IEnumerator Statue()
        {
            // By: marble, and never seen to move.
            m_By.Body.Face.Now = Mood.Calm;
            Seize(180f);
            var at = m_Of.At;
            var far = Vector3.ProjectOnPlane(m_By.At - at, Vector3.up);
            var stand = m_By.Body.Stand;
            (m_Killer.Hertz, m_Killer.Damping) = (60f, 1f);
            void Appear(float near, int pose)
            {
                var floor = new Vector3(at.x, m_Floor.y, at.z) + far.normalized * near;
                m_Floor = floor;
                m_Killer.At = To(0f, 1.18f, 0f);
                (m_Killer.Look, m_By.Body.Face.Now) = ((Body.HeadAt - m_Killer.At).normalized, pose < 2 ? Mood.Calm : pose == 2 ? Mood.Hungry : Mood.Angry);
                for (var side = 0; side < 2; side++)
                {
                    var out_ = side == 0 ? -1f : 1f;
                    // Hands to its eyes, as if it wept; then not.
                    if (pose == 0)
                        m_Killer.Hands[side] = new HunterMover.Hold { Set = true, At = To(out_ * 0.13f, 1.72f, 0.72f), Up = Way(out_ * 0.3f, 0f, 1f), Point = Way(-out_ * 0.2f, 1f, 0f), Hertz = 60f };
                    else if (pose < 3)
                        m_Killer.Hands[side] = new HunterMover.Hold { Set = true, At = To(out_ * 0.35f, 1.35f + 0.1f * pose, 0.7f + 0.2f * pose), Up = Way(out_ * 0.4f, 0.6f, -0.5f), Point = Way(0f, 0.3f, 1f), Hertz = 60f };
                    if (pose == 0)
                        m_Killer.At = To(0f, 0.92f, 0f);
                }
                // It is simply there.
                m_By.Put(floor, m_Yaw);
                m_By.Take(m_Killer);
            }
            Appear(far.magnitude, 0);
            var steps = new[] { far.magnitude, far.magnitude * 0.66f, far.magnitude * 0.40f, 1.05f };
            for (var i = 0; i < 4; i++)
            {
                foreach (var p in For(i == 0 ? 1.3f : 0.85f))
                {
                    m_Victim.At = at;
                    m_Victim.Look = (m_By.Body.HeadAt - Body.HeadAt).normalized;
                    for (var side = 0; side < 2; side++)
                        m_Victim.Hands[side] = new HunterMover.Hold { Set = true, Down = true, At = at + Vector3.down * Body.Stand + Way(side == 0 ? 0.38f : -0.38f, 0f, -0.1f), Up = Vector3.up, Point = Way(0f, 0f, -1f) };
                    // Whatever you do, don't blink.
                    Body.Face.Fear = 0.3f + 0.25f * i;
                    Look(m_Of, i < 3 ? Mood.Scared : Mood.Terror, i < 3 ? 0f : 1f);
                    Body.Face.Awake();
                    yield return null;
                }
                foreach (var p in For(0.16f))
                {
                    Body.Face.Blink();
                    if (i < 3 && p > 0.4f && Vector3.Distance(m_Floor, new Vector3(at.x, m_Floor.y, at.z)) > steps[i + 1] + 0.01f)
                        Appear(steps[i + 1], i + 1);
                    yield return null;
                }
            }
            for (var side = 0; side < 2; side++)
                m_Killer.Hands[side] = new HunterMover.Hold { Set = true, At = Body.HeadAt + Way(side == 0 ? -0.17f : 0.17f, 0f, 0f), Up = Way(side == 0 ? -1f : 1f, 0.2f, 0f), Point = Way(0f, 0.3f, 1f), Grip = 0.3f, Hertz = 60f };
            m_Killer.At = To(0f, 0.92f, 0f);
            foreach (var p in For(0.55f))
            {
                Look(m_Of, Mood.Cry, 0.5f);
                yield return null;
            }
            // Between two blinks: right round.
            m_Victim.Neck = 180f;
            m_Victim.Look = Way(0.05f, 0.1f, 1f);
            Body.Face.Blink();
            foreach (var p in For(0.35f))
            {
                for (var side = 0; side < 2; side++)
                    m_Killer.Hands[side].At = Body.HeadAt + Way(side == 0 ? -0.17f : 0.17f, 0f, 0f);
                Look(m_Of, Mood.Dead);
                yield return null;
            }
            Body.Mark("Neck", new Vector3(0f, 0.04f, 0.06f), 0.10f, 0.2f);
            Blood?.Burst(Body.HeadAt + Body.HeadTurn * new Vector3(0f, -0.05f, 0.17f), Body.HeadTurn * Vector3.forward * 1.5f, 0.15f);
            Finish(Way(0f, 0f, 0.9f));
            foreach (var p in For(1.5f))
                yield return null;
        }

        IEnumerator FallingDoor()
        {
            // Thing: a door off its hinges, its foot near the one who dies. Its up is its height, its forward its face.
            var door = m_Stage.Thing;
            Seize();
            var start = m_Of.At;
            var foot = door.position;
            var turn = door.rotation;
            var to = Vector3.ProjectOnPlane(start - foot, Vector3.up).normalized;
            var axle = Vector3.Cross(Vector3.up, to);
            (m_Victim.Yaw, m_Victim.Look) = (Mathf.Atan2(-to.x, -to.z) * Mathf.Rad2Deg + 180f, to);
            HunterMover.Hold Floor(int side) => new() { Set = true, Down = true, At = start + Vector3.down * Body.Stand + Quaternion.Euler(0f, m_Victim.Yaw, 0f) * new Vector3(side == 0 ? -0.38f : 0.38f, 0f, 0.14f), Up = Vector3.up, Point = Quaternion.Euler(0f, m_Victim.Yaw, 0f) * Vector3.forward };
            foreach (var p in For(1.7f))
            {
                // It creaks. It is behind you.
                door.rotation = Quaternion.AngleAxis(5f * p * Mathf.Abs(Mathf.Sin(m_Clock * 5f)), axle) * turn;
                m_Victim.At = start;
                (m_Victim.Hands[0], m_Victim.Hands[1]) = (Floor(0), Floor(1));
                m_Victim.Look = p < 0.55f ? to : Vector3.Slerp(to, -to + Vector3.up * 0.7f, Ease((p - 0.55f) / 0.45f));
                Look(m_Of, p < 0.4f ? Mood.Happy : p < 0.65f ? Mood.Calm : Mood.Shock);
                yield return null;
            }
            foreach (var p in For(0.5f))
            {
                door.rotation = Quaternion.AngleAxis(Mathf.Lerp(5f, 86f, p * p * p), axle) * turn;
                Look(m_Of, Mood.Terror, 1f);
                Cover(1f);
                var high = Mathf.Lerp(1f, 0.10f, Mathf.Clamp01((p - 0.82f) / 0.18f));
                if (high < 1f)
                    Flat(high);
                yield return null;
            }
            Finish(Vector3.zero);
            Blood?.Burst(start + Vector3.down * 0.45f + to * 0.2f, to * 2.6f + Vector3.up * 0.8f, 1f, 1.5f);
            for (var i = 0; i < 14; i++)
                Blood?.Smear(start + axle * ((i & 1) * 2 - 1) * Any(0.85f, 1.35f) + to * Any(-0.6f, 1.5f), Vector3.down, Any(0.3f, 0.8f));
            // Comes out on both sides.
            foreach (var side in new[] { -1f, 1f })
                Blood?.Pool(start + axle * side * 0.75f + to * 0.2f, 2.1f);
            foreach (var p in For(2.0f))
            {
                // One small bounce, and quiet.
                Flat(0.0f);
                door.rotation = Quaternion.AngleAxis(86f - 7f * Mathf.Max(0f, 1f - p * 5f) * Mathf.Abs(Mathf.Sin(p * 24f)), axle) * turn;
                yield return null;
            }
        }

        IEnumerator Dunked()
        {
            // From where it stands: a crouch, a leap, and head first through the ring. The monster hangs there a moment, pleased.
            var side = Catch;
            float out_ = side == 0 ? -1f : 1f;
            Vector3 ring = m_Stage.Wall, away = m_Stage.WallOut, start = m_Floor;
            var ground = Physics.Raycast(ring + away * m_Scale + Vector3.down * 0.3f, Vector3.down, out var under, 6f, HunterMover.Solid, QueryTriggerInteraction.Ignore) ? under.point.y : start.y;
            var (from, goal) = (m_Yaw, Mathf.Atan2(-away.x, -away.z) * Mathf.Rad2Deg);
            void Turn(float p)
            {
                m_Yaw = Mathf.LerpAngle(from, goal, Ease(Mathf.Clamp01(p)));
                m_Ahead = Quaternion.Euler(0f, m_Yaw, 0f);
                (m_Killer.Yaw, m_Killer.Look) = (m_Yaw, (ring - m_By.Body.HeadAt).normalized);
            }
            // Head down in its fist, held up like a ball.
            void Ball(float over)
            {
                m_Victim.At = Vector3.Lerp(m_Victim.At, Palm(side) + Vector3.up * (0.20f * over) - away * 0.05f, 1f - Mathf.Exp(-22f * m_Dt));
                m_Victim.Up = Vector3.Slerp(Vector3.up, -away * 0.3f + Vector3.down, over).normalized;
                (m_Victim.Yaw, m_Victim.Look, m_Victim.Panic) = (m_Yaw + 180f, (away + Vector3.down * 0.6f).normalized, 1f);
                m_Victim.Hands[0].Set = m_Victim.Hands[1].Set = false;
            }
            void Balance(float high) => Hand(1 - side, To(-out_ * 0.95f, high, -0.25f), Way(-out_, 0.4f, 0f), Way(-out_ * 0.6f, 0.4f, 0.6f), 0f, 7f);
            Seize();
            (m_Victim.Hertz, m_Killer.Hertz) = (20f, 9f);
            foreach (var p in For(0.32f))
            {
                Turn(p * 0.6f);
                Balance(0.8f);
                Hand(side, To(out_ * 0.6f, 1.15f, 0.1f), Way(0f, 1f, -0.3f), Way(0f, 0.4f, 1f), 1f, 8f);
                m_Killer.At += Vector3.down * (0.22f * Ease(p) * m_Scale);
                Ball(p);
                Look(m_By, Mood.Hungry);
                Look(m_Of, Mood.Terror, 1f);
                yield return null;
            }
            var top = new Vector3(ring.x, ring.y - 1.45f * m_Scale, ring.z) + away * (1.0f * m_Scale);
            foreach (var p in For(0.52f))
            {
                m_Floor = Vector3.Lerp(start, top, Mathf.Sin(p * Mathf.PI * 0.5f)) + Vector3.up * (0.5f * p * (1f - p));
                Turn(0.6f + p);
                Balance(1.5f);
                Hand(side, To(out_ * 0.25f, Mathf.Lerp(1.4f, 2.15f, Ease(p)), Mathf.Lerp(0f, 0.35f, p)), Way(0f, 1f, -0.3f), Way(0f, 0.6f, 1f), 1f, 10f);
                Ball(1f);
                Look(m_By, Mood.Angry, 1f);
                Look(m_Of, Mood.Shock);
                yield return null;
            }
            var high = m_Of.At;
            foreach (var p in For(0.15f))
            {
                m_Floor = top;
                Balance(1.6f);
                Hand(side, Vector3.Lerp(ring + Vector3.up * 0.6f, ring + away * 0.36f + Vector3.up * 0.08f, p), Way(0f, 1f, 0f), Way(0f, -0.3f, 1f), 1f, 16f);
                (m_Victim.At, m_Victim.Up) = (Vector3.Lerp(high, ring + Vector3.down * 0.10f, p), Vector3.down);
                yield return null;
            }
            m_Stage.Through?.Invoke();
            Body.Thump(1f);
            Look(m_Of, Mood.Dizzy);
            Blood?.Burst(ring + Vector3.down * 0.25f, Vector3.down * 2f, 0.6f);
            Body.Mark("Crown", new Vector3(0f, 0.1f, 0.05f), 0.09f, 0.7f);
            // Stuck by the hips, arms going, while it hangs from the rim by the same hand and swings.
            var hang = new Vector3(top.x, ring.y - 1.95f * m_Scale, top.z);
            void Hang(float t)
            {
                m_Floor = Vector3.Lerp(top, hang, Ease(Mathf.Clamp01(t * 4f))) + away * (0.16f * m_Scale * Mathf.Sin(t * 6f) * Mathf.Exp(-t));
                Hand(side, ring + away * 0.42f + Vector3.up * 0.06f, Way(0f, 1f, -0.2f), Way(0f, 0f, 1f), 1f, 14f);
                m_Killer.Look = (Body.HeadAt - m_By.Body.HeadAt).normalized;
                Look(m_By, Mood.Happy, 0.6f);
            }
            var hung = 0f;
            foreach (var p in For(0.75f))
            {
                hung += m_Dt;
                Balance(1.3f);
                Hang(hung);
                (m_Victim.At, m_Victim.Up) = (ring + Vector3.down * (0.12f + 0.05f * Mathf.Sin(m_Clock * 21f)), (Vector3.down + Way(0.16f * Mathf.Sin(m_Clock * 13f), 0f, 0f)).normalized);
                Look(m_Of, p < 0.3f ? Mood.Dizzy : Mood.Cry, p < 0.3f ? 0f : 1f);
                yield return null;
            }
            // One tap, and it drops.
            foreach (var _ in For(0.14f))
            {
                hung += m_Dt;
                Hand(1 - side, ring + Vector3.up * 0.18f, Way(0f, 1f, 0f), Way(0f, 0f, 1f), 0f, 14f);
                Hang(hung);
                yield return null;
            }
            var (net, spot) = (m_Of.At, new Vector3(ring.x, ground + 0.24f, ring.z) + away * 0.1f);
            foreach (var p in For(Mathf.Sqrt(2f * Mathf.Max(0.3f, net.y - spot.y) / 9.81f)))
            {
                hung += m_Dt;
                Balance(1.3f);
                Hang(hung);
                (m_Victim.At, m_Victim.Up) = (Vector3.Lerp(net, spot, p * p), Vector3.down);
                Look(m_Of, Mood.Terror, 1f);
                yield return null;
            }
            Look(m_Of, Mood.Dead);
            Body.Thump(1f);
            Body.Mark("Crown", new Vector3(0f, 0.12f, 0f), 0.13f, 1f);
            Body.Face.Swollen[1] = 0.8f;
            var floor = new Vector3(spot.x, ground, spot.z);
            Blood?.Burst(floor + Vector3.up * 0.1f, Vector3.up * 2.4f, 0.9f, 0.9f);
            Blood?.Pool(floor, 1.0f);
            Finish(away * 0.9f + Vector3.up * 0.6f);
            foreach (var _ in For(0.35f))
            {
                hung += m_Dt;
                Balance(1.3f);
                Hang(hung);
                yield return null;
            }
            var (drop, land) = (m_Floor, new Vector3(hang.x, ground, hang.z) + away * (0.5f * m_Scale));
            foreach (var p in For(0.36f))
            {
                m_Floor = Vector3.Lerp(drop, land, p * p);
                Balance(1.2f);
                Hand(side, To(out_ * 0.8f, 1.7f, 0.2f), Way(out_, 0.4f, 0f), Way(0f, 1f, 0.3f), 0f, 8f);
                yield return null;
            }
            m_Floor = land;
            m_By.Body.Thump(0.6f);
            Rest(0);
            Rest(1);
            m_Killer.At = To(0f, 1.10f, 0f);
            foreach (var _ in Gloat(0.9f))
                yield return null;
        }

        IEnumerator Shutter()
        {
            // Thing: a fire shutter, up. Whoever lies on the line under it when it comes down is two people.
            var shutter = m_Stage.Thing;
            foreach (var _ in PickUpBoth(1.45f, 1.10f))
                yield return null;
            var arms = new HunterPiece[2];
            foreach (var _ in PullArms(0.75f, arms))
                yield return null;
            Look(m_Of, Mood.Cry, 1f);
            var line = shutter.position;
            var along = Vector3.ProjectOnPlane(line - m_Floor, Vector3.up).normalized;
            var under = new Vector3(line.x, m_Floor.y + 0.19f, line.z) - along * 0.12f;
            arms[0].Drop(Way(1.5f, 1f, 0f), Round() * 5f);
            arms[1].Drop(Way(-1.5f, 1f, 0f), Round() * 5f);
            foreach (var _ in Fly(under, 0.45f, 0f, 0.3f))
            {
                Look(m_By, Mood.Angry);
                Hand(0, To(-0.4f, 1.2f, 1.3f), Vector3.up, Way(0f, 0f, 1f), 0f, 8f);
                Hand(1, To(0.4f, 1.2f, 1.3f), Vector3.up, Way(0f, 0f, 1f), 0f, 8f);
                yield return null;
            }
            Rest(0);
            m_Victim.Hertz = 14f;
            foreach (var p in For(0.75f))
            {
                // On its back, head this way, looking up at it.
                m_Victim.At = under;
                (m_Victim.Up, m_Victim.Panic) = ((-along + Vector3.up * 0.10f).normalized, 0f);
                m_Victim.Yaw = m_Yaw;
                m_Victim.Look = (Vector3.up + along * 0.5f).normalized;
                Look(m_Of, p < 0.5f ? Mood.Cry : Mood.Shock, p < 0.5f ? 1f : 0f);
                // It reaches for the lever.
                Hand(1, To(1.1f, 1.7f, 0.9f), Way(1f, 0.2f, 0f), Way(0f, 0.6f, 1f), p > 0.7f ? 1f : 0f, 6f);
                m_Killer.Look = Way(1f, 0.3f, 0.8f);
                Look(m_By, Mood.Happy);
                yield return null;
            }
            var top = shutter.position;
            var low = new Vector3(top.x, m_Floor.y, top.z);
            foreach (var p in For(0.32f))
            {
                shutter.position = Vector3.Lerp(top, low, p * p);
                Hand(1, To(1.1f, 1.1f, 0.9f), Way(1f, 0.2f, 0f), Way(0f, 0.2f, 1f), 1f, 12f);
                Look(m_Of, Mood.Terror, 1f);
                yield return null;
            }
            Sever(HunterBody.Hips, Vector3.down, along * 0.8f + Vector3.up * 0.4f, 1f);
            Blood?.Burst(low + Vector3.up * 0.15f, -along * 2.4f + Vector3.up * 2f, 1f, 1.1f);
            for (var i = 0; i < 6; i++)
                Blood?.Smear(low - along * 0.15f + Vector3.up * Any(0.2f, 0.9f) + Vector3.Cross(Vector3.up, along) * Any(-0.5f, 0.5f), along, Any(0.25f, 0.5f));
            Blood?.Pool(low - along * 0.4f, 1.5f);
            foreach (var p in For(1.1f))
            {
                Look(m_Of, p < 0.5f ? Mood.Strangled : Mood.Dead);
                m_Killer.Look = (Body.HeadAt - m_By.Body.HeadAt).normalized;
                Rest(1);
                yield return null;
            }
            Finish(Vector3.zero);
            foreach (var _ in Gloat())
                yield return null;
        }
    }
}
