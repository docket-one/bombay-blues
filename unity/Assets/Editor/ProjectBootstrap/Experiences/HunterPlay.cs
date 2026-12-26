using System;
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
using Object = UnityEngine.Object;
using Phase = BombayBlues.Experiences.HunterMatch.Phase;

namespace ProjectBootstrap
{
    // Plays Hunter Inbound itself on this PC, through a pretend controller, and films it through the player's eyes: every
    // page once, the lessons, and a round of each mode with a bot's head on your shoulders.
    //   Unity -batchmode -projectPath unity -executeMethod ProjectBootstrap.HunterPlay.Run -film <folder> -do pages|learn|hunt|beast|shift|night|free|film|filmnight|cast [-place 0|1|2] [-seconds 60] [-every 3]
    [InitializeOnLoad]
    internal static partial class HunterPlay
    {
        const string k_Armed = "Bombay.HunterPlay";
        const float k_Rate = 30f;
        const BindingFlags k_Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        static string s_Folder, s_Do;
        static int s_Place, s_Every;
        static float s_Seconds;
        static HunterGame s_Game;
        static Gamepad s_Pad;
        static CoreServices s_Core;
        static Camera s_Camera;
        static RenderTexture s_Target;
        static Texture2D s_Image;
        static int s_LastFrame, s_Tick, s_Part, s_Shot;
        static bool s_Asked;
        static float s_Worst;
        static double s_Spent;
        static Phase s_Was;

