using UnityEngine;

namespace BombayBlues.Experiences
{
    // What a face shows: the mood it is in, blinks, where it looks, and a mouth that follows the voice. Every part has
    // its own spring, so faces overshoot and settle instead of switching.
    public sealed class HunterFace
    {
        public enum Mood { Calm, Alert, Scared, Held, Dizzy, Happy, Angry, Hurt, Sly }
        public enum Part { LidUp, LidLow, Bulge, Pupil, Smile, Frown, BrowUp, BrowDown, Round, Puff, Jaw }
        const int k_Parts = 11;

        //                                  lids: upper, lower  bulge pupil smile frown up    down  round puff  jaw
        static readonly float[][] s_Moods =
        {
            new[] { -.34f, .00f, 1.00f, .52f, .10f, .00f, .00f, .00f, .00f, .00f, .00f }, // Calm: half asleep
            new[] { -.85f, .00f, 1.08f, .46f, .00f, .00f, .70f, .00f, .10f, .00f, .06f }, // Alert
            new[] { -1.0f, .00f, 1.26f, .30f, .00f, .80f, 1.00f, .00f, .00f, .00f, .34f }, // Scared
            new[] { -1.4f, .00f, 1.62f, .20f, .00f, .50f, 1.30f, .00f, .20f, .00f, 1.0f }, // Held
            new[] { -.10f, .20f, 1.10f, .62f, .00f, .30f, .30f, .00f, .50f, .40f, .22f }, // Dizzy
            new[] { -.30f, .38f, 1.02f, .58f, 1.10f, .00f, .40f, .00f, .00f, .35f, .16f }, // Happy
            new[] {  .02f, .28f, 1.00f, .42f, .00f, .60f, .00f, 1.10f, .00f, .00f, .12f }, // Angry
            new[] {  .80f, .80f, .92f, .36f, .00f, 1.10f, .00f, .90f, .00f, .20f, .30f }, // Hurt
            new[] {  .02f, .34f, 1.00f, .46f, .90f, .00f, .00f, .55f, .00f, .00f, .00f }, // Sly
        };
        // Screaming takes over the whole face: a monkey's all eyes, a monster's all teeth.
        static readonly float[] s_Shriek = { -1.5f, .00f, 1.55f, .20f, .45f, .55f, 1.30f, .00f, .00f, .00f, 1.22f };
        static readonly float[] s_Roar = { -.70f, .20f, 1.22f, .26f, .60f, .60f, .00f, 1.25f, .00f, .00f, 1.25f };
        static readonly float[] s_Speeds = { 7f, 6f, 5f, 4f, 5f, 5f, 6f, 6f, 9f, 6f, 9f };

        readonly HunterDial[] m_Parts = new HunterDial[k_Parts];
        readonly System.Random m_Random;
        float m_Blink = 2f, m_Closed, m_Glance, m_Sound, m_Shape, m_ShapeGoal, m_Open;
        Vector2 m_Look, m_LookGoal;
        bool m_Syllable;

        public Mood Now = Mood.Calm;
        // A bot's voice, 0..1: the mouth makes up its own shapes.
        public float Voice;
        // A player's real voice: the mouth does what theirs does.
        public HunterVoice.Mouth Mouth;
        // A monster roars where a monkey shrieks.
        public bool Fierce;
        // How hard it is screaming right now, 0..1.
        public float Scream { get; private set; }
        // Where to look, in the head's own space; zero looks about by itself.
        public Vector3 Interest;

        public HunterFace(int seed)
        {
            m_Random = new System.Random(seed);
            for (var i = 0; i < k_Parts; i++)
                m_Parts[i].At = s_Moods[0][i];
        }

        public float this[Part part] => m_Parts[(int)part].At;
        // Degrees right and up, each eye: dizzy eyes and stretched ones don't agree.
        public Vector2 Eye(int side) => m_Look + (Now == Mood.Dizzy ? Spin(side) : Now == Mood.Held ? new Vector2(side == 0 ? 9f : -9f, side == 0 ? 5f : -4f) : Vector2.zero);
        Vector2 Spin(int side) => new Vector2(Mathf.Cos(m_Clock * 9f + side * 2f), Mathf.Sin(m_Clock * 9f + side * 2f)) * 16f;
        float m_Clock;

        float Any(float from, float to) => from + (to - from) * (float)m_Random.NextDouble();

        public void Step(float dt)
        {
            m_Clock += dt;
            // A knock or a blow closes the eyes; otherwise a blink now and then, sometimes twice.
            m_Blink -= dt;
            if (m_Blink < 0f)
                (m_Closed, m_Blink) = (0.09f, Now is Mood.Scared or Mood.Held ? Any(0.7f, 1.6f) : m_Random.NextDouble() < 0.2 ? 0.22f : Any(1.6f, 4.8f));
            m_Closed -= dt;
            m_Glance -= dt;
            if (Interest.sqrMagnitude > 0.001f)
                m_LookGoal = new Vector2(Mathf.Atan2(Interest.x, Interest.z), Mathf.Atan2(Interest.y, new Vector2(Interest.x, Interest.z).magnitude)) * Mathf.Rad2Deg;
            else if (m_Glance < 0f)
                (m_LookGoal, m_Glance) = (new Vector2(Any(-20f, 20f), Any(-9f, 8f)), Now == Mood.Scared ? Any(0.15f, 0.5f) : Any(0.5f, 2.2f));
            m_LookGoal = Vector2.ClampMagnitude(m_LookGoal, 30f);
            // Eyes jump, they don't glide.
            m_Look = Vector2.MoveTowards(m_Look, m_LookGoal, 420f * dt);

            // The mouth: opens with loudness, and every syllable takes another shape between "oo" and "ee".
            var said = Mathf.Max(Voice, Mouth.Loud);
            var real = Mouth.Loud >= Voice && Mouth.Loud > 0f || Mouth.Scream > 0.05f;
            m_Sound = Mathf.Lerp(m_Sound, said, 1f - Mathf.Exp(-(said > m_Sound ? 45f : 20f) * dt));
            Scream = Mathf.Lerp(Scream, Mouth.Scream, 1f - Mathf.Exp(-(Mouth.Scream > Scream ? 26f : 7f) * dt));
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
            for (var i = 0; i < k_Parts; i++)
            {
                var goal = mood[i];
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
                }
                goal = Mathf.Lerp(goal, (Fierce ? s_Roar : s_Shriek)[i], Scream);
                // The jaw shakes with it.
                if ((Part)i == Part.Jaw)
                    goal += Scream * 0.07f * Mathf.Sin(m_Clock * 71f);
                var speed = s_Speeds[i];
                if ((Part)i is Part.Jaw or Part.Round && m_Sound > 0.05f)
                    speed = 13f;
                if ((Part)i == Part.LidUp && m_Closed > -0.1f)
                    speed = 15f;
                m_Parts[i].Follow(goal, speed, i is (int)Part.Bulge or (int)Part.BrowUp or (int)Part.BrowDown ? 0.42f : 0.72f, dt);
            }
        }

        // Struck: everything jumps at once and springs back.
        public void Jolt(float force)
        {
            m_Parts[(int)Part.Bulge].Speed += 9f * force;
            m_Parts[(int)Part.Jaw].Speed += 14f * force;
            m_Parts[(int)Part.Puff].Speed += 10f * force;
            m_Closed = 0f;
        }
    }
}
