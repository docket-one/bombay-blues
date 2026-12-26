using System;
using System.Collections.Generic;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // The ways to go, numbered as in the video the founder shared (docs/references/gilla.md).
    public enum HunterDeath
    {
        Punched = 1, NeckStretched, Slammed, Stabbed, HeadSawn, HeadBitten, Hammered, ThrownAtWall, ArmsThenKilled, PulledInHalf, SawnInHalf, SawInside,
        ArmByArm, SlicedInAir, Skewered, Infected, Shapeshifter, IntoAnother, ManyAtOnce, Shark, Screamer, Bear, LittleOne, Dynamite, Statue, FallingDoor, Shutter,
        // After the founder's 27: through the hoop, at the school.
        Dunked,
    }

    // What a body can take, what shows on it, and what its face makes of it all.
    public sealed class HunterLife
    {
        public const float Punch = 0.34f, Back = 3f;

        public readonly HunterMover Mover;
        HunterBody Body => Mover.Body;
        // 1 whole, 0 gone.
        public float Left { get; private set; } = 1f;
        public bool Dead { get; private set; }
        public HunterDeath By { get; private set; }
        // Seconds since it died.
        public float Gone { get; private set; }
        public event Action<HunterLife> Died;

        float m_Bleed, m_Drip, m_SinceHurt = 99f, m_SinceKill = 99f, m_SinceSaw = 99f, m_Held, m_Hunted, m_Weep, m_Danger = 99f;
        Vector3 m_From;
        // Somebody directs the face (HunterDeaths): the moods below keep out of it.
        public bool Directed;
        // On the monsters' side: a monster, or a small helper.
        public bool Hunts;
        // Nobody can see it, so nobody fears for it.
        public bool Unseen;

        public HunterLife(HunterMover mover) => (Mover, mover.Life, Hunts) = (mover, this, mover.Body.Heavy);

        // ---- Being hurt ----

        public static (float much, float deep, HunterDeath kind) Blow(HunterBody by) => by.name.Split('(')[0].Trim() switch
        {
            "Tinker" => (0.67f, 1.05f, HunterDeath.Stabbed),
            "Crusher" => (0.84f, 0.25f, HunterDeath.Hammered),
            "Climber" => (0.67f, 0.9f, HunterDeath.Skewered),
            "Whisper" => (0.5f, 0.7f, HunterDeath.SlicedInAir),
            _ => (by.Heavy ? 0.5f : Punch, by.Heavy ? 0.6f : 0.2f, HunterDeath.Punched),
        };

        // A monster's blow lands: what it does depends on what the monster has for an arm.
        public void Hit(HunterMover by, Vector3 at)
        {
            var (much, deep, kind) = Blow(by.Body);
            Hurt(much, at, (Mover.At - by.At).normalized, deep, kind);
            by.Life?.Stained(0.6f);
        }

        // Flung into a wall or a floor: `force` 0..1. The first few centimetres of a fall are free.
        public void Slammed(Vector3 at, Vector3 normal, float force)
        {
            if (Body.Heavy)
                return;
            if (Dead || force > 0.55f)
                HunterBlood.Now?.Smear(at + normal * 0.1f, -normal, (Dead ? 0.35f : 0.2f) + 0.4f * force);
            if (!Dead && force > 0.55f)
                Hurt(Mathf.Lerp(0.2f, 0.5f, (force - 0.55f) / 0.45f), at, -normal, 0.2f, HunterDeath.ThrownAtWall);
        }

        // deep: see HunterBody.Mark. Opens a cut, or leaves a bruise.
        public void Hurt(float much, Vector3 at, Vector3 way, float deep, HunterDeath by)
        {
            if (Dead || Hunts || Unseen)
                return;
            Left = Mathf.Max(0f, Left - much);
            (m_SinceHurt, m_From) = (0f, -way);
            Body.Mark(Body.OnSkin(at), deep > 0.3f ? 0.075f : 0.10f, deep);
            // A knock on the head shuts an eye, and it stays shut.
            if (Vector3.Distance(at, Body.HeadAt) < 0.34f * Body.Size)
            {
                var side = Vector3.Dot(at - Body.HeadAt, Body.HeadTurn * Vector3.right) > 0f ? 1 : 0;
                Body.Face.Swollen[side] = Mathf.Min(0.85f, Body.Face.Swollen[side] + 0.45f + 0.3f * much);
                Body.Mark(side == 0 ? "EyeL" : "EyeR", new Vector3(0f, 0.01f, 0.03f), 0.09f, 0.2f);
                Body.Mark("Jaw", new Vector3(side == 0 ? -0.03f : 0.03f, 0f, 0.10f), 0.03f, 0.4f);
            }
            m_Bleed = Mathf.Max(m_Bleed, deep > 0.3f ? 1f : 1f - Left);
            HunterBlood.Now?.Burst(at, way * 2.6f, deep > 0.3f ? 0.35f + 0.4f * much : 0.12f);
            Body.Face.Jolt(0.8f);
            if (Left <= 0.001f)
                Kill(by, way * 3f + Vector3.up * 1.5f);
        }

        public void Kill(HunterDeath by, Vector3 speed)
        {
            if (Dead)
                return;
            (Dead, By, Left, Gone, m_Bleed) = (true, by, 0f, 0f, 1f);
            Mover.Die(speed);
            Died?.Invoke(this);
        }

        // Medicine: cuts close, eyes open.
        public void Heal()
        {
            if (Dead)
                return;
            (Left, m_Bleed) = (1f, 0f);
            (Body.Face.Swollen[0], Body.Face.Swollen[1]) = (0f, 0f);
            Body.Clean();
        }

        // Somebody else's blood, on hands and face: 0..1.
        public void Stained(float much)
        {
            m_SinceKill = 0f;
            if (!Body.Heavy)
                return;
            Body.Mark("HandL", Vector3.zero, 0.07f + 0.06f * much, -1f);
            Body.Mark("HandR", Vector3.zero, 0.07f + 0.06f * much, -1f);
            if (much > 0.7f)
                Body.Mark("Jaw", new Vector3(0f, 0f, 0.12f), 0.07f * much, -1f);
        }

        // Whole again, somewhere else.
        public void Return(Vector3 floor, float yaw)
        {
            (Dead, Left, Gone, m_Bleed, m_SinceHurt, m_Held, Directed) = (false, 1f, 0f, 0f, 99f, 0f, false);
            (Body.Cells, Body.Neck, Body.Stretch) = (HunterBody.Whole, Vector3.zero, 1f);
            (Body.Face.Swollen[0], Body.Face.Swollen[1]) = (0f, 0f);
            Body.Press(Vector3.zero, Vector3.one);
            Body.Clean();
            Mover.Put(floor, yaw);
        }

        // ---- What the face makes of it ----

        // All a mood depends on. Distances in metres, times in seconds.
        public struct Sense
        {
            public bool Heavy, Held, HoldsSomebody, Dizzy;
            // Threat: how far the nearest monster is. Hunted: how long one has been near.
            public float Threat, Prey, Hunted, HeldFor, SinceHurt, SinceKill, SinceSawDeath, SinceDanger, Left;
        }

        // Fear starts this far off and is complete at the near end.
        public const float Far = 18f, Near = 5f;

        public static float Fear(float threat) => Mathf.Clamp01((Far - threat) / (Far - Near));

        public static HunterFace.Mood Feel(in Sense s)
        {
            if (s.Heavy)
                return s.SinceHurt < 0.9f ? HunterFace.Mood.Angry : s.SinceKill < 2.4f ? HunterFace.Mood.Happy : s.HoldsSomebody || s.Prey < Far ? HunterFace.Mood.Hungry : HunterFace.Mood.Calm;
            if (s.SinceHurt < 0.7f)
                return HunterFace.Mood.Pain;
            // Held: the shock, then screaming, then tears.
            if (s.Held)
                return s.HeldFor < 0.4f ? HunterFace.Mood.Shock : s.HeldFor < 2.4f ? HunterFace.Mood.Terror : HunterFace.Mood.Cry;
            if (s.Dizzy)
                return HunterFace.Mood.Dizzy;
            // Nobody is ever calm with a monster about.
            if (s.Threat < Near)
                return HunterFace.Mood.Terror;
            if (s.SinceSawDeath < 1.1f)
                return HunterFace.Mood.Shock;
            // Chased for a while, or a friend gone, or badly hurt: it cries as it runs.
            if (s.Threat < Far)
                return s.Hunted > 3f || s.SinceSawDeath < 8f || s.Left < 0.7f ? HunterFace.Mood.Cry : HunterFace.Mood.Scared;
            if (s.SinceSawDeath < 5f || s.Left < 0.7f && s.SinceDanger < 8f)
                return HunterFace.Mood.Cry;
            // Got away with it.
            return s.SinceDanger < 2.5f ? HunterFace.Mood.Happy : HunterFace.Mood.Calm;
        }

        public void Step(float dt, IReadOnlyList<HunterLife> all)
        {
            m_SinceHurt += dt;
            m_SinceKill += dt;
            m_SinceSaw += dt;
            if (Dead)
                Gone += dt;
            // Drips where it goes: a trail somebody can follow. Slows by itself, and never quite stops when badly hurt.
            m_Bleed = Mathf.MoveTowards(m_Bleed, Dead ? 0f : 0.35f * Mathf.Clamp01(1f - Left), dt * 0.12f);
            m_Drip -= dt;
            if (m_Bleed > 0.02f && m_Drip < 0f && !Body.Heavy)
            {
                m_Drip = Mathf.Lerp(0.9f, 0.07f, Mathf.Sqrt(m_Bleed));
                HunterBlood.Now?.Drip(Mover.At + Vector3.down * 0.12f * Body.Size, Mover.Speed * 0.6f, Body, m_Bleed);
            }

            float threat = 99f, prey = 99f;
            HunterLife nearest = null;
            foreach (var other in all)
            {
                if (other == this || other.Unseen)
                    continue;
                var far = Vector3.Distance(other.Mover.At, Mover.At);
                // A helper is only half as frightening.
                if (other.Hunts && !other.Body.Heavy)
                    far *= 2f;
                if (other.Hunts != Hunts && !other.Dead && far < (Hunts ? prey : threat))
                {
                    if (Hunts) prey = far; else threat = far;
                    nearest = other;
                }
                if (!Hunts && !other.Hunts && other.Dead && other.Gone < 0.1f && far < 14f)
                    m_SinceSaw = Mathf.Min(m_SinceSaw, 0f);
            }
            m_Danger = threat < Far * 0.8f ? 0f : m_Danger + dt;
            m_Hunted = threat < Far * 0.8f ? m_Hunted + dt : 0f;
            m_Held = Mover.Now is HunterMover.State.Held ? m_Held + dt : 0f;
            Weep(dt);
            if (Directed)
                return;
            var face = Body.Face;
            if (Dead)
                face.Now = Gone < 0.5f ? HunterFace.Mood.Shock : HunterFace.Mood.Dead;
            else
            {
                face.Fear = Fear(threat);
                face.Now = Feel(new Sense
                {
                    Heavy = Hunts, Held = m_Held > 0f, HoldsSomebody = Mover.Victim != null, Dizzy = Mover.Now == HunterMover.State.Tumble, Threat = threat, Prey = prey, Hunted = m_Hunted, HeldFor = m_Held, SinceHurt = m_SinceHurt,
                    SinceKill = m_SinceKill, SinceSawDeath = m_SinceSaw, SinceDanger = m_Danger, Left = Left,
                });
            }
            // Eyes go to whatever matters most.
            var look = m_SinceHurt < 0.5f ? m_From : nearest != null && Mathf.Min(threat, prey) < Far ? nearest.Mover.At + Vector3.up * 0.2f - Body.EyesAt : Vector3.zero;
            face.Interest = look == Vector3.zero || Dead ? Vector3.zero : Quaternion.Inverse(Body.HeadTurn) * look;
        }

        // Tears run off the chin and fall; in terror, sweat flies off the forehead.
        void Weep(float dt)
        {
            var face = Body.Face;
            if (HunterBlood.Now == null || Body.Own || (m_Weep -= dt) > 0f || face.Tears < 0.45f)
                return;
            m_Weep = Mathf.Lerp(0.22f, 0.05f, face.Tears);
            var side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            var sweat = face.Now is HunterFace.Mood.Scared or HunterFace.Mood.Terror && UnityEngine.Random.value < 0.4f;
            var at = Body.HeadAt + Body.HeadTurn * (sweat ? new Vector3(side * 0.13f, 0.13f, 0.06f) : new Vector3(side * 0.095f, -0.03f, 0.165f)) * Body.Size;
            HunterBlood.Now.Tear(at, Mover.Speed * 0.5f + Body.HeadTurn * (sweat ? new Vector3(side * 0.9f, 1.1f, 0.2f) : new Vector3(side * 0.35f, 0.15f, 0.45f)), Body.Size);
        }

        // ---- Seen from inside ----

        // Where your own eyes are: in your head while you live; afterwards slowly back and up, upright all the while.
        public Vector3 View(float yaw)
        {
            if (!Dead)
                return Body.EyesAt;
            var back = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0.75f, -1.35f);
            var far = Mathf.SmoothStep(0f, 1f, Gone / 1.6f);
            if (Physics.SphereCast(m_DiedAt, 0.12f, back.normalized, out var hit, back.magnitude, HunterMover.Solid, QueryTriggerInteraction.Ignore) && hit.rigidbody == null)
                back = back.normalized * hit.distance;
            return m_DiedAt + back * far;
        }

        Vector3 m_DiedAt;
        // Call as it dies, with where the eyes were.
        public void SeenFrom(Vector3 eyes) => m_DiedAt = eyes;

        // Your own state, for everything on screen: red as you are hurt, grey as you go, colour again after you return.
        public void Colour() => Shader.SetGlobalVector("_HunterView", new Vector4(Dead ? Mathf.Clamp01(Gone / 0.8f) : 0f, Dead ? 0f : Mathf.Clamp01(0.75f - m_SinceHurt) * 0.8f + (Left < 0.35f ? 0.12f + 0.06f * Mathf.Sin(Time.time * 5f) : 0f), 0f, 0f));
    }
}
