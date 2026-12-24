using UnityEngine;

namespace BombayBlues.Experiences
{
    // Everything the race sounds like. The player's four motors and the air rushing by are made live, so they
    // follow the sticks at once; songs, places, rivals and effects are files (design/sounds/synth_drone_sounds.py,
    // songs credited in THIRD_PARTY_NOTICES.md).
    [RequireComponent(typeof(AudioSource))]
    public sealed class DroneSound : MonoBehaviour
    {
        // In the order of m_Cues.
        public enum Cue { Gate, StuntGate, Missed, Trick, Stunt, Near, Scrape, Crash, Back, Boost, Count, Go, Lap, Finish, Edge }

        [SerializeField] AudioClip[] m_Cues;
        [Tooltip("One of each for every DroneCourse.Stage, in order.")]
        [SerializeField] AudioClip[] m_Songs;
        [Tooltip("Who made each song, as its licence asks.")]
        [SerializeField] string[] m_Credits;
        [SerializeField] AudioClip[] m_Places;
        [SerializeField] AudioClip m_RivalMotors;
        [SerializeField] AudioSource m_Song, m_Place, m_Effects;
        [SerializeField] AudioLowPassFilter m_Muffle;

        const float k_PlaceLevel = 0.75f;

        readonly AudioSource[] m_Rivals = new AudioSource[3];
        readonly float[] m_RivalFar = new float[3];
        readonly float[] m_Spin = new float[4], m_Turns = new float[4], m_TurnsNow = { 90f, 90f, 90f, 90f };
        float[] m_Echo;
        int m_EchoAt;
        volatile float m_Wind, m_Gain, m_Strain, m_Inside;
        float m_WindNow, m_GainNow, m_StrainNow, m_InsideNow, m_Buzz, m_Low, m_Band, m_Roar, m_RoarLow, m_Side, m_Flutter, m_Rate;
        float m_Dip, m_SongNow, m_Cut = 22000f;
        uint m_Seed = 77123u;

        public bool HasSong => m_Song.clip != null;
        public string Credit { get; private set; } = "";

        void Awake()
        {
            m_Rate = AudioSettings.outputSampleRate;
            m_Echo = new float[Mathf.CeilToInt(m_Rate * 0.12f)];
            var source = GetComponent<AudioSource>();
            source.clip = null;
            source.loop = true;
            source.spatialBlend = 0f;
            source.Play();
        }

        // Rivals are heard from where they are.
        public void Follow(Transform[] rivals)
        {
            for (var i = 0; i < m_Rivals.Length && i < rivals.Length; i++)
            {
                var source = m_Rivals[i] = rivals[i].gameObject.AddComponent<AudioSource>();
                source.clip = m_RivalMotors;
                source.loop = true;
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = 3f;
                source.maxDistance = 120f;
                // The pitch as one passes is worked out below: the engine's own would jump whenever a race restarts.
                source.dopplerLevel = 0f;
                source.time = i * 0.31f;
            }
        }

        public void Enter(DroneCourse.Stage stage)
        {
            Swap(m_Song, m_Songs, (int)stage);
            Credit = m_Credits != null && (int)stage < m_Credits.Length ? m_Credits[(int)stage] : "";
            Swap(m_Place, m_Places, (int)stage);
        }

        static void Swap(AudioSource source, AudioClip[] clips, int i)
        {
            var clip = clips != null && i < clips.Length ? clips[i] : null;
            if (source.clip == clip && source.isPlaying)
                return;
            source.Stop();
            source.clip = clip;
            source.volume = 0f;
            if (clip != null)
                source.Play();
        }

        // From the top, for the start of a run.
        public void Restart()
        {
            if (m_Song.clip == null)
                return;
            m_Song.time = 0f;
            m_Song.Play();
        }

        // Every frame. motors: how hard each of the four is working, 0..1 (DroneBody's order); speed in m/s; gain 0
        // silences the drone; strain 0..1; inside 0..1 for walls and roof close round you.
        public void Fly(float[] motors, float speed, float gain, float strain = 0f, float inside = 0f)
        {
            // Push goes with the square of the turns. Four motors never quite match.
            for (var i = 0; i < 4; i++)
                m_Turns[i] = (72f + 205f * Mathf.Sqrt(motors[i])) * (1f + (i - 1.5f) * 0.011f);
            m_Wind = Mathf.Clamp01(speed / 50f);
            m_Gain = gain;
            m_Strain = Mathf.Clamp01(strain);
            m_Inside = inside;
        }

        public void Play(Cue cue, float level = 1f, float pitch = 1f)
        {
            var clip = m_Cues != null && (int)cue < m_Cues.Length ? m_Cues[(int)cue] : null;
            if (clip == null)
                return;
            // Only quick, small sounds change pitch, and those never overlap a long one that would bend with them.
            m_Effects.pitch = pitch;
            m_Effects.PlayOneShot(clip, level * 0.75f);
            if (cue is Cue.Crash or Cue.Finish or Cue.StuntGate)
                m_Dip = Mathf.Max(m_Dip, cue == Cue.Crash ? 1f : 0.45f);
        }

