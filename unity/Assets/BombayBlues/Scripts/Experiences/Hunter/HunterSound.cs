using System;
using System.Collections.Generic;
using UnityEngine;
using Cue = BombayBlues.Experiences.HunterMatch.Cue;

namespace BombayBlues.Experiences
{
    // Everything heard in Hunter Inbound: each hand, voice and door from where it is, dull when a wall is in between, and
    // music that follows how close the danger is. Sounds: design/sounds/synth_hunter_sounds.py. Songs are credited in the game.
    public sealed class HunterSound : MonoBehaviour
    {
        public enum Song { Menu, Calm, Tense, Won }
        const string k_Effects = "bb.hunter.effects", k_Voices = "bb.hunter.voices";

        // Named as their files are: a cue's own name and a number.
        [SerializeField] AudioClip[] m_Clips, m_Songs;
        [SerializeField] AudioClip m_Heart;
        [SerializeField] string m_Credit;

        sealed class Mouth { public AudioSource From; public AudioLowPassFilter Wall; public HunterPlayer Who; public float Level, Look; public bool Voice; }
        readonly Mouth[] m_Mouths = new Mouth[26];
        readonly AudioSource[] m_Decks = new AudioSource[2];
        AudioSource m_Air, m_Beat, m_Flat;
        readonly Dictionary<string, List<AudioClip>> m_ByName = new();
        readonly System.Random m_Random = new(5);
        int m_Next, m_Deck;
        float m_BeatIn, m_Dip;
        Song m_Playing = (Song)(-1);

        public string Credit => m_Credit;
        public static int Effects { get => Level(k_Effects); set => PlayerPrefs.SetInt(k_Effects, Mathf.Clamp(value, 0, 10)); }
        public static int Voices { get => Level(k_Voices); set => PlayerPrefs.SetInt(k_Voices, Mathf.Clamp(value, 0, 10)); }
        static int Level(string key) => Mathf.Clamp(PlayerPrefs.GetInt(key, 8), 0, 10);
        static float Loud(int level) => Mathf.Pow(level / 10f, 1.3f);

        static bool Spoken(Cue cue) => cue is Cue.Whimper or Cue.Shriek or Cue.Sob or Cue.Chatter or Cue.Growl or Cue.Roar or Cue.Bellow or Cue.Pounce or Cue.Shout or Cue.Whistle;

        // How far each carries (m), and how loud it is.
        static (float far, float loud) Carries(Cue cue) => cue switch
        {
            Cue.Bellow or Cue.Boom or Cue.Bell or Cue.Show => (120f, 1f),
            Cue.Roar or Cue.Shriek or Cue.Shout or Cue.Shutter or Cue.Break or Cue.Saw or Cue.Slam or Cue.Turn => (60f, 1f),
            Cue.Step => (20f, 0.5f),
            Cue.Thump => (55f, 1f),
            Cue.Jump or Cue.Click or Cue.Stone => (26f, 0.6f),
            Cue.Growl => (30f, 0.9f),
            Cue.Chatter => (18f, 0.6f),
            Cue.Land => (30f, 0.7f),
            _ => (38f, 0.85f),
        };

        void Awake()
        {
            foreach (var clip in m_Clips)
            {
                var name = clip.name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
                if (!m_ByName.TryGetValue(name, out var list))
                    m_ByName[name] = list = new List<AudioClip>();
                list.Add(clip);
            }
            AudioSource Source(string name, bool loop)
            {
                var source = new GameObject(name).AddComponent<AudioSource>();
                source.transform.SetParent(transform, false);
                (source.playOnAwake, source.loop, source.dopplerLevel) = (false, loop, 0f);
                return source;
            }
            for (var i = 0; i < m_Mouths.Length; i++)
            {
                var source = Source("Mouth", false);
                (source.spatialBlend, source.rolloffMode, source.minDistance) = (0.92f, AudioRolloffMode.Custom, 1.5f);
                source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, s_Fall);
                m_Mouths[i] = new Mouth { From = source, Wall = source.gameObject.AddComponent<AudioLowPassFilter>() };
                m_Mouths[i].Wall.enabled = false;
            }
            (m_Decks[0], m_Decks[1], m_Air, m_Beat, m_Flat) = (Source("Deck", true), Source("Deck", true), Source("Air", true), Source("Heart", false), Source("Flat", false));
            m_Beat.clip = m_Heart;
        }

        // Loud near by, half as loud a third of the way, gone at the end.
        static readonly AnimationCurve s_Fall = new(new Keyframe(0f, 1f, 0f, -2.6f), new Keyframe(0.12f, 0.66f, -1.8f, -1.8f), new Keyframe(0.4f, 0.24f, -0.7f, -0.7f), new Keyframe(1f, 0f, -0.1f, 0f));

