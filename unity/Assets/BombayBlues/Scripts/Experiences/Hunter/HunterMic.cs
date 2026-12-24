using UnityEngine;

namespace BombayBlues.Experiences
{
    // The player's own microphone, listened to while they let it. Nothing is kept: each piece becomes the shape of
    // a mouth and a character's voice, and is forgotten. Unity's microphone is the same on Android, iPhone and a computer.
    public sealed class HunterMic : MonoBehaviour
    {
        public readonly HunterVoice Voice = new HunterVoice();
        // What the player chose, and the hold-to-talk or hold-to-mute button.
        [System.NonSerialized] public bool On;
        public bool Listening => m_Clip != null;
        // Whose voice it becomes. Set when a round gives out the parts.
        [System.NonSerialized] public bool Monster;
        // Each piece of sound in the character's voice, for whoever sends it to friends. The real one goes nowhere.
        public event System.Action<float[]> Spoken;

        HunterVoiceChanger m_Changer;
        bool m_Was;

        // Its length is what each reading takes.
        readonly float[] m_Piece = new float[256];
        AudioClip m_Clip;
        int m_At;
        float m_Retry;

        void Update()
        {
            if (!On || !Application.isFocused)
            {
                Stop();
                return;
            }
            if (m_Clip == null)
            {
                m_Retry -= Time.unscaledDeltaTime;
                if (m_Retry < 0f)
                    Begin();
                return;
            }
            var at = Microphone.GetPosition(null);
            // Taken by a call, or unplugged: try again soon, quietly.
            if (at < 0 || !Microphone.IsRecording(null))
            {
                Stop();
                m_Retry = 2f;
                return;
            }
            var waiting = (at - m_At + m_Clip.samples) % m_Clip.samples;
            // After a hiccup only the newest sound matters.
            if (waiting > Rate / 4)
                (m_At, waiting) = ((at - 2048 + m_Clip.samples) % m_Clip.samples, 2048);
            while (waiting >= m_Piece.Length)
            {
                m_Clip.GetData(m_Piece, m_At);
                Voice.Hear(m_Piece, 0, m_Piece.Length);
                if (m_Changer == null || m_Was != Monster)
                    (m_Changer, m_Was) = (new HunterVoiceChanger(Monster), Monster);
                m_Changer.Change(m_Piece, 0, m_Piece.Length);
                Spoken?.Invoke(m_Piece);
                m_At = (m_At + m_Piece.Length) % m_Clip.samples;
                waiting -= m_Piece.Length;
            }
        }

        const int Rate = HunterVoice.Rate;

        void Begin()
        {
            m_Retry = 2f;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                return;
#endif
            if (Microphone.devices.Length == 0)
                return;
            m_Clip = Microphone.Start(null, true, 1, Rate);
            m_At = 0;
            if (m_Clip != null && (m_Clip.channels != 1 || m_Clip.frequency != Rate))
                Stop();
        }

        void Stop()
        {
            if (m_Clip == null)
                return;
            Microphone.End(null);
            Destroy(m_Clip);
            m_Clip = null;
            Voice.Quiet();
        }

        void OnDisable() => Stop();
    }
}
