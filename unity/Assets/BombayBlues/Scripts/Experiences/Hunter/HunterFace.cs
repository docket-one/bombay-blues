using UnityEngine;

namespace BombayBlues.Experiences
{
    // What a face shows: the mood it is in, blinks, where it looks, tears, and a mouth that follows the voice. Every part
    // has its own spring, so faces overshoot and settle instead of switching.
    public sealed class HunterFace
    {
        // Few, and none that could be taken for another across a room (founder, 25 December).
        public enum Mood { Calm, Happy, Scared, Terror, Cry, Shock, Pain, Angry, Dizzy, Strangled, Hungry, Dead }
        // Smile to Tongue are moves of the skin, in the order the bodies were sculpted (rig.py).
        public enum Part { LidUp, LidLow, Bulge, Pupil, Smile, Frown, BrowUp, BrowDown, Round, Puff, Worry, Sneer, Squeeze, Wide, Skew, Tongue, Jaw }
        const int k_Parts = 17;
        public const int Shapes = 12;

        // Everything not said is at rest.
        static float[] Look(float lidUp = 0f, float lidLow = 0f, float bulge = 1f, float pupil = 0.5f, float smile = 0f, float frown = 0f, float browUp = 0f, float browDown = 0f, float round = 0f, float puff = 0f, float worry = 0f, float sneer = 0f, float squeeze = 0f, float wide = 0f, float skew = 0f, float tongue = 0f, float jaw = 0f) =>
            new[] { lidUp, lidLow, bulge, pupil, smile, frown, browUp, browDown, round, puff, worry, sneer, squeeze, wide, skew, tongue, jaw };

        static readonly float[][] s_Moods =
        {
            Look(lidUp: -.30f, pupil: .52f, smile: .15f), // Calm: half asleep
            Look(lidUp: -.10f, lidLow: .55f, bulge: 1.04f, pupil: .62f, smile: 1.45f, browUp: .9f, puff: .5f, squeeze: .5f, jaw: .55f), // Happy: laughing
            Look(lidUp: -1.05f, bulge: 1.30f, pupil: .30f, frown: .85f, browUp: .35f, worry: 1.45f, sneer: .55f, wide: 1.0f, jaw: .13f), // Scared: teeth chattering
            Look(lidUp: -1.6f, bulge: 1.72f, pupil: .15f, frown: .75f, browUp: 1.3f, worry: 1.3f, wide: .60f, tongue: .25f, jaw: 1.22f), // Terror: screaming
            Look(lidUp: .42f, lidLow: .55f, bulge: 1.04f, pupil: .60f, frown: 1.6f, browUp: .15f, worry: 1.6f, squeeze: .70f, wide: .95f, jaw: .80f), // Cry: wailing
            Look(lidUp: -1.5f, bulge: 1.42f, pupil: .24f, browUp: 1.6f, round: 1.35f, jaw: .62f), // Shock: a small round mouth
            Look(lidUp: 1.0f, lidLow: .95f, bulge: .92f, frown: .60f, browDown: 1.2f, sneer: 1.4f, squeeze: 1.4f, wide: 1.2f, jaw: .10f), // Pain: eyes shut, teeth together
            Look(lidUp: .05f, lidLow: .25f, bulge: 1.05f, pupil: .34f, smile: .15f, frown: .50f, browDown: 1.55f, sneer: 1.1f, wide: .55f, jaw: .42f), // Angry
            Look(lidUp: -.10f, lidLow: .20f, bulge: 1.12f, pupil: .60f, browUp: .50f, round: .45f, skew: 1.2f, tongue: .75f, jaw: .30f), // Dizzy: tongue out, eyes going round
            Look(lidUp: -1.6f, bulge: 2.0f, pupil: .13f, browUp: 1.5f, round: .55f, puff: 1.5f, worry: .60f, tongue: 1.2f, jaw: .62f), // Strangled: eyes popping
            Look(lidUp: -.20f, lidLow: .25f, bulge: 1.05f, pupil: .30f, smile: 1.1f, browDown: .80f, sneer: .60f, tongue: .30f, jaw: .55f), // Hungry: a monster that has seen you
            Look(lidUp: -.45f, bulge: 1.16f, pupil: .34f, worry: .50f, skew: .55f, tongue: 1.2f, jaw: .50f), // Dead
        };
        // Screaming takes over the whole face: a monkey's all eyes, a monster's all teeth.
        static readonly float[] s_Shriek = Look(lidUp: -1.5f, bulge: 1.55f, pupil: .20f, smile: .20f, frown: .45f, browUp: 1.0f, worry: .90f, wide: .60f, jaw: 1.22f);
        static readonly float[] s_Roar = Look(lidUp: -.70f, lidLow: .20f, bulge: 1.22f, pupil: .26f, smile: .40f, frown: .50f, browDown: 1.25f, sneer: 1.3f, wide: .50f, tongue: .40f, jaw: 1.25f);
        static readonly float[] s_Speeds = { 7f, 6f, 5f, 4f, 5f, 5f, 6f, 6f, 9f, 6f, 5f, 7f, 7f, 6f, 5f, 3.5f, 9f };

