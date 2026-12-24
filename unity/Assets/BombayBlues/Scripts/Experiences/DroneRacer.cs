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
    // The head is never moved: the city moves past it (design.md 7.3). The camera is bolted to the drone, so
    // every roll, dive and knock is in the view. Only the system's Reduce motion holds the horizon level.
    // Flown with real sticks (throttle, yaw, pitch, roll) on a controller or as two raised hands, or Easy: one
    // stick, one hand or a look says where to go, and the same drone tilts and throttles itself to get there.
    // Freestyle is the same drone and places with nothing to follow.
    public sealed class DroneRacer : Demo, IDeskGame
    {
        enum Mode { Ready, Countdown, Racing, Paused, Done }

        [Serializable]
        sealed class Trace { public float Time; public Vector3[] Points; }

        static readonly string[] s_Levels = { "Rookie", "Pro", "Ace" };
        // Set against the test pilot, who averages 27 m/s on the real sticks and 29 flying Easy, without boost.
        static readonly float[] s_Pace = { 19f, 25f, 30f };
        static readonly int s_From = Shader.PropertyToID("_RaceFrom"), s_To = Shader.PropertyToID("_RaceTo"),
            s_Velocity = Shader.PropertyToID("_RaceVelocity"), s_Time = Shader.PropertyToID("_RaceTime"),
            s_Next = Shader.PropertyToID("_RaceNext"), s_Rain = Shader.PropertyToID("_RaceRain"), s_Strength = Shader.PropertyToID("_Strength"),
            s_Blur = Shader.PropertyToID("_RaceBlur"), s_Swing = Shader.PropertyToID("_RaceSwing"), s_Air = Shader.PropertyToID("_RaceAir");
        // How long the pretend camera's shutter stays open: a 60th of a second, as on the videos this follows.
        const float k_Shutter = 1f / 60f;
        const float k_Sample = 0.2f;
        const int k_MostSamples = 1500;
        const string k_BestKey = "bb.drone.best.", k_StageKey = "bb.drone.stage", k_LevelKey = "bb.drone.level", k_StyleKey = "bb.drone.style", k_WonKey = "bb.drone.won.";
        // How far the hand moves from where it appeared for full stick, in degrees seen from the head.
        const float k_HandReach = 11f, k_HeadReach = 26f;
        // Racers point the camera up, so that leaning into full speed looks ahead and not at the ground.
        const float k_Uptilt = 30f;
        // The frame is drawn higher in view than a camera so tilted would see it: something still to sit in.
        const float k_FrameTilt = 10f;

        [SerializeField] Transform m_World;
        [Tooltip("One root for each DroneCourse.Stage, in order.")]
        [SerializeField] GameObject[] m_Stages;
        [Tooltip("Each stage's gates and their glow, in the same order: hidden in freestyle.")]
        [SerializeField] GameObject[] m_Rings;
        [Tooltip("What casts the daylight stage's shadows, and the material that draws them.")]
        [SerializeField] Mesh[] m_Sunlit;
        [SerializeField] Mesh[] m_SunlitWorks;
        [SerializeField] Material m_Shadow;
        [SerializeField] Renderer m_Rain;
        [Tooltip("The drone's own frame round the pilot; its four propellers.")]
        [SerializeField] Transform m_Frame;
        [SerializeField] Transform[] m_Props;
        [Tooltip("Points the way round; ahead reads as up.")]
        [SerializeField] Transform m_Arrow;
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
        DroneRace.Style m_Style;
        float m_Rush, m_Surge;
        Vector3 m_Swing;
        Quaternion m_LastView = Quaternion.identity;
        bool m_WasBoosting;
        bool m_Free, m_Flicked;
        float m_Clock, m_Count, m_NextSample, m_Dark, m_SaidFor, m_PressedAt, m_After;
        readonly float[] m_Spins = new float[4];
        readonly Vector2[] m_HandCentre = new Vector2[2];
        readonly bool[] m_HandSeen = new bool[2], m_Fist = new bool[2];
        DroneRace.Trick m_Asked;
        RectTransform m_Menu, m_Hud, m_Boost, m_Throttle;
        TMP_Text m_Title, m_Detail, m_Hint, m_Credit, m_Place, m_Speed, m_Laps, m_Said, m_Far, m_Music;
        GameObject m_FarBack;
        BBButton m_Go, m_FreeButton, m_Quieter, m_Louder, m_StageButton, m_LevelButton, m_StyleButton;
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
            Shader.SetGlobalVector(s_Blur, velocity * (k_Shutter * (BBFade.ReduceMotion ? 0.35f : 1f)));
            // Turning smears less than it would on film, or the next gate would be lost in it.
            Shader.SetGlobalVector(s_Swing, m_Swing * (k_Shutter * 0.35f));
            Shader.SetGlobalFloat(s_Next, nextGate);
            m_Train.localPosition = new Vector3(Mathf.Repeat(time * 24f, 900f) - 450f, 0f, 0f);
            if (m_Stage != DroneCourse.Stage.MidnightMonsoon)
            {
                Shader.SetGlobalFloat(s_Rain, 0.3f);
                return;
            }
            var roofed = Course.Inside(position);
            Shader.SetGlobalFloat(s_Rain, roofed ? 0.08f : 1f);
        }

        // The same, some way round the lap on the racing line: for pictures.
        public void PoseAt(float at, float time)
        {
            var along = Course.Along(at);
            var next = 0;
            while (next < Course.Gates.Count - 1 && Course.Gates[next].At < at)
                next++;
            var attitude = DroneBody.Lean(Vector3.ClampMagnitude((Course.Along(at + 4f) - Course.Along(at - 4f)) * (30f * 30f / 8f), 45f), along * 30f, Course.Facing(at));
            var camera = attitude * Quaternion.Euler(-k_Uptilt, 0f, 0f);
            Look(Course.Point(at), camera, along * 30f, time, next);
            m_Frame.localRotation = Quaternion.Euler(k_FrameTilt, 0f, 0f);
            for (var i = 0; i < m_Rivals.Length; i++)
            {
                var rival = new DroneRival(Course, i, 30f);
                while (rival.Travelled < at + 11f + i * 12f)
                    rival.Advance(0.05f, 3f);
                m_Rivals[i].localPosition = rival.Position;
                m_Rivals[i].localRotation = rival.Facing;
            }
            m_Ghost.gameObject.SetActive(false);
            m_Arrow.localRotation = Quaternion.Euler(-38f, 0f, 0f) * Quaternion.LookRotation(Quaternion.Inverse(camera) * (Course.Point(at + 37f) - Course.Point(at)));
        }

        // ---- Arriving and leaving ----

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Invite = RoomTransport.Room;
            m_Level = Mathf.Clamp(PlayerPrefs.GetInt(k_LevelKey, 0), 0, 2);
            m_Style = (DroneRace.Style)Mathf.Clamp(PlayerPrefs.GetInt(k_StyleKey, (int)DroneRace.Style.Level), 0, 2);
            Choose((DroneCourse.Stage)Mathf.Clamp(PlayerPrefs.GetInt(k_StageKey, 0), 0, m_Stages.Length - 1));
            m_Best = Read();
            m_Sound.Follow(m_Rivals);
            m_Sound.Enter(m_Stage);
            BBGestures.Started += OnGesture;
            BBGestures.Ended += OnGestureEnd;
            BuildHud();
            BuildMenu();
            BuildControls();
            Line();
            Show(Mode.Ready);
        }

        public override void OnDemoExit(CoreServices core)
        {
            BBGestures.Started -= OnGesture;
            BBGestures.Ended -= OnGestureEnd;
            m_Fist[0] = m_Fist[1] = false;
            LeaveRoom();
            m_Sound.Silence();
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
            m_Asked = DroneRace.Trick.None;
            m_WasBoosting = false;
        }

        void Show(Mode mode)
        {
            m_Mode = mode;
            var menu = mode is Mode.Ready or Mode.Paused or Mode.Done;
            m_Menu.gameObject.SetActive(menu);
            m_Controls.gameObject.SetActive(false);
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
            m_Sound.Restart();
            m_HandSeen[0] = m_HandSeen[1] = false;
            Show(Mode.Countdown);
        }

        // The second button: straight into the air, no countdown. Paused, it ends the run and brings the menu back.
        void FreeOrEnd()
        {
            if (m_Mode is not (Mode.Ready or Mode.Done or Mode.Paused))
                return;
            m_Free = m_Mode != Mode.Paused;
            m_HandSeen[0] = m_HandSeen[1] = false;
            if (m_Free)
                LeaveRoom();
            Line();
            Show(m_Free ? Mode.Racing : Mode.Ready);
            if (m_Free)
            {
                m_Sound.Restart();
                m_Sound.Play(DroneSound.Cue.Go);
                Say("Freestyle");
            }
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
            m_Go = BB.Button("Go", m_Menu, "Race", BBButton.Variant.Filled, new Vector2(-227f, 36f), Go, width: 136f);
            m_FreeButton = BB.Button("Freestyle", m_Menu, "", BBButton.Variant.Outlined, new Vector2(-76f, 36f), FreeOrEnd, width: 152f);
            BB.Button("Controls page", m_Menu, "Controls", BBButton.Variant.Outlined, new Vector2(83f, 36f), () => ShowControls(true), width: 152f);
            BB.Button("Home", m_Menu, "Home", BBButton.Variant.Outlined, new Vector2(231f, 36f), () => m_Core.Demos.ExitToLobby(), width: 128f);
            m_StageButton = BB.Button("Stage", m_Menu, "", BBButton.Variant.Outlined, new Vector2(-101f, -32f), NextStage, width: 388f);
            m_Quieter = BB.Button("Music quieter", m_Menu, "-", BBButton.Variant.Outlined, new Vector2(137f, -32f), () => TurnMusic(-1), width: 56f);
            m_Music = BB.Text("Music", m_Menu, "", BBTheme.Type.Callout, new Vector2(202f, -32f), new Vector2(74f, 30f), BBTheme.OnSurface);
            m_Louder = BB.Button("Music louder", m_Menu, "+", BBButton.Variant.Outlined, new Vector2(267f, -32f), () => TurnMusic(1), width: 56f);
            m_LevelButton = BB.Button("Rivals", m_Menu, "", BBButton.Variant.Outlined, new Vector2(-151.5f, -100f), NextLevel, width: 287f);
            m_StyleButton = BB.Button("Flying", m_Menu, "", BBButton.Variant.Outlined, new Vector2(151.5f, -100f), NextStyle, width: 287f);
            m_Hint = BB.Text("Controls", m_Menu, "", BBTheme.Type.Callout, new Vector2(0f, -151f), new Vector2(610f, 46f), BBTheme.OnSurfaceVariant);
            m_Credit = BB.Text("Song", m_Menu, "", BBTheme.Type.Callout, new Vector2(0f, -186f), new Vector2(600f, 20f), BBTheme.OnSurfaceVariant);
        }

        // Every control for the way you fly, beside what you'd use: your hands, a controller, or on a PC the keyboard.
        static readonly string[] s_EasyControls =
        {
            "Accelerate|Pinch and hold|Right trigger|W", "Slow down|Let go|Left trigger brakes|S brakes", "Turn|Move your raised hand|Left stick|A and D",
            "Climb and dive|Raise or lower it|Left stick|Up and down arrows", "Boost, from the orange bar|Make a fist|A|Shift", "Roll|Swipe|X, or flick right stick|Q and E",
        };
        static readonly string[] s_RealControls =
        {
            "Throttle|Left hand up, down|Left stick up, down|W and S", "Turn|Left hand sideways|Left stick sideways|A and D", "Tilt forward and back|Right hand up, down|Right stick|Up and down arrows",
            "Tilt sideways|Right hand sideways|Right stick|Left and right arrows", "Boost, from the orange bar|Pinch|A or right trigger|Shift", "Stunt|Fly it yourself|X|Space",
        };
        static readonly string[] s_SameControls =
        {
            "Back on course|Happens by itself|Y|R", "Pause|Turn your palm up|Start or B|Esc", "Look around|Turn your head|Turn your head|Mouse",
        };

        void BuildControls()
        {
            const float distance = 2.1f;
            m_Controls = BB.Canvas("Drone Racer controls", transform, new Vector2(720f, 440f), distance, BBTheme.Surface);
            m_Controls.gameObject.AddComponent<GazeCanvas>();
            m_Controls.localPosition = new Vector3(0f, -0.12f, distance);
            m_ControlsTitle = BB.Text("Title", m_Controls, "", BBTheme.Type.Title1, new Vector2(0f, 184f), new Vector2(660f, 40f), BBTheme.OnSurface);
            for (var row = 0; row < m_Cells.GetLength(0); row++)
            {
                var y = 142f - row * 31f;
                if (row % 2 == 1)
                    BB.Surface("Row", m_Controls, new Vector2(0f, y), new Vector2(676f, 30f), new Color(1f, 1f, 1f, 0.07f), 8f);
                for (var column = 0; column < 3; column++)
                    m_Cells[row, column] = BB.Text("Cell", m_Controls, "", BBTheme.Type.Callout, new Vector2(column == 0 ? -218f : column == 1 ? 24f : 238f, y), new Vector2(column == 0 ? 224f : 204f, 28f),
                        row == 0 ? BBTheme.OnSurfaceVariant : column == 0 ? BBTheme.OnSurface : new Color(1f, 0.74f, 0.36f), TextAlignmentOptions.Left);
            }
            m_ControlsStyle = BB.Button("Other way to fly", m_Controls, "", BBButton.Variant.Outlined, new Vector2(-172f, -184f), () => { NextStyle(); ShowControls(true); }, width: 320f);
            BB.Button("Done", m_Controls, "Done", BBButton.Variant.Filled, new Vector2(172f, -184f), () => ShowControls(false), width: 320f);
            m_Controls.gameObject.SetActive(false);
        }

        RectTransform m_Controls;
        TMP_Text m_ControlsTitle;
        BBButton m_ControlsStyle;
        readonly TMP_Text[,] m_Cells = new TMP_Text[10, 3];

        void ShowControls(bool shown)
        {
            m_Controls.gameObject.SetActive(shown);
            m_Menu.gameObject.SetActive(!shown);
            if (!shown)
                return;
            var easy = m_Style == DroneRace.Style.Easy;
            m_ControlsTitle.text = "Controls: " + m_Style;
            m_ControlsStyle.Text = "Flying: " + m_Style;
            void Fill(int row, string words)
            {
                var part = words.Split('|');
                (m_Cells[row, 0].text, m_Cells[row, 1].text, m_Cells[row, 2].text) = (part[0], Application.isMobilePlatform ? part[1] : part[3], part[2]);
            }
            Fill(0, "|Hands|Controller|Keyboard");
            var own = easy ? s_EasyControls : s_RealControls;
            for (var i = 0; i < own.Length; i++)
                Fill(1 + i, own[i]);
            for (var i = 0; i < s_SameControls.Length; i++)
                Fill(1 + own.Length + i, s_SameControls[i]);
        }

        void TurnMusic(int by)
        {
            if (!m_Sound.HasSong)
                return;
            BBMusic.Level += by;
            if (m_Mode is Mode.Racing or Mode.Countdown)
                Say(BBMusic.Name);
            else
                Describe();
        }

        void NextStyle()
        {
            m_Style = (DroneRace.Style)(((int)m_Style + 1) % 3);
            PlayerPrefs.SetInt(k_StyleKey, (int)m_Style);
            Describe();
        }

        void NextStage()
        {
            if (m_Mode == Mode.Paused)
                return;
            Choose((DroneCourse.Stage)(((int)m_Stage + 1) % m_Stages.Length));
            PlayerPrefs.SetInt(k_StageKey, (int)m_Stage);
            m_Sound.Enter(m_Stage);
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
            m_Quieter.gameObject.SetActive(m_Sound.HasSong);
            m_Louder.gameObject.SetActive(m_Sound.HasSong);
            m_Music.text = m_Sound.HasSong ? BBMusic.Name : "";
            m_LevelButton.Text = "Rivals: " + s_Levels[m_Level];
            m_StyleButton.Text = "Flying: " + m_Style;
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
                    ? $"3 laps for points. Stunts anywhere, more through violet rings.\n{Best()}"
                    : $"3 laps, {Course.Gates.Count - 1} checkpoints, 3 rivals.  {s_Levels[m_Level]}: {won}\n{best}";
            }
            m_Hint.text = m_Style switch
            {
                DroneRace.Style.Easy => "Easy: you steer and accelerate, it balances itself",
                DroneRace.Style.Level => "Level: a real drone that levels when you let go. Tilting makes it sink: add throttle",
                _ => "Acro: a real drone that stays as you tilt it",
            };
            m_Credit.text = m_Sound.HasSong ? "Music: " + m_Sound.Credit : "";
        }

        public bool Choosing => m_Mode is not (Mode.Racing or Mode.Countdown);
        bool IDeskGame.OwnKeys => false;
        bool IDeskGame.Drives => m_Style == DroneRace.Style.Easy;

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
            // Throttle, with a mark where a level drone hovers.
            BB.Surface("Throttle well", m_Hud, new Vector2(-10f, -204f), new Vector2(200f, 6f), new Color(1f, 1f, 1f, 0.18f), 3f);
            m_Throttle = (RectTransform)BB.Surface("Throttle", m_Hud, new Vector2(-10f, -204f), new Vector2(200f, 6f), new Color(0.35f, 0.85f, 0.95f), 3f).transform;
            BB.Surface("Hover mark", m_Hud, new Vector2(-110f + 200f * Mathf.Sqrt(DroneBody.Hover), -204f), new Vector2(3f, 12f), Color.white, 1f);
            m_FarBack = BB.Surface("Checkpoint back", m_Hud, new Vector2(0f, 190f), new Vector2(112f, 38f), new Color(0.02f, 0.03f, 0.06f, 0.55f), 19f).gameObject;
            m_Far = BB.Text("Checkpoint", m_Hud, "", BBTheme.Type.Title1, new Vector2(0f, 190f), new Vector2(150f, 38f), BBTheme.OnSurface);
            m_Said = BB.Text("Call", m_Hud, "", BBTheme.Type.LargeTitle, new Vector2(0f, 420f), new Vector2(600f, 60f), BBTheme.OnSurface);
        }

        // Points for a medal on a stunt stage.
        static readonly int[] s_Medals = { 3000, 7000, 11000 };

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
                    m_Sound.Play(DroneSound.Cue.Gate, 0.55f);
                    Haptics.Tick();
                    break;
                case DroneRace.Event.StuntGate:
                    m_Sound.Play(DroneSound.Cue.StuntGate, 0.8f);
                    Haptics.Tick();
                    Say($"Stunt checkpoint  +{250 * Mathf.Max(1, m_Race.Chain)}");
                    break;
                case DroneRace.Event.Missed:
                    m_Sound.Play(DroneSound.Cue.Missed, 0.5f);
                    Say($"Missed checkpoint  +{m_Race.LastPenalty:0} s");
                    break;
                case DroneRace.Event.Lap:
                    m_Sound.Play(DroneSound.Cue.Lap, 0.55f);
                    Say(m_Race.Lap == DroneRace.Laps - 1 ? "Final lap" : $"Lap {m_Race.Lap + 1}");
                    break;
                case DroneRace.Event.Trick:
                    m_Sound.Play(DroneSound.Cue.Stunt, 0.45f);
                    Say(m_Race.Chain > 1 ? $"Stunt chain x{m_Race.Chain}" : "Stunt");
                    break;
                case DroneRace.Event.NearMiss:
                    m_Sound.Play(DroneSound.Cue.Near, 0.9f);
                    Say("Close!", 0.6f);
                    break;
                case DroneRace.Event.Scrape:
                    m_Sound.Play(DroneSound.Cue.Scrape, 0.6f);
                    Haptics.Tick();
                    break;
                case DroneRace.Event.Crash:
                    m_Sound.Play(DroneSound.Cue.Crash);
                    Haptics.Tick();
                    Say("Crash", 1f);
                    break;
                case DroneRace.Event.Back:
                    m_Sound.Play(DroneSound.Cue.Back, 0.5f);
                    break;
                case DroneRace.Event.Edge:
                    m_Sound.Play(DroneSound.Cue.Edge, 0.5f);
                    Say("Too far out: wind");
                    break;
                case DroneRace.Event.Finished:
                    Finish();
                    break;
            }
        }

        void Finish()
        {
            m_Sound.Play(DroneSound.Cue.Finish, 0.8f);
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
                    m_Sound.Play(DroneSound.Cue.Count, 0.7f);
                    Say(now.ToString(), 0.9f);
                }
                if (m_Count <= 0f)
                {
                    m_Sound.Play(DroneSound.Cue.Go, 0.8f);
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
            if (pad.startButton.wasPressedThisFrame && !m_Controls.gameObject.activeSelf || (racing && pad.buttonEast.wasPressedThisFrame))
            {
                if (racing)
                    Show(Mode.Paused);
                else
                    Go();
                return;
            }
            // The music, quieter or louder, in flight as well.
            if (pad.dpad.up.wasPressedThisFrame)
                TurnMusic(1);
            else if (pad.dpad.down.wasPressedThisFrame)
                TurnMusic(-1);
            if (racing)
            {
                if (pad.buttonNorth.wasPressedThisFrame && m_Mode == Mode.Racing)
                    m_Race.GiveUp();
                return;
            }
            if (m_Controls.gameObject.activeSelf)
            {
                if (pad.buttonEast.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame && !GazePointer.IsInteractive(m_Core.Gaze.Target))
                    ShowControls(false);
                return;
            }
            // The menu without pointing at it: A races, B goes home, R1 is freestyle, L1 the stage, left and right the rivals.
            if (pad.buttonSouth.wasPressedThisFrame && !GazePointer.IsInteractive(m_Core.Gaze.Target))
                Go();
            else if (pad.buttonEast.wasPressedThisFrame)
                m_Core.Demos.ExitToLobby();
            else if (pad.dpad.right.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame)
                NextLevel();
            else if (pad.leftShoulder.wasPressedThisFrame)
                NextStage();
            else if (pad.rightShoulder.wasPressedThisFrame)
                FreeOrEnd();
            else if (pad.buttonNorth.wasPressedThisFrame)
                ShowControls(true);
            else if (pad.buttonWest.wasPressedThisFrame)
                NextStyle();
        }

        void Race(float dt, Gamepad pad)
        {
            var sticks = Fly(pad, dt);
            if (m_Asked != DroneRace.Trick.None && m_Race.Start(m_Asked))
                m_Sound.Play(DroneSound.Cue.Trick, 0.7f);
            m_Asked = DroneRace.Trick.None;
            var before = m_Race.Velocity.magnitude;
            m_Race.Advance(dt, sticks);
            // Gaining speed shows as a little of what boost shows in full.
            m_Surge = Mathf.Lerp(m_Surge, Mathf.InverseLerp(3f, 14f, (m_Race.Velocity.magnitude - before) / Mathf.Max(dt, 1e-3f)) * 0.45f, 1f - Mathf.Exp(-5f * dt));
            foreach (var rival in m_Racing)
                rival.Advance(dt, m_Race.Seconds);
            if (!m_Free && m_Race.Seconds >= m_NextSample && m_Trail.Count < k_MostSamples)
            {
                m_Trail.Add(m_Race.Position);
                m_NextSample += k_Sample;
            }
            if (m_Race.Boosting && !m_WasBoosting)
                m_Sound.Play(DroneSound.Cue.Boost, 0.7f);
            m_WasBoosting = m_Race.Boosting;
            var body = m_Race.Body;
            // The motors are heard straining when they are turning the drone hard.
            m_Sound.Fly(body.Motors, body.Velocity.magnitude, m_Race.Crashed ? 0f : 0.62f, (m_Race.Boosting ? 0.5f : m_Surge) + body.Spin.magnitude / 12f, Course.Inside(body.Position) ? 1f : 0f);
        }

        // Whatever the pilot is using, as sticks.
        DroneRace.Sticks Fly(Gamepad pad, float dt)
        {
            var easy = new DroneRace.Sticks();
            float help;
            if (pad != null)
            {
                var left = pad.leftStick.ReadValue();
                var right = pad.rightStick.ReadValue();
                var gas = pad.rightTrigger.ReadValue();
                var boost = pad.buttonSouth.isPressed || m_Style != DroneRace.Style.Easy && gas > 0.4f;
                if (pad.buttonWest.wasPressedThisFrame)
                    m_Asked = Way(right.magnitude > 0.3f ? right : new Vector2(left.x < 0f ? -1f : 1f, 0f));
                if (m_Style != DroneRace.Style.Easy)
                    return new DroneRace.Sticks { Style = m_Style, Throttle = left.y, Yaw = left.x, Pitch = right.y, Roll = right.x, Boost = boost };
                if (!m_Flicked && right.magnitude > 0.75f)
                    m_Asked = Way(right);
                m_Flicked = right.magnitude > 0.4f;
                // Gentle in the middle, all of it at the edge.
                (easy.Turn, easy.Climb, easy.Brake, easy.Boost) = (left.x * Mathf.Abs(left.x), left.y * Mathf.Abs(left.y), pad.leftTrigger.ReadValue(), boost);
                (easy.Throttled, easy.Gas) = (true, gas);
                help = 0.35f;
            }
            else
            {
                var one = Hand(0, out var left, out var pinched);
                var two = Hand(1, out var right, out var pinchedToo);
                if (one && two && m_Style != DroneRace.Style.Easy)
                    return new DroneRace.Sticks { Style = m_Style, Throttle = left.y, Yaw = left.x, Pitch = right.y, Roll = right.x, Boost = pinched || pinchedToo };
                if (one || two)
                {
                    var hand = two ? right : left;
                    // A pinch is the accelerator, a fist the boost; an open hand still flies, at half pace.
                    (easy.Turn, easy.Climb, easy.Boost) = (hand.x, hand.y, m_Fist[two ? 1 : 0]);
                    (easy.Throttled, easy.Gas) = (true, easy.Boost || (two ? pinchedToo : pinched) ? 1f : 0.5f);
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
                    (easy.Turn, easy.Climb, easy.Boost) = (Dead(yaw / k_HeadReach), Dead(up / k_HeadReach), press != null && press.isPressed && m_Clock - m_PressedAt >= 0.22f);
                    help = 0.55f;
                }
            }
            // With no line to lean toward, easy flying only keeps you off the walls.
            if (m_Free)
                return m_Race.Guard(easy);
            // It leans toward the line, most when the pilot isn't doing much, and never boosts.
            var line = m_Race.Pilot();
            var mine = Mathf.Clamp01(new Vector2(easy.Turn, easy.Climb).magnitude);
            help = Mathf.Lerp(Mathf.Min(0.9f, help + 0.35f), help * 0.6f, mine);
            easy.Turn = Mathf.Lerp(easy.Turn, line.Turn, help);
            easy.Follow = help;
            return easy;
        }

        static DroneRace.Trick Way(Vector2 flick) => Mathf.Abs(flick.x) > Mathf.Abs(flick.y)
            ? flick.x < 0f ? DroneRace.Trick.RollLeft : DroneRace.Trick.RollRight
            : flick.y > 0f ? DroneRace.Trick.FlipForward : DroneRace.Trick.FlipBack;

        static float Dead(float value) => Mathf.Clamp(Mathf.Sign(value) * Mathf.Max(0f, Mathf.Abs(value) - 0.12f) / 0.88f, -1f, 1f);

        // A raised hand is a stick: wherever it appears is the middle.
        bool Hand(int hand, out Vector2 stick, out bool pinched)
        {
            stick = default;
            pinched = false;
            var gestures = BBGestures.Instance;
            if (gestures == null || !gestures.IsTracking(hand))
                return m_HandSeen[hand] = false;
            var to = m_Core.transform.InverseTransformDirection(gestures.Tracker.Hands[hand].PalmCentre - m_Core.Head.position);
            var seen = new Vector2(Mathf.Atan2(to.x, to.z), Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude)) * Mathf.Rad2Deg;
            if (!m_HandSeen[hand])
                m_HandCentre[hand] = seen;
            m_HandSeen[hand] = true;
            var off = (seen - m_HandCentre[hand]) / k_HandReach;
            stick = new Vector2(Dead(off.x), Dead(off.y));
            // Held past the edge, the middle follows, so turning back answers at once.
            if (off.magnitude > 1.25f)
                m_HandCentre[hand] = seen - off.normalized * (1.25f * k_HandReach);
            pinched = gestures.Feed != null && gestures.Feed.IsPinchingHand(hand);
            return true;
        }

        void OnGestureEnd(int hand, BBGestures.Gesture gesture)
        {
            if (gesture == BBGestures.Gesture.Fist)
                m_Fist[hand] = false;
        }

        void OnGesture(int hand, BBGestures.Gesture gesture)
        {
            if (gesture == BBGestures.Gesture.Fist)
                m_Fist[hand] = true;
            // Flying with both hands as sticks, a quick move is a stick movement, not a swipe.
            if (m_Mode != Mode.Racing || (m_Style != DroneRace.Style.Easy && m_HandSeen[0] && m_HandSeen[1]))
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
            var body = race.Body;
            var steady = BBFade.ReduceMotion;
            var flying = m_Mode == Mode.Racing && !race.Crashed;
            var pace = flying ? Mathf.InverseLerp(14f, 42f, race.Velocity.magnitude) : 0f;
            m_Rush = Mathf.Lerp(m_Rush, !flying ? 0f : race.Boosting ? 1f : m_Surge, 1f - Mathf.Exp(-6f * dt));
            // Wind, wash and knocks already move the drone itself; this is only the motors' buzz in the mount.
            float Noise(float rate, float row) => Mathf.PerlinNoise(m_Clock * rate, row) * 2f - 1f;
            var buzz = Quaternion.Euler(new Vector3(Noise(17f, 1f), Noise(15f, 5f), Noise(13f, 9f)) * (0.22f * pace * pace * (1f + m_Rush)));
            var camera = race.Attitude * Quaternion.Euler(-k_Uptilt, 0f, 0f);
            var view = steady ? Quaternion.Euler(0f, race.Yaw, 0f) : camera * buzz;
            m_Swing = steady ? Vector3.zero : race.Attitude * body.Spin;
            Look(race.Position, view, race.Velocity, m_Clock, race.NextGate);
            m_Frame.localRotation = Quaternion.Inverse(view) * camera * Quaternion.Euler(k_FrameTilt, 0f, 0f);
            for (var i = 0; i < m_Props.Length; i++)
            {
                // Each at its own motor's speed, slowed to what a camera would seem to catch.
                m_Spins[i] = Mathf.Repeat(m_Spins[i] + dt * 7400f * Mathf.Sqrt(body.Motors[i]), 360f);
                m_Props[i].localRotation = Quaternion.Euler(0f, i % 2 == 0 ? m_Spins[i] : -m_Spins[i], 0f);
            }

            // The faster the view swings, the narrower it gets; a crash goes dark until you're back on the line.
            var swing = Quaternion.Angle(m_LastView, view) / Mathf.Max(dt, 0.001f);
            m_LastView = view;
            var want = m_Mode == Mode.Racing ? race.Crashed ? 1f : Mathf.InverseLerp(steady ? 20f : 60f, steady ? 95f : 320f, swing) * 0.85f : 0f;
            m_Dark = Mathf.MoveTowards(m_Dark, want, dt * (race.Crashed ? 1.3f : 2.6f));
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetFloat(s_Strength, m_Dark);
            m_Vignette.SetPropertyBlock(m_Block);

            Guide(race, view, dt);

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
                Set(m_Laps, m_Free ? $"{Mathf.RoundToInt(race.Position.y)} m up    {race.Tricks} stunts" : $"Lap {Mathf.Min(race.Lap + 1, DroneRace.Laps)}/{DroneRace.Laps}    {Clock(race.Time)}");
                m_Boost.sizeDelta = new Vector2(Mathf.Max(10f, 200f * race.Boost), 10f);
                m_Boost.anchoredPosition = new Vector2(-110f + m_Boost.sizeDelta.x / 2f, -160f);
                var push = Mathf.Sqrt((body.Motors[0] + body.Motors[1] + body.Motors[2] + body.Motors[3]) / 4f);
                m_Throttle.sizeDelta = new Vector2(Mathf.Max(6f, 200f * push), 6f);
                m_Throttle.anchoredPosition = new Vector2(-110f + m_Throttle.sizeDelta.x / 2f, -204f);
                m_SaidFor -= dt;
                if (m_SaidFor <= 0f)
                    Set(m_Said, "");
            }
            if (m_Mode is not (Mode.Racing or Mode.Paused))
                m_Sound.Fly(body.Motors, 3f, m_Mode == Mode.Countdown ? 0.6f : 0.25f);
            else if (m_Mode == Mode.Paused || GazePointer.SystemInputActive)
                m_Sound.Fly(body.Motors, 0f, 0f);
            for (var i = 0; i < m_Rivals.Length; i++)
                m_Sound.Rival(i, alone && (m_Mode is Mode.Racing or Mode.Countdown) && !GazePointer.SystemInputActive, dt);
            // The music comes forward with the speed.
            m_Sound.Mix(m_Mode == Mode.Racing ? Mathf.Lerp(0.8f, 1f, Mathf.Max(pace, m_Rush)) : m_Mode == Mode.Countdown ? 0.7f : 0.45f, m_Mode == Mode.Paused, GazePointer.SystemInputActive, dt);
        }

        // The arrow points along the route a little way ahead, round corners and not through walls, and back to
        // the route when you have left it. Under it, how far the next checkpoint is.
        void Guide(DroneRace race, Quaternion view, float dt)
        {
            m_Arrow.gameObject.SetActive(!m_Free && (m_Mode is Mode.Racing or Mode.Countdown) && !race.Crashed);
            if (!m_Arrow.gameObject.activeSelf)
            {
                Set(m_Far, "");
                m_FarBack.SetActive(false);
                return;
            }
            var way = Quaternion.Inverse(view) * (Course.Point(race.At + 16f + race.Velocity.magnitude * 0.7f) - race.Position);
            if (way.sqrMagnitude > 0.01f)
                m_Arrow.localRotation = Quaternion.Slerp(m_Arrow.localRotation, Quaternion.Euler(-38f, 0f, 0f) * Quaternion.LookRotation(way), 1f - Mathf.Exp(-9f * dt));
            m_FarBack.SetActive(true);
            Set(m_Far, $"{Mathf.Max(0, Mathf.RoundToInt(race.ToGate / 10f) * 10)} m");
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
