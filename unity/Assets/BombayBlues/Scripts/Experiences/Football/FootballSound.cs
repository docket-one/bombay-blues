using UnityEngine;

namespace BombayBlues.Experiences
{
    // What a match sounds like: boots, bodies, whistle and Pulse from where they happen, a crowd that rises and falls
    // with play, and a song kept low. Sounds: design/sounds/synth_football_sounds.py. Songs are credited in the game.
    public sealed class FootballSound : MonoBehaviour
    {
        // Named as their files are.
        public enum Cue { Pass, Kick, Strike, Bounce, Header, Post, Net, Catch, Parry, Tackle, Slide, Skill, Wall, Whistle, LongWhistle, Gather, Release, Pulse, Meet, Struggle, Ready, Goal, Ooh }

        const string k_Key = "bb.gfc.effects";
        [SerializeField] AudioClip[] m_Cues;
        [SerializeField] AudioClip m_MenuSong, m_MatchSong;
        [SerializeField] AudioSource m_Song, m_Calm, m_Loud, m_Weather;
        [SerializeField] AudioClip m_RainFall, m_SnowWind;
        [SerializeField] AudioLowPassFilter m_Muffle;
        [SerializeField] string m_Credit;

        readonly AudioSource[] m_Voices = new AudioSource[10];
        int m_Next;
        float m_Cheer, m_Dip, m_SongNow, m_Cut = 22000f;

        public string Credit => m_Credit;
        public static int Effects
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(k_Key, 8), 0, 10);
            set => PlayerPrefs.SetInt(k_Key, Mathf.Clamp(value, 0, 10));
        }
        static float Level => Mathf.Pow(Effects / 10f, 1.3f);

        void Awake()
        {
            for (var i = 0; i < m_Voices.Length; i++)
            {
                var voice = m_Voices[i] = new GameObject("Voice").AddComponent<AudioSource>();
                voice.transform.SetParent(transform, false);
                voice.playOnAwake = false;
                // Mostly from its place, partly everywhere: a kick 25 m away is still heard.
                voice.spatialBlend = 0.75f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.minDistance = 4f;
                voice.maxDistance = 75f;
                voice.dopplerLevel = 0f;
            }
        }

        public void Enter()
        {
            m_Calm.Play();
            m_Loud.time = 3f;
            m_Loud.Play();
            Song(false);
        }

        public void Weather(bool rain, bool snow)
        {
            var clip = rain ? m_RainFall : snow ? m_SnowWind : null;
            if (m_Weather.clip == clip)
                return;
            m_Weather.Stop();
            m_Weather.clip = clip;
            if (clip != null)
                m_Weather.Play();
        }

        public void Song(bool match)
        {
            var clip = match ? m_MatchSong : m_MenuSong;
            if (m_Song.clip == clip && m_Song.isPlaying || clip == null)
                return;
            m_Song.clip = clip;
            m_SongNow = 0f;
            m_Song.Play();
        }

        public void Play(Cue cue, Vector3 at, float level = 1f, float pitch = 1f)
        {
            var voice = m_Voices[m_Next++ % m_Voices.Length];
            voice.transform.position = at;
            // The crowd and the light are all round you.
            voice.spatialBlend = cue is Cue.Goal or Cue.Ooh or Cue.Ready or Cue.Whistle or Cue.LongWhistle ? 0.2f : 0.75f;
            voice.pitch = pitch;
            voice.volume = level * Level;
            voice.clip = m_Cues[(int)cue];
            voice.Play();
            if (cue is Cue.Goal or Cue.Release or Cue.Pulse)
                m_Dip = 1f;
        }

        public void Mix(float cheer, float song, bool muffled, bool hush, float dt)
        {
            m_Cheer = Mathf.MoveTowards(m_Cheer, cheer, dt * 0.9f);
            m_Dip = Mathf.MoveTowards(m_Dip, 0f, dt * 0.6f);
            var quiet = hush ? 0.15f : muffled ? 0.35f : 1f;
            m_Calm.volume = Mathf.Lerp(0.55f, 0.35f, m_Cheer) * Level * quiet;
            m_Loud.volume = Mathf.Pow(m_Cheer, 1.6f) * 0.75f * Level * quiet;
            m_Weather.volume = 0.5f * Level * quiet;
            m_SongNow = Mathf.MoveTowards(m_SongNow, song * (hush ? 0.2f : 1f) * (1f - 0.6f * m_Dip), dt * 0.8f);
            m_Song.volume = m_SongNow * BBMusic.Volume;
            m_Cut *= Mathf.Pow((muffled ? 800f : 22000f) / m_Cut, 1f - Mathf.Exp(-6f * dt));
            m_Muffle.cutoffFrequency = m_Cut;
        }

        public void Hold(bool held)
        {
            foreach (var voice in m_Voices)
                if (held)
                    voice.Pause();
                else
                    voice.UnPause();
        }

        public void Silence()
        {
            foreach (var source in GetComponentsInChildren<AudioSource>())
                source.Stop();
            m_Calm.Stop();
            m_Loud.Stop();
            m_Weather.Stop();
        }
    }
}