        readonly HunterDial[] m_Parts = new HunterDial[k_Parts];
        readonly System.Random m_Random;
        float m_Blink = 2f, m_Closed, m_Glance, m_Sound, m_Shape, m_ShapeGoal, m_Open, m_Shiver;
        Vector2 m_Look, m_LookGoal;
        bool m_Syllable;

        public Mood Now = Mood.Calm;
        // A bot's voice, 0..1: the mouth makes up its own shapes.
        public float Voice;
        // A player's real voice: the mouth does what theirs does.
        public HunterVoice.Mouth Mouth;
        // A monster roars where a monkey shrieks.
        public bool Fierce;
        // How near the danger is, 0..1: how much of the fear shows while it is Scared, and how much it shakes.
        public float Fear = 1f;
        // How hard it trembles right now, 0..1; the body does it too.
        public float Shiver => m_Shiver;
        // How hard it is screaming right now, 0..1.
        public float Scream { get; private set; }
        // Where to look, in the head's own space; zero looks about by itself.
        public Vector3 Interest;
        // An eye swollen shut, 0..1, each side; and it stays so.
        public readonly float[] Swollen = new float[2];
        // Wet cheeks, and eyes gone red: 0..1.
        public float Tears { get; private set; }
        public float Red { get; private set; }
        // How the head itself takes part: sobs, laughs, shakes itself, turns away. Degrees.
        public Vector3 Nod { get; private set; }

        public HunterFace(int seed)
        {
            m_Random = new System.Random(seed);
            for (var i = 0; i < k_Parts; i++)
                m_Parts[i].At = s_Moods[0][i];
        }

        public float this[Part part] => m_Parts[(int)part].At;
        // Skin move number i.
        public float Shape(int i) => m_Parts[(int)Part.Smile + i].At + Always[i];
        // How this one is made: added to whatever it feels, so no two monsters have the same face.
        public readonly float[] Always = new float[Shapes];
        public void Born(params (Part part, float much)[] parts)
        {
            foreach (var (part, much) in parts)
                Always[part - Part.Smile] = much;
        }
        // The upper lid of one eye.
        public float Lid(int side) => Swollen[side] > 0.05f ? Mathf.Max(this[Part.LidUp], Swollen[side]) : this[Part.LidUp];
        // Degrees right and up, each eye: dizzy eyes and stretched ones don't agree, and dead ones have given up.
        public Vector2 Eye(int side) => m_Look + Now switch
        {
            Mood.Dizzy => new Vector2(Mathf.Cos(m_Clock * 9f + side * 2f), Mathf.Sin(m_Clock * 9f + side * 2f)) * 16f,
            Mood.Strangled => new Vector2(side == 0 ? -17f : 19f, side == 0 ? 11f : -8f) + Tremble(side) * 3f,
            Mood.Terror => Tremble(side) * 2.6f,
            Mood.Scared => Tremble(side) * (1.4f * Fear),
            Mood.Dead => new Vector2(side == 0 ? -14f : 9f, side == 0 ? 16f : -9f),
            _ => Vector2.zero,
        };
        Vector2 Tremble(int side) => new(Mathf.Sin(m_Clock * 47f + side), Mathf.Sin(m_Clock * 39f + side * 2f));
        float m_Clock;

        float Any(float from, float to) => from + (to - from) * (float)m_Random.NextDouble();

