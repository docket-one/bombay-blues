using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BombayBlues.Experiences;
using BombayBlues.World;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Happening = BombayBlues.Experiences.FootballMatch.Event;
using Object = UnityEngine.Object;

namespace ProjectBootstrap
{
    // Plays GFC for real on the PC through a pretend simple Bluetooth controller: menu, settings, a season match with
    // half-time, full time and the next match, then a spell seen through your own eyes and one with nothing in hand.
    // Films the first of each, and what leads up to a goal or a Pulse. Fails if the match gets stuck. Halves are a minute
    // long here; FootballMatchTests plays whole ones.
    //   Unity -batchmode -projectPath unity -executeMethod ProjectBootstrap.FootballFilm.Run -film <folder>
    // With -pages it only opens and pictures every page.
    [InitializeOnLoad]
    internal static class FootballFilm
    {
        const string k_Armed = "Bombay.FootballFilm";
        const float k_Rate = 30f;
        const BindingFlags k_Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly string[] s_Keys = { "bb.gfc.season", "bb.gfc.season.before", "bb.gfc.redlocal", "bb.gfc.view", "bb.gfc.bounce", "bb.gfc.aim", "bb.gfc.level", "bb.gfc.minutes", "bb.gfc.offside", "bb.gfc.shot", "bb.gfc.trailer", "bb.gfc.city", "bb.gfc.weather" };

        static string s_Folder, s_Mode = "";
        static FootballGame s_Game;
        static FootballMatch s_Heard;
        static Gamepad s_Pad;
        static Camera s_Camera;
        static RenderTexture s_Target;
        static Texture2D s_Image;
        static int s_LastFrame, s_Shot, s_Tick, s_Part;
        static bool s_Asked;
        static float s_Extra, s_Played, s_Hold, s_Fastest, s_Behind, s_Lined, s_Off, s_Fastturn;
        static readonly Dictionary<Happening, int> s_Count = new();