        // song 0..1 how far forward the music is; muffled as if from another room; hush for a system panel.
        public void Mix(float song, bool muffled, bool hush, float dt)
        {
            m_Dip = Mathf.MoveTowards(m_Dip, 0f, dt * 0.8f);
            var level = song * (hush ? 0.2f : 1f) * (1f - 0.7f * m_Dip);
            m_SongNow = Mathf.MoveTowards(m_SongNow, level, dt * 1.6f);
            m_Song.volume = m_SongNow * BBMusic.Volume;
            m_Place.volume = Mathf.MoveTowards(m_Place.volume, k_PlaceLevel * (hush ? 0.2f : 1f), dt * 0.8f);
            var cut = muffled ? 700f : Mathf.Lerp(22000f, 900f, Mathf.Clamp01(m_Dip * 1.3f - 0.3f));
            m_Cut *= Mathf.Pow(cut / m_Cut, 1f - Mathf.Exp(-6f * dt));
            m_Muffle.cutoffFrequency = m_Cut;
        }

        public void Rival(int i, bool heard, float dt)
        {
            var source = m_Rivals[i];
            if (source == null)
                return;
            if (heard != source.isPlaying && source.gameObject.activeInHierarchy)
            {
                if (heard)
                    source.Play();
                else
                    source.Pause();
            }
            var listener = Camera.main;
            if (!heard || listener == null || dt <= 0f)
                return;
            var far = Vector3.Distance(source.transform.position, listener.transform.position);
            var closing = Mathf.Clamp((m_RivalFar[i] - far) / dt, -60f, 60f);
            m_RivalFar[i] = far;
            source.pitch = Mathf.Lerp(source.pitch, 343f / (343f - closing) * (0.96f + i * 0.05f), 1f - Mathf.Exp(-14f * dt));
            source.volume = 0.8f;
        }

        public void Silence()
        {
            m_Gain = 0f;
            m_Song.Stop();
            m_Place.Stop();
            foreach (var rival in m_Rivals)
                if (rival != null)
                    rival.Stop();
        }

        float Noise()
        {
            m_Seed ^= m_Seed << 13;
            m_Seed ^= m_Seed >> 17;
            m_Seed ^= m_Seed << 5;
            return m_Seed / 2147483648f - 1f;
        }

        // Shaped on a recording of a real race: a hum at 140 to 180 Hz, the blades' own note three times
        // higher and nearly as strong, and a roar on top that falls away past 4 kHz.
        void OnAudioFilterRead(float[] data, int channels)
        {
            if (m_Rate <= 0f || m_Echo == null)
                return;
            var dt = 1f / m_Rate;
            var roarA = 1f - Mathf.Exp(-2f * Mathf.PI * 4000f * dt);
            var floorA = 1f - Mathf.Exp(-2f * Mathf.PI * 700f * dt);
            var near = (int)(m_Rate * 0.043f);
            var size = m_Echo.Length;
            for (var s = 0; s < data.Length; s += channels)
            {
                m_WindNow += (m_Wind - m_WindNow) * 0.0002f;
                m_GainNow += (m_Gain - m_GainNow) * 0.0006f;
                m_StrainNow += (m_Strain - m_StrainNow) * 0.0004f;
                m_InsideNow += (m_Inside - m_InsideNow) * 0.00008f;
                float hum = 0f, blades = 0f, side = 0f;
                for (var i = 0; i < 4; i++)
                {
                    m_TurnsNow[i] += (m_Turns[i] - m_TurnsNow[i]) * 0.0005f;
                    var spin = m_Spin[i] + m_TurnsNow[i] * dt;
                    m_Spin[i] = spin = spin >= 1f ? spin - 1f : spin;
                    // Parabolas for sines: near enough here, and a phone has better things to do.
                    var saw = spin * 2f - 1f;
                    var b = spin * 3f;
                    b = (b - (int)b) * 2f - 1f;
                    var blade = 4f * b * (1f - (b < 0f ? -b : b));
                    hum += saw * 0.6f;
                    blades += blade + 0.35f * b;
                    side += i % 2 == 0 ? blade + saw : -blade - saw;
                }
                var hiss = Noise();
                m_Roar += (hiss - m_Roar) * roarA;
                m_RoarLow += (m_Roar - m_RoarLow) * floorA;
                // The roar comes in beats as each blade passes, and flutters in the drone's own wash.
                m_Flutter += (Noise() * 40f - m_Flutter) * 0.0006f;
                var roar = (m_Roar - m_RoarLow) * (0.7f + 0.09f * blades + m_StrainNow * m_Flutter);
                m_Low += (hiss - m_Low) * (0.02f + 0.13f * m_WindNow);
                m_Band += (m_Low - m_Band) * 0.012f;
                var motors = hum * 0.030f + blades * 0.026f + roar * (0.10f + 0.12f * m_StrainNow);
                m_Buzz += (motors - m_Buzz) * 0.55f;
                var bed = m_Buzz + (m_Low - m_Band) * m_WindNow * m_WindNow * 0.95f;
                m_Side += (side * 0.010f - m_Side) * 0.4f;
                // Walls close by throw it back.
                var first = m_Echo[(m_EchoAt + size - near) % size];
                var second = m_Echo[m_EchoAt];
                m_Echo[m_EchoAt] = bed + second * 0.45f * m_InsideNow;
                m_EchoAt = m_EchoAt + 1 == size ? 0 : m_EchoAt + 1;
                var left = (bed + m_Side + first * 0.50f * m_InsideNow) * m_GainNow;
                var right = (bed - m_Side + second * 0.60f * m_InsideNow) * m_GainNow;
                data[s] = Mathf.Clamp(left, -0.95f, 0.95f);
                if (channels > 1)
                    data[s + 1] = Mathf.Clamp(right, -0.95f, 0.95f);
                for (var c = 2; c < channels; c++)
                    data[s + c] = 0f;
            }
        }
    }
}