        public void Play(Cue cue, Vector3 at, float force, HunterPlayer by, Vector3 ear)
        {
            if (!m_ByName.TryGetValue(cue.ToString().ToLowerInvariant(), out var clips))
                return;
            var clip = clips[m_Random.Next(clips.Count)];
            // Nowhere in particular: only for you.
            if (cue is Cue.Tick or Cue.Warn or Cue.Back && by?.You == true)
            {
                m_Flat.PlayOneShot(clip, force * Loud(Effects) * 0.8f);
                return;
            }
            var (far, loud) = Carries(cue);
            var away = Vector3.Distance(at, ear);
            if (away > far)
                return;
            var mouth = Free(cue, away);
            if (mouth == null)
                return;
            var source = mouth.From;
            source.Stop();
            source.transform.position = at;
            (source.clip, source.maxDistance, mouth.Voice, mouth.Level, mouth.Look) = (clip, far, Spoken(cue), loud * Mathf.Clamp01(0.25f + 0.75f * force), 0f);
            // Bodies carry their sounds with them; doors stay.
            mouth.Who = by != null && (mouth.Voice || cue is Cue.Saw) ? by : null;
            var size = by == null ? 1f : by.Mover.Body.Size;
            // Your own weight, right under you all the time: less of it.
            if (cue == Cue.Thump && by?.You == true)
                mouth.Level *= 0.55f;
            // Everybody has their own voice: small ones are higher.
            var own = by == null || !mouth.Voice ? 1f : 1f + ((by.Number * 37 % 11) - 5) * 0.018f;
            source.pitch = own * (mouth.Voice && size < 0.7f && by.IsBeast ? 1.7f : cue is Cue.Step or Cue.Thump ? Mathf.Lerp(1.15f, 0.8f, Mathf.InverseLerp(0.8f, 2.4f, size)) : 1f) * (0.96f + 0.08f * (float)m_Random.NextDouble());
            Set(mouth, ear);
            source.Play();
            if (cue is Cue.Bellow or Cue.Boom or Cue.Turn)
                m_Dip = 1f;
        }

        // A silent one, else the quietest that matters less.
        Mouth Free(Cue cue, float away)
        {
            Mouth least = null;
            for (var i = 0; i < m_Mouths.Length; i++)
            {
                var one = m_Mouths[(m_Next + i) % m_Mouths.Length];
                if (!one.From.isPlaying)
                {
                    m_Next = (m_Next + i + 1) % m_Mouths.Length;
                    return one;
                }
                if (least == null || one.From.volume < least.From.volume)
                    least = one;
            }
            return cue == Cue.Step && away > 6f ? null : least;
        }

        void Set(Mouth mouth, Vector3 ear)
        {
            if (mouth.Who != null && mouth.Who.Mover?.Body != null)
                mouth.From.transform.position = mouth.Who.Mover.Body.HeadAt;
            var to = mouth.From.transform.position - ear;
            var wall = to.magnitude > 1.2f && Physics.Raycast(ear, to.normalized, out var hit, to.magnitude - 0.5f, HunterMover.Solid, QueryTriggerInteraction.Ignore) && hit.rigidbody == null;
            mouth.Wall.enabled = wall;
            mouth.Wall.cutoffFrequency = 1100f;
            mouth.From.volume = mouth.Level * (wall ? 0.62f : 1f) * Loud(mouth.Voice ? Voices : Effects);
        }

        // For you alone, whatever is going on: "unlock", "win", "lose".
        public void Tell(string name, float level = 0.8f)
        {
            if (m_ByName.TryGetValue(name, out var clips))
                m_Flat.PlayOneShot(clips[0], level * Loud(Effects));
        }

        public void Air(AudioClip clip)
        {
            if (m_Air.clip == clip)
                return;
            m_Air.clip = clip;
            if (clip != null)
                m_Air.Play();
        }

        public void Music(Song song)
        {
            if (m_Playing == song || m_Songs[(int)song] == null)
                return;
            m_Playing = song;
            m_Deck = 1 - m_Deck;
            // What was playing may still be fading: it goes on from where it is when it comes back.
            if (m_Decks[m_Deck].clip != m_Songs[(int)song])
            {
                m_Decks[m_Deck].clip = m_Songs[(int)song];
                m_Decks[m_Deck].Play();
            }
            else if (!m_Decks[m_Deck].isPlaying)
                m_Decks[m_Deck].Play();
        }

        // `fear`: 0 none, 1 it has you. `hush`: a menu of the app itself is up.
        public void Mix(float fear, float song, bool still, bool hush, Vector3 ear, float dt)
        {
            m_Dip = Mathf.MoveTowards(m_Dip, 0f, dt * 0.4f);
            for (var i = 0; i < 2; i++)
            {
                var goal = i == m_Deck ? song * (hush ? 0.2f : 1f) * (1f - 0.75f * m_Dip) * BBMusic.Volume : 0f;
                m_Decks[i].volume = Mathf.MoveTowards(m_Decks[i].volume, goal, dt * 0.35f);
                if (i != m_Deck && m_Decks[i].volume <= 0f && m_Decks[i].isPlaying)
                    m_Decks[i].Pause();
            }
            m_Air.volume = Mathf.MoveTowards(m_Air.volume, (still ? 0.25f : 0.5f) * Loud(Effects) * (hush ? 0.3f : 1f), dt);
            foreach (var mouth in m_Mouths)
                if (mouth.From.isPlaying && (mouth.Look -= dt) < 0f)
                {
                    mouth.Look = 0.12f;
                    Set(mouth, ear);
                }
            m_BeatIn -= dt;
            if (fear > 0.05f && !still && m_BeatIn <= 0f)
            {
                m_BeatIn = Mathf.Lerp(1.15f, 0.46f, fear);
                m_Beat.volume = Mathf.Lerp(0.15f, 0.85f, fear) * Loud(Effects);
                m_Beat.Play();
            }
        }

        public void Hold(bool held)
        {
            foreach (var mouth in m_Mouths)
                if (held)
                    mouth.From.Pause();
                else
                    mouth.From.UnPause();
        }

        // Nobody of the last round goes on shouting.
        public void Quiet()
        {
            foreach (var mouth in m_Mouths)
            {
                mouth.From.Stop();
                mouth.Who = null;
            }
        }

        public void Silence()
        {
            foreach (var source in GetComponentsInChildren<AudioSource>())
                source.Stop();
            m_Playing = (Song)(-1);
        }
    }
}