        static FootballFilm() => EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || SessionState.GetString(k_Armed, "") == "")
                return;
            s_Folder = SessionState.GetString(k_Armed, "");
            SessionState.SetString(k_Armed, "");
            Time.captureDeltaTime = 1f / k_Rate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            s_Pad = InputSystem.AddDevice<Gamepad>();
            EditorApplication.update += Step;
        };

        public static void Run()
        {
            var arguments = Environment.GetCommandLineArgs();
            var folder = arguments[Array.IndexOf(arguments, "-film") + 1];
            Directory.CreateDirectory(folder);
            SessionState.SetString(k_Armed, folder);
            if (Array.IndexOf(arguments, "-keep") < 0)
            {
                var setup = new FootballSetup();
                StereoBuilder.EnsureFolder(setup.Folder);
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                setup.BuildScene(setup.Folder);
                EditorSceneManager.SaveScene(scene, setup.ScenePath);
                AssetDatabase.SaveAssets();
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        static T Get<T>(string name) => (T)typeof(FootballGame).GetField(name, k_Any).GetValue(s_Game);

        static void Step()
        {
            if (Time.frameCount == s_LastFrame)
                return;
            s_LastFrame = Time.frameCount;
            try
            {
                Play();
            }
            catch (Exception exception)
            {
                Debug.LogError($"[FootballFilm] {exception}");
                Leave(1);
            }
        }

        static void Leave(int code)
        {
            EditorApplication.update -= Step;
            Time.captureDeltaTime = 0f;
            Debug.Log("[FootballFilm] " + string.Join(", ", s_Count.Select(c => $"{c.Key} {c.Value}")));
            Debug.Log($"[FootballFilm] camera at most {s_Fastest:F1} m/s; {s_Off / Mathf.Max(s_Lined, 0.01f):F1} degrees off the line to the ball on average, over 45 for {s_Behind:F1} s of {s_Lined:F0}; turns at most {s_Fastturn:F0} degrees/s");
            EditorApplication.Exit(code);
        }

        static void Check(bool good, string what)
        {
            if (!good)
                throw new Exception(what);
        }

        static void Play()
        {
            if (!s_Asked)
            {
                // A new player. These are this PC's Editor settings for the game, not a phone's.
                foreach (var key in s_Keys)
                    PlayerPrefs.DeleteKey(key);
                PlayerPrefs.SetInt("bb.gfc.minutes", 0);
                PlayerPrefs.SetInt("bb.gfc.trailer", 1);
                EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Demos/Football/Football.unity", new LoadSceneParameters(LoadSceneMode.Single));
                s_Asked = true;
                return;
            }
            if (s_Game == null)
            {
                s_Game = Object.FindAnyObjectByType<FootballGame>();
                if (s_Game != null)
                    Enter();
                Check(s_Game != null || ++s_Tick < 300, "the scene has no game in it");
                return;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-pages") >= 0)
            {
                Pages();
                return;
            }
            var mode = Get<object>("m_Mode").ToString();
            if (mode != s_Mode)
                (s_Mode, s_Tick) = (mode, 0);
            s_Tick++;
            var match = s_Game.Match;
            if (match != s_Heard)
            {
                s_Heard = match;
                match.Happened += (what, _, _) =>
                {
                    s_Count[what] = s_Count.GetValueOrDefault(what) + 1;
                    if (s_Mode == "Playing" && what is Happening.Gather or Happening.Goal or Happening.Meet or Happening.Penalty)
                        s_Extra = Mathf.Max(s_Extra, what == Happening.Goal ? 4f : 2.5f);
                };
            }
            var state = new GamepadState();
            var filming = false;
            if (s_Tick == 20 && mode != "Playing")
                Snap($"card-{s_Part}-{mode}");
            var pressed = s_Tick is >= 26 and < 28;
            switch (mode)
            {
                case "Menu":
                    if (s_Part == 0 && pressed)
                        state = state.WithButton(GamepadButton.North);
                    else if (s_Part == 1 && pressed)
                        state = state.WithButton(GamepadButton.South);
                    break;
                case "Settings":
                    if (pressed)
                        state = state.WithButton(GamepadButton.East);
                    s_Part = 1;
                    break;
                case "Half":
                    Check(FootballSeason.Load().Halfway, "half-time was not saved");
                    if (pressed)
                        state = state.WithButton(GamepadButton.South);
                    s_Part = 2;
                    break;
                case "Done":
                    if (s_Tick == 21)
                    {
                        Check(FootballSeason.Load().Round == 1, "the result was not saved");
                        Debug.Log($"[FootballFilm] {match.HomeGoals} : {match.AwayGoals}, your goals {Get<int>("m_YourGoals")}, shots {match.Shots[0]} : {match.Shots[1]}, passes {match.Passes[0]} : {match.Passes[1]}, tackles {match.Tackles[0]} : {match.Tackles[1]}");
                    }
                    if (pressed)
                        state = state.WithButton(GamepadButton.South);
                    s_Part = 3;
                    break;
                case "Paused":
                    if (pressed)
                        state = state.WithButton(GamepadButton.South);
                    break;
                case "Playing":
                    s_Played += Time.deltaTime;
                    s_Extra -= Time.deltaTime;
                    // Pro in the first match; in the next one your own eyes, then nothing in hand at all.
                    if (s_Part == 3 && s_Tick is 2 or 3 && Get<object>("m_Camera").ToString() == "Pro")
                        state = state.WithButton(GamepadButton.RightStick);
                    if (s_Part == 3 && s_Tick == 16 * 30)
                    {
                        s_Part = 4;
                        s_Tick = 0;
                        InputSystem.RemoveDevice(s_Pad);
                        s_Pad = null;
                    }
                    else if (s_Part == 4 && s_Tick > 9 * 30)
                    {
                        s_Game.OnDemoExit(Object.FindAnyObjectByType<CoreServices>());
                        Leave(0);
                        return;
                    }
                    if (s_Part < 4)
                        Drive(match, ref state);
                    filming = s_Part switch { 1 => s_Tick < 15 * 30, 2 => s_Tick < 5 * 30, _ => true } || s_Extra > 0f;
                    s_Fastest = Mathf.Max(s_Fastest, Get<Vector3>("m_Going").magnitude);
                    // How well the camera keeps to the line from you to the ball, whenever there is one to speak of.
                    var line = match.Ball.Position - match.You.At;
                    line.y = 0f;
                    s_Fastturn = Mathf.Max(s_Fastturn, Mathf.Abs(Get<float>("m_Turning")));
                    if (match.Now == FootballMatch.Phase.Play && match.Holder != match.You && line.magnitude > 2.5f && !match.Moving)
                    {
                        var off = Mathf.Abs(Mathf.DeltaAngle(Get<float>("m_Yaw"), Mathf.Atan2(line.x, line.z) * Mathf.Rad2Deg));
                        s_Lined += Time.deltaTime;
                        s_Off += off * Time.deltaTime;
                        if (off > 45f)
                            s_Behind += Time.deltaTime;
                    }
                    Check(s_Tick < 260 * 30, $"stuck in {match.Now} {match.Kind}, half {match.Half} at {match.Clock:F0} s");
                    break;
            }
            Time.captureDeltaTime = filming || mode != "Playing" ? 1f / k_Rate : 1f / 20f;
            if (s_Pad != null)
                InputSystem.QueueStateEvent(s_Pad, state);
            // You glance at the ball, no further than is comfortable.
            var to = Get<FootballView>("m_View").World.TransformPoint(match.Ball.Position) - s_Camera.transform.position;
            var yaw = mode != "Playing" ? 0f : Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -40f, 40f) * 0.7f;
            s_Camera.transform.rotation = Quaternion.Slerp(s_Camera.transform.rotation, Quaternion.Euler(mode == "Playing" ? 3f : 0f, yaw, 0f), 0.12f);
            Get<CoreServices>("m_Core").Head.rotation = s_Camera.transform.rotation;
            if (filming)
                Snap($"play-{s_Part}-{s_Shot++:0000}");
        }

        static readonly string[] s_Pages = { "Menu", "Quick", "Settings", "Controls", "Playing", "Paused", "Half", "Done", "Menu" };

        static void Pages()
        {
            void Call(string name, params object[] with) => typeof(FootballGame).GetMethod(name, k_Any).Invoke(s_Game, with);
            void Open(string page) => Call("Show", Enum.Parse(typeof(FootballGame).GetNestedType("Mode", k_Any), page));
            var page = s_Pages[Mathf.Min(s_Part, s_Pages.Length - 1)];
            if (s_Tick++ == 0)
            {
                if (s_Part == s_Pages.Length - 1)
                {
                    // Four matches into a season, on snow.
                    var season = Get<FootballSeason>("m_Season");
                    season.Played(2, 0, 1);
                    season.Played(1, 1, 0);
                    season.Played(0, 1, 0);
                    season.Played(3, 1, 2);
                }
                if (page == "Quick")
                    Call("Choose", "bb.gfc.city", 1);
                if (page == "Playing")
                    Call("PlaySeason");
                else
                    Open(page);
                if (page == "Quick")
                    Call("Choose", "bb.gfc.weather", 1);
            }
            InputSystem.QueueStateEvent(s_Pad, new GamepadState());
            if (s_Tick < (page == "Playing" ? 400 : 45))
                return;
            Snap($"page-{s_Part}-{page}");
            (s_Part, s_Tick) = (s_Part + 1, 0);
            if (s_Part == s_Pages.Length)
                Leave(0);
        }

        // Somebody who knows roughly how to play.
        static void Drive(FootballMatch match, ref GamepadState state)
        {
            var you = match.You;
            var t = s_Tick;
            var way = Vector3.zero;
            if (match.Gathering && match.Caster == you)
            {
                if (match.Gathered is > 0.97f and < 1.06f)
                    state = state.WithButton(GamepadButton.North);
            }
            else if (match.Struggling_ && t % 6 < 2)
                state = state.WithButton(GamepadButton.South);
            else if (match.Holder == you || match.Now == FootballMatch.Phase.Restart && match.Taker == you)
            {
                var goal = new Vector3(0f, 0f, 30f) - you.At;
                way = goal.normalized;
                var near = match.Men.Where(m => !m.Home && !m.Keeper && !m.Out).OrderBy(m => Vector3.Distance(m.At, you.At)).First();
                if (Vector3.Distance(near.At, you.At) < 4f && Vector3.Dot(near.At - you.At, way) > 0f)
                    way = (way + Vector3.Cross(Vector3.up, way) * (Vector3.Cross(way, near.At - you.At).y > 0f ? -0.9f : 0.9f)).normalized;
                state.rightTrigger = goal.magnitude > 14f ? 1f : 0f;
                if (match.Now == FootballMatch.Phase.Restart && t % 40 < 2)
                    state = state.WithButton(GamepadButton.South);
                if (you.Pulse >= 1f && goal.magnitude < 24f && t % 20 < 2)
                    state = state.WithButton(GamepadButton.North);
                else if (goal.magnitude < 15f || s_Hold > 0f)
                {
                    s_Hold += Time.deltaTime;
                    if (s_Hold < 0.45f)
                        state = state.WithButton(GamepadButton.East);
                    else if (s_Hold > 1f)
                        s_Hold = 0f;
                }
                else if (Vector3.Distance(near.At, you.At) < 2.6f && t % 24 < 2)
                    state = state.WithButton(t % 48 < 24 ? GamepadButton.South : GamepadButton.West);
            }
            else
            {
                s_Hold = 0f;
                var ours = match.Holder is { Home: true };
                way = ours ? new Vector3(match.Holder.At.x > 0f ? -6f : 6f, 0f, Mathf.Min(match.Holder.At.z + 9f, 24f)) - you.At : match.Ball.Position - you.At;
                state.rightTrigger = way.magnitude > 6f ? 1f : 0f;
                way = Vector3.ClampMagnitude(way / 2f, 1f);
                if (ours && t % 90 < 2)
                    state = state.WithButton(GamepadButton.South);
                if (!ours && match.Holder != null && Vector3.Distance(match.Holder.At, you.At) < 1.7f && t % 12 < 2)
                    state = state.WithButton(GamepadButton.West);
            }
            way.y = 0f;
            // Through your eyes, forward is where you look; behind your player, where the camera faces.
            way = Quaternion.Inverse(Quaternion.Euler(0f, s_Part == 3 ? Mathf.Atan2(LookNow().x, LookNow().z) * Mathf.Rad2Deg : Get<float>("m_Yaw"), 0f)) * way;
            var push = Vector2.ClampMagnitude(new Vector2(way.x, way.z), 1f);
            state.leftStick = push.magnitude < 0.01f ? push : push.normalized * Mathf.Lerp(0.125f, 0.925f, push.magnitude);
        }

        static Vector3 LookNow() => Quaternion.Inverse(Get<FootballView>("m_View").World.rotation) * s_Camera.transform.forward;

        // The least of the app the game needs round it.
        static void Enter()
        {
            foreach (var other in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                other.enabled = false;
            BBEnvironment.SetDim(0, true);
            var host = new GameObject("Film core");
            var core = host.AddComponent<CoreServices>();
            var head = new GameObject("Film head");
            head.SetActive(false);
            var fusion = head.AddComponent<HeadPoseFusion>();
            fusion.enabled = false;
            head.SetActive(true);
            var manager = host.AddComponent<DemoManager>();
            manager.enabled = false;
            var gaze = head.AddComponent<GazePointer>();
            gaze.enabled = false;
            void Set(string name, object value) => typeof(CoreServices).GetField(name, k_Any).SetValue(core, value);
            Set("m_Fusion", fusion);
            Set("m_Demos", manager);
            Set("m_Gaze", gaze);
            s_Camera = new GameObject("Film camera").AddComponent<Camera>();
            s_Camera.enabled = false;
            s_Camera.tag = "MainCamera";
            s_Camera.gameObject.AddComponent<AudioListener>();
            // As wide across as the headset shows, about 90 degrees.
            s_Camera.fieldOfView = 58f;
            s_Camera.nearClipPlane = 0.05f;
            s_Camera.farClipPlane = 1000f;
            s_Camera.clearFlags = CameraClearFlags.SolidColor;
            s_Camera.backgroundColor = Color.black;
            s_Target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            s_Camera.targetTexture = s_Target;
            s_Image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            s_Game.OnDemoEnter(core);
        }

        static void Snap(string name)
        {
            Canvas.ForceUpdateCanvases();
            s_Camera.Render();
            RenderTexture.active = s_Target;
            s_Image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(s_Folder, name + ".jpg"), s_Image.EncodeToJPG(88));
        }
    }
}
