using System;
using System.Collections.Generic;
using System.IO;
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

namespace ProjectBootstrap
{
    // Plays Drone Racer for real on the PC, through a pretend simple Bluetooth controller: menu, countdown,
    // a race with a stunt now and then, results; then freestyle and back out. Films the start of each stage at 30 frames a second, to
    // compare its pacing with real race footage, and fails if a race doesn't finish. Skips the middle lap to
    // save time: DroneRaceTests flies all three.
    //   Unity -batchmode -projectPath unity -executeMethod ProjectBootstrap.DroneFilm.Run -film <folder>
    [InitializeOnLoad]
    internal static class DroneFilm
    {
        const string k_Armed = "Bombay.DroneFilm";
        const float k_Rate = 30f, k_Filmed = 14f;
        const BindingFlags k_Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        static string s_Folder;
        static DroneRacer s_Racer;
        static Gamepad s_Pad;
        static Camera s_Camera;
        static RenderTexture s_Target;
        static Texture2D s_Image;
        static int s_Stage, s_Tick, s_LastFrame, s_Shot;
        static float s_Settled;
        static bool s_Asked;
        static readonly List<float> s_GateTimes = new();

        static DroneFilm() => EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || SessionState.GetString(k_Armed, "") == "")
                return;
            s_Folder = SessionState.GetString(k_Armed, "");
            SessionState.SetString(k_Armed, "");
            Time.captureDeltaTime = 1f / k_Rate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            s_Most = 0;
            AudioListener.pause = true;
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
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        static T Get<T>(string name) => (T)typeof(DroneRacer).GetField(name, k_Any).GetValue(s_Racer);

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
                Debug.LogError($"[DroneFilm] {exception}");
                Leave(1);
            }
        }

        static void Leave(int code)
        {
            EditorApplication.update -= Step;
            Time.captureDeltaTime = 0f;
            EditorApplication.Exit(code);
        }

        static void Play()
        {
            const string path = "Assets/_Project/Demos/DroneRacer/DroneRacer.unity";
            if (!s_Asked)
            {
                // Starts as a new player. These are this PC's Editor settings for the game, not a phone's.
                foreach (var key in new[] { "bb.drone.stage", "bb.drone.best.0", "bb.drone.best.1", "bb.drone.best.2", "bb.drone.level", "bb.drone.feel", "bb.drone.points.2" })
                    PlayerPrefs.DeleteKey(key);
                EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
                s_Asked = true;
                return;
            }
            if (s_Racer == null)
            {
                s_Racer = Object.FindAnyObjectByType<DroneRacer>();
                if (s_Racer != null)
                    Enter();
                return;
            }
            s_Tick++;
            var mode = Get<object>("m_Mode").ToString();
            var race = Get<DroneRace>("m_Race");
            var state = new GamepadState();
            var filming = false;
            if (s_Stage == 3 && (race.Free || s_WasFree))
            {
                Freestyle(mode, race, ref state, ref filming);
                if (s_Racer == null)
                    return;
            }
            else if (mode == "Ready")
            {
                // A moment on the menu; the second time round, the D-pad picks the next stage.
                filming = s_Tick < 20;
                if (s_Tick == 10)
                    Snap($"menu-{s_Stage}");
                if (s_Tick is >= 30 and < 33)
                    state = state.WithButton(GamepadButton.South);
            }
            else if (mode is "Countdown" or "Racing")
            {
                filming = race.Seconds < k_Filmed;
                if (mode == "Racing")
                {
                    if (race.Lap == 1)
                        typeof(DroneRace).GetProperty("Lap").SetValue(race, DroneRace.Laps - 1);
                    if (race.Seconds < 0.1f)
                    {
                        s_GateTimes.Clear();
                        race.Happened -= Marked;
                        race.Happened += Marked;
                    }
                    var line = race.Pilot(0.8f * Mathf.Sin(race.Seconds * 0.7f));
                    // The game squares the stick for a gentle middle, and flight help is on: ask for the root.
                    float Root(float x) => Mathf.Sign(x) * Mathf.Sqrt(Mathf.Abs(x));
                    state.leftStick = new Vector2(Root(line.Turn), Root(line.Climb));
                    state.leftTrigger = line.Brake;
                    state.rightTrigger = race.Boost > 0.45f && line.Brake < 0.05f || race.Boosting && race.Boost > 0.1f ? 1f : 0f;
                    // A roll every six seconds, on a straight; on the stunt course, through the violet gates.
                    var gate = s_Racer.Course.Gates[race.NextGate];
                    if (s_Racer.Course.Stunts ? gate.Stunt && Vector3.Distance(race.Position, gate.Centre) < 16f :
                        race.Seconds % 6f > 4.6f && race.Seconds % 6f < 4.8f && Mathf.Abs(line.Turn) < 0.3f)
                        state.rightStick = new Vector2(1f, 0f);
                    if (race.Seconds > 300f)
                        throw new Exception($"{s_Racer.Course.Place} never finished: lap {race.Lap}, gate {race.NextGate}");
                }
            }
            else if (mode == "Done")
            {
                s_Settled += Time.deltaTime;
                if (s_Settled > 1.6f)
                {
                    Snap($"results-{s_Stage}");
                    s_GateTimes.Sort();
                    var middle = s_GateTimes.Count > 0 ? s_GateTimes[s_GateTimes.Count / 2] : 0f;
                    Debug.Log($"[DroneFilm] {s_Racer.Course.Place}: finished in {race.Time:F1} s, best lap {race.BestLap:F1} s, {race.Tricks} stunts, {race.StuntGates} stunt gates, {race.Score} points, penalty {race.Penalty:F0} s, a gate every {middle:F2} s and something every {middle / 2f:F2} s, {Triangles(false)} triangles, at most {s_Most} in view");
                    s_Most = 0;
                    s_Stage++;
                    s_Settled = 0f;
                    s_Tick = 0;
                    // After the last stage, freestyle in the same place.
                    state = state.WithButton(s_Stage == 3 ? GamepadButton.RightShoulder : GamepadButton.DpadDown);
                }
            }
            // Filmed at 30 a second; the rest of the race runs in bigger steps, which the game must cope with too.
            Time.captureDeltaTime = mode == "Racing" && !filming ? 1f / 15f : 1f / k_Rate;
            InputSystem.QueueStateEvent(s_Pad, state);
            if (mode == "Racing")
                s_Most = Math.Max(s_Most, Triangles(true));
            if (filming)
                Snap($"{(s_Stage == 0 ? "night" : s_Stage == 1 ? "day" : s_Stage == 2 ? "works" : "free")}-{s_Shot++:0000}");
        }

        static bool s_WasFree;
        static int s_Crashes;

        static void Check(bool good, string what)
        {
            if (!good)
                throw new Exception("Freestyle: " + what);
        }

        // Wanders about for 14 seconds with stunts, stops and hovers, pauses, ends the run, and looks for rings
        // where there should be none.
        static void Freestyle(string mode, DroneRace race, ref GamepadState state, ref bool filming)
        {
            var rings = GameObject.Find("Rings") != null;
            if (!s_WasFree)
            {
                s_WasFree = true;
                s_Tick = 0;
                race.Happened += what => s_Crashes += what == DroneRace.Event.Crash ? 1 : 0;
            }
            if (mode == "Racing")
            {
                Check(!rings, "rings are still showing");
                filming = race.Seconds < 12f;
                if (race.Seconds < 14f)
                {
                    state.leftStick = new Vector2(0.75f * Mathf.Sin(race.Seconds * 0.8f), 0.55f * Mathf.Sin(race.Seconds * 0.5f + 0.6f));
                    state.rightTrigger = race.Seconds % 5f > 3.5f ? 1f : 0f;
                    if (race.Seconds % 4f is > 2f and < 2.2f)
                        state.rightStick = race.Seconds % 8f < 4f ? new Vector2(1f, 0f) : new Vector2(0f, 1f);
                }
                else if (race.Seconds < 18f)
                    state.leftTrigger = 1f;
                else
                {
                    Check(race.Crashed || race.Velocity.magnitude < 1f, $"still moving at {race.Velocity.magnitude:F1} m/s with the brake held");
                    Check(race.Lap == 0 && race.NextGate == 0 && race.Penalty == 0f, "gates were counted");
                    Check(race.Tricks > 0, "no stunts");
                    Debug.Log($"[DroneFilm] Freestyle: {race.Tricks} stunts, {s_Crashes} crashes, hovered at {race.Velocity.magnitude:F2} m/s, {Triangles(false)} triangles");
                    if (s_Tick % 2 == 0)
                        state = state.WithButton(GamepadButton.Start);
                }
            }
            else if (mode == "Paused")
            {
                s_Settled += Time.deltaTime;
                if (s_Settled > 0.5f)
                {
                    if (s_Settled < 0.5f + 1.5f / k_Rate)
                        Snap("menu-free");
                    if (s_Tick % 2 == 0)
                        state = state.WithButton(GamepadButton.RightShoulder);
                }
            }
            else
            {
                Check(mode == "Ready", $"ending the run led to {mode}");
                Check(rings, "the rings did not come back for racing");
                s_Racer.OnDemoExit(Object.FindAnyObjectByType<CoreServices>());
                s_Racer = null;
                Leave(0);
            }
        }

        static float s_LastGate;
        static void Marked(DroneRace.Event what)
        {
            var race = Get<DroneRace>("m_Race");
            if (what is not (DroneRace.Event.Gate or DroneRace.Event.Missed))
                return;
            if (race.Seconds > s_LastGate)
                s_GateTimes.Add(race.Seconds - s_LastGate);
            s_LastGate = race.Seconds;
        }

        static long s_Most;

        static long Triangles(bool inView)
        {
            long triangles = 0;
            // As wide as the headset's own view.
            var planes = GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(95f, 1f, 0.05f, 1000f) * s_Camera.worldToCameraMatrix);
            foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                if (filter.sharedMesh != null && (!inView || GeometryUtility.TestPlanesAABB(planes, filter.GetComponent<Renderer>().bounds)))
                    triangles += filter.sharedMesh.GetIndexCount(0) / 3;
            return triangles;
        }

        // The least of the app the game needs round it, as AllAppsGallery does.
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
            s_Camera.fieldOfView = 80f;
            s_Camera.nearClipPlane = 0.05f;
            s_Camera.farClipPlane = 1000f;
            s_Camera.clearFlags = CameraClearFlags.SolidColor;
            s_Camera.backgroundColor = Color.black;
            s_Target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            s_Camera.targetTexture = s_Target;
            s_Image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            s_Racer.OnDemoEnter(core);
        }

        static void Snap(string name)
        {
            Canvas.ForceUpdateCanvases();
            s_Camera.Render();
            RenderTexture.active = s_Target;
            s_Image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(s_Folder, name + ".jpg"), s_Image.EncodeToJPG(90));
        }
    }
}
