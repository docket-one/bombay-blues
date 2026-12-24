using System;
using BombayBlues.Input;
using BombayBlues.Platform;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;
using Happening = BombayBlues.Experiences.FootballMatch.Event;

namespace BombayBlues.Experiences
{
    // GFC as you play it: one player in a team of seven. The pitch moves past your head (design.md 7.3). Both cameras
    // turn to face from your player to the ball; the horizon never tips. The Pro camera stays behind your player and Eyes
    // puts you in their boots. Played with raised hands, a controller, or a look and a tap.
    public sealed partial class FootballGame : Demo, IDeskGame
    {
        enum Mode { Trailer, Menu, Quick, Settings, Controls, Playing, Paused, Half, Done }
        enum View { Pro, Eyes }
        public enum Weather { Clear, Rain, Snow }

        const string k_View = "bb.gfc.view", k_Bounce = "bb.gfc.bounce", k_Aim = "bb.gfc.aim", k_Level = "bb.gfc.level", k_Minutes = "bb.gfc.minutes", k_Offside = "bb.gfc.offside", k_Shot = "bb.gfc.shot", k_Seen = "bb.gfc.trailer", k_City = "bb.gfc.city", k_Weather = "bb.gfc.weather";
        static readonly string[] s_Bounces = { "Off", "Soft", "Full" }, s_Levels = { "Rookie", "Pro", "Ace" };
        static readonly int[] s_Minutes = { 1, 2, 3, 4 };
        static readonly int s_Strength = Shader.PropertyToID("_Strength"), s_Away = Shader.PropertyToID("_Away");
        const float k_Foot = -300f;                             // how low your Pulse bar sits
        const float k_HandReach = 9f, k_HeadReach = 24f, k_Eye = 1.64f;

        [SerializeField] FootballView m_View;
        [SerializeField] Transform m_Stands;
        [SerializeField] Renderer m_Vignette;
        [SerializeField] Material m_Bowl;
        [SerializeField] GameObject m_YouMark, m_PassMark;
        [SerializeField] FootballSound m_Sound;
        [SerializeField] VideoClip m_Trailer;

        CoreServices m_Core;
        FootballMatch m_Match;
        FootballSeason m_Season;
        FootballSeason.Club m_Club;
        Mode m_Mode, m_Behind;
        View m_Camera;
        bool m_InSeason, m_Sure;
        Vector3 m_At = new(0f, 3f, -16f), m_Going;
        float m_Yaw, m_Dark, m_Unseen = 9f, m_SaidFor, m_Stride, m_Pillar, m_HoldTap, m_HandsFor;
        int m_YourGoals;
        readonly Vector2[] m_Centre = new Vector2[2];
        readonly bool[] m_Seen = new bool[2], m_Pinched = new bool[2], m_Shooting = new bool[2];
        readonly float[] m_PinchFor = new float[2];
        bool m_SwipeAsked, m_FistDown, m_FistUp;
        FootballMatch.Controls m_Now;
        MaterialPropertyBlock m_Block;

        RectTransform m_Hud, m_Screen, m_Pulse, m_Power;
        RawImage m_ScoreBadge;
        TMP_Text m_Score, m_Said, m_Where, m_PulseText;
        VideoPlayer m_Player;
        RenderTexture m_Film;

        public FootballMatch Match => m_Match;
        // A menu is up, to be pointed at.
        public bool Choosing => m_Mode is not (Mode.Playing or Mode.Trailer);
        bool IDeskGame.OwnKeys => true;
        bool IDeskGame.Drives => false;

        // ---- Arriving and leaving ----

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Camera = (View)Mathf.Clamp(PlayerPrefs.GetInt(k_View, 0), 0, 1);
            m_Season = FootballSeason.Load();
            m_View.Prepare();
            m_Sound.Enter();
            BBGestures.Started += OnGesture;
            BBGestures.Ended += OnGestureEnd;
            BuildHud();
            BuildMenu();
            NewMatch(false);
            if (m_Trailer != null && PlayerPrefs.GetInt(k_Seen, 0) == 0)
                PlayTrailer();
            else
                Show(Mode.Menu);
        }

