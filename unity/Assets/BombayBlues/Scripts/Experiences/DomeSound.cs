using UnityEngine;

namespace BombayBlues.Experiences
{
    // The Dome's sound: the show's music or a film's own sound, put through the hall (DomeAcoustics), and
    // what the lights follow: how strong its bass, middle and treble are now.
    [RequireComponent(typeof(AudioSource))]
    public sealed class DomeSound : MonoBehaviour
    {
        [SerializeField] AudioSource m_Source;
        [Tooltip("The crowd, as the lights go down and at the end.")]
        [SerializeField] AudioSource m_Crowd;
        [SerializeField] AudioClip m_Applause;

        DomeAcoustics m_Hall;
        float m_LowA, m_LowB, m_Rate;
        volatile float m_Bass, m_Middle, m_Treble;
        float m_Loudest = 0.05f;

        public AudioSource Source => m_Source;
        // Bass, middle, treble, 0..1, already smoothed.
        public Vector3 Levels { get; private set; }

        void Awake()
        {
            m_Rate = AudioSettings.outputSampleRate;
            m_Hall = new DomeAcoustics(m_Rate);
        }

        // turn: how far the head is from the stage (degrees, right positive).
        public void Follow(float turn, int seat, float volume, float dt)
        {
            if (m_Hall == null)
                return;
            m_Hall.Turn = Mathf.DeltaAngle(0f, turn) * Mathf.Deg2Rad;
            m_Hall.Seat = seat;
            m_Source.volume = Mathf.MoveTowards(m_Source.volume, volume, dt * 1.5f);
            m_Crowd.volume = volume * 0.5f;
            // Measured against the loudest so far, slowly forgotten, so quiet films move the lights too.
            var now = new Vector3(m_Bass, m_Middle, m_Treble) / Mathf.Max(m_Source.volume, 0.05f);
            if (!m_Source.isPlaying)
                now = Vector3.zero;
            m_Loudest = Mathf.Max(m_Loudest * (1f - 0.03f * dt), Mathf.Max(now.x, Mathf.Max(now.y, now.z)), 0.02f);
            now /= m_Loudest;
            // Up quickly, down slowly: it swells rather than flickers.
            var levels = Levels;
            for (var i = 0; i < 3; i++)
                levels[i] = Mathf.Lerp(levels[i], Mathf.Clamp01(now[i]), 1f - Mathf.Exp(-dt * (now[i] > levels[i] ? 11f : 2.6f)));
            Levels = levels;
        }

        public void Applaud(float level)
        {
            if (m_Applause != null)
                m_Crowd.PlayOneShot(m_Applause, level);
        }

        // On the audio thread.
        void OnAudioFilterRead(float[] data, int channels)
        {
            if (m_Hall == null || channels != 2)
                return;
            float low = 1f - Mathf.Exp(-2f * Mathf.PI * 140f / m_Rate), mid = 1f - Mathf.Exp(-2f * Mathf.PI * 2200f / m_Rate);
            float bass = 0f, middle = 0f, treble = 0f;
            for (var i = 0; i < data.Length; i += 2)
            {
                var x = (data[i] + data[i + 1]) * 0.5f;
                m_LowA += (x - m_LowA) * low;
                m_LowB += (x - m_LowB) * mid;
                bass += m_LowA * m_LowA;
                middle += (m_LowB - m_LowA) * (m_LowB - m_LowA);
                treble += (x - m_LowB) * (x - m_LowB);
            }
            var n = Mathf.Max(1, data.Length / 2);
            m_Bass = Mathf.Sqrt(bass / n);
            m_Middle = Mathf.Sqrt(middle / n) * 1.2f;
            m_Treble = Mathf.Sqrt(treble / n) * 2.2f;
            m_Hall.Process(data, channels);
        }
    }
}
