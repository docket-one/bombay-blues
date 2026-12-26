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
    // Plays Night Circuit's PC version for real, on a pretend keyboard: the circuit fetched from its scene, menu, countdown,
    // a pause, a trip back to the road, a pit stop with the limiter, a crash, a wheel torn off and the tow to the
    // pits, every lap, the flag, the results. With -retire 1 the race is given up instead; with -knocks 1 nothing big breaks,
    // only three knocks, with -win 1 the rivals give up, and with -back 1 you only back away from a wall and drive on. Counts the slow views, and fails if a knock starts one. Fails if the race doesn't finish,
    // you never stopped for tyres in a full race, or the broken car was not asked about.
    //   Unity -batchmode -projectPath unity -executeMethod ProjectBootstrap.CircuitDrive.Run -film <folder> [-place 0] [-weather 0] [-long 1] [-retire 1] [-knocks 1] [-win 1] [-back 1]
    [InitializeOnLoad]
    internal static class CircuitDrive
    {
        const string k_Armed = "Bombay.CircuitDrive";
        const BindingFlags k_Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        static string s_Folder;
        static CircuitGame s_Game;
        static Keyboard s_Keys;
        static int s_Tick, s_Last, s_Paused, s_Races, s_Stops, s_Shot;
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
            string Said(string what, string or) => Array.IndexOf(arguments, "-" + what) is var i && i >= 0 ? arguments[i + 1] : or;
            var (place, weather, long1) = (int.Parse(Said("place", "0")), int.Parse(Said("weather", "0")), int.Parse(Said("long", "1")));
            (int, string)[] set = { (place, "place"), (weather, "weather"), (long1, "long") };
            foreach (var (value, key) in set)
                PlayerPrefs.SetInt("bb.circuit." + key, value);
            var circuit = CircuitPlace.All[place];
            PlayerPrefs.DeleteKey($"bb.circuit.best.{circuit.Id}.{weather}");
            PlayerPrefs.DeleteKey($"bb.circuit.race.{circuit.Id}.{weather}.{(long1 == 1 ? circuit.Laps : 3)}");
            foreach (var one in new[] { "retire", "knocks", "win", "back" })
                SessionState.SetBool(k_Armed + one, Said(one, "0") == "1");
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
            if (s_Watch.Elapsed.TotalSeconds > 900)
                throw new Exception($"not finished after 900 s: {(s_Game == null ? "no game" : Get<object>("m_Mode") + $", {Get<float>("m_Time"):F0} s raced, {s_Fast * 3.6f:F0} km/h at most")}");
            if (s_Game == null)
            {
                s_Game = Object.FindAnyObjectByType<CircuitGame>();
                return;
            }
            // The game keeps this PC's play at 60; a test need not wait.
            Application.targetFrameRate = -1;
            // The circuit is fetched behind the menu.
            var stage = Get<CircuitStage>("m_Stage");
            if (stage.Cars.Length == 0)
                return;
            s_Tick++;
            var mode = Get<object>("m_Mode").ToString();
            var car = stage.Cars[0];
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
                // Once, by mistake, must do nothing.
                if (s_Paused == 7)
                    held.Add(Key.T);
                if (s_Paused == 12)
                    Snap("paused-asked");
                if (s_Paused is > 14 and < 18)
                    held.Add(Key.Enter);
            }
            else if (mode == "Broken")
            {
                s_Broken++;
                if (s_Broken == 26)
                    Snap("broken");
                if (s_Broken == 12)
                    s_AskedAt = time;
                if (Retires ? s_Broken is 30 or 40 : s_Broken == 30)
                    held.Add(Retires ? Key.T : Key.Enter);
                if (s_Broken > 90)
                    throw new Exception("stuck at the panel");
            }
            else if (mode == "Towing")
            {
                if (s_Towed++ == 0)
                    s_Tow.Start();
                if (s_Towed == 8)
                    Snap("towing");
            }
            else if (mode is "Countdown" or "Racing")
            {
                if (mode == "Countdown" && s_Tick == 75)
                    Snap("grid");
                // Nothing drives for you now, so the test has to: a driver who only taps keys, as a person would.
                var drive = Drive(car);
                held.AddRange(mode == "Racing" ? drive : new[] { Key.W });
                if (Backs && mode == "Racing" && time > 14f)
                {
                    held.Clear();
                    held.AddRange(Back(car));
                }
                if (mode == "Racing" && time is > 9f and < 9.1f && s_Paused == 0)
                    held.Add(Key.Escape);
                if (time is > 40f and < 40.05f)
                    held.Add(Key.R);
                if (mode == "Racing" && (int)(time / 19f) != (int)((time - 1f / 30f) / 19f))
                    Snap($"race-{(int)time:000}");
                var pits = Get<CircuitPits>("m_Pits");
                ref var stop = ref pits.Stops[0];
                // Halfway, in for tyres and fuel; the limiter goes on at the line and off again after.
                if (mode == "Racing" && stop.Made == 0 && Get<CircuitTimes>("m_Times").Lap[0] >= Laps / 2 && Get<CircuitLine>("m_Line").Pits(car.Round) < 0f && car.Round > 600f)
                    s_Eye.Pit = true;
                if (stop.Made > s_Stops)
                {
                    s_Stops = stop.Made;
                    (s_Eye.Pit, s_Eye.Been) = (false, true);
                }
                if (s_Eye != null && stop.Now == CircuitPits.Step.Away && s_Eye.Been && Get<CircuitLine>("m_Line").Pits(car.Round) < 0f)
                    s_Eye.Been = false;
                var limit = stop.Now != CircuitPits.Step.Away || s_Eye?.Pit == true && Get<CircuitLine>("m_Line").Pits(car.Round) is >= 0f and < 60f;
                if (limit != Get<bool>("m_Limiter") && s_Tick % 6 < 3 && mode == "Racing")
                    held.Add(Key.L);
                if (stop.Now != CircuitPits.Step.Away && ++s_Shot is 40 or 150 or 210 or 270 or 330)
                    Snap($"pits-{s_Shot}");
                if (s_Tow.IsRunning)
                {
                    s_Tow.Stop();
                    Debug.Log($"[Drive] towed: asked at {s_AskedAt:F1} s, back at {time:F1} s, {s_Towed} frames in the dark, {s_Tow.Elapsed.TotalSeconds:F1} s of real time");
                }
                if (s_Towed > 0 && ++s_After is 25 or 200)
                    Snap($"after-tow-{s_After}");
                // On the second lap a wheel goes.
                if (mode == "Racing" && !s_Torn && !Knocks && !Wins && Get<CircuitTimes>("m_Times").Lap[0] == 1 && Get<CircuitLine>("m_Line").Pits(car.Round) < 0f && car.Speed > 40f && car.Round > 700f)
                {
                    s_Torn = true;
                    car.Tear(1);
                }
                // On the last lap somebody hits you, to see the view leave the car.
                if (mode == "Racing" && !s_Crashed && !Knocks && !Wins && Get<CircuitTimes>("m_Times").Lap[0] == Laps - 1 && Get<CircuitLine>("m_Line").Pits(car.Round) < 0f && car.Speed > 40f && car.Round % Get<CircuitLine>("m_Line").Length > 600f)
                {
                    s_Crashed = true;
                    car.Pop(1);
                    car.FrontWing = 0.3f;
                    car.Turning += 2.5f;
                }
                // A knock on each of three laps: hard to miss, and nothing to watch.
                if (Knocks && mode == "Racing" && s_Knocks <= Get<CircuitTimes>("m_Times").Lap[0] && s_Knocks < 3 && Get<CircuitLine>("m_Line").Pits(car.Round) < 0f && car.Speed > 40f && car.Round > 500f)
                {
                    s_Knocks++;
                    (car.Hit, car.FrontWing) = (20f, car.FrontWing - 0.12f);
                    car.Sideways += 2.5f;
                    s_Knocked = 3;
                }
                // The wheel you see, with a key held down.
                if (mode == "Racing" && s_Press != 0f && Mathf.Abs(s_Held) > 0.75f && car.Speed > 30f && s_Steered < 4 && time > s_Next)
                {
                    s_Next = time + 7f;
                    Snap($"steer-{s_Steered++}-{(s_Press > 0f ? "right" : "left")}");
                }
                // The map away for three seconds and back.
                if (mode == "Racing" && !Backs && (time is > 33f and < 33.05f || time is > 36f and < 36.05f))
                    held.Add(Key.M);
                if (mode == "Racing" && !Backs && !Get<CircuitWatch>("m_Watch").On && (time is > 35f and < 35.05f || time is > 38f and < 38.05f))
                {
                    if (Get<RectTransform>("m_Where").gameObject.activeSelf == time < 36f)
                        throw new Exception("M does not put the map away and bring it back");
                    Snap(time < 36f ? "map-off" : "map-on");
                }
                // The next curve's sign, each colour twice.
                if (mode == "Racing" && time > 12f && Get<CircuitAhead>("m_Ahead") is var sign && !Get<CircuitWatch>("m_Watch").On && car.Speed > 25f && time > s_Signed && s_Signs[(int)sign.Now] < 2)
                {
                    s_Signed = time + 2.3f;
                    Snap($"sign-{sign.Now}-{s_Signs[(int)sign.Now]++}");
                }
                if (s_Knocked > 0 && --s_Knocked == 0)
                    Snap("knock-" + s_Knocks);
                if (Wins && mode == "Racing" && time > 30f)
                    for (var i = 1; i < stage.Cars.Length; i++)
                        stage.Cars[i].Retire();
                var watch = Get<CircuitWatch>("m_Watch");
                if (watch.Seen > s_Views)
                {
                    (s_Views, s_View) = (watch.Seen, 0);
                    s_Moments.Add($"{watch.Moment} at {time:F0} s");
                    if (s_Knocked > 0)
                        throw new Exception("a knock started the slow view");
                }
                if (watch.On && ++s_View % 16 == 0)
                    Snap($"watch-{s_Views}-{watch.Moment}-{s_View:000}");
                s_Fast = Mathf.Max(s_Fast, car.Speed);
                foreach (var wheel in car.Wheels)
                    s_Off += wheel.On is CircuitGround.Grass or CircuitGround.Gravel ? 1f / 120f : 0f;
            }
            else if (s_Races++ == 0)
            {
                s_Tick = 0;
                Debug.Log($"[Drive] slow views: {s_Views} ({string.Join(", ", s_Moments)}), {s_Knocks} knocks staged");
                if (s_Broken == 0 && !Knocks && !Wins)
                    throw new Exception("a car without a wheel was not asked about");
            }
            else if (s_Tick == 45)
            {
                Snap("results");
                if (s_Stops == 0 && !Retires)
                    throw new Exception("no pit stop");
                Debug.Log($"[Drive] rivals who stopped: {System.Linq.Enumerable.Count(Get<CircuitPits>("m_Pits").Stops, s => s.Made > 0) - 1} of 20, their best lap {System.Linq.Enumerable.Min(System.Linq.Enumerable.Where(System.Linq.Enumerable.Skip(Get<CircuitTimes>("m_Times").BestLap, 1), b => b > 0f)):F1}");
                var home = Get<CircuitTimes>("m_Times").Home;
                Debug.Log($"[Drive] finished in {time:F1} s, best lap {Get<CircuitTimes>("m_Times").BestLap[0]:F1}, penalties {Get<CircuitReferee>("m_Referee").Penalty[0]:F0} s, car {car.Health * 100f:F0}%, fastest {s_Fast * 3.6f:F0} km/h, off the road {s_Off:F1} s, {s_Stops} stops, {car.Fuel:F0} kg left, tyres {car.Rubber * 100f:F0}%, home {string.Join(" ", Array.ConvertAll(home, h => h.ToString("F0")))}, place {typeof(CircuitGame).GetMethod("Place", k_Any).Invoke(s_Game, null)}, tested in {s_Watch.Elapsed.TotalSeconds:F0} s");
                EditorApplication.Exit(0);
            }
            InputSystem.QueueStateEvent(s_Keys, new KeyboardState(held.ToArray()));
        }

        static int Laps => (int)typeof(CircuitGame).GetProperty("Laps", k_Any).GetValue(s_Game);

        static CircuitPilot s_Eye;
        static bool s_Learnt;
        static bool s_Crashed, s_Torn;
        static int s_Knocked, s_Steered;
        static float s_Next;
        static int s_Broken, s_Towed, s_After;
        static float s_AskedAt;
        static readonly System.Diagnostics.Stopwatch s_Tow = new();
        static bool Retires => SessionState.GetBool(k_Armed + "retire", false);
        static bool Knocks => SessionState.GetBool(k_Armed + "knocks", false);
        static bool Wins => SessionState.GetBool(k_Armed + "win", false);
        static int s_Knocks, s_Views, s_View;
        static readonly System.Collections.Generic.List<string> s_Moments = new();
        static float s_Held, s_Press;
        static readonly int[] s_Signs = new int[3];
        static float s_Signed;

        static bool Backs => SessionState.GetBool(k_Armed + "back", false);
        static int s_Backing;
        static Vector3 s_Wall;

        // Nose against the wall, the brake held until it has backed off, then the accelerator.
        static Key[] Back(CircuitCar car)
        {
            var t = s_Backing++;
            if (t == 0)
            {
                var line = Get<CircuitLine>("m_Line");
                car.Put(car.Round, line.Wall(car.Round, 1) - 5f, 5f);
                car.Yaw += 1.3f;
            }
            if (t is 45 or 100 or 140 or 230)
                Snap("back-" + t);
            if (t == 60)
                s_Wall = car.At;
            if (t == 150)
            {
                Debug.Log($"[Drive] backed {(car.At - s_Wall).magnitude:F1} m from the wall in 3 s, {car.Forward * 3.6f:F0} km/h, reverse {car.Reverse}");
                if (!car.Reverse || (car.At - s_Wall).magnitude < 5f)
                    throw new Exception("it does not back away");
            }
            if (t == 231)
            {
                Debug.Log($"[Drive] forward again at {car.Forward * 3.6f:F0} km/h, reverse {car.Reverse}");
                if (car.Reverse || car.Forward < 3f)
                    throw new Exception("it does not go forward again");
                car.Put(car.Round, 0f, 0f);
                // The hill it stands on now climbs the other way.
                (car.Yaw, car.Nose, car.Lean) = (car.Yaw + Mathf.PI, -car.Nose, -car.Lean);
            }
            if (t == 250)
            {
                Snap("wrong-way");
                if (!Get<TMPro.TMP_Text>("m_Far").text.StartsWith("Turn"))
                    throw new Exception("not told it faces the wrong way");
                EditorApplication.Exit(0);
            }
            return t < 40 ? new[] { Key.UpArrow } : t < 60 ? Array.Empty<Key>() : t < 110 ? new[] { Key.DownArrow } : t < 150 ? new[] { Key.DownArrow, Key.RightArrow } : new[] { Key.UpArrow, Key.LeftArrow };
        }

        static System.Collections.Generic.List<Key> Drive(CircuitCar car)
        {
            s_Eye ??= new CircuitPilot(Get<CircuitLine>("m_Line"), car.Wet) { Box = CircuitPits.BoxOf(0) };
            if (!s_Learnt)
                s_Eye.Learn(0.80f);
            s_Learnt = true;
            s_Eye.Held = Get<CircuitStage>("m_Stage").Pilots[0].Held;
            var (steer, gas, brake, drifting) = (car.Steer, car.Throttle, car.Brake, car.Drifting);
            s_Eye.Mind(car, Get<CircuitStage>("m_Stage").Cars, 1f / 30f);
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
            // The mirrors first, as each frame does.
            Get<CircuitStage>("m_Stage").Behind.Render();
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
