using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BombayBlues.Experiences;
using BombayBlues.Platform;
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
    // Plays the Dome for real on the PC with a pretend simple Bluetooth controller: the menu, a few seconds of
    // each scene, a scene change and the finale with their sound, a change of seat, then a video file in every shape. Films it at 30 a second,
    // and fails if a video doesn't play, stays dark or makes no sound.
    //   Unity -batchmode -projectPath unity -executeMethod ProjectBootstrap.DomeFilm.Run -film <folder> -video <file>
    [InitializeOnLoad]
    internal static class DomeFilm
    {
        const string k_Armed = "Bombay.DomeFilm", k_VideoKey = "Bombay.DomeFilm.Video";
        const BindingFlags k_Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        static string s_Folder, s_Video, s_Shot;
        static DomeShow s_Show;
        static Gamepad s_Pad;
        static Camera s_Camera;
        static RenderTexture s_Target;
        static Texture2D s_Image;
        static int s_LastFrame, s_Frame, s_Part, s_Tick;
        static double s_Started;
        static bool s_Asked;
        static readonly Dictionary<string, List<float>> s_Sound = new();

        static DomeFilm() => EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || SessionState.GetString(k_Armed, "") == "")
                return;
            s_Folder = SessionState.GetString(k_Armed, "");
            s_Video = SessionState.GetString(k_VideoKey, "");
            SessionState.SetString(k_Armed, "");
            Time.captureDeltaTime = 1f / 30f;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            AudioRenderer.Start();
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            s_Pad = InputSystem.AddDevice<Gamepad>();
            s_Started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Step;
        };

        public static void Run()
        {
            string Argument(string name)
            {
                var all = Environment.GetCommandLineArgs();
                return all[Array.IndexOf(all, name) + 1];
            }
            Directory.CreateDirectory(Argument("-film"));
            SessionState.SetString(k_Armed, Argument("-film"));
            SessionState.SetString(k_VideoKey, Argument("-video"));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        static T Get<T>(string name) => (T)typeof(DomeShow).GetField(name, k_Any).GetValue(s_Show);
        static void Put(string name, object value) => typeof(DomeShow).GetField(name, k_Any).SetValue(s_Show, value);
        static void Call(string name, params object[] with) => typeof(DomeShow).GetMethod(name, k_Any).Invoke(s_Show, with);
        static string Now => Get<object>("m_Mode").ToString();

        static void Step()
        {
            if (Time.frameCount == s_LastFrame)
                return;
            s_LastFrame = Time.frameCount;
            try
            {
                Hear();
                Play();
                if (EditorApplication.timeSinceStartup - s_Started > 220)
                    throw new Exception($"Too slow: still at part {s_Part}, {Now}");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[DomeFilm] {exception}");
                Leave(1);
            }
        }

        static void Leave(int code)
        {
            EditorApplication.update -= Step;
            Time.captureDeltaTime = 0f;
            AudioRenderer.Stop();
            foreach (var (name, samples) in s_Sound)
                Wave(Path.Combine(s_Folder, name + ".wav"), samples);
            EditorApplication.Exit(code);
        }

        static void Check(bool good, string what)
        {
            if (!good)
                throw new Exception(what);
        }

        static void Next()
        {
            s_Part++;
            s_Tick = 0;
            s_Shot = null;
        }

        // Films this part for so many frames.
        static bool Film(string shot, int frames, float up = 0f, float yaw = 0f)
        {
            var head = Get<CoreServices>("m_Core").Head;
            var turn = Quaternion.Euler(-14f - up, yaw, 0f);
            head.rotation = Quaternion.Slerp(head.rotation, turn, 0.05f);
            s_Camera.transform.SetPositionAndRotation(head.position, head.rotation);
            s_Shot = shot;
            Snap($"{shot}-{s_Frame++:0000}");
            return s_Tick >= frames;
        }

        static void Play()
        {
            if (!s_Asked)
            {
                foreach (var key in new[] { "bb.dome.seat", "bb.dome.calm", "bb.dome.volume" })
                    PlayerPrefs.DeleteKey(key);
                EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Demos/Dome/Dome.unity", new LoadSceneParameters(LoadSceneMode.Single));
                s_Asked = true;
                return;
            }
            if (s_Show == null)
            {
                s_Show = Object.FindAnyObjectByType<DomeShow>();
                if (s_Show != null)
                    Enter();
                return;
            }
            s_Tick++;
            var state = new GamepadState();
            var music = Get<AudioClip>("m_Music");
            var length = music != null ? music.length : 240f;
            switch (s_Part)
            {
                case 0:
                    if (s_Tick == 25)
                    {
                        Snap("menu");
                        Debug.Log($"[DomeFilm] {Triangles(false)} triangles, {Triangles(true)} ahead of you");
                    }
                    // The list of videos, full, as it can't be on a PC.
                    if (s_Tick == 26)
                    {
                        Call("OpenLibrary");
                        for (var i = 1; i < 9; i++)
                            Get<List<PhoneVideo>>("m_Videos").Add(new PhoneVideo { Title = $"Holiday film {i}" });
                        Call("Turn", 0);
                    }
                    if (s_Tick == 60)
                    {
                        Snap("library");
                        Get<List<PhoneVideo>>("m_Videos").Clear();
                    }
                    if (s_Tick is > 60 and < 64)
                        state = state.WithButton(GamepadButton.East);
                    if (s_Tick == 80)
                        Check(Now == "Lobby", $"B on the videos led to {Now}");
                    if (s_Tick is > 86 and < 90)
                        state = state.WithButton(GamepadButton.South);
                    if (s_Tick > 120)
                    {
                        Check(Now == "Show", $"A on the menu led to {Now}");
                        Next();
                    }
                    break;
                case 1:
                    // The opening: a small picture, then everything.
                    if (s_Tick == 1)
                        Jump(5f, music);
                    if (Film("1-opening", 330))
                        Next();
                    break;
                case 2: case 3: case 4: case 5:
                {
                    var scene = s_Part - 2;
                    // The whale; the change into Rangoli and on; fireworks; the finale.
                    if (s_Tick == 1)
                        Jump(scene switch { 0 => 44f, 1 => length / 4f - 4.5f, 2 => length / 2f + 40f, _ => length - 9f }, music);
                    if (scene == 1 && s_Tick == 150)
                        Jump(length / 4f + 28f, music);
                    if (scene == 2 && s_Tick == 60)
                        typeof(DomeShow).GetMethod("Pressed", k_Any).Invoke(s_Show, null);
                    if (Film($"{s_Part}-scene", scene == 1 ? 300 : 210, scene is 0 or 1 ? 16f : 6f, scene == 2 ? 20f : 0f))
                    {
                        Check(Mathf.Approximately(Get<Vector4>("m_Sent").x, scene), $"scene {scene} was not on");
                        Next();
                    }
                    break;
                }
                case 6:
                    // Another seat, in the dark.
                    if (s_Tick < 4)
                        state = state.WithButton(GamepadButton.West);
                    if (s_Tick > 30)
                    {
                        Check(Get<int>("m_Seat") == 2, "X did not change seat");
                        if (Film("6-high", 110))
                            Next();
                    }
                    break;
                case 7:
                    if (s_Tick < 4)
                        state = state.WithButton(GamepadButton.East);
                    if (s_Tick == 40)
                    {
                        Check(Now == "Lobby", $"B in the show led to {Now}");
                        s_Show.Watch(new BombayBlues.Platform.PhoneVideo { Title = "Test film", Path = s_Video });
                    }
                    if (s_Tick > 60 && Now == "Film" && Get<UnityEngine.Video.VideoPlayer>("m_Player").time > 0.3)
                        Next();
                    break;
                case 8:
                    if (Film("8-film", 240))
                    {
                        Snap("film-fill");
                        var light = Get<Color>("m_FilmLight");
                        Check(light.maxColorComponent > 0.01f, "the film never lit the hall");
                        Check(s_Sound["8-film"].Exists(x => Mathf.Abs(x) > 0.01f), "the film made no sound");
                        Debug.Log($"[DomeFilm] film playing at {Get<UnityEngine.Video.VideoPlayer>("m_Player").time:F1} s, hall light {light}, crop {Get<Rect>("m_Crop")}");
                        Next();
                    }
                    break;
                case 9:
                    // Every other shape, one press each.
                    if (s_Tick % 30 is 1 or 2)
                        state = state.WithButton(GamepadButton.North);
                    if (s_Tick % 30 == 28)
                        Snap($"film-{Get<object>("m_Layout")}");
                    if (s_Tick >= 119)
                        Next();
                    break;
                default:
                    if (s_Tick < 4)
                        state = state.WithButton(GamepadButton.South);
                    if (s_Tick == 10)
                        Check(Get<bool>("m_Paused"), "A did not pause the film");
                    if (s_Tick is > 12 and < 16)
                        state = state.WithButton(GamepadButton.East);
                    if (s_Tick > 60)
                    {
                        Check(Now == "Lobby" && Get<UnityEngine.Video.VideoPlayer>("m_Player") == null, "the film did not end");
                        s_Show.OnDemoExit(Object.FindAnyObjectByType<CoreServices>());
                        Leave(0);
                    }
                    break;
            }
            InputSystem.QueueStateEvent(s_Pad, state);
        }

        static void Jump(float to, AudioClip music)
        {
            Put("m_Clock", to);
            if (music != null)
                Get<DomeSound>("m_Sound").Source.time = Mathf.Min(to, music.length - 1f);
        }

        // This frame's worth of sound; kept while filming, so the clip has the sound its pictures had.
        static void Hear()
        {
            var channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            var count = AudioRenderer.GetSampleCountForCaptureFrame() * channels;
            if (count <= 0)
                return;
            using var buffer = new Unity.Collections.NativeArray<float>(count, Unity.Collections.Allocator.Temp);
            AudioRenderer.Render(buffer);
            if (s_Shot == null)
                return;
            if (!s_Sound.TryGetValue(s_Shot, out var kept))
                s_Sound[s_Shot] = kept = new List<float>();
            foreach (var sample in buffer)
                kept.Add(sample);
        }

        static void Wave(string path, List<float> samples)
        {
            var rate = AudioSettings.outputSampleRate;
            using var file = new BinaryWriter(File.Create(path));
            // 32-bit float, stereo: anything over full scale shows up when measured.
            file.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            file.Write(36 + samples.Count * 4);
            file.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            file.Write(16);
            file.Write((short)3);
            file.Write((short)2);
            file.Write(rate);
            file.Write(rate * 8);
            file.Write((short)8);
            file.Write((short)32);
            file.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            file.Write(samples.Count * 4);
            foreach (var sample in samples)
                file.Write(sample);
        }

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
            s_Show.OnDemoEnter(core);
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