        static HunterPlay() => EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || SessionState.GetString(k_Armed, "") == "")
                return;
            var all = SessionState.GetString(k_Armed, "").Split('|');
            SessionState.SetString(k_Armed, "");
            (s_Folder, s_Do, s_Place, s_Seconds, s_Every) = (all[0], all[1], int.Parse(all[2]), float.Parse(all[3]), int.Parse(all[4]));
            Time.captureDeltaTime = 1f / k_Rate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            s_Pad = InputSystem.AddDevice<Gamepad>();
            EditorApplication.update += Step;
        };

        public static void Run()
        {
            var arguments = Environment.GetCommandLineArgs();
            string After(string name, string usual) => Array.IndexOf(arguments, name) is var i && i > 0 ? arguments[i + 1] : usual;
            var folder = After("-film", "");
            Directory.CreateDirectory(folder);
            SessionState.SetString(k_Armed, string.Join("|", folder, After("-do", "pages"), After("-place", "0"), After("-seconds", "60"), After("-every", "3")));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        static T Get<T>(string name) => (T)typeof(HunterGame).GetField(name, k_Any).GetValue(s_Game);
        static void Call(string name, params object[] with) => typeof(HunterGame).GetMethod(name, k_Any).Invoke(s_Game, with);
        static void Open(string page) => Call("Show", Enum.Parse(typeof(HunterGame).GetNestedType("Mode", k_Any), page));

        static void Step()
        {
            if (Time.frameCount == s_LastFrame)
                return;
            s_LastFrame = Time.frameCount;
            EditorApplication.QueuePlayerLoopUpdate();
            try
            {
                Play();
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Hunter] {exception}");
                Leave(1);
            }
        }

        static void Leave(int code)
        {
            EditorApplication.update -= Step;
            Time.captureDeltaTime = 0f;
            Clean();
            Debug.Log($"[Hunter] {s_Do} filmed, {s_Shot} pictures, code {code}");
            EditorApplication.Exit(code);
        }

        // This PC's Editor settings for the game, not anybody's progress.
        static void Clean()
        {
            HunterSave.Forget();
            foreach (var key in new[] { "edges", "turning", "calm", "rivals", "subtitles", "hand", "monkeys", "monsters", "mic" })
                PlayerPrefs.DeleteKey("bb.hunter." + key);
            PlayerPrefs.SetInt("bb.hunter.trailer", 1);
        }

        static void Play()
        {
            if (!s_Asked)
            {
                Clean();
                EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Demos/HunterInbound/HunterInbound.unity", new LoadSceneParameters(LoadSceneMode.Single));
                s_Asked = true;
                return;
            }
            if (s_Game == null)
            {
                s_Game = Object.FindAnyObjectByType<HunterGame>();
                if (s_Game != null)
                    Enter();
                else if (++s_Tick > 300)
                    throw new Exception("the scene has no game in it");
                return;
            }
            s_Tick++;
            if (s_Do == "cast")
                Parade();
            else if (s_Do == "pages")
                Pages();
            else
                Round();
        }

        static HunterSave Save => Get<HunterSave>("m_Save");

        static readonly (string name, Action open, int wait)[] s_Pages =
        {
            ("first", () => Open("Menu"), 45),
            ("home", () => { (Save.Learned, Save.Points, Save.Fur, Save.Kind) = (true, 1240, 2, "Hook"); Call("Stand"); Open("Menu"); }, 45),
            ("lodge", () => { Save.Place = 1; Save.Kind = "Crusher"; Call("Choose", (Action)(() => Save.Mode = 1)); }, 45),
            ("school", () => Call("Choose", (Action)(() => Save.Place = 2)), 45),
            ("night", () => { (Save.Night, Save.Out) = (5, new[] { 4, 1, 0 }); Call("Choose", (Action)(() => Save.Mode = 2)); }, 45),
            ("you", () => { (Save.Mode, Save.Place) = (0, 0); Call("Choose", (Action)(() => { })); Open("You"); }, 30),
            ("settings", () => Open("Settings"), 20),
            ("controls", () => Call("ShowControls", Enum.Parse(typeof(HunterGame).GetNestedType("Mode", k_Any), "Menu")), 20),
            ("gather", () => Call("Play", false), 120),
            ("paused", () => Open("Paused"), 20),
            ("over", () => { Open("Playing"); s_Game.Match.You.Points = 1500f; typeof(HunterMatch).GetMethod("End", k_Any, null, new[] { typeof(bool) }, null).Invoke(s_Game.Match, new object[] { true }); }, 40),
            ("done", () => { }, 90),
            ("learn", () => Call("Play", true), 60),
        };

        static void Pages()
        {
            InputSystem.QueueStateEvent(s_Pad, new GamepadState());
            if (s_Tick == 1)
                s_Pages[s_Part].open();
            if (s_Tick < s_Pages[s_Part].wait)
                return;
            Snap($"page-{s_Part:00}-{s_Pages[s_Part].name}");
            (s_Part, s_Tick) = (s_Part + 1, 0);
            if (s_Part == s_Pages.Length)
                Leave(0);
        }

        static void Round()
        {
            if (s_Tick == 1)
            {
                (Save.Learned, Save.Place, Save.Points, Save.Fur, Save.Kind) = (true, s_Place, 9000, 2, "Crusher");
                Save.Mode = s_Do switch { "shift" => 1, "night" or "filmnight" => 2, "free" => 3, _ => 0 };
                Save.Side = s_Do == "beast" ? 2 : 1;
                (Save.Night, Save.Out) = (new[] { 1, 6, 10 }[s_Place], new[] { 4, 4, 4 });
                Call("Play", s_Do == "learn");
                s_Game.Match.Said += text => Debug.Log($"[Hunter] {s_Game.Match.Time:F1} said: {text}");
                s_Was = s_Game.Match.Now;
                if (s_Do.StartsWith("film"))
                    Crew();
                return;
            }
            var match = s_Game.Match;
            if (match == null || Get<object>("m_Mode").ToString() != "Playing" || match.Time > s_Seconds)
            {
                Snap("last");
                s_Game.OnDemoExit(s_Core);
                Leave(0);
                return;
            }
            if (match.Now != s_Was)
                Debug.Log($"[Hunter] {match.Time:F1} {s_Was = match.Now}, you {(match.You.IsBeast ? match.You.Kind : "a monkey")}, alive {match.Alive}");
            Drive(match);
            if (s_Do.StartsWith("film"))
                Follow(match);
            else if (s_Tick % s_Every == 0)
                Snap($"{s_Do}-{s_Shot++:0000}");
        }

        // A bot's mind, your eyes and thumbs.
        static void Drive(HunterMatch match)
        {
            var (you, dt) = (match.You, Time.deltaTime);
            var ask = you.Life.Dead || you.Busy || you.Ghost ? new HunterAsk { Move = new HunterMover.Wish { Look = s_Core.Head.forward } } : you.Brain.Think(dt);
            var state = new GamepadState();
            var learning = s_Do == "learn";
            if (learning)
                Learn(match, ref ask);
            var look = ask.Move.Look;
            if (match.Now == Phase.Vote && !you.Ghost)
            {
                var one = match.Players.First(other => !other.You && other.Prey);
                look = one.At - s_Core.Head.position;
                if (match.Clock > 3f && s_Tick % 20 < 2)
                    state = state.WithButton(GamepadButton.RightShoulder);
            }
            if (look.sqrMagnitude > 0.01f)
            {
                var rig = s_Core.Head.parent;
                var to = Quaternion.LookRotation(rig.InverseTransformDirection(look)).eulerAngles;
                var goal = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0f, to.x), -35f, 30f), to.y, 0f);
                s_Core.Head.localRotation = Quaternion.RotateTowards(s_Core.Head.localRotation, goal, 260f * dt);
            }
            var forward = Vector3.ProjectOnPlane(s_Core.Head.forward, Vector3.up).normalized;
            var way = Quaternion.Inverse(Quaternion.LookRotation(forward == Vector3.zero ? Vector3.forward : forward)) * ask.Move.Way;
            state.leftStick = Vector2.ClampMagnitude(new Vector2(way.x, way.z), 1f) * (ask.Move.Sprint ? 1f : 0.55f);
            void Button(bool on, GamepadButton button) { if (on) state = state.WithButton(button); }
            Button(ask.Move.Jump, GamepadButton.South);
            Button(ask.Shake, GamepadButton.East);
            Button(ask.Power, GamepadButton.West);
            Button(ask.Call, GamepadButton.North);
            Button(ask.Move.Grab, GamepadButton.RightShoulder);
            Button(ask.Move.Cower, GamepadButton.DpadDown);
            if (ask.Move.Throw || ask.Move.Strike)
                state.rightTrigger = 1f;
            InputSystem.QueueStateEvent(s_Pad, state);
        }

        // Somebody who does as they are told.
        static void Learn(HunterMatch match, ref HunterAsk ask)
        {
            var lesson = Get<int>("m_Lesson");
            var you = match.You;
            if (s_Was2 != lesson)
                Debug.Log($"[Hunter] {match.Time:F1} lesson {s_Was2 = lesson}: {Get<string>("m_Task")}");
            var wall = new Vector3(11.9f, 0f, -3f);
            var thing = match.Place.Things.Where(one => one.gameObject.activeSelf).OrderBy(one => Vector3.Distance(one.transform.position, you.At)).First().transform.position;
            var to = Vector3.ProjectOnPlane((lesson switch { 3 => wall, 4 => thing, _ => match.Place.Gather + Quaternion.Euler(0f, match.Time * 40f, 0f) * Vector3.forward * 5f }) - you.At, Vector3.up);
            ask = new HunterAsk { Move = new HunterMover.Wish { Way = to.normalized, Look = to.normalized, Sprint = lesson != 1 } };
            var press = s_Tick % 24 < 3;
            ask.Move.Jump = lesson == 2 && press || lesson == 3 && to.magnitude < 2.2f && press;
            ask.Move.Grab = lesson == 4 && to.magnitude < 1.3f && press || lesson == 5;
            if (lesson == 4 && to.magnitude < 1f)
                ask.Move.Look = thing - you.Mover.Body.EyesAt;
            ask.Move.Throw = lesson == 5 && press;
            ask.Power = lesson == 6 && press;
        }

        static int s_Was2 = -1;

        // The least of the app the game needs round it.
        static void Enter()
        {
            foreach (var other in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                other.enabled = false;
            BBEnvironment.SetDim(0, true);
            var host = new GameObject("Film core");
            s_Core = host.AddComponent<CoreServices>();
            var head = new GameObject("Film head");
            head.SetActive(false);
            var fusion = head.AddComponent<HeadPoseFusion>();
            fusion.enabled = false;
            head.SetActive(true);
            var manager = host.AddComponent<DemoManager>();
            manager.enabled = false;
            var gaze = head.AddComponent<GazePointer>();
            gaze.enabled = false;
            FootballSetup.Fill(s_Core, ("m_Fusion", fusion), ("m_Demos", manager), ("m_Gaze", gaze));
            s_Camera = new GameObject("Film camera").AddComponent<Camera>();
            s_Camera.transform.SetParent(head.transform, false);
            (s_Camera.enabled, s_Camera.tag) = (false, "MainCamera");
            s_Camera.gameObject.AddComponent<AudioListener>();
            // As much as the PC version shows; the headset shows a little more.
            (s_Camera.fieldOfView, s_Camera.nearClipPlane, s_Camera.farClipPlane) = (80f, 0.05f, 200f);
            (s_Camera.clearFlags, s_Camera.backgroundColor) = (CameraClearFlags.SolidColor, Color.black);
            s_Target = new RenderTexture(1280, 768, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            s_Camera.targetTexture = s_Target;
            s_Image = new Texture2D(1280, 768, TextureFormat.RGB24, false);
            s_Game.OnDemoEnter(s_Core);
            s_Tick = 0;
        }

        static void Snap(string name)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var body in Object.FindObjectsByType<HunterBody>(FindObjectsSortMode.None))
                foreach (var skin in body.Levels)
                    skin.forceMatrixRecalculationPerRender = true;
            s_Camera.Render();
            RenderTexture.active = s_Target;
            s_Image.ReadPixels(new Rect(0, 0, 1280, 768), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(s_Folder, name + ".jpg"), s_Image.EncodeToJPG(88));
        }
    }
}