        public void Step(float dt)
        {
            m_Clock += dt;
            var dead = Now == Mood.Dead;
            // A knock or a blow closes the eyes; otherwise a blink now and then, sometimes twice.
            m_Blink -= dt;
            if (m_Blink < 0f && !dead)
                (m_Closed, m_Blink) = (0.09f, Now is Mood.Scared or Mood.Cry ? Any(0.7f, 1.6f) : m_Random.NextDouble() < 0.2 ? 0.22f : Any(1.6f, 4.8f));
            m_Closed -= dt;
            m_Glance -= dt;
            if (dead)
                m_LookGoal = Vector2.zero;
            else if (Interest.sqrMagnitude > 0.001f)
                m_LookGoal = new Vector2(Mathf.Atan2(Interest.x, Interest.z), Mathf.Atan2(Interest.y, new Vector2(Interest.x, Interest.z).magnitude)) * Mathf.Rad2Deg;
            else if (m_Glance < 0f)
                (m_LookGoal, m_Glance) = (new Vector2(Any(-20f, 20f), Any(-9f, 8f)), Now is Mood.Scared or Mood.Terror ? Any(0.12f, 0.4f) : Any(0.5f, 2.2f));
            m_LookGoal = Vector2.ClampMagnitude(m_LookGoal, 30f);
            // Eyes jump, they don't glide; dying ones do.
            m_Look = Vector2.MoveTowards(m_Look, m_LookGoal, (dead ? 30f : 420f) * dt);

            var weep = Now switch { Mood.Cry => 1f, Mood.Terror => 0.75f, Mood.Scared => 0.5f * Fear, Mood.Strangled or Mood.Pain => 0.6f, _ => 0f };
            Tears = Fierce ? 0f : Mathf.MoveTowards(Tears, weep, dt * (weep > Tears ? 1.4f : 0.15f));
            Red = Mathf.MoveTowards(Red, Now is Mood.Strangled or Mood.Cry ? 1f : Now is Mood.Pain or Mood.Angry or Mood.Terror ? 0.6f : dead ? 0.4f : 0f, dt * 0.8f);
            m_Shiver = Mathf.MoveTowards(m_Shiver, Now switch { Mood.Terror => 1f, Mood.Scared => Fear, Mood.Cry => 0.6f, Mood.Strangled or Mood.Pain => 0.5f, _ => 0f }, dt * 3f);
            // Sobbing comes in breaths: in, in, in, and a long one out.
            var sob = Now == Mood.Cry ? Mathf.Abs(Mathf.Sin(m_Clock * 6.2f)) * (0.55f + 0.45f * Mathf.Sin(m_Clock * 1.55f)) : 0f;
            Nod = Now switch
            {
                Mood.Cry => new Vector3(-12f + 20f * sob, 0f, 5f * Mathf.Sin(m_Clock * 1.7f)),
                Mood.Happy => new Vector3(-9f + 6f * Mathf.Sin(m_Clock * 17f), 0f, 4f * Mathf.Sin(m_Clock * 3.1f)),
                // Drawn down between the shoulders, looking up at it.
                Mood.Scared => new Vector3(9f * Fear, 0f, 0f),
                Mood.Terror => new Vector3(-13f, 0f, 0f),
                Mood.Dizzy => new Vector3(6f * Mathf.Sin(m_Clock * 4f), 0f, 9f * Mathf.Cos(m_Clock * 4f)),
                Mood.Dead => new Vector3(8f, 0f, 12f),
                _ => Vector3.zero,
            } + new Vector3(Mathf.Sin(m_Clock * 61f), Mathf.Sin(m_Clock * 53f), Mathf.Sin(m_Clock * 71f)) * (2.0f * m_Shiver);

            // The mouth: opens with loudness, and every syllable takes another shape between "oo" and "ee".
            var said = dead ? 0f : Mathf.Max(Voice, Mouth.Loud);
            var real = Mouth.Loud >= Voice && Mouth.Loud > 0f || Mouth.Scream > 0.05f;
            m_Sound = Mathf.Lerp(m_Sound, said, 1f - Mathf.Exp(-(said > m_Sound ? 45f : 20f) * dt));
            var scream = dead ? 0f : Mouth.Scream;
            Scream = Mathf.Lerp(Scream, scream, 1f - Mathf.Exp(-(scream > Scream ? 26f : 7f) * dt));
            var loud = m_Sound > 0.12f;
            if (loud && !m_Syllable)
                m_ShapeGoal = Any(-1f, 1f);
            m_Syllable = m_Sound > (m_Syllable ? 0.08f : 0.12f);
            if (real)
                m_ShapeGoal = Mouth.Round - Mathf.Max(Mouth.Wide, Mouth.Hiss * 0.6f);
            m_Shape = Mathf.Lerp(m_Shape, m_Syllable ? m_ShapeGoal : 0f, 1f - Mathf.Exp(-(real ? 34f : 22f) * dt));
            m_Open = Mathf.Lerp(m_Open, real ? (0.30f + 0.85f * Mouth.Open) * (1f - 0.75f * Mouth.Hiss) : 1.05f - 0.35f * Mathf.Abs(m_Shape), 1f - Mathf.Exp(-34f * dt));
            // Eyes stay open through a scream.
            if (Scream > 0.3f)
                m_Closed = -1f;

            var mood = s_Moods[(int)Now];
            var share = Now == Mood.Scared ? Mathf.SmoothStep(0.25f, 1f, Fear) : 1f;
            for (var i = 0; i < k_Parts; i++)
            {
                var goal = Mathf.Lerp(s_Moods[0][i], mood[i], share);
                switch ((Part)i)
                {
                    case Part.LidUp when m_Closed > 0f: goal = 1f; break;
                    case Part.LidLow when m_Closed > 0f: goal = Mathf.Max(goal, 0.5f); break;
                    case Part.LidUp: goal -= m_Sound * 0.5f; break;
                    case Part.Jaw: goal = Mathf.Max(goal * (1f - 0.6f * Mathf.Min(1f, m_Sound * 4f)), 0f) + m_Sound * m_Open * 1.2f; break;
                    // A mouth full of long teeth can't purse as far.
                    case Part.Round: goal += Mathf.Max(0f, m_Shape) * Mathf.Min(1f, m_Sound * 3f) * (Fierce ? 0.25f : 1f); break;
                    case Part.Smile: goal += Mathf.Max(0f, -m_Shape) * Mathf.Min(1f, m_Sound * 3f) * 0.7f; break;
                    case Part.BrowUp: goal += m_Sound * 0.6f; break;
                    case Part.Puff: goal += Mathf.Max(0f, m_Shape) * m_Sound * 0.5f; break;
                    // Lips quiver before the rest gives way.
                    case Part.Frown: goal += m_Shiver * 0.30f * Mathf.Sin(m_Clock * 47f); break;
                    case Part.Wide: goal += m_Shiver * 0.25f * Mathf.Sin(m_Clock * 58f); break;
                }
                goal = Mathf.Lerp(goal, (Fierce ? s_Roar : s_Shriek)[i], Scream);
                // The jaw shakes with it, and chatters with fear.
                if ((Part)i == Part.Jaw)
                    goal += Scream * 0.07f * Mathf.Sin(m_Clock * 71f) + m_Shiver * 0.10f * Mathf.Sin(m_Clock * 62f) + sob * 0.35f;
                var speed = s_Speeds[i];
                if ((Part)i is Part.Jaw or Part.Round && m_Sound > 0.05f)
                    speed = 13f;
                if ((Part)i == Part.LidUp && m_Closed > -0.1f)
                    speed = 15f;
                if (dead)
                    speed = Mathf.Min(speed, 1.4f);
                m_Parts[i].Follow(goal, speed, i is (int)Part.Bulge or (int)Part.BrowUp or (int)Part.BrowDown or (int)Part.Tongue ? 0.42f : 0.72f, dt);
            }
        }

        // Shuts the eyes now; keeps them open.
        public void Blink() => m_Closed = 0.09f;
        public void Awake() => (m_Blink, m_Closed) = (1f, m_Closed);

        // Struck: everything jumps at once and springs back.
        public void Jolt(float force)
        {
            m_Parts[(int)Part.Bulge].Speed += 9f * force;
            m_Parts[(int)Part.Jaw].Speed += 14f * force;
            m_Parts[(int)Part.Puff].Speed += 10f * force;
            m_Parts[(int)Part.Skew].Speed += (m_Random.NextDouble() < 0.5 ? -1f : 1f) * 16f * force;
            m_Closed = 0f;
        }
    }
}