        public override void OnDemoExit(CoreServices core)
        {
            Keep();
            BBGestures.Started -= OnGesture;
            BBGestures.Ended -= OnGestureEnd;
            StopTrailer();
            m_Sound.Silence();
            m_Core = null;
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused || m_Core == null)
                return;
            Keep();
            if (m_Mode == Mode.Playing)
                Show(Mode.Paused);
        }

        // A season match left after half-time goes on from half-time.
        void Keep()
        {
            if (!m_InSeason || m_LinedUp || m_Match == null || m_Match.Half < 2 || m_Match.Now == FootballMatch.Phase.FullTime || m_Mode is Mode.Menu or Mode.Trailer)
                return;
            m_Season.Halfway = true;
            m_Season.Save();
        }

        int Level => Mathf.Clamp(PlayerPrefs.GetInt(k_Level, 0), 0, 2);
        int Minutes => s_Minutes[Mathf.Clamp(PlayerPrefs.GetInt(k_Minutes, 2), 0, 3)];
        int Bounce => Mathf.Clamp(PlayerPrefs.GetInt(k_Bounce, 1), 0, 2);
        bool AimByEyes => PlayerPrefs.GetInt(k_Aim, 0) == 0;

        bool City => PlayerPrefs.GetInt(k_City, 0) == 1;
        Weather Falling => (Weather)Mathf.Clamp(PlayerPrefs.GetInt(k_Weather, 0), 0, 2);

        // Season clubs have their own ground and weather; a quick match has yours.
        void Stage()
        {
            var (city, falling) = m_InSeason ? (m_Club.City, m_Club.Weather) : (City, Falling);
            m_View.Stage(city, falling == Weather.Rain ? 1f : 0f, falling == Weather.Snow ? 1f : 0f);
            m_Sound.Weather(falling == Weather.Rain, falling == Weather.Snow);
        }

        // In a quick match: what you pick is what you see behind the page.
        void Choose(string key, int pick)
        {
            if (PlayerPrefs.GetInt(key, 0) != pick && key is k_City or k_Weather)
                m_Dark = 1f;
            PlayerPrefs.SetInt(key, pick);
            LineUp(false);
            Describe();
        }

        FootballSeason.Club Opponent => FootballSeason.Clubs[Level switch { 0 => 0, 1 => 3, _ => 5 }];

        void NewMatch(bool season)
        {
            m_InSeason = season;
            m_LinedUp = false;
            m_Club = season && !m_Season.Over ? FootballSeason.Clubs[m_Season.Round] : Opponent;
            var skill = season ? m_Club.Skill : Level * 0.5f;
            m_Match = new FootballMatch(Environment.TickCount, skill, Minutes * 60f, PlayerPrefs.GetInt(k_Offside, 0) == 1);
            m_Match.RedLocal = PlayerPrefs.GetInt(k_Shot, 0) == 1 && m_Season.HasRedLocal;
            m_Match.Happened += OnMatch;
            m_YourGoals = 0;
            if (season && m_Season.Halfway)
                m_Match.Resume(m_Season.HalfHome, m_Season.HalfAway);
            m_View.Clear();
            for (var i = 0; i < 14; i++)
                m_View.Figures[i].Motion = m_Match.Men[i].Motion;
            m_View.Dress(m_Club.Pulse);
            Wear(m_ScoreBadge, Number(m_Club));
            Stage();
            m_Bowl.SetColor(s_Away, Color.Lerp(m_Club.Pulse, new Color(0.8f, 0.05f, 0.22f), 0.35f));
            Turn();
        }

        void Turn() => m_Stands.localRotation = Quaternion.Euler(0f, m_Match.Half == 2 ? 180f : 0f, 0f);

        // ---- Menus ----

        // Drawn after the stadium's light, which would shine through it.
        static void Above(RectTransform canvas) => canvas.GetComponent<Canvas>().sortingOrder = 10;

        // What to press, by what is in your hands.
        static string Do(string pad, string keys, string hands) => Gamepad.current != null ? pad : AtDesk ? keys : hands;
        static bool AtDesk => !Application.isMobilePlatform && Keyboard.current != null;

        void Show(Mode mode)
        {
            m_Mode = mode;
            m_Menu.gameObject.SetActive(mode is not (Mode.Playing or Mode.Trailer));
            m_Hud.gameObject.SetActive(mode == Mode.Playing);
            m_Screen.gameObject.SetActive(mode == Mode.Trailer);
            m_Sound.Song(mode == Mode.Playing || mode is Mode.Paused or Mode.Half);
            m_Sound.Hold(mode == Mode.Paused);
            if (mode != Mode.Settings)
                m_Sure = false;
            if (mode is Mode.Menu or Mode.Trailer or Mode.Quick)
                LineUp(mode != Mode.Quick);
            Describe();
        }

        void Options(Mode from)
        {
            m_Behind = from;
            Show(Mode.Settings);
        }

        void Clear()
        {
            if (!m_Sure)
            {
                m_Sure = true;
                return;
            }
            m_Sure = false;
            FootballSeason.Forget();
            m_Season = new FootballSeason();
            NewMatch(false);
            Show(Mode.Menu);
        }

        void PlaySeason()
        {
            if (m_Season.Over)
            {
                m_Season = new FootballSeason { Best = m_Season.Best };
                m_Season.Save();
            }
            NewMatch(true);
            Show(Mode.Playing);
        }

        void PlayQuick()
        {
            NewMatch(false);
            Show(Mode.Playing);
        }

        void Again()
        {
            if (m_InSeason)
                (m_Season.Halfway, m_Season.HalfHome, m_Season.HalfAway) = (false, 0, 0);
            NewMatch(m_InSeason);
            Show(Mode.Playing);
        }

        void SecondHalf()
        {
            m_Match.SecondHalf();
            Turn();
            Show(Mode.Playing);
        }

        void ToMenu()
        {
            Keep();
            NewMatch(false);
            Show(Mode.Menu);
        }

        void Leave() => m_Core.Demos.ExitToLobby();

        void NextCamera()
        {
            m_Camera = m_Camera == View.Pro ? View.Eyes : View.Pro;
            PlayerPrefs.SetInt(k_View, (int)m_Camera);
            m_Dark = 1f;
            Settle();
            if (m_Mode != Mode.Settings)
                Say(m_Camera == View.Pro ? "Pro camera" : "Your eyes");
        }

        // ---- The opening trailer: a film on a screen in the stadium, so cuts in it never move you ----

        void PlayTrailer()
        {
            if (m_Trailer == null)
                return;
            Show(Mode.Trailer);
            m_Player = gameObject.AddComponent<VideoPlayer>();
            m_Film = new RenderTexture(1280, 720, 0) { name = "GFC trailer" };
            m_Player.clip = m_Trailer;
            m_Player.renderMode = VideoRenderMode.RenderTexture;
            m_Player.targetTexture = m_Film;
            m_Player.audioOutputMode = VideoAudioOutputMode.Direct;
            m_Player.isLooping = false;
            m_Player.loopPointReached += _ => EndTrailer();
            m_Screen.GetComponentInChildren<RawImage>().texture = m_Film;
            m_Player.Play();
        }

        void EndTrailer()
        {
            if (m_Mode != Mode.Trailer)
                return;
            PlayerPrefs.SetInt(k_Seen, 1);
            StopTrailer();
            Show(Mode.Menu);
        }

        void StopTrailer()
        {
            if (m_Player != null)
                Destroy(m_Player);
            m_Player = null;
            if (m_Film == null)
                return;
            m_Film.Release();
            Destroy(m_Film);
            m_Film = null;
        }

        // ---- On the pitch ----

        void BuildHud()
        {
            const float distance = 2.2f;
            m_Hud = BB.Canvas("GFC display", transform, new Vector2(700f, 560f), distance);
            m_Hud.localPosition = new Vector3(0f, 0f, distance);
            m_Hud.localScale *= 1.3f;
            Above(m_Hud);
            var back = new Color(0.02f, 0.03f, 0.06f, 0.88f);
            BB.Surface("Score back", m_Hud, new Vector2(0f, 250f), new Vector2(380f, 48f), back, 22f);
            Badge(m_Hud, k_Comets, -204f, 250f, 70f);
            m_ScoreBadge = Badge(m_Hud, 0, 204f, 250f, 70f);
            m_Score = BB.Text("Score", m_Hud, "", BBTheme.Type.Title1, new Vector2(0f, 250f), new Vector2(340f, 40f), BBTheme.OnSurface);
            m_Said = BB.Text("Call", m_Hud, "", BBTheme.Type.LargeTitle, new Vector2(0f, 150f), new Vector2(680f, 60f), BBTheme.OnSurface);
            m_Where = BB.Text("Ball", m_Hud, "", BBTheme.Type.Title1, new Vector2(0f, 30f), new Vector2(690f, 44f), new Color(1f, 0.85f, 0.3f));
            BB.Surface("Pulse well", m_Hud, new Vector2(0f, k_Foot), new Vector2(260f, 14f), back, 7f);
            m_Pulse = (RectTransform)BB.Surface("Pulse", m_Hud, new Vector2(0f, k_Foot), new Vector2(260f, 14f), new Color(0.25f, 0.65f, 1f), 7f).transform;
            m_PulseText = BB.Text("Pulse text", m_Hud, "", BBTheme.Type.Headline, new Vector2(0f, k_Foot - 30f), new Vector2(680f, 30f), BBTheme.OnSurface);
            m_Power = (RectTransform)BB.Surface("Power", m_Hud, new Vector2(0f, k_Foot + 26f), new Vector2(260f, 8f), new Color(1f, 0.6f, 0.15f), 4f).transform;

            m_Screen = BB.Canvas("GFC trailer", transform, new Vector2(960f, 600f), 2.6f);
            Above(m_Screen);
            m_Screen.localPosition = new Vector3(0f, 0.05f, 2.6f);
            var film = new GameObject("Film", typeof(RectTransform)).AddComponent<RawImage>();
            film.transform.SetParent(m_Screen, false);
            film.raycastTarget = false;
            film.rectTransform.sizeDelta = new Vector2(960f, 540f);
            BB.Text("Skip", m_Screen, "Any press or pinch to skip", BBTheme.Type.Callout, new Vector2(0f, -290f), new Vector2(500f, 24f), BBTheme.OnSurfaceVariant);
        }

        void Say(string text, float seconds = 1.6f)
        {
            m_Said.text = text;
            m_SaidFor = seconds;
        }

        void OnMatch(Happening what, Vector3 at, float strong)
        {
            var from = m_View.World.TransformPoint(at);
            void Play(FootballSound.Cue cue, float level = 1f, float pitch = 1f) => m_Sound.Play(cue, from, level, pitch);
            var white = new Color(0.7f, 0.85f, 1f);
            Color Light(bool home) => home ? FootballView.HomePulse : m_Club.Pulse;
            var near = Vector3.Distance(at, m_Match.You.At) < 1.6f;
            switch (what)
            {
                case Happening.Cut:
                    m_View.Ball = m_Match.Ball;
                    foreach (var figure in m_View.Figures)
                        figure.Body.Pose(figure.Motion, 0f);
                    m_View.Cut();
                    m_Dark = 1f;
                    Settle();
                    if (m_Match.Taker == m_Match.You)
                        Say(m_Match.Kind switch { FootballMatch.Restart.Penalty => "Your penalty", FootballMatch.Restart.FreeKick => "Your free kick", _ => "Your ball" });
                    break;
                case Happening.Whistle: Play(FootballSound.Cue.Whistle, 0.6f * strong); break;
                case Happening.LongWhistle: Play(FootballSound.Cue.LongWhistle, 0.7f); break;
                case Happening.Kick:
                    Play(strong < 0.6f ? FootballSound.Cue.Pass : FootballSound.Cue.Kick, 0.55f + 0.3f * strong, 0.95f + 0.1f * Mathf.Repeat(m_Match.Seconds * 7f, 1f));
                    if (near)
                        Haptics.Tick();
                    break;
                case Happening.Strike:
                    Play(FootballSound.Cue.Strike, strong);
                    m_View.Burst(at, 0f, white, 9);
                    if (near)
                        Haptics.Tick();
                    break;
                case Happening.Bounce: Play(FootballSound.Cue.Bounce, strong * 0.5f); break;
                case Happening.Wall:
                    Play(FootballSound.Cue.Wall, 0.3f + 0.5f * strong);
                    m_View.Burst(at, 0f, new Color(0.2f, 0.6f, 1f), 14);
                    break;
                case Happening.Post: Play(FootballSound.Cue.Post); Say("Off the post", 1.1f); break;
                case Happening.Net: Play(FootballSound.Cue.Net); break;
                case Happening.Goal:
                    m_Sound.Play(FootballSound.Cue.Goal, from, strong > 0.5f ? 1f : 0.55f);
                    if (m_Match.Scorer == m_Match.You)
                        m_YourGoals++;
                    Say(strong < 0.5f ? $"{m_Club.Name} score" : m_Match.Scorer == m_Match.You ? "GOAL! Yours" : "GOAL!", 3f);
                    Haptics.Tick();
                    break;
                case Happening.Catch: Play(FootballSound.Cue.Catch, 0.4f + 0.5f * strong); break;
                case Happening.Parry: Play(FootballSound.Cue.Parry); break;
                case Happening.Header: Play(FootballSound.Cue.Header); break;
                case Happening.Tackle:
                    Play(FootballSound.Cue.Tackle, 0.7f * strong);
                    m_View.Burst(at, 0f, new Color(1f, 0.9f, 0.7f), 7);
                    if (near)
                        Haptics.Tick();
                    break;
                case Happening.Slide:
                    Play(FootballSound.Cue.Slide);
                    m_View.Burst(at, 0f, new Color(0.10f, 0.42f, 0.08f), 16);
                    break;
                case Happening.Skill: Play(FootballSound.Cue.Skill, strong * 0.7f); break;
                case Happening.Foul: Say("Foul"); break;
                case Happening.Handball: Say("Handball"); break;
                case Happening.Offside: Say("Offside"); break;
                case Happening.SinBin: Say((int)strong < 7 ? (int)strong == m_Match.Yours ? "Second foul: a minute off" : "We lose one for a minute" : "They lose one for a minute", 2.4f); break;
                case Happening.Corner: Say("Corner", 1f); break;
                case Happening.GoalKick: Say("Goal kick", 1f); break;
                case Happening.Penalty: Say("Penalty!", 2f); break;
                case Happening.Ooh: Play(FootballSound.Cue.Ooh, 0.7f * strong); break;
                case Happening.PulseReady: Play(FootballSound.Cue.Ready, 0.7f); Say("Pulse ready"); break;
                case Happening.Gather: Play(FootballSound.Cue.Gather); Say(FootballMatch.MoveNames[(int)m_Match.Casting_], 1.4f); break;
                case Happening.Release:
                    Play(FootballSound.Cue.Release);
                    m_Pillar = 1f;
                    m_View.ChargeColor = Light(m_Match.Caster.Home);
                    m_View.Burst(at, 1f, Light(m_Match.Caster.Home), 40);
                    if (m_Match.Caster == m_Match.You)
                        Say(m_Match.Performed > 0.85f ? "Perfect!" : m_Match.Performed > 0.5f ? "Good" : "Off beat", 1.1f);
                    Haptics.Tick();
                    break;
                case Happening.Pulse:
                    Play(FootballSound.Cue.Pulse, strong);
                    m_View.Burst(at, strong, m_Match.Charge > 0f ? m_View.ChargeColor : Light(m_Match.Last == null || m_Match.Last.Home), 34);
                    if (m_Match.Charge <= 0f)
                        Say(FootballMatch.MoveNames[(int)m_Match.Casting_], 1.1f);
                    break;
                case Happening.Meet:
                    Play(FootballSound.Cue.Meet);
                    m_View.Burst(at, 0.9f, Color.Lerp(Light(true), Light(false), 0.5f), 34);
                    Say(FootballMatch.MoveNames[(int)m_Match.Casting_], 0.9f);
                    break;
                case Happening.Struggle: Play(FootballSound.Cue.Struggle); Say(Do("Push! Tap A", "Push! Tap J", "Push! Pinch fast"), 1.5f); break;
                case Happening.HalfTime:
                    if (m_InSeason)
                    {
                        (m_Season.Halfway, m_Season.HalfHome, m_Season.HalfAway) = (true, m_Match.HomeGoals, m_Match.AwayGoals);
                        m_Season.Save();
                    }
                    Show(Mode.Half);
                    break;
                case Happening.FullTime:
                    if (m_InSeason)
                        m_Season.Played(m_Match.HomeGoals, m_Match.AwayGoals, m_YourGoals);
                    Show(Mode.Done);
                    break;
            }
        }

        void Update()
        {
            if (m_Core == null)
                return;
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            var system = GazePointer.SystemInputActive;
            var pad = Gamepad.current;
            m_Now = default;
            if (!system)
                Buttons(pad);
            if (m_Core == null)
                return;
            var running = m_LinedUp || m_Mode is Mode.Playing or Mode.Done or Mode.Half && !system;
            if (m_Mode == Mode.Playing && !system)
                Read(pad, dt);
            else
                m_Now.Auto = true;
            if (m_LinedUp)
                Stand(dt);
            else if (running)
            {
                // Behind the score, two teams carry on without you.
                m_Match.Advance(dt, m_Now);
                Set(dt);
                m_View.Step(dt, m_Match.Slow, m_Match.Caster != null ? m_View.Figures[m_Match.Caster.Index] : null);
            }
            Camera_(running ? dt : 0f);
            Display(dt);
            m_Sound.Mix(m_LinedUp ? 0.25f : m_Match.Cheer, m_Mode == Mode.Trailer ? 0f : m_Mode == Mode.Playing ? 0.55f : 0.8f, m_Mode is Mode.Paused or Mode.Settings or Mode.Trailer, system, dt);
        }

        // What the match says, as light.
        void Set(float dt)
        {
            var match = m_Match;
            m_View.Ball = match.Ball;
            m_View.Cheer = match.Cheer;
            var speed = match.Ball.Velocity.magnitude;
            m_View.Flying = match.Holder == null;
            var charge = match.Casting_ == FootballMatch.Move_.MonsoonDive && match.Caster != null && !match.Gathering ? 0.45f : match.Charge;
            m_View.Charge = Mathf.MoveTowards(m_View.Charge, charge, dt * (charge > m_View.Charge ? 8f : 2.5f));
            m_View.Streak = Mathf.MoveTowards(m_View.Streak, match.Holder == null ? Mathf.InverseLerp(10f, 25f, speed) : 0f, dt * 6f);
            m_Pillar = Mathf.MoveTowards(m_Pillar, 0f, dt * 0.9f);
            m_View.Pillar = Mathf.SmoothStep(0f, 1f, m_Pillar);
            if (match.Caster != null)
                m_View.Shining = m_View.Figures[match.Caster.Index];
            for (var i = 0; i < 14; i++)
                m_View.Figures[i].Pulse = match.Men[i].Shine;
        }

        // ---- Your hands ----

        void Buttons(Gamepad pad)
        {
            var press = Pointer.current?.press;
            var any = pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame) || press != null && press.wasPressedThisFrame || Pinching() ||
                Keyboard.current?.anyKey.wasPressedThisFrame == true;
            if (m_Mode == Mode.Trailer)
            {
                if (any && m_Player != null && m_Player.time > 0.4)
                    EndTrailer();
                return;
            }
            var keys = Keyboard.current;
            if (pad?.startButton.wasPressedThisFrame == true || keys?.escapeKey.wasPressedThisFrame == true)
            {
                if (m_Mode == Mode.Playing)
                    Show(Mode.Paused);
                else
                    m_First?.Invoke();
                return;
            }
            if (m_Mode == Mode.Playing)
            {
                if (pad?.rightStickButton.wasPressedThisFrame == true || keys?.vKey.wasPressedThisFrame == true)
                    NextCamera();
                return;
            }
            if (pad == null)
                return;
            // The menu without pointing at it: A is the first button, B goes back.
            if (pad.buttonSouth.wasPressedThisFrame && !GazePointer.IsInteractive(m_Core.Gaze.Target))
                m_First?.Invoke();
            else if (pad.buttonEast.wasPressedThisFrame)
            {
                if (m_Mode == Mode.Settings)
                    Show(m_Behind);
                else if (m_Mode == Mode.Controls)
                    Show(m_Under);
                else if (m_Mode == Mode.Quick)
                    Show(Mode.Menu);
                else if (m_Mode == Mode.Menu)
                    Leave();
                else if (m_Mode is Mode.Done or Mode.Paused or Mode.Half)
                    ToMenu();
            }
            else if (pad.buttonNorth.wasPressedThisFrame && m_Mode is not (Mode.Settings or Mode.Controls))
                Options(m_Mode);
        }

        bool Pinching()
        {
            var feed = BBGestures.Instance != null ? BBGestures.Instance.Feed : null;
            return feed != null && (feed.IsPinchingHand(0) || feed.IsPinchingHand(1));
        }

        void Read(Gamepad pad, float dt)
        {
            var world = Quaternion.Inverse(m_View.World.rotation);
            m_Now.Eye = m_At;
            var look = world * m_Core.Head.forward;
            if (AimByEyes)
            {
                m_Now.Look = look;
                if (look.y < -0.03f)
                    m_Now.Spot = m_At + look * Mathf.Min(m_At.y / -look.y, 45f);
                else
                    m_Now.Spot = m_At + new Vector3(look.x, 0f, look.z).normalized * 40f;
                m_Now.Spot.y = 0f;
            }
            var stick = Vector2.zero;
            var keys = Keyboard.current;
            if (pad != null)
            {
                stick = pad.leftStick.ReadValue();
                m_Now.Sprint = pad.rightTrigger.ReadValue() > 0.4f;
                m_Now.Pass = m_Now.Pump = pad.buttonSouth.wasPressedThisFrame;
                m_Now.Through = pad.rightShoulder.wasPressedThisFrame && !pad.leftStickButton.isPressed;
                m_Now.ShotDown = pad.buttonEast.wasPressedThisFrame;
                m_Now.ShotUp = pad.buttonEast.wasReleasedThisFrame;
                m_Now.Skill = pad.buttonWest.wasPressedThisFrame;
                m_Now.Pulse = pad.buttonNorth.wasPressedThisFrame;
                m_Unseen = 0f;
            }
            else if (keys != null && m_HandsFor <= 0f && Keys(keys, ref stick))
                m_Unseen = 0f;
            else
                Hands(ref stick, dt);
            // Forward is where you face in Eyes, and where the camera faces in Pro.
            var flat = Eyes ? Mathf.Atan2(look.x, look.z) : m_Yaw * Mathf.Deg2Rad;
            stick = new Vector2(stick.x * Mathf.Cos(flat) + stick.y * Mathf.Sin(flat), stick.y * Mathf.Cos(flat) - stick.x * Mathf.Sin(flat));
            m_Now.Move = Vector2.ClampMagnitude(stick, 1f);
        }

        // For trying the game at a desk.
        bool Keys(Keyboard keys, ref Vector2 stick)
        {
            float Axis(UnityEngine.InputSystem.Controls.KeyControl less, UnityEngine.InputSystem.Controls.KeyControl more) => (more.isPressed ? 1f : 0f) - (less.isPressed ? 1f : 0f);
            stick = Vector2.ClampMagnitude(new Vector2(Axis(keys.aKey, keys.dKey) + Axis(keys.leftArrowKey, keys.rightArrowKey), Axis(keys.sKey, keys.wKey) + Axis(keys.downArrowKey, keys.upArrowKey)), 1f);
            if (stick != Vector2.zero || keys.anyKey.isPressed)
                m_Keyed = 6f;
            m_Now.Sprint = keys.leftShiftKey.isPressed;
            m_Now.Pass = m_Now.Pump = keys.jKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame;
            m_Now.Through = keys.lKey.wasPressedThisFrame;
            m_Now.ShotDown = keys.kKey.wasPressedThisFrame;
            m_Now.ShotUp = keys.kKey.wasReleasedThisFrame;
            m_Now.Skill = keys.iKey.wasPressedThisFrame;
            m_Now.Pulse = keys.uKey.wasPressedThisFrame;
            m_Keyed -= Time.deltaTime;
            return m_Keyed > 0f || !Application.isMobilePlatform && m_Keyed > -20f;
        }

        float m_Keyed;

        // Any raised hand runs: where it appears is the middle, and pushing past the edge sprints. Either hand pinches.
        void Hands(ref Vector2 stick, float dt)
        {
            var gestures = BBGestures.Instance;
            var steering = -1;
            for (var hand = 0; hand < 2; hand++)
            {
                if (gestures == null || !gestures.IsTracking(hand))
                {
                    if (m_Shooting[hand])
                        m_Now.ShotUp = true;
                    m_Seen[hand] = m_Pinched[hand] = m_Shooting[hand] = false;
                    continue;
                }
                var to = m_Core.transform.InverseTransformDirection(gestures.Tracker.Hands[hand].PalmCentre - m_Core.Head.position);
                var seen = new Vector2(Mathf.Atan2(to.x, to.z), Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude)) * Mathf.Rad2Deg;
                if (!m_Seen[hand])
                    m_Centre[hand] = seen;
                m_Seen[hand] = true;
                // The left hand steers when both are up.
                if (steering < 0)
                {
                    steering = hand;
                    var off = (seen - m_Centre[hand]) / k_HandReach;
                    var much = off.magnitude;
                    stick = much < 0.18f ? Vector2.zero : off / much * Mathf.Clamp01((much - 0.18f) / 0.6f);
                    m_Now.Sprint = much > 1.15f;
                    // Held past the edge, the middle follows, so turning back answers at once.
                    if (much > 1.5f)
                        m_Centre[hand] = seen - off / much * (1.5f * k_HandReach);
                }
                var pinched = gestures.Feed != null && gestures.Feed.IsPinchingHand(hand) && !gestures.IsFist(hand);
                if (pinched)
                {
                    if (!m_Pinched[hand])
                    {
                        m_PinchFor[hand] = 0f;
                        m_Now.Pump = true;
                    }
                    m_PinchFor[hand] += dt;
                    if (m_PinchFor[hand] > 0.22f && !m_Shooting[hand])
                        m_Shooting[hand] = m_Now.ShotDown = true;
                }
                else if (m_Pinched[hand])
                {
                    if (m_Shooting[hand])
                        m_Now.ShotUp = true;
                    else if (m_Match.Holder != null && m_Match.Holder.Home != m_Match.You.Home)
                        m_Now.Skill = true;
                    else
                        m_Now.Pass = true;
                    m_Shooting[hand] = false;
                }
                m_Pinched[hand] = pinched;
            }
            if (m_SwipeAsked)
                m_Now.Skill = m_Now.Sprint = true;
            m_Now.Pulse |= m_FistDown;
            m_Now.PulseUp |= m_FistUp;
            m_SwipeAsked = m_FistDown = m_FistUp = false;
            m_Unseen = steering >= 0 ? 0f : m_Unseen + dt;
            m_HandsFor = steering >= 0 ? 3f : Mathf.Max(0f, m_HandsFor - dt);
            if (m_Unseen < 1.2f)
                return;
            // Nobody's hands in sight: your player looks after themselves; a tap does what fits, a held one your Pulse.
            m_Now.Auto = true;
            var press = Pointer.current?.press;
            if (press == null)
                return;
            if (press.isPressed)
            {
                var before = m_HoldTap;
                m_HoldTap += dt;
                if (before < 0.45f && m_HoldTap >= 0.45f)
                    m_Now.Pulse = true;
            }
            if (press.wasReleasedThisFrame)
            {
                m_Now.Pass = m_Now.Skill = m_Now.Pump = m_HoldTap < 0.45f;
                // With the ball a tap kicks; without it, it tackles.
                if (m_Match.Holder == m_Match.You)
                    m_Now.Skill = false;
                m_HoldTap = 0f;
            }
        }

        void OnGesture(int hand, BBGestures.Gesture gesture)
        {
            if (m_Mode != Mode.Playing)
                return;
            if (gesture is BBGestures.Gesture.SwipeLeft or BBGestures.Gesture.SwipeRight)
                m_SwipeAsked = true;
            else if (gesture == BBGestures.Gesture.Fist)
                m_FistDown = true;
            else if (gesture == BBGestures.Gesture.ThumbsUp && m_Match.Now == FootballMatch.Phase.Goal)
                m_Match.SkipCelebration();
        }

        void OnGestureEnd(int hand, BBGestures.Gesture gesture)
        {
            if (gesture == BBGestures.Gesture.Fist)
                m_FistUp = true;
        }

        // ---- The view ----

        void Settle()
        {
            m_Yaw = Facing();
            m_At = Wanted();
            m_Going = Vector3.zero;
            m_Turning = 0f;
        }

        float m_Turning;

        // Both cameras face along the line from your player to the ball (founder, 24 December). With the ball at your
        // own feet that line swings with every touch, so there it hands over to the line to the goal you attack.
        float Facing()
        {
            if (m_LinedUp)
                return 0f;
            var you = m_Match.You.At;
            float Toward(Vector3 to) => Mathf.Atan2(to.x - you.x, to.z - you.z) * Mathf.Rad2Deg;
            var goal = Toward(new Vector3(0f, 0f, FootballMatch.HalfLong + 2f));
            if (m_Match.Caster == m_Match.You || m_Match.Holder == m_Match.You)
                return goal;
            var ball = m_Match.Ball.Position;
            var away = new Vector2(ball.x - you.x, ball.z - you.z).magnitude;
            return Mathf.LerpAngle(m_Yaw, Toward(ball), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 2.2f, away)));
        }

        // Where the Pro camera would be: behind your player on that line, close and low when you run at goal with the ball.
        Vector3 Wanted()
        {
            var you = m_Match.You;
            if (m_LinedUp)
                return s_LineEye;
            var with = m_Match.Holder == you || m_Match.Caster == you;
            var up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-14f, 10f, you.At.z));
            var behind = Mathf.Lerp(with ? 5.2f : 6.5f, with ? 3.7f : 5.2f, up);
            if (m_Match.Caster == you)
                behind = 4f;
            if (m_Match.Now == FootballMatch.Phase.Goal)
                behind = 5f;
            var back = Quaternion.Euler(0f, m_Yaw, 0f) * Vector3.back;
            // Inside the boards: near a line it comes closer and looks down more, rather than off the line to the ball.
            float Room(float at, float way, float edge) => Mathf.Abs(way) < 0.01f ? 99f : (Mathf.Sign(way) * edge - at) / way;
            var room = Mathf.Min(Room(you.At.x, back.x, FootballMatch.HalfWide + 2.4f), Room(you.At.z, back.z, FootballMatch.HalfLong + 4.4f));
            var far = Mathf.Clamp(behind, 1.8f, Mathf.Max(1.8f, room));
            var high = Mathf.Lerp(1.85f, 2.6f, Mathf.InverseLerp(3.8f, 6.5f, behind)) + (behind - far) * 0.25f;
            return new Vector3(you.At.x, 0f, you.At.z) + back * far + Vector3.up * high;
        }

        // Through your own eyes only while you simply play: a leap, a flip or a team piling onto you is seen from behind.
        bool Eyes => m_Camera == View.Eyes && !m_LinedUp && m_Match.Now != FootballMatch.Phase.Goal && m_Match.Caster != m_Match.You;
        bool m_WasEyes;

        void Camera_(float dt)
        {
            if (Eyes != m_WasEyes)
            {
                m_WasEyes = Eyes;
                m_Dark = 1f;
                Settle();
            }
            // Slow enough to follow: half a second to come round, and never more than a third of a turn in a second.
            m_Yaw = m_LinedUp ? 0f : Mathf.SmoothDampAngle(m_Yaw, Facing(), ref m_Turning, 0.38f, 120f, Mathf.Max(dt, 1e-4f));
            if (Eyes)
            {
                var motion = m_Match.You.Motion;
                var speed = motion.Velocity.magnitude;
                // The founder's swing: your stride lifts and sways you, and the horizon never tips.
                m_Stride += speed / FootballMotion.Stride(speed) * dt * Mathf.PI * 2f;
                var much = Bounce * 0.5f * Mathf.InverseLerp(0.5f, 6f, speed) * (BBFade.ReduceMotion ? 0f : 1f);
                var facing = Quaternion.Euler(0f, motion.Heading, 0f);
                var look = Quaternion.Inverse(m_View.World.rotation) * m_Core.Head.forward;
                var ahead = new Vector3(look.x, 0f, look.z).normalized * 0.12f;
                // A runner's head is ahead of their hips.
                ahead += motion.Velocity * 0.045f;
                var drop = motion.Doing == null ? 0f : Mathf.Clamp(m_View.World.InverseTransformPoint(m_View.Figures[m_Match.Yours].Head.position).y - 1.6f, -0.9f, 0.6f) * 0.5f;
                var bounce = facing * new Vector3(Mathf.Cos(m_Stride) * 0.035f, Mathf.Abs(Mathf.Sin(m_Stride)) * 0.065f, 0f) * much;
                m_At = motion.Position + Vector3.up * (k_Eye + drop) + ahead + bounce;
            }
            else
            {
                // It follows gently, but swings round your player rather than cutting across them.
                m_At = Vector3.SmoothDamp(m_At, Wanted(), ref m_Going, 0.26f, 18f, Mathf.Max(dt, 1e-4f));
            }
            var back = Quaternion.Inverse(Quaternion.Euler(0f, m_Yaw, 0f));
            m_View.World.SetPositionAndRotation(m_Core.Head.position - back * m_At, back);
            m_View.Inside(m_View.Figures[m_Match.Yours], Eyes);
            m_View.Draw(m_At);

            // Dark for the moment everyone is moved, narrower while the camera slides fast.
            var moving = m_Match.Moving && m_Mode == Mode.Playing;
            var slide = Mathf.Max(!Eyes ? Mathf.InverseLerp(6.5f, 14f, m_Going.magnitude) * 0.55f : 0f, Mathf.InverseLerp(25f, 110f, Mathf.Abs(m_Turning)) * 0.6f);
            m_Dark = Mathf.MoveTowards(m_Dark, moving ? 1f : slide, Time.deltaTime * (moving ? 6f : 2.4f));
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetFloat(s_Strength, m_Dark);
            m_Vignette.SetPropertyBlock(m_Block);
        }

        void Display(float dt)
        {
            var playing = m_Mode == Mode.Playing;
            var you = m_Match.You;
            void Mark(GameObject mark, FootballMatch.Man man, bool shown)
            {
                mark.SetActive(shown && man != null);
                if (!mark.activeSelf)
                    return;
                var far = Vector3.Distance(m_At, man.At);
                mark.transform.localPosition = man.At + Vector3.up * (2.12f + 0.05f * Mathf.Sin(Time.unscaledTime * 4f));
                mark.transform.localRotation = Quaternion.Euler(0f, Time.unscaledTime * 90f, 0f);
                mark.transform.localScale = Vector3.one * Mathf.Clamp(far / 8f, 0.8f, 2.6f);
            }
            Mark(m_YouMark, you, playing && !Eyes && !you.Out && m_Match.Caster == null);
            Mark(m_PassMark, m_Match.PassTo, playing && (m_Match.Holder == you || m_Match.Now == FootballMatch.Phase.Restart && m_Match.Taker == you));
            if (!playing)
                return;
            var left = Mathf.Max(0f, m_Match.HalfSeconds - m_Match.Clock);
            Put(m_Score, $"{m_Match.HomeGoals} : {m_Match.AwayGoals}     {(m_Match.Half == 3 ? "Next goal wins" : $"{(m_Match.Half == 1 ? "1st" : "2nd")}  {(int)left / 60}:{(int)left % 60:00}")}");
            var full = 260f * you.Pulse;
            m_Pulse.sizeDelta = new Vector2(Mathf.Max(14f, full), 14f);
            m_Pulse.anchoredPosition = new Vector2(-130f + m_Pulse.sizeDelta.x / 2f, k_Foot);
            Put(m_PulseText, m_Match.Gathering && m_Match.Caster == you ? Do("Y again as the bar fills", "U again as the bar fills", "Open your hand as the bar fills")
                : you.Out ? $"Back in {Mathf.CeilToInt(you.Off)} s"
                : m_Match.Now == FootballMatch.Phase.Restart && m_Match.Taker == you ? Do("A pass   Hold B: shoot", "J pass   Hold K: shoot", "Pinch: pass   Hold a pinch: shoot")
                : you.Pulse >= 1f ? Do("Pulse ready: Y", "Pulse ready: U", "Pulse ready: close your fist") : m_Now.Auto ? Do("", "Playing for you: WASD to take over", "Playing for you: raise a hand to take over") : "");
            // Your kick's power, or how near the perfect moment is.
            var bar = m_Match.Gathering && m_Match.Caster == you ? Mathf.Clamp01(m_Match.Gathered) : m_Match.ShotPower;
            m_Power.gameObject.SetActive(bar > 0.02f);
            m_Power.sizeDelta = new Vector2(Mathf.Max(8f, 260f * bar), 8f);
            m_Power.anchoredPosition = new Vector2(-130f + m_Power.sizeDelta.x / 2f, k_Foot + 26f);
            // The ball when it's out of sight: which way to look.
            var to = m_Core.Head.InverseTransformPoint(m_View.World.TransformPoint(m_Match.Ball.Position));
            var side = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            m_Where.alignment = side < 0f ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
            Put(m_Where, Mathf.Abs(side) < 38f ? "" : side < 0f ? "<  Ball" : "Ball  >");
            m_SaidFor -= dt;
            if (m_SaidFor <= 0f)
                Put(m_Said, "");
        }

        static void Put(TMP_Text label, string text)
        {
            if (label.text != text)
                label.text = text;
        }
    }
}
