using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BombayBlues.Experiences
{
    // Night Circuit to drive: nine circuits, twenty drivers, tyres that wear, fuel that runs out, a car that breaks, and a
    // crew that puts it right. A first version to try on a PC (DeskBuild), with a controller or the keyboard; hands on the
    // wheel and the phone come later. Nothing drives for you, and everything you need to know is low in the view.
    // Here: how a race runs. CircuitGame.Menu: what you read.
    public sealed partial class CircuitGame : Demo, IDeskGame
    {
        enum Mode { Ready, Countdown, Racing, Paused, Broken, Towing, Done }

        const int k_Sprint = 3, k_Row = 10;     // a sprint's laps; you start eleventh
        const float k_Bold = 0.67f;             // every rival drives at this one setting
        static readonly string[] s_Names = { "You", "Kiran", "Zoya", "Mateo", "Ines", "Tomas", "Aiko", "Ravi", "Lena", "Otto", "Nadia", "Hugo", "Priya", "Sven", "Maya", "Luca", "Farah", "Owen", "Tara", "Emil", "Noor" };
        const string k_Weather = "bb.circuit.weather", k_Place = "bb.circuit.place", k_Long = "bb.circuit.long", k_Best = "bb.circuit.best.", k_Race = "bb.circuit.race.";

        [SerializeField] CircuitStage m_Stage;
        [SerializeField] CircuitVoice m_Voice;
        [SerializeField] Shader m_OverText, m_OverShape;     // the race row, drawn over the car

        readonly CircuitSound.Other[] m_Others = new CircuitSound.Other[7];
        CircuitTimes m_Times;
        CircuitReferee m_Referee;
        CircuitPits m_Pits;
        CircuitLine m_Line;
        CircuitHands m_Hands;
        CoreServices m_Core;
        Mode m_Mode;
        int m_Condition, m_Which, m_Loaded = -1;
        CircuitTyre m_Tyre;
        float m_Clock, m_Time, m_Count, m_SaidFor, m_Stuck, m_Shown;
        bool m_Outside, m_Record, m_Long, m_Eager, m_Limiter;

        CircuitPlace Circuit => CircuitPlace.All[m_Which];
        int Laps => m_Long ? Circuit.Laps : k_Sprint;
        // Best laps don't care how long the race was; best races do.
        string LapKey => $"{k_Best}{Circuit.Id}.{m_Condition}";
        string RaceKey => $"{k_Race}{Circuit.Id}.{m_Condition}.{Laps}";

        public bool Choosing => m_Mode is not (Mode.Racing or Mode.Countdown or Mode.Towing);
        bool IDeskGame.OwnKeys => true;
        bool IDeskGame.Drives => true;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Condition = Mathf.Clamp(PlayerPrefs.GetInt(k_Weather, 0), 0, 2);
            m_Which = Mathf.Clamp(PlayerPrefs.GetInt(k_Place, 0), 0, CircuitPlace.All.Length - 1);
            m_Long = PlayerPrefs.GetInt(k_Long, 1) == 1;
            m_Tyre = m_Condition == 2 ? CircuitTyre.Rain : CircuitTyre.Hard;
            m_Stage.World.gameObject.SetActive(false);
            m_Stage.Begin(core.Head, BBFade.ReduceMotion);
            m_Stage.Met = (a, b, goingA, goingB, hard) => m_Referee.Touch(a, b, m_Stage.Cars, goingA, goingB, hard);
            BuildMenu();
            BuildHud();
            Show(Mode.Ready);
        }

        public override void OnDemoExit(CoreServices core)
        {
            Shader.SetGlobalFloat("_BBEnvDim", 0f);
            m_Core = null;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && !Choosing && m_Mode != Mode.Towing)
                Show(Mode.Paused);
        }

        // ---- Circuits: each is a scene of its own, fetched behind the menu ----

        AsyncOperation m_Coming;
        CircuitTrack m_Track;
        Scene m_Scene;
        int m_Fetching;
        float m_Settled;

        static string SceneOf(CircuitPlace place) => "Circuit " + place.Id;

        void Fetch()
        {
            if (m_Coming == null)
            {
                // Paging through the list loads only the one you stay on.
                if (m_Loaded == m_Which || (m_Settled -= Time.unscaledDeltaTime) > 0f)
                    return;
                m_Fetching = m_Which;
                var name = SceneOf(Circuit);
#if UNITY_EDITOR
                m_Coming = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode($"Assets/_Project/Demos/NightCircuit/{name}.unity", new LoadSceneParameters(LoadSceneMode.Additive));
#else
                m_Coming = SceneManager.LoadSceneAsync(name, LoadSceneMode.Additive);
#endif
                return;
            }
            if (!m_Coming.isDone)
                return;
            m_Coming = null;
            var scene = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
            var track = scene.GetRootGameObjects()[0].GetComponent<CircuitTrack>();
            var (old, was) = (m_Track, m_Scene);
            (m_Track, m_Scene, m_Loaded) = (track, scene, m_Fetching);
            m_Stage.World.gameObject.SetActive(true);
            m_Line = CircuitPlace.All[m_Loaded].Line;
            m_Stage.Use(m_Line, track);
            if (old != null)
            {
                Destroy(old.gameObject);
                SceneManager.UnloadSceneAsync(was);
                Resources.UnloadUnusedAssets();
            }
            if (m_Loaded != m_Which)
                return;
            Line();
            Describe();
            if (m_Eager)
                Go();
        }

        void Turn(int by)
        {
            m_Which = (m_Which + by + CircuitPlace.All.Length) % CircuitPlace.All.Length;
            PlayerPrefs.SetInt(k_Place, m_Which);
            m_Settled = 0.35f;
            Describe();
        }

        // ---- A race ----

        // On the grid, in the boxes painted on the road.
        void Line()
        {
            if (m_Loaded != m_Which)
                return;
            float wet = m_Condition == 2 ? 1f : 0f;
            var places = new (float, float, float, float, bool)[m_Stage.Most];
            for (var i = 0; i < places.Length; i++)
            {
                var row = i == 0 ? k_Row : i <= k_Row ? i - 1 : i;
                var at = m_Line.Length - 8f * row - 4.2f;
                places[i] = (at, (row % 2 == 0 ? 3.1f : -3.1f) - m_Line.Line(at), 0f, i == 0 ? 1f : k_Bold + 0.004f * (i * 7 % 5 - 2), false);
            }
            m_Stage.Grid(m_Condition, places);
            // Enough to reach the stop in a race; all of it in a sprint.
            var need = Laps * m_Line.Length * CircuitPits.PerMetre * 1.1f + 1.5f;
            var fuel = Mathf.Min(CircuitCar.Tank, Laps < 5 ? need : need * 0.62f);
            for (var i = 0; i < places.Length; i++)
            {
                m_Stage.Cars[i].Fresh(i == 0 ? m_Tyre : wet > 0f ? CircuitTyre.Rain : i % 2 == 0 ? CircuitTyre.Hard : CircuitTyre.Soft, fuel);
                m_Stage.Pilots[i].Held = true;
                m_Stage.Pilots[i].Beside = i == 0 ? 0f : 0.25f * (i * 3 % 5 - 2);
            }
            m_Times = new CircuitTimes(m_Stage.Cars, m_Line.Length, Laps);
            m_Referee = new CircuitReferee(m_Line, m_Stage.Cars, wet) { Ruled = Rule };
            m_Pits = m_Stage.Pits = new CircuitPits(m_Line, m_Stage.Cars, m_Stage.Pilots, m_Times, Laps, wet) { Sped = Sped };
            (m_Time, m_Stuck, m_Record, m_Limiter, m_Told, m_Lost) = (0f, 0f, false, false, 0, 0);
            (m_Crash, m_Still) = (-1f, null);
            m_Halt = new CircuitHalt();
            Dim(0f);
            m_Hands = new CircuitHands();
        }

        void Show(Mode mode)
        {
            (m_Mode, m_Asked, m_Open) = (mode, null, 0f);
            m_Menu.gameObject.SetActive(Choosing);
            m_Hud.gameObject.SetActive(!Choosing);
            m_Stage.Wiped = Choosing;
            if (Choosing)
                Describe();
        }

        void Go()
        {
            if (m_Mode == Mode.Paused)
            {
                Show(m_Count > 0f ? Mode.Countdown : Mode.Racing);
                return;
            }
            if (m_Mode == Mode.Broken)
            {
                // A pinch still on the accelerator is no answer.
                if (m_Open < 0.7f)
                    return;
                (m_Tow, m_Crash) = (0f, -1f);
                Show(Mode.Towing);
                Say("Towed to the pits", 9f);
                return;
            }
            if (!Choosing)
                return;
            // Not here yet: it starts when it is.
            m_Eager = m_Loaded != m_Which;
            if (m_Eager)
            {
                Describe();
                return;
            }
            Launch();
        }

        void Launch()
        {
            Line();
            m_Count = 3.4f;
            Show(Mode.Countdown);
        }

        // Whatever gives up a race you are still in asks once more: a slip must not cost it.
        System.Action m_Asked;
        float m_Open;           // how long this menu has been up (s), or since it last asked

        bool Sure(System.Action what)
        {
            if (m_Asked == what)
                return true;
            (m_Asked, m_Open) = (what, 0f);
            Describe();
            return false;
        }

        void Again()
        {
            if (m_Mode is Mode.Paused or Mode.Broken && Sure(Again))
                Launch();
        }

        // Out of the race, by your own choice: the results, with everybody else still racing.
        void Retire()
        {
            if (m_Mode is not (Mode.Paused or Mode.Broken) || !Sure(Retire))
                return;
            m_Stage.Cars[0].Retire();
            m_Times.Out[0] = true;
            Finish();
        }

        void End()
        {
            if (m_Mode is Mode.Paused or Mode.Broken && !Sure(End))
                return;
            if (m_Mode == Mode.Ready)
            {
                m_Core.Demos.ExitToLobby();
                return;
            }
            m_Tyre = m_Condition == 2 ? CircuitTyre.Rain : m_Tyre;
            Line();
            m_Count = 0f;
            Show(Mode.Ready);
        }

        void NextWeather()
        {
            m_Condition = (m_Condition + 1) % 3;
            PlayerPrefs.SetInt(k_Weather, m_Condition);
            // What anybody would fit; you may still choose otherwise.
            m_Tyre = m_Condition == 2 ? CircuitTyre.Rain : m_Tyre == CircuitTyre.Rain ? CircuitTyre.Hard : m_Tyre;
            Line();
            Describe();
        }

        void NextLength()
        {
            m_Long = !m_Long;
            PlayerPrefs.SetInt(k_Long, m_Long ? 1 : 0);
            Line();
            Describe();
        }

        void NextTyre()
        {
            m_Tyre = (CircuitTyre)(((int)m_Tyre + 1) % 3);
            Line();
            Describe();
        }

        int Place() => m_Times.Place(0, m_Time, m_Referee.Penalty);

        void Rule(int who, CircuitReferee.Why why, int other)
        {
            if (why != CircuitReferee.Why.Knock)
                m_Times.Void[who] = true;
            if (who != 0 || m_Mode != Mode.Racing)
                return;
            if (why == CircuitReferee.Why.CutWarning)
                Say("Corner cut: warning, lap won't count", 3f, s_Warn);
            else
                Say(why == CircuitReferee.Why.Cut ? "+5 s   Corner cut" : $"+5 s   Knocked {s_Names[other]} off", 3f, s_Bad);
        }

        // Too fast behind the wall.
        void Sped(int who)
        {
            m_Referee.Penalty[who] += CircuitReferee.Cost;
            if (who == 0 && m_Mode == Mode.Racing)
                Say("+5 s   Too fast in the pits", 3f, s_Bad);
        }

        void Update()
        {
            if (m_Core == null)
                return;
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            var system = GazePointer.SystemInputActive;
            if (m_Mode is Mode.Ready)
                Fetch();
            if (Choosing && (m_Open += Time.deltaTime) > 4f && m_Asked != null)
            {
                m_Asked = null;
                Describe();
            }
            if (!system)
                Buttons();
            // Leaving the game, or nothing to drive on yet.
            if (m_Core == null || m_Stage.Cars.Length == 0)
                return;
            if (m_Mode == Mode.Towing && !system)
                Tow(dt);
            else if (m_Mode is not (Mode.Paused or Mode.Broken) && !system)
            {
                Watch(dt);
                // A crash is watched at a quarter of the speed, by everyone.
                var slow = m_Crash >= 0f && m_Slowly ? dt * 0.25f : dt;
                m_Clock += slow;
                if (m_Mode == Mode.Countdown)
                    Counting(dt);
                if (m_Mode is Mode.Racing or Mode.Done)
                    m_Time += slow;
                m_Stage.Step(slow, m_Mode == Mode.Done && m_Still == null ? null : Drive);
                if (m_Mode is Mode.Racing or Mode.Done)
                    Follow(slow);
            }
            Listen(system);
            if ((m_SaidFor -= dt) <= 0f)
                (m_Said.text, m_Said.color) = Standing();
            Status();
        }

        // After the head has moved, so the circuit is drawn round where it is now.
        void LateUpdate()
        {
            if (m_Core == null || m_Stage.Cars.Length == 0)
                return;
            var head = Matrix4x4.Translate(m_Core.Head.position);
            if (m_Still is { } still)
            {
                m_Stage.Show(m_Clock, head, true, still);
                return;
            }
            var from = m_Outside ? Matrix4x4.TRS(new Vector3(0f, 2.1f, -9.6f), Quaternion.Euler(2f, 0f, 0f), Vector3.one)
                : BBFade.ReduceMotion ? Matrix4x4.Translate(CircuitStage.Seat)
                : Matrix4x4.TRS(CircuitStage.Seat + m_Stage.Head.Off, Quaternion.Euler(0f, 0f, m_Stage.Head.Tip * Mathf.Rad2Deg), Vector3.one);
            m_Stage.Show(m_Clock, head * from.inverse, m_Outside);
        }

        void Counting(float dt)
        {
            var before = Mathf.CeilToInt(m_Count);
            m_Count -= dt;
            var now = Mathf.CeilToInt(m_Count);
            if (now != before && now is > 0 and <= 3)
                Say(now.ToString(), 0.9f);
            if (m_Count > 0f)
                return;
            foreach (var pilot in m_Stage.Pilots)
                pilot.Held = false;
            Say("Go", 0.9f);
            Show(Mode.Racing);
        }

        void Follow(float dt)
        {
            var lapped = m_Times.Follow(m_Stage.Cars, m_Time);
            m_Pits.Move(dt);
            m_Referee.Watch(m_Stage.Cars, m_Line.Length, dt);
            if (m_Mode == Mode.Done)
            {
                // The others are still coming home.
                if ((m_Shown -= dt) <= 0f)
                {
                    m_Shown = 0.5f;
                    Describe();
                }
                return;
            }
            var you = m_Stage.Cars[0];
            m_Stuck = you.Speed < 3f && m_Time > 4f && !you.Out && m_Pits.Stops[0].Now == CircuitPits.Step.Away ? m_Stuck + dt : 0f;
            // Hit hard, or a wheel torn off: seen from outside.
            var lost = you.Lost & 0xF0 & ~m_Lost;
            m_Lost = you.Lost;
            if (m_Crash < 0f && (you.Hit > 12f || lost != 0))
                Crash(true);
            // It can't be raced any more: stopped for you, seen from outside, and then you are asked. The last metres to the flag
            // may be rolled.
            var why = m_Halt.Why;
            var left = Laps * m_Line.Length - m_Times.Gone[0];
            if (m_Halt.Follow(you, dt, m_Pits.Yours || left is > 0f and < 400f && you.Speed > 15f) && m_Crash < 0f)
                Crash(false);
            if (m_Halt.Why == CircuitEnd.None)
                Warn(you);
            else if (m_Halt.Why != why)
                Say(CircuitHalt.Say(you, m_Halt.Why, s_Corners) + ": stopping", CircuitHalt.Most + 1f, s_Bad);
            if (!lapped)
                return;
            float lap = m_Times.LastLap, best = PlayerPrefs.GetFloat(LapKey, 0f), own = m_Times.BestLap[0];
            var mark = m_Times.LastMark;
            if (own > 0f && (best == 0f || own < best))
            {
                PlayerPrefs.SetFloat(LapKey, own);
                m_Record = true;
            }
            if (m_Times.Home[0] > 0f)
            {
                float total = m_Times.Home[0] + m_Referee.Penalty[0], race = PlayerPrefs.GetFloat(RaceKey, 0f);
                if (race == 0f || total < race)
                {
                    PlayerPrefs.SetFloat(RaceKey, total);
                    m_Record = true;
                }
                Finish();
                return;
            }
            var word = mark == CircuitTimes.Mark.Fastest ? "   Fastest lap" : mark == CircuitTimes.Mark.Best ? "   Your best" : "";
            Say(Clock(lap) + word + (m_Times.Lap[0] == Laps - 1 ? "   Final lap" : ""), 3f, mark == CircuitTimes.Mark.Fastest ? s_Fastest : mark == CircuitTimes.Mark.Best ? s_Better : null);
        }

        void Finish()
        {
            PlayerPrefs.Save();
            m_Stage.Cars[0].Limiter = m_Limiter = false;
            Show(Mode.Done);
        }

        // ---- A crash: your eyes leave the car in the dark, before it spins, and watch from beside the road, not moving ----

        const float k_Out = 0.16f, k_Seen = 3.9f, k_Back = 4.1f, k_Whole = 4.35f;
        CircuitHalt m_Halt;
        float m_Crash = -1f, m_Tow;        // seconds since the crash, and since the tow began (as you live them)
        bool m_Slowly;                     // a crash; else a car that has given up, seen for a moment only
        int m_Lost;
        Matrix4x4? m_Still;

        static void Dim(float dark) => Shader.SetGlobalFloat("_BBEnvDim", dark);

        void Crash(bool slowly) => (m_Crash, m_Slowly) = (0f, slowly);

        // Near where the car will have slid to, on the open side of it, level and at head height; it comes towards you and stops.
        Matrix4x4 Beside()
        {
            var car = m_Stage.Cars[0];
            // One that has only lost a wheel slides on further than one that has hit a wall.
            var (round, across) = m_Line.Locate(car.At + car.Going * (car.Unfit == CircuitEnd.None || car.Speed < 25f ? 0.6f : 0.85f), car.Round);
            across = Mathf.Clamp(across, 2f - m_Line.Wall(round, -1), m_Line.Wall(round, 1) - 2f);
            var side = across > 0f ? -1f : 1f;
            // Never beyond the wall.
            var beside = Mathf.Clamp(across + side * 6.5f, 1.2f - m_Line.Wall(round + 4f, -1), m_Line.Wall(round + 4f, 1) - 1.2f);
            var eye = m_Line.Point(round + 4f, beside, 1.75f);
            var way = Vector3.Lerp(car.At, m_Line.Point(round, across), 0.7f) - eye;
            way.y = 0f;
            return Matrix4x4.TRS(eye, Quaternion.LookRotation(way), Vector3.one);
        }

        void Watch(float dt)
        {
            if (m_Crash < 0f)
                return;
            var before = m_Crash;
            m_Crash += dt;
            if (before < k_Out && m_Crash >= k_Out)
            {
                m_Still = Beside();
                m_Hud.gameObject.SetActive(false);
            }
            var car = m_Stage.Cars[0];
            // It ends here: the menu comes up in front of the wreck, and nothing goes dark again.
            if (car.Unfit != CircuitEnd.None && !m_Pits.Yours && m_Crash > (m_Slowly ? k_Seen - 0.2f : 1.5f))
            {
                m_Crash = -1f;
                Dim(0f);
                Show(Mode.Broken);
                return;
            }
            if (before < k_Back && m_Crash >= k_Back)
            {
                m_Still = null;
                m_Hud.gameObject.SetActive(!Choosing);
            }
            Dim(m_Crash < k_Out ? m_Crash / k_Out : m_Crash < 2f ? Mathf.InverseLerp(k_Out + 0.25f, k_Out, m_Crash) : m_Crash < k_Back ? Mathf.InverseLerp(k_Seen, k_Back, m_Crash) : Mathf.InverseLerp(k_Whole, k_Back, m_Crash));
            if (m_Crash >= k_Whole)
            {
                m_Crash = -1f;
                Dim(0f);
            }
        }

        // The tow, in the dark: the others race on, as many seconds as it takes, run through as fast as the phone or PC can
        // without stopping your head. You open your eyes in your box with the crew at work.
        void Tow(float dt)
        {
            var before = m_Tow;
            m_Tow += dt;
            if (m_Tow < k_Out)
            {
                Dim(m_Tow / k_Out);
                return;
            }
            Dim(1f);
            if (before < k_Out)
            {
                m_Still = null;
                m_Pits.Tow(0);
                m_Referee.Carried(0, m_Stage.Cars[0].Round);
                (m_Hands, m_Stuck, m_Lost) = (new CircuitHands(), 0f, 0);
            }
            const float step = 1f / 45f;
            var spent = Time.realtimeSinceStartup;
            while (m_Pits.Stops[0].Time < 0f && Time.realtimeSinceStartup - spent < 0.010f)
            {
                m_Clock += step;
                m_Time += step;
                m_Stage.Step(step, Drive);
                m_Times.Follow(m_Stage.Cars, m_Time);
                m_Pits.Move(step);
                m_Referee.Watch(m_Stage.Cars, m_Line.Length, step);
            }
            if (m_Pits.Stops[0].Time < 0f)
                return;
            m_Lost = m_Stage.Cars[0].Lost;
            // Out of the dark, as after a crash.
            m_Crash = k_Back;
            m_Slowly = false;
            Show(Mode.Racing);
            Say("In your box", 1.2f);
        }

        void Listen(bool system)
        {
            var you = m_Stage.Cars[0];
            // The seven nearest are all you can tell apart.
            for (var i = 0; i < m_Others.Length; i++)
                m_Others[i] = new CircuitSound.Other { Near = 999f };
            for (var i = 1; i < m_Stage.Cars.Length; i++)
            {
                var other = m_Stage.Cars[i];
                var gap = other.At - you.At;
                gap.y = 0f;
                var far = Mathf.Max(1f, gap.magnitude);
                if (other.Gone || !other.Runs || far >= m_Others[^1].Near)
                    continue;
                var one = new CircuitSound.Other { Revs = other.Revs, Near = far, Side = Vector3.Dot(gap, you.Right) / far, Closing = -Vector3.Dot(other.Going - you.Going, gap) / far };
                var at = m_Others.Length - 1;
                for (; at > 0 && m_Others[at - 1].Near > far; at--)
                    m_Others[at] = m_Others[at - 1];
                m_Others[at] = one;
            }
            ref var stop = ref m_Pits.Stops[0];
            // Off with the old, on with the new.
            var gun = stop.Now == CircuitPits.Step.Work && stop.Wheels is > 0.05f and < 0.26f or > 0.72f and < 0.96f ? 1f : 0f;
            m_Voice.Hear(you, m_Condition == 2 ? 1f : 0f, m_Others, m_Mode is Mode.Paused or Mode.Broken || system ? 0f : m_Mode is Mode.Ready or Mode.Done or Mode.Towing ? 0.25f : 0.8f, gun);
            you.Hit = 0f;
        }

        void Buttons()
        {
            var pad = Gamepad.current;
            var keys = Application.isMobilePlatform ? null : Keyboard.current;
            bool Either(bool? a, bool? b) => a == true || b == true;
            var pause = Either(pad?.startButton.wasPressedThisFrame, keys?.escapeKey.wasPressedThisFrame);
            if (m_Mode == Mode.Towing)
                return;
            if (!Choosing)
            {
                if (pause || pad?.buttonEast.wasPressedThisFrame == true)
                    Show(Mode.Paused);
                else if (m_Mode == Mode.Racing && m_Crash < 0f && Either(pad?.buttonNorth.wasPressedThisFrame, keys?.rKey.wasPressedThisFrame))
                    Back();
                else if (Either(pad?.dpad.down.wasPressedThisFrame, keys?.lKey.wasPressedThisFrame))
                    Say((m_Limiter = !m_Limiter) ? "Pit limiter on" : "Pit limiter off", 1.2f);
                else if (Either(pad?.dpad.up.wasPressedThisFrame, keys?.tKey.wasPressedThisFrame))
                {
                    m_Pits.Next = (CircuitTyre)(((int)m_Pits.Next + 1) % 3);
                    Say($"Next stop: {s_Tyres[(int)m_Pits.Next]} tyres", 1.6f);
                }
                // From outside is for trying it on a flat screen only: in a headset it would drag your eyes about.
                else if (!Application.isMobilePlatform && Either(pad?.rightShoulder.wasPressedThisFrame, keys?.cKey.wasPressedThisFrame))
                    m_Outside = !m_Outside;
                return;
            }
            if (pause)
            {
                if (m_Mode != Mode.Broken)
                    Go();
                return;
            }
            // The menu without pointing at it. The panel comes up by itself, so a key still going for the race must not choose.
            if (m_Mode == Mode.Broken && m_Asked == null && m_Open < 0.7f)
                return;
            if (m_Mode is Mode.Paused or Mode.Broken)
            {
                if (Either(pad?.buttonWest.wasPressedThisFrame, keys?.tKey.wasPressedThisFrame))
                {
                    Retire();
                    return;
                }
                if (Either(pad?.buttonNorth.wasPressedThisFrame, keys?.rKey.wasPressedThisFrame))
                {
                    Again();
                    return;
                }
            }
            var press = Either(pad?.buttonSouth.wasPressedThisFrame, keys?.enterKey.wasPressedThisFrame);
            if (press && !GazePointer.IsInteractive(m_Core.Gaze.Target))
                Go();
            else if (m_Mode != Mode.Ready)
                return;
            else if (Either(pad?.dpad.right.wasPressedThisFrame, keys?.rightArrowKey.wasPressedThisFrame))
                Turn(1);
            else if (Either(pad?.dpad.left.wasPressedThisFrame, keys?.leftArrowKey.wasPressedThisFrame))
                Turn(-1);
            else if (pad?.leftShoulder.wasPressedThisFrame == true)
                NextWeather();
            else if (pad?.rightShoulder.wasPressedThisFrame == true)
                NextLength();
            else if (pad?.buttonWest.wasPressedThisFrame == true)
                NextTyre();
        }

        // Back on the road where you left it, rolling. What is broken stays broken.
        void Back()
        {
            var you = m_Stage.Cars[0];
            if (m_Halt.Why != CircuitEnd.None || m_Pits.Yours)
                return;
            you.Put(you.Round, Mathf.Clamp(you.Across, -3f, 3f), 14f);
            m_Stuck = 0f;
            m_Hands = new CircuitHands();
        }

        void Drive(CircuitCar car, CircuitPilot pilot)
        {
            float turn = 0f, gas = 0f, brake = 0f;
            var slide = false;
            car.Limiter = m_Limiter;
            // While you watch from outside, or are towed, nobody drives: the brakes are on.
            if (m_Crash >= 0f && m_Still != null || m_Mode is Mode.Done or Mode.Towing)
            {
                m_Hands.Take(car, true, 0f, 0f, 1f, false, Mathf.Min(Time.deltaTime, 0.05f));
                return;
            }
            if (Gamepad.current is { } pad)
            {
                // Gentle in the middle, all of it at the edge.
                var x = pad.leftStick.x.ReadValue();
                turn = x * Mathf.Lerp(0.45f, 1f, Mathf.Abs(x));
                (gas, brake, slide) = (pad.rightTrigger.ReadValue(), pad.leftTrigger.ReadValue(), pad.buttonWest.isPressed);
            }
            if (!Application.isMobilePlatform && Keyboard.current is { } keys)
            {
                turn = Mathf.Clamp(turn + (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1f : 0f), -1f, 1f);
                gas = Mathf.Max(gas, keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1f : 0f);
                brake = Mathf.Max(brake, keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1f : 0f);
                slide |= keys.spaceKey.isPressed;
            }
            // Beyond driving: you only steer.
            if (m_Halt.Why != CircuitEnd.None)
                (gas, brake, slide) = (0f, 1f, false);
            m_Hands.Take(car, pilot.Held, turn, gas, brake, slide, Mathf.Min(Time.deltaTime, 0.05f));
        }
    }
}
