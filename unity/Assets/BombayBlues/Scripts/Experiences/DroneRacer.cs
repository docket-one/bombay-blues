using System;
using System.Collections.Generic;
using BombayBlues.Input;
using BombayBlues.Platform;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Hands;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BombayBlues.Experiences
{
    // Drone Racer from the pilot's eye: three laps of a stage against three rivals and your own best.
    // The head is never moved: the city moves past it (design.md 7.3). How much of the drone's own motion the
    // view shares is the pilot's choice (Feel): Real leans, trembles and smears with speed like a drone's
    // camera, Steady keeps the horizon level and still, Full rolls all the way over.
    // Flown by hand (held up like a stick, pinch to boost, swipe to roll), by a simple Bluetooth controller,
    // or by looking where to go. Freestyle is the same drone and places with nothing to follow. With none of them, the drone holds the line by itself.
    public sealed class DroneRacer : Demo
    {
        enum Feel { Real, Steady, Full }
        enum Mode { Ready, Countdown, Racing, Paused, Done }

        [Serializable]
        sealed class Trace { public float Time; public Vector3[] Points; }

        static readonly string[] s_Levels = { "Rookie", "Pro", "Ace" };
        // Set against the test pilot, who averages 30 m/s without boost.
        static readonly float[] s_Pace = { 24.5f, 28.5f, 32.5f };
        static readonly int s_From = Shader.PropertyToID("_RaceFrom"), s_To = Shader.PropertyToID("_RaceTo"),
            s_Velocity = Shader.PropertyToID("_RaceVelocity"), s_Time = Shader.PropertyToID("_RaceTime"),
            s_Next = Shader.PropertyToID("_RaceNext"), s_Rain = Shader.PropertyToID("_RaceRain"), s_Strength = Shader.PropertyToID("_Strength"),
            s_Blur = Shader.PropertyToID("_RaceBlur"), s_Swing = Shader.PropertyToID("_RaceSwing"), s_Air = Shader.PropertyToID("_RaceAir");
        // How long the pretend camera's shutter stays open: a 60th of a second, as on the videos this follows.
        const float k_Shutter = 1f / 60f;
        const float k_Sample = 0.2f;
        const int k_MostSamples = 1500;
        const string k_BestKey = "bb.drone.best.", k_StageKey = "bb.drone.stage", k_LevelKey = "bb.drone.level", k_FeelKey = "bb.drone.feel", k_HelpKey = "bb.drone.help", k_WonKey = "bb.drone.won.";
        // How far the hand moves from where it appeared for full stick, in degrees seen from the head.
        const float k_HandReach = 11f, k_HeadReach = 26f;

        [SerializeField] Transform m_World;
        [Tooltip("One root for each DroneCourse.Stage, in order.")]
        [SerializeField] GameObject[] m_Stages;
        [Tooltip("Each stage's gates, hoops and their glow, in the same order: hidden in freestyle.")]
        [SerializeField] GameObject[] m_Rings;
        [Tooltip("What casts the daylight stage's shadows, and the material that draws them.")]
        [SerializeField] Mesh[] m_Sunlit;
        [SerializeField] Mesh[] m_SunlitWorks;
        [SerializeField] Material m_Shadow;
        [SerializeField] Renderer m_Rain;
        [Tooltip("The drone's own frame round the pilot; its four propellers.")]
        [SerializeField] Transform m_Frame;
        [SerializeField] Transform[] m_Props;
        [SerializeField] Transform[] m_Rivals;
        [SerializeField] Transform m_Ghost;
        [SerializeField] Transform m_Train;
        [SerializeField] Renderer m_Vignette;
        [SerializeField] DroneSound m_Sound;

        readonly DroneRival[] m_Racing = new DroneRival[3];
        readonly List<Vector3> m_Trail = new();
        readonly Dictionary<int, (Transform body, Vector3 at, float yaw, float travelled)> m_Peers = new();
        readonly DroneCourse[] m_Courses = new DroneCourse[3];
        DroneCourse.Stage m_Stage;
        RenderTexture m_SunMap;
        DroneRace m_Race;
        CoreServices m_Core;
        Trace m_Best;
        Mode m_Mode;
        int m_Level;
        Feel m_Feel;
        float m_Swing, m_Kick, m_Rush;
        bool m_Free, m_Help, m_Flicked, m_HandSeen;
        float m_Clock, m_Count, m_NextSample, m_Dark, m_Spin, m_SaidFor, m_PressedAt, m_LastYaw, m_After;
        Vector2 m_HandCentre;
        int m_Hand = -1;
        DroneRace.Trick m_Asked;
        RectTransform m_Menu, m_Hud, m_Boost;
        TMP_Text m_Title, m_Detail, m_Hint, m_Place, m_Speed, m_Laps, m_Said;
        BBButton m_Go, m_FreeButton, m_StageButton, m_LevelButton, m_TiltButton, m_HelpButton;
        RoomTransport m_Room;
        RaceVoice m_Voice;
        string m_Invite;
        float m_NextPose;
        ushort m_Tick;
        MaterialPropertyBlock m_Block;

        public DroneCourse Course => CourseFor(m_Stage);

        DroneCourse CourseFor(DroneCourse.Stage stage) => m_Courses[(int)stage] ??= new DroneCourse(stage);

        static readonly string[] s_StageNames = { "Midnight Monsoon", "Kite Day", "The Old Works" };
        static readonly int s_SunMap = Shader.PropertyToID("_RaceSunMap");
        const string k_Day = "BB_RACE_DAY";

        // ---- The view ----

        public void Choose(DroneCourse.Stage stage)
        {
            m_Stage = stage;
            for (var i = 0; i < m_Stages.Length; i++)
                m_Stages[i].SetActive(i == (int)stage);
            // Each daylight stage has its own shadows.
            if (m_SunMap != null)
                m_SunMap.Release();
            Shader.SetGlobalFloat(s_Air, stage == DroneCourse.Stage.OldWorks ? 1f : 0f);
            if (stage != DroneCourse.Stage.MidnightMonsoon)
                Shader.EnableKeyword(k_Day);
            else
                Shader.DisableKeyword(k_Day);
        }

        // The sun doesn't move, so its shadows are drawn once: how near the sun each spot's first surface is.
        void Shade()
        {
            if (m_Stage == DroneCourse.Stage.MidnightMonsoon || (m_SunMap != null && m_SunMap.IsCreated()))
                return;
            if (m_SunMap == null)
                m_SunMap = new RenderTexture(2048, 2048, 0, RenderTextureFormat.RHalf) { name = "Race shadows", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            m_SunMap.Create();
            using var draw = new UnityEngine.Rendering.CommandBuffer { name = "Race shadows" };
            draw.SetRenderTarget(m_SunMap);
            draw.ClearRenderTarget(false, true, new Color(-1000f, 0f, 0f, 0f));
            foreach (var part in m_Stage == DroneCourse.Stage.OldWorks ? m_SunlitWorks : m_Sunlit)
                draw.DrawMesh(part, Matrix4x4.identity, m_Shadow, 0, 0);
            Graphics.ExecuteCommandBuffer(draw);
            Shader.SetGlobalTexture(s_SunMap, m_SunMap);
        }

        void OnDestroy()
        {
            Shader.DisableKeyword(k_Day);
            if (m_SunMap == null)
                return;
            m_SunMap.Release();
            DestroyImmediate(m_SunMap);
        }

        // Puts the city round a drone here, turned like this, for the race and for pictures.
        public void Look(Vector3 position, Quaternion attitude, Vector3 velocity, float time, int nextGate)
        {
            Shade();
            var back = Quaternion.Inverse(attitude);
            var eye = m_Core != null ? m_Core.Head.position : Vector3.zero;
            m_World.SetPositionAndRotation(eye - back * position, back);
            Shader.SetGlobalMatrix(s_To, m_World.localToWorldMatrix);
            Shader.SetGlobalMatrix(s_From, m_World.worldToLocalMatrix);
            Shader.SetGlobalVector(s_Velocity, velocity);
            Shader.SetGlobalFloat(s_Time, time);
            Shader.SetGlobalVector(s_Blur, velocity * (k_Shutter * (m_Feel == Feel.Steady ? 0.35f : 1f)));
            // Turning smears less than it would on film, or the next gate would be lost in it.
            Shader.SetGlobalVector(s_Swing, m_Feel == Feel.Steady ? Vector3.zero : Vector3.up * (m_Swing * Mathf.Deg2Rad * k_Shutter * 0.35f));
            Shader.SetGlobalFloat(s_Next, nextGate);
            m_Train.localPosition = new Vector3(Mathf.Repeat(time * 24f, 900f) - 450f, 0f, 0f);
            if (m_Stage != DroneCourse.Stage.MidnightMonsoon)
            {
                Shader.SetGlobalFloat(s_Rain, 0.3f);
                return;
            }
            var roofed = Course.Clear(position + Vector3.up * 9f, 0.1f, out _) < 0f || Course.Clear(position + Vector3.up * 5f, 0.1f, out _) < 0f;
            Shader.SetGlobalFloat(s_Rain, roofed ? 0.08f : 1f);
        }

        // The same, some way round the lap on the racing line: for pictures.
        public void PoseAt(float at, float time)
        {
            var along = Course.Along(at);
            var next = 0;
            while (next < Course.Gates.Count - 1 && Course.Gates[next].At < at)
                next++;
            Look(Course.Point(at), Quaternion.Euler(0f, Course.Facing(at), 0f), along * 32f, time, next);
            var bend = Mathf.DeltaAngle(Course.Facing(at), Course.Facing(at + 14f));
            m_Frame.localRotation = Quaternion.Euler(-Mathf.Asin(along.y) * Mathf.Rad2Deg * 0.45f, 0f, Mathf.Clamp(-bend * 1.6f, -50f, 50f));
            for (var i = 0; i < m_Rivals.Length; i++)
            {
                var rival = new DroneRival(Course, i, 30f);
                while (rival.Travelled < at + 11f + i * 12f)
                    rival.Advance(0.05f, 3f);
                m_Rivals[i].localPosition = rival.Position;
                m_Rivals[i].localRotation = rival.Facing;
            }
            m_Ghost.gameObject.SetActive(false);
        }

        // ---- Arriving and leaving ----

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Invite = RoomTransport.Room;
            m_Level = Mathf.Clamp(PlayerPrefs.GetInt(k_LevelKey, 0), 0, 2);
            m_Feel = (Feel)Mathf.Clamp(PlayerPrefs.GetInt(k_FeelKey, 0), 0, 2);
            m_Help = PlayerPrefs.GetInt(k_HelpKey, 1) == 1;
            Choose((DroneCourse.Stage)Mathf.Clamp(PlayerPrefs.GetInt(k_StageKey, 0), 0, m_Stages.Length - 1));
            m_Best = Read();
            BBGestures.Started += OnGesture;
            BuildHud();
            BuildMenu();
            Line();
            Show(Mode.Ready);
        }

        public override void OnDemoExit(CoreServices core)
        {
            BBGestures.Started -= OnGesture;
            LeaveRoom();
            m_Sound.Fly(0f, 0f, 0f);
            Shader.DisableKeyword(k_Day);
            m_Core = null;
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused)
                return;
            LeaveRoom();
            if (m_Mode is Mode.Racing or Mode.Countdown)
                Show(Mode.Paused);
        }

        // A fresh grid.
        void Line()
        {
            m_Race = new DroneRace(Course, m_Free);
            foreach (var rings in m_Rings)
                rings.SetActive(!m_Free);
            m_Race.Happened += OnRace;
            for (var i = 0; i < m_Racing.Length; i++)
                m_Racing[i] = new DroneRival(Course, i, s_Pace[m_Level] * (1f - i * 0.028f));
            m_Trail.Clear();
            m_NextSample = m_After = 0f;
            m_LastYaw = m_Race.Yaw;
            m_Asked = DroneRace.Trick.None;
        }

        void Show(Mode mode)
        {
            m_Mode = mode;
            var menu = mode is Mode.Ready or Mode.Paused or Mode.Done;
            m_Menu.gameObject.SetActive(menu);
            m_Hud.gameObject.SetActive(!menu);
            if (menu)
                Describe();
        }

        void Go()
        {
            if (m_Mode == Mode.Paused)
            {
                Show(Mode.Racing);
                return;
            }
            if (m_Mode is not (Mode.Ready or Mode.Done))
                return;
            m_Free = false;
            Line();
            m_Count = 3.2f;
            m_HandSeen = false;
            Show(Mode.Countdown);
        }

        // The second button: straight into the air, no countdown. Paused, it ends the run and brings the menu back.
        void FreeOrEnd()
        {
            if (m_Mode is not (Mode.Ready or Mode.Done or Mode.Paused))
                return;
            m_Free = m_Mode != Mode.Paused;
            m_HandSeen = false;
            if (m_Free)
                LeaveRoom();
            Line();
            Show(m_Free ? Mode.Racing : Mode.Ready);
            if (m_Free)
                Say("Freestyle");
        }

        // ---- Menus ----

        void BuildMenu()
        {
            const float distance = 2.1f;
            m_Menu = BB.Canvas("Drone Racer menu", transform, new Vector2(640f, 396f), distance, BBTheme.Surface);
            m_Menu.gameObject.AddComponent<GazeCanvas>();
            m_Menu.localPosition = new Vector3(0f, -0.12f, distance);
            m_Title = BB.Text("Title", m_Menu, "", BBTheme.Type.Title1, new Vector2(0f, 158f), new Vector2(590f, 44f), BBTheme.OnSurface);
            m_Detail = BB.Text("Detail", m_Menu, "", BBTheme.Type.Body, new Vector2(0f, 102f), new Vector2(590f, 66f), BBTheme.OnSurfaceVariant);
            m_Go = BB.Button("Go", m_Menu, "Race", BBButton.Variant.Filled, new Vector2(-202f, 36f), Go, width: 186f);
            m_FreeButton = BB.Button("Freestyle", m_Menu, "", BBButton.Variant.Outlined, new Vector2(0f, 36f), FreeOrEnd, width: 186f);
            BB.Button("Home", m_Menu, "Home", BBButton.Variant.Outlined, new Vector2(202f, 36f), () => m_Core.Demos.ExitToLobby(), width: 186f);
            m_StageButton = BB.Button("Stage", m_Menu, "", BBButton.Variant.Outlined, new Vector2(0f, -32f), NextStage, width: 570f);
            m_LevelButton = BB.Button("Rivals", m_Menu, "", BBButton.Variant.Outlined, new Vector2(-202f, -100f), NextLevel, width: 186f);
            m_HelpButton = BB.Button("Flight help", m_Menu, "", BBButton.Variant.Outlined, new Vector2(0f, -100f), () => Flip(ref m_Help, k_HelpKey), width: 186f);
            m_TiltButton = BB.Button("Feel", m_Menu, "", BBButton.Variant.Outlined, new Vector2(202f, -100f), NextFeel, width: 186f);
            m_Hint = BB.Text("Controls", m_Menu, "", BBTheme.Type.Callout, new Vector2(0f, -160f), new Vector2(600f, 40f), BBTheme.OnSurfaceVariant);
        }

        void Flip(ref bool choice, string key)
        {
            choice = !choice;
            PlayerPrefs.SetInt(key, choice ? 1 : 0);
            Describe();
        }

        void NextFeel()
        {
            m_Feel = (Feel)(((int)m_Feel + 1) % 3);
            PlayerPrefs.SetInt(k_FeelKey, (int)m_Feel);
            Describe();
        }

        void NextStage()
        {
            if (m_Mode == Mode.Paused)
                return;
            Choose((DroneCourse.Stage)(((int)m_Stage + 1) % m_Stages.Length));
            PlayerPrefs.SetInt(k_StageKey, (int)m_Stage);
            m_Best = Read();
            Line();
            // A new place: its own menu, not the last race's result.
            Show(Mode.Ready);
        }

        void NextLevel()
        {
            // Rivals can't change halfway round.
            if (m_Mode == Mode.Paused)
                return;
            m_Level = (m_Level + 1) % s_Levels.Length;
            PlayerPrefs.SetInt(k_LevelKey, m_Level);
            Describe();
        }

        void Describe()
        {
            m_Go.Text = m_Mode == Mode.Paused ? "Resume" : m_Mode == Mode.Done ? "Race again" : "Race";
            m_FreeButton.Text = m_Mode == Mode.Paused ? "End run" : "Freestyle";
            m_StageButton.Text = "Stage: " + s_StageNames[(int)m_Stage];
            m_LevelButton.Text = "Rivals: " + s_Levels[m_Level];
            m_HelpButton.Text = m_Help ? "Flight help: On" : "Flight help: Off";
            m_TiltButton.Text = "Feel: " + m_Feel;
            var best = m_Best == null ? "No time set yet" : "Your best " + Clock(m_Best.Time);
            if (m_Mode == Mode.Done)
            {
                var place = Place();
                m_Title.text = Course.Stunts ? Medal(m_Race.Score) : place == 1 ? "You won" : $"Finished {Ordinal(place)}";
                m_Detail.text = $"{Clock(m_Race.Time)}   Best lap {Clock(m_Race.BestLap)}\n{m_Race.Tricks} stunts, {m_Race.Score} points   {best}";
            }
            else
            {
                m_Title.text = m_Mode == Mode.Paused ? "Paused" : s_StageNames[(int)m_Stage];
                var won = PlayerPrefs.GetInt(WonKey, 0) == 1 ? "Won" : "Not won yet";
                m_Detail.text = m_Free
                    ? $"Freestyle: fly anywhere, no rings and no clock.\n{m_Race.Tricks} stunts so far"
                    : Course.Stunts
                    ? $"3 laps for points. Roll or flip through the violet gates.\n{Best()}"
                    : $"3 laps, {Course.Gates.Count} gates, 3 rivals.  {s_Levels[m_Level]}: {won}\n{best}";
            }
            m_Hint.text = Gamepad.current != null
                ? "Left stick fly   RT boost   LT brake   Right stick flick: stunts\nMenu pause   R1 freestyle, where LT stops and hovers"
                : "Hold a hand up and move it to fly   Pinch: boost   Swipe: roll\nNo hand? Look where you want to go, tap to boost";
        }

        void BuildHud()
        {
            const float distance = 1.9f;
            m_Hud = BB.Canvas("Flight display", transform, new Vector2(620f, 420f), distance);
            // Between the propellers, just over the nose; bigger than a menu's text because it is read at a glance.
            m_Hud.localPosition = new Vector3(0f, -0.27f, distance);
            m_Hud.localScale *= 1.3f;
            // Behind the numbers, so they read against a bright sky too.
            BB.Surface("Dash", m_Hud, new Vector2(0f, -174f), new Vector2(560f, 70f), new Color(0.02f, 0.03f, 0.06f, 0.55f), 24f);
            m_Place = BB.Text("Place", m_Hud, "", BBTheme.Type.Title1, new Vector2(-196f, -174f), new Vector2(130f, 44f), BBTheme.OnSurface, TextAlignmentOptions.Left);
            m_Laps = BB.Text("Lap", m_Hud, "", BBTheme.Type.Headline, new Vector2(-10f, -186f), new Vector2(220f, 30f), BBTheme.OnSurface);
            m_Speed = BB.Text("Speed", m_Hud, "", BBTheme.Type.Title1, new Vector2(186f, -174f), new Vector2(170f, 44f), BBTheme.OnSurface, TextAlignmentOptions.Right);
            BB.Surface("Boost well", m_Hud, new Vector2(-10f, -160f), new Vector2(200f, 10f), new Color(1f, 1f, 1f, 0.18f), 5f);
            m_Boost = (RectTransform)BB.Surface("Boost", m_Hud, new Vector2(-10f, -160f), new Vector2(200f, 10f), new Color(1f, 0.66f, 0.2f), 5f).transform;
            m_Said = BB.Text("Call", m_Hud, "", BBTheme.Type.LargeTitle, new Vector2(0f, 420f), new Vector2(600f, 60f), BBTheme.OnSurface);
        }

        // Points for a medal on a stunt stage.
        static readonly int[] s_Medals = { 6000, 14000, 26000 };

        static string Medal(int score) => score >= s_Medals[2] ? "Gold" : score >= s_Medals[1] ? "Silver" : score >= s_Medals[0] ? "Bronze" : "Course flown";

        string PointsKey => "bb.drone.points." + (int)m_Stage;

        string Best()
        {
            var points = PlayerPrefs.GetInt(PointsKey, 0);
            return points == 0 ? $"Gold is {s_Medals[2]:N0} points" : $"Your best {points:N0} points ({Medal(points)})";
        }

        string WonKey => $"{k_WonKey}{(int)m_Stage}.{m_Level}";

        string BestKey => k_BestKey + (int)m_Stage;

        static string Clock(float seconds) => $"{(int)seconds / 60}:{seconds % 60f:00.00}";

        static string Ordinal(int place) => place switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => place + "th" };

        void Say(string text, float seconds = 1.1f)
        {
            m_Said.text = text;
            m_SaidFor = seconds;
        }

        int Place()
        {
            var place = 1;
            if (m_Peers.Count > 0)
            {
                foreach (var peer in m_Peers.Values)
                    place += peer.travelled > m_Race.Travelled ? 1 : 0;
                return place;
            }
            foreach (var rival in m_Racing)
            {
                // Missed gates count: a rival who gets home inside your penalty beat you.
                var ahead = m_Race.Finished
                    ? rival.FinishedAt > 0f ? rival.FinishedAt < m_Race.Time : rival.Travelled + s_Pace[m_Level] * m_Race.Penalty >= Course.Length * DroneRace.Laps
                    : rival.Travelled > m_Race.Travelled;
                place += ahead ? 1 : 0;
            }
            return place;
        }

        // ---- Racing ----

        void OnRace(DroneRace.Event what)
        {
            switch (what)
            {
                case DroneRace.Event.Gate:
                    m_Sound.Play(660f, 990f, 0.16f, 0.16f);
                    Haptics.Tick();
                    break;
                case DroneRace.Event.StuntGate:
                    m_Sound.Play(660f, 1980f, 0.45f, 0.22f);
                    Haptics.Tick();
                    Say($"Stunt gate  +{250 * Mathf.Max(1, m_Race.Chain)}");
                    break;
                case DroneRace.Event.Missed:
                    m_Sound.Play(240f, 150f, 0.35f, 0.22f);
                    Say($"Missed gate  +{DroneRace.MissedPenalty:0} s");
                    break;
                case DroneRace.Event.Lap:
                    m_Sound.Play(520f, 1040f, 0.5f, 0.2f);
                    Say(m_Race.Lap == DroneRace.Laps - 1 ? "Final lap" : $"Lap {m_Race.Lap + 1}");
                    break;
                case DroneRace.Event.Trick:
                    m_Sound.Play(500f, 1500f, 0.3f, 0.18f);
                    Say(m_Race.Chain > 1 ? $"Stunt chain x{m_Race.Chain}" : "Stunt");
                    break;
                case DroneRace.Event.NearMiss:
                    m_Sound.Play(900f, 300f, 0.22f, 0.3f, 0.9f);
                    Say("Close!", 0.6f);
                    break;
                case DroneRace.Event.Scrape:
                    m_Sound.Play(1800f, 900f, 0.12f, 0.2f, 0.8f);
                    m_Kick = Mathf.Max(m_Kick, 0.5f);
                    Haptics.Tick();
                    break;
                case DroneRace.Event.Crash:
                    m_Sound.Play(140f, 40f, 0.7f, 0.6f, 0.65f);
                    m_Kick = 1f;
                    Haptics.Tick();
                    Say("Crash", 1f);
                    break;
                case DroneRace.Event.Edge:
                    Say("Turning back");
                    break;
                case DroneRace.Event.Finished:
                    Finish();
                    break;
            }
        }

        void Finish()
        {
            m_Sound.Play(520f, 1560f, 0.9f, 0.25f);
            // Rivals still out there finish on their own pace; Place() already counts who was first.
            if (Course.Stunts)
                PlayerPrefs.SetInt(PointsKey, Mathf.Max(m_Race.Score, PlayerPrefs.GetInt(PointsKey, 0)));
            else if (Place() == 1 && m_Peers.Count == 0)
                PlayerPrefs.SetInt(WonKey, 1);
            if (m_Best == null || m_Race.Time < m_Best.Time)
            {
                m_Best = new Trace { Time = m_Race.Time, Points = m_Trail.ToArray() };
                PlayerPrefs.SetString(BestKey, JsonUtility.ToJson(m_Best));
            }
            PlayerPrefs.Save();
            Show(Mode.Done);
        }

        Trace Read()
        {
            try
            {
                var trace = JsonUtility.FromJson<Trace>(PlayerPrefs.GetString(BestKey, ""));
                return trace?.Points != null && trace.Points.Length is > 1 and <= k_MostSamples && trace.Time > 0f ? trace : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        void Update()
        {
            if (m_Core == null)
                return;
            var dt = Mathf.Min(Time.deltaTime, 0.1f);
            var pad = Gamepad.current;
            var system = GazePointer.SystemInputActive;
            if (!system)
                Buttons(pad);
            if (m_Core == null)
                return;
            if (m_Mode != Mode.Paused)
                m_Clock += dt;
            if (m_Mode == Mode.Countdown && !system)
            {
                var before = Mathf.CeilToInt(m_Count);
                m_Count -= dt;
                var now = Mathf.CeilToInt(m_Count);
                if (now != before && now is > 0 and <= 3)
                {
                    m_Sound.Play(440f, 440f, 0.18f, 0.25f);
                    Say(now.ToString(), 0.9f);
                }
                if (m_Count <= 0f)
                {
                    m_Sound.Play(880f, 880f, 0.5f, 0.28f);
                    Say("Go", 0.8f);
                    Show(Mode.Racing);
                }
            }
            else if (m_Mode == Mode.Racing && !system)
                Race(dt, pad);
            // After the flag, the city carries on.
            if (m_Mode == Mode.Done)
            {
                m_After += dt;
                foreach (var rival in m_Racing)
                    rival.Advance(dt, m_Race.Seconds + m_After);
            }
            Rooms(pad);
            Draw(dt);
        }

        void Buttons(Gamepad pad)
        {
            var racing = m_Mode is Mode.Racing or Mode.Countdown;
            if (pad == null)
                return;
            if (pad.startButton.wasPressedThisFrame || (racing && pad.buttonEast.wasPressedThisFrame))
            {
                if (racing)
                    Show(Mode.Paused);
                else
                    Go();
                return;
            }
            if (racing)
                return;
            // The menu without pointing at it: A races, B goes home, R1 is freestyle, the D-pad sets the choices.
            if (pad.buttonSouth.wasPressedThisFrame && !GazePointer.IsInteractive(m_Core.Gaze.Target))
                Go();
            else if (pad.buttonEast.wasPressedThisFrame)
                m_Core.Demos.ExitToLobby();
            else if (pad.dpad.right.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame)
                NextLevel();
            else if (pad.dpad.down.wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame)
                NextStage();
            else if (pad.rightShoulder.wasPressedThisFrame)
                FreeOrEnd();
            else if (pad.buttonNorth.wasPressedThisFrame)
                NextFeel();
            else if (pad.buttonWest.wasPressedThisFrame)
                Flip(ref m_Help, k_HelpKey);
        }

        void Race(float dt, Gamepad pad)
        {
            var sticks = Fly(pad, dt);
            if (m_Asked != DroneRace.Trick.None && m_Race.Start(m_Asked))
                m_Sound.Play(300f, 700f, 0.4f, 0.12f, 0.5f);
            m_Asked = DroneRace.Trick.None;
            m_Race.Advance(dt, sticks);
            foreach (var rival in m_Racing)
                rival.Advance(dt, m_Race.Seconds);
            if (!m_Free && m_Race.Seconds >= m_NextSample && m_Trail.Count < k_MostSamples)
            {
                m_Trail.Add(m_Race.Position);
                m_NextSample += k_Sample;
            }
            var effort = Mathf.Clamp01(0.45f + (sticks.Boost && m_Race.Boost > 0f ? 0.5f : 0f) + Mathf.Abs(sticks.Turn) * 0.12f + sticks.Climb * 0.2f - sticks.Brake * 0.4f);
            m_Sound.Fly(m_Race.Crashed ? 0f : effort, m_Race.Velocity.magnitude, 0.8f);
        }

        // Whatever the pilot is using, as sticks.
        DroneRace.Sticks Fly(Gamepad pad, float dt)
        {
            var line = m_Race.Pilot();
            DroneRace.Sticks sticks;
            float help;
            if (pad != null)
            {
                var stick = pad.leftStick.ReadValue();
                var flick = pad.rightStick.ReadValue();
                sticks = new DroneRace.Sticks
                {
                    // Gentle in the middle, all of it at the edge.
                    Turn = stick.x * Mathf.Abs(stick.x), Climb = stick.y * Mathf.Abs(stick.y),
                    Brake = pad.leftTrigger.ReadValue(), Boost = pad.rightTrigger.ReadValue() > 0.4f || pad.buttonSouth.isPressed,
                };
                if (!m_Flicked && flick.magnitude > 0.75f)
                    m_Asked = Mathf.Abs(flick.x) > Mathf.Abs(flick.y) ? flick.x < 0f ? DroneRace.Trick.RollLeft : DroneRace.Trick.RollRight
                        : flick.y > 0f ? DroneRace.Trick.FlipForward : DroneRace.Trick.FlipBack;
                m_Flicked = flick.magnitude > 0.4f;
                help = 0.35f;
            }
            else if (Hand(out var hand, out var pinched))
            {
                sticks = new DroneRace.Sticks { Turn = hand.x, Climb = hand.y, Boost = pinched };
                help = 0.5f;
            }
            else
            {
                var look = m_Core.Head.forward;
                var yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                var up = Mathf.Asin(Mathf.Clamp(look.y, -1f, 1f)) * Mathf.Rad2Deg;
                var press = Pointer.current?.press;
                if (press != null && press.wasPressedThisFrame)
                    m_PressedAt = m_Clock;
                // A quick tap is a roll the way you're turning; held, it boosts.
                if (press != null && press.wasReleasedThisFrame && m_Clock - m_PressedAt < 0.22f)
                    m_Asked = yaw < 0f ? DroneRace.Trick.RollLeft : DroneRace.Trick.RollRight;
                sticks = new DroneRace.Sticks { Turn = Dead(yaw / k_HeadReach), Climb = Dead(up / k_HeadReach), Boost = press != null && press.isPressed && m_Clock - m_PressedAt >= 0.22f };
                help = 0.55f;
            }
            if (!m_Help)
                return sticks;
            // With no line to lean toward, help only keeps you off the walls.
            if (m_Free)
                return m_Race.Guard(sticks);
            // Help leans on the sticks toward the line, most when the pilot isn't doing much, and never boosts.
            var mine = Mathf.Clamp01(new Vector2(sticks.Turn, sticks.Climb).magnitude);
            help = Mathf.Lerp(Mathf.Min(0.9f, help + 0.35f), help * 0.6f, mine);
            sticks.Turn = Mathf.Lerp(sticks.Turn, line.Turn, help);
            sticks.Climb = Mathf.Lerp(sticks.Climb, line.Climb, help);
            sticks.Brake = Mathf.Max(sticks.Brake, line.Brake * help);
            return sticks;
        }

        static float Dead(float value) => Mathf.Clamp(Mathf.Sign(value) * Mathf.Max(0f, Mathf.Abs(value) - 0.12f) / 0.88f, -1f, 1f);

        // A raised hand is the stick: wherever it appears is the middle.
        bool Hand(out Vector2 stick, out bool pinched)
        {
            stick = default;
            pinched = false;
            var gestures = BBGestures.Instance;
            if (gestures == null)
                return m_HandSeen = false;
            if (m_Hand < 0 || !gestures.IsTracking(m_Hand))
            {
                m_HandSeen = false;
                m_Hand = gestures.IsTracking(1) ? 1 : gestures.IsTracking(0) ? 0 : -1;
                if (m_Hand < 0)
                    return false;
            }
            var to = m_Core.transform.InverseTransformDirection(gestures.Tracker.Hands[m_Hand].PalmCentre - m_Core.Head.position);
            var seen = new Vector2(Mathf.Atan2(to.x, to.z), Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude)) * Mathf.Rad2Deg;
            if (!m_HandSeen)
                m_HandCentre = seen;
            m_HandSeen = true;
            var off = (seen - m_HandCentre) / k_HandReach;
            stick = new Vector2(Dead(off.x), Dead(off.y));
            // Held past the edge, the middle follows, so turning back answers at once.
            if (off.magnitude > 1.25f)
                m_HandCentre = seen - off.normalized * (1.25f * k_HandReach);
            pinched = gestures.Feed != null && gestures.Feed.IsPinchingHand(m_Hand);
            return true;
        }

        void OnGesture(int hand, BBGestures.Gesture gesture)
        {
            if (m_Mode != Mode.Racing)
                return;
            m_Asked = gesture switch
            {
                BBGestures.Gesture.SwipeLeft => DroneRace.Trick.RollLeft,
                BBGestures.Gesture.SwipeRight => DroneRace.Trick.RollRight,
                BBGestures.Gesture.DoublePinch => DroneRace.Trick.FlipForward,
                _ => m_Asked,
            };
        }

        void Draw(float dt)
        {
            var race = m_Race;
            var done = Mathf.SmoothStep(0f, 1f, race.TrickDone) * 360f;
            // A stunt cut short by the flag levels out.
            var trick = (race.Finished ? DroneRace.Trick.None : race.Doing) switch
            {
                DroneRace.Trick.RollLeft => Quaternion.Euler(0f, 0f, done),
                DroneRace.Trick.RollRight => Quaternion.Euler(0f, 0f, -done),
                DroneRace.Trick.FlipForward => Quaternion.Euler(done, 0f, 0f),
                DroneRace.Trick.FlipBack => Quaternion.Euler(-done, 0f, 0f),
                _ => Quaternion.identity,
            };
            var yaw = Quaternion.Euler(0f, race.Yaw, 0f);
            var lean = Quaternion.Euler(-race.Pitch * 0.45f, 0f, race.Bank);
            var feel = BBFade.ReduceMotion ? Feel.Steady : m_Feel;
            var flying = m_Mode == Mode.Racing && !race.Crashed;
            var turned = Mathf.DeltaAngle(m_LastYaw, race.Yaw) / Mathf.Max(dt, 0.001f);
            m_Swing = Mathf.Lerp(m_Swing, flying ? turned : 0f, 1f - Mathf.Exp(-12f * dt));

            // The faster, the rougher: a fine tremble from the motors, a slower wander from the air, a jolt
            // from a knock. The drone round you shakes a good deal more than the world does.
            var pace = flying ? Mathf.InverseLerp(14f, 46f, race.Velocity.magnitude) : 0f;
            m_Rush = Mathf.Lerp(m_Rush, race.Boosting && flying ? 1f : 0f, 1f - Mathf.Exp(-6f * dt));
            m_Kick = Mathf.MoveTowards(m_Kick, 0f, dt * 2.2f);
            float Noise(float rate, float row) => Mathf.PerlinNoise(m_Clock * rate, row) * 2f - 1f;
            var rough = pace * pace * (1f + 0.8f * m_Rush) + m_Kick * 2.5f;
            var tremble = new Vector3(Noise(17f, 1f), Noise(15f, 5f), Noise(13f, 9f)) * (0.30f * rough);
            var wander = new Vector3(Noise(1.7f, 13f) * 0.8f, Noise(1.3f, 17f) * 0.6f, Noise(1.1f, 21f) * 2.0f) * pace;
            var steady = feel == Feel.Steady;
            var shake = steady ? Quaternion.identity : Quaternion.Euler(tremble + wander);
            // Real shares a third of each bank and dive; stunts stay in the drone's frame.
            var share = steady ? Quaternion.identity : feel == Feel.Full ? lean * trick : Quaternion.Slerp(Quaternion.identity, lean, 0.34f);
            Look(race.Position, yaw * share * shake, race.Velocity, m_Clock, race.NextGate);
            m_Frame.localRotation = Quaternion.Inverse(share) * lean * trick * Quaternion.Euler(tremble * (steady ? 1f : 2.6f));
            // Boost throws the drone forward under you.
            m_Frame.localPosition = new Vector3(0f, -0.02f * m_Rush, 0.07f * m_Rush) + new Vector3(tremble.y, tremble.x, 0f) * 0.004f;
            m_Spin = Mathf.Repeat(m_Spin + dt * 2900f, 360f);
            for (var i = 0; i < m_Props.Length; i++)
                m_Props[i].localRotation = Quaternion.Euler(0f, i % 2 == 0 ? m_Spin : -m_Spin, 0f);

            // The faster the view swings, the narrower it gets; a crash goes dark until you're back on the line.
            var swing = Mathf.Abs(turned);
            m_LastYaw = race.Yaw;
            var want = m_Mode == Mode.Racing ? race.Crashed ? 1f : Mathf.InverseLerp(steady ? 20f : 35f, 95f, swing) * 0.85f + (feel == Feel.Full ? 0.15f : 0f) : 0f;
            m_Dark = Mathf.MoveTowards(m_Dark, want, dt * 2.6f);
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetFloat(s_Strength, m_Dark);
            m_Vignette.SetPropertyBlock(m_Block);

            var alone = m_Peers.Count == 0 && !Course.Stunts && !m_Free;
            for (var i = 0; i < m_Rivals.Length; i++)
            {
                m_Rivals[i].gameObject.SetActive(alone);
                m_Rivals[i].localPosition = Aside(m_Racing[i].Position, i);
                m_Rivals[i].localRotation = m_Racing[i].Facing;
            }
            var ghost = !m_Free && m_Best != null && m_Mode == Mode.Racing && race.Seconds < (m_Best.Points.Length - 1) * k_Sample;
            m_Ghost.gameObject.SetActive(ghost);
            if (ghost)
            {
                var f = race.Seconds / k_Sample;
                var i = (int)f;
                var from = m_Best.Points[i];
                var to = m_Best.Points[i + 1];
                m_Ghost.localPosition = Vector3.Lerp(from, to, f - i);
                if ((to - from).sqrMagnitude > 0.01f)
                    m_Ghost.localRotation = Quaternion.LookRotation(to - from);
            }

            if (m_Mode is Mode.Racing or Mode.Countdown)
            {
                Set(m_Place, m_Free ? "" : Course.Stunts ? m_Race.Score.ToString("N0") : Ordinal(Place()));
                Set(m_Speed, $"{Mathf.RoundToInt(race.Velocity.magnitude * 3.6f)} km/h");
                Set(m_Laps, m_Free ? $"Freestyle    {race.Tricks} stunts" : $"Lap {Mathf.Min(race.Lap + 1, DroneRace.Laps)}/{DroneRace.Laps}    {Clock(race.Time)}");
                m_Boost.sizeDelta = new Vector2(Mathf.Max(10f, 200f * race.Boost), 10f);
                m_Boost.anchoredPosition = new Vector2(-110f + m_Boost.sizeDelta.x / 2f, -160f);
                m_SaidFor -= dt;
                if (m_SaidFor <= 0f)
                    Set(m_Said, "");
            }
            if (m_Mode is not (Mode.Racing or Mode.Paused))
                m_Sound.Fly(0.15f, 4f, 0.35f);
            else if (m_Mode == Mode.Paused)
                m_Sound.Fly(0f, 0f, 0f);
        }

        // A rival never fills your face: close to you, they are drawn moving out to one side.
        Vector3 Aside(Vector3 rival, int i)
        {
            var away = rival - m_Race.Position;
            var near = Mathf.InverseLerp(9f, 3f, away.magnitude);
            if (near <= 0f)
                return rival;
            var right = Quaternion.Euler(0f, m_Race.Yaw, 0f) * Vector3.right;
            var side = Vector3.Dot(away, right);
            var want = (Mathf.Abs(side) > 0.6f ? Mathf.Sign(side) : i % 2 == 0 ? 1f : -1f) * 3f;
            return rival + right * ((want - side) * Mathf.SmoothStep(0f, 1f, near));
        }

        static void Set(TMP_Text label, string text)
        {
            if (label.text != text)
                label.text = text;
        }

        // ---- Racing friends: the test relay only, by invitation (RoomTransport) ----

        void LeaveRoom()
        {
            m_Room?.Dispose();
            m_Room = null;
            if (m_Voice != null)
                m_Voice.enabled = false;
            foreach (var peer in m_Peers.Values)
                Destroy(peer.body.gameObject);
            m_Peers.Clear();
        }

        void Rooms(Gamepad pad)
        {
            // Freestyle is for one.
            if (m_Invite == null || m_Free)
                return;
            if (pad?.dpad.up.wasPressedThisFrame == true)
            {
                if (m_Room != null)
                {
                    LeaveRoom();
                    return;
                }
                m_Room = new RoomTransport();
                _ = m_Room.Run($"{RoomTransport.Local}/race_{m_Invite}_{(int)m_Stage}");
                m_Voice = m_Voice != null ? m_Voice : gameObject.AddComponent<RaceVoice>();
                m_Voice.enabled = true;
            }
            if (m_Room == null)
                return;
            if (m_Room.Ended)
            {
                LeaveRoom();
                return;
            }
            while (m_Room.Read(out var packet))
            {
                int id = packet[1];
                if (id is < 1 or > 8)
                    continue;
                if (packet[0] == 34)
                {
                    m_Voice.Leave(id);
                    if (m_Peers.Remove(id, out var gone))
                        Destroy(gone.body.gameObject);
                }
                else if (packet[0] == 35)
                    m_Voice.Receive(id, packet);
                else if (packet[0] == 33 && packet.Length == 24)
                {
                    float Value(int i) => BitConverter.ToSingle(packet, 4 + i * 4);
                    if (!m_Peers.TryGetValue(id, out var peer))
                        peer.body = Instantiate(m_Rivals[id % m_Rivals.Length], m_World);
                    m_Peers[id] = (peer.body, new Vector3(Value(0), Value(1), Value(2)), Value(3), Value(4));
                }
            }
            foreach (var peer in m_Peers.Values)
            {
                peer.body.gameObject.SetActive(true);
                peer.body.localPosition = Vector3.Lerp(peer.body.localPosition, peer.at, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
                peer.body.localRotation = Quaternion.Slerp(peer.body.localRotation, Quaternion.Euler(12f, peer.yaw, 0f), 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            }
            if (m_Mode == Mode.Racing)
                m_Voice.Pump(m_Room);
            else
                m_Voice.StopMic();
            if (m_Mode != Mode.Racing || Time.unscaledTime < m_NextPose)
                return;
            m_NextPose = Time.unscaledTime + 0.05f;
            var data = new byte[24];
            data[0] = 33;
            Buffer.BlockCopy(BitConverter.GetBytes(m_Tick++), 0, data, 2, 2);
            var values = new[] { m_Race.Position.x, m_Race.Position.y, m_Race.Position.z, m_Race.Yaw, m_Race.Travelled };
            Buffer.BlockCopy(values, 0, data, 4, 20);
            m_Room.Send(data);
        }
    }
}
