using System;
using System.IO;
using System.Reflection;
using BombayBlues.Experiences;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace ProjectBootstrap
{
    // Plays Night Circuit's PC version for real, on a pretend keyboard: menu, countdown, a pause, a trip back
    // to the road, the flag, the results. Fails if the race doesn't finish. Drives the first and last laps
    // only, to save time.
    //   Unity -batchmode -projectPath unity -executeMethod ProjectBootstrap.CircuitDrive.Run -film <folder>
    [InitializeOnLoad]
    internal static class CircuitDrive
    {
        const string k_Armed = "Bombay.CircuitDrive";
        const BindingFlags k_Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        static string s_Folder;
        static CircuitGame s_Game;
        static Keyboard s_Keys;
        static int s_Tick, s_Last, s_Paused, s_Races;
        static float s_Fast, s_Off;
        static readonly System.Diagnostics.Stopwatch s_Watch = new();

        static CircuitDrive() => EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || SessionState.GetString(k_Armed, "") == "")
                return;
            s_Folder = SessionState.GetString(k_Armed, "");
            SessionState.SetString(k_Armed, "");
            Time.captureDeltaTime = 1f / 30f;
            QualitySettings.vSyncCount = 0;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            s_Keys = InputSystem.AddDevice<Keyboard>();
            // Reloading the code halfway would forget where the test had got to; and nobody wants to hear it.
            EditorApplication.LockReloadAssemblies();
            AudioListener.volume = 0f;
            s_Watch.Start();
            EditorApplication.update += Step;
        };

        public static void Run()
        {
            var arguments = Environment.GetCommandLineArgs();
            var folder = arguments[Array.IndexOf(arguments, "-film") + 1];
            Directory.CreateDirectory(folder);
            SessionState.SetString(k_Armed, folder);
            foreach (var key in new[] { "weather", "level", "best.0", "best.1", "best.2", "race.0", "race.1", "race.2" })
                PlayerPrefs.DeleteKey("bb.circuit." + key);
            DeskBuild.Scene("circuit");
            EditorApplication.isPlaying = true;
        }

        static T Get<T>(string name) => (T)typeof(CircuitGame).GetField(name, k_Any).GetValue(s_Game);

        static void Step()
        {
            if (Time.frameCount == s_Last)
                return;
            s_Last = Time.frameCount;
            try
            {
                Play();
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Drive] {exception}");
                EditorApplication.Exit(1);
            }
        }

        static void Play()
        {
            if (s_Watch.Elapsed.TotalSeconds > 200)
                throw new Exception($"not finished after 200 s: {(s_Game == null ? "no game" : Get<object>("m_Mode") + $", {Get<float>("m_Time"):F0} s raced, {s_Fast * 3.6f:F0} km/h at most")}");
            if (s_Game == null)
            {
                s_Game = Object.FindAnyObjectByType<CircuitGame>();
                return;
            }
            // The game keeps this PC's play at 60; a test need not wait.
            Application.targetFrameRate = -1;
            s_Tick++;
            var mode = Get<object>("m_Mode").ToString();
            var car = Get<CircuitStage>("m_Stage").Cars[0];
            var time = Get<float>("m_Time");
            var held = new System.Collections.Generic.List<Key>();
            if (mode == "Ready")
            {
                if (s_Tick == 30)
                    Snap("menu-" + s_Races);
                if (s_Tick is > 34 and < 38)
                    held.Add(Key.Enter);
            }
            else if (mode == "Paused")
            {
                if (++s_Paused == 5)
                    Snap("paused");
                if (s_Paused is > 8 and < 12)
                    held.Add(Key.Enter);
            }
            else if (mode is "Countdown" or "Racing")
            {
                if (mode == "Countdown" && s_Tick == 75)
                    Snap("grid");
                // Nothing drives for you now, so the test has to: a driver who only taps keys, as a person would.
                var drive = Drive(car);
                held.AddRange(mode == "Racing" ? drive : new[] { Key.W });
                if (mode == "Racing" && time is > 9f and < 9.1f && s_Paused == 0)
                    held.Add(Key.Escape);
                if (time is > 40f and < 40.05f)
                    held.Add(Key.R);
                if (mode == "Racing" && (int)(time / 7f) != (int)((time - 1f / 30f) / 7f))
                    Snap($"race-{(int)time:000}");
                s_Fast = Mathf.Max(s_Fast, car.Speed);
                foreach (var wheel in car.Wheels)
                    s_Off += wheel.On is CircuitGround.Grass or CircuitGround.Gravel ? 1f / 120f : 0f;
                // The middle lap is skipped, for everyone.
                var times = Get<CircuitTimes>("m_Times");
                if (times.Lap[0] == 1 && !s_Skipped)
                {
                    s_Skipped = true;
                    for (var i = 0; i < 4; i++)
                    {
                        times.Lap[i] += CircuitGame.Laps - 2;
                        times.Gone[i] += Get<CircuitLine>("m_Line").Length * (CircuitGame.Laps - 2);
                    }
                }
            }
            else if (s_Races++ == 0)
                s_Tick = 0;
            else if (s_Tick == 45)
            {
                Snap("results");
                Debug.Log($"[Drive] finished in {time:F1} s, best lap {Get<CircuitTimes>("m_Times").BestLap[0]:F1}, penalties {Get<CircuitReferee>("m_Referee").Penalty[0]:F0} s, car {car.Health * 100f:F0}%, fastest {s_Fast * 3.6f:F0} km/h, off the road {s_Off:F1} s, place {typeof(CircuitGame).GetMethod("Place", k_Any).Invoke(s_Game, null)}, tested in {s_Watch.Elapsed.TotalSeconds:F0} s");
                EditorApplication.Exit(0);
            }
            InputSystem.QueueStateEvent(s_Keys, new KeyboardState(held.ToArray()));
        }

        static CircuitPilot s_Eye;
        static bool s_Skipped;
        static float s_Held, s_Press;

        static System.Collections.Generic.List<Key> Drive(CircuitCar car)
        {
            s_Eye ??= new CircuitPilot(Get<CircuitLine>("m_Line"), car.Wet) { Bold = 0.82f };
            var (steer, gas, brake, drifting) = (car.Steer, car.Throttle, car.Brake, car.Drifting);
            s_Eye.Drive(car);
            var (want, go, stop) = (car.Steer / Mathf.Max(0.05f, CircuitHands.Most(car)) + car.Slide * 6f, car.Throttle > 0.3f, car.Brake > 0.25f);
            (car.Steer, car.Throttle, car.Brake, car.Drifting) = (steer, gas, brake, drifting);
            var keys = new System.Collections.Generic.List<Key>();
            var press = Mathf.Abs(want) < 0.08f ? 0f : Mathf.Abs(want - s_Held) < 0.12f ? s_Press : Mathf.Sign(want - s_Held) == Mathf.Sign(want) ? Mathf.Sign(want) : 0f;
            s_Press = press;
            s_Held = s_Held * 0.88f + press * 0.12f;
            if (press != 0f)
                keys.Add(press > 0f ? Key.D : Key.A);
            if (go)
                keys.Add(Key.W);
            if (stop)
                keys.Add(Key.S);
            return keys;
        }

        static void Snap(string name)
        {
            var camera = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<GameDesk>().GetComponentInChildren<Camera>();
            var target = RenderTexture.GetTemporary(1280, 720, 24);
            var was = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = was;
            RenderTexture.active = target;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(target);
            File.WriteAllBytes($"{s_Folder}/{name}.jpg", image.EncodeToJPG(88));
            Object.DestroyImmediate(image);
        }
    }
}
