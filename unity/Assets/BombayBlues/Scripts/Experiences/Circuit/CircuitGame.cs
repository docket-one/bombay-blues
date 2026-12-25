using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BombayBlues.Experiences
{
    // Night Circuit to drive: three laps against three drivers, by day, at night or in rain. A first version to try on a
    // PC (DeskBuild), with a controller or the keyboard; hands on the wheel and the phone come later. Nothing drives for
    // you, everything you need to know is low in the view, and brute force costs time and the car.
    public sealed class CircuitGame : Demo, IDeskGame
    {
        enum Mode { Ready, Countdown, Racing, Paused, Done }

        public const int Laps = 3;
        static readonly string[] s_Weather = { "Day", "Night", "Rain" }, s_Levels = { "Rookie", "Pro", "Ace" }, s_Names = { "You", "Teal", "Blue", "Amber" };
        static readonly Color s_Fastest = new(0.76f, 0.55f, 1f), s_Better = new(0.40f, 0.87f, 0.52f), s_Bad = new(1f, 0.42f, 0.36f), s_Warn = new(1f, 0.72f, 0.30f);
        static readonly float[] s_Bold = { 0.76f, 0.87f, 0.98f };
        const string k_Weather = "bb.circuit.weather", k_Level = "bb.circuit.level", k_Best = "bb.circuit.best.", k_Race = "bb.circuit.race.";

        [SerializeField] CircuitStage m_Stage;
        [SerializeField] CircuitVoice m_Voice;

        readonly CircuitSound.Other[] m_Others = new CircuitSound.Other[3];
        CircuitTimes m_Times;
        CircuitReferee m_Referee;
        CircuitLine m_Line;
        CircuitHands m_Hands;
        CoreServices m_Core;
        Mode m_Mode;
        int m_Condition, m_Level;
        float m_Clock, m_Time, m_Count, m_SaidFor, m_Stuck, m_Shown;
        bool m_Outside, m_Record;
        RectTransform m_Menu, m_Hud;
        TMP_Text m_Title, m_Detail, m_Hint, m_Place, m_LapText, m_TimeText, m_Gap, m_Car, m_Said;
        GameObject m_Results;
        readonly TMP_Text[,] m_Rows = new TMP_Text[4, 5];
        BBButton m_Go, m_End, m_WeatherButton, m_LevelButton;

        public bool Choosing => m_Mode is not (Mode.Racing or Mode.Countdown);
        bool IDeskGame.OwnKeys => true;
        bool IDeskGame.Drives => true;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Line = CircuitLine.RoyalPark();
            m_Condition = Mathf.Clamp(PlayerPrefs.GetInt(k_Weather, 0), 0, 2);
            m_Level = Mathf.Clamp(PlayerPrefs.GetInt(k_Level, 0), 0, 2);
            m_Stage.Begin(m_Line, core.Head, BBFade.ReduceMotion);
            m_Stage.Met = (a, b, goingA, goingB, hard) => m_Referee.Touch(a, b, m_Stage.Cars, goingA, goingB, hard);
            BuildMenu();
            BuildHud();
            Line();
            Show(Mode.Ready);
        }

        public override void OnDemoExit(CoreServices core) => m_Core = null;

        void OnApplicationPause(bool paused)
        {
            if (paused && !Choosing)
                Show(Mode.Paused);
        }

        // On the grid, in the boxes painted on the road: you start last.
        void Line()
        {
            (float, float, float, float, bool) Box(int row, float bold) =>
                (m_Line.Length - 8f * row - 4.2f, (row % 2 == 0 ? 3.1f : -3.1f) - m_Line.Line(m_Line.Length - 8f * row - 4.2f), 0f, bold, false);
            var bold = s_Bold[m_Level];
            m_Stage.Grid(m_Condition, Box(3, 1f), Box(0, bold), Box(1, bold - 0.02f), Box(2, bold - 0.04f));
            foreach (var pilot in m_Stage.Pilots)
                pilot.Held = true;
            m_Times = new CircuitTimes(m_Stage.Cars, m_Line.Length, Laps);
            m_Referee = new CircuitReferee(m_Line, m_Stage.Cars, m_Condition == 2 ? 1f : 0f) { Ruled = Rule };
            (m_Time, m_Stuck, m_Record) = (0f, 0f, false);
            m_Hands = new CircuitHands();
        }

        void Show(Mode mode)
        {
            m_Mode = mode;
            m_Menu.gameObject.SetActive(Choosing);
            m_Hud.gameObject.SetActive(!Choosing);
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
            if (!Choosing)
                return;
            Line();
            m_Count = 3.4f;
            Show(Mode.Countdown);
        }

        void End()
        {
            if (m_Mode == Mode.Ready)
            {
                m_Core.Demos.ExitToLobby();
                return;
            }
            Line();
            m_Count = 0f;
            Show(Mode.Ready);
        }

        void Next(ref int what, int many, string key)
        {
            what = (what + 1) % many;
            PlayerPrefs.SetInt(key, what);
            Line();
            Describe();
        }

        void BuildMenu()
        {
            const float distance = 2.1f;
            m_Menu = BB.Canvas("Night Circuit menu", transform, new Vector2(640f, 380f), distance, new Color(0.07f, 0.08f, 0.10f, 0.93f));
            m_Menu.gameObject.AddComponent<GazeCanvas>();
            m_Menu.localPosition = new Vector3(0f, 0.30f, distance);
            m_Title = BB.Text("Title", m_Menu, "", BBTheme.Type.Title1, new Vector2(0f, 150f), new Vector2(590f, 44f), BBTheme.OnSurface);
            m_Detail = BB.Text("Detail", m_Menu, "", BBTheme.Type.Body, new Vector2(0f, 100f), new Vector2(590f, 60f), BBTheme.OnSurfaceVariant);
            m_Go = BB.Button("Go", m_Menu, "Race", BBButton.Variant.Filled, new Vector2(-151.5f, 36f), Go, width: 287f);
            m_End = BB.Button("End", m_Menu, "Leave", BBButton.Variant.Outlined, new Vector2(151.5f, 36f), End, width: 287f);
            m_WeatherButton = BB.Button("Weather", m_Menu, "", BBButton.Variant.Outlined, new Vector2(-151.5f, -32f), () => Next(ref m_Condition, 3, k_Weather), width: 287f);
            m_LevelButton = BB.Button("Rivals", m_Menu, "", BBButton.Variant.Outlined, new Vector2(151.5f, -32f), () => Next(ref m_Level, 3, k_Level), width: 287f);
            m_Hint = BB.Text("Controls", m_Menu, "", BBTheme.Type.Callout, new Vector2(0f, -122f), new Vector2(600f, 110f), BBTheme.OnSurfaceVariant);
            // After the flag: place, who, time, best lap, penalties.
            var results = BB.Group("Results", m_Menu, new Vector2(0f, -86f), new Vector2(590f, 170f));
            m_Results = results.gameObject;
            for (var row = 0; row < 4; row++)
                for (var column = 0; column < 5; column++)
                {
                    var (x, wide) = column switch { 0 => (-265f, 50f), 1 => (-180f, 110f), 2 => (-55f, 120f), 3 => (100f, 170f), _ => (240f, 100f) };
                    m_Rows[row, column] = BB.Text("Cell", results, "", BBTheme.Type.Body, new Vector2(x, 60f - 38f * row), new Vector2(wide, 30f), BBTheme.OnSurface, column < 2 ? TextAlignmentOptions.Left : TextAlignmentOptions.Right);
                }
        }

        // Everything you need while racing in one slim row, low in the view, over the car's nose and never over the road.
        // It keeps still while the car shakes.
        void BuildHud()
        {
            const float distance = 0.62f;
            m_Hud = BB.Canvas("Race display", transform, new Vector2(640f, 120f), distance);
            m_Hud.localPosition = Quaternion.Euler(15.2f, 0f, 0f) * new Vector3(0f, 0f, distance);
            m_Hud.localRotation = Quaternion.Euler(15.2f, 0f, 0f);
            BB.Surface("Back", m_Hud, Vector2.zero, new Vector2(480f, 32f), new Color(0.02f, 0.03f, 0.06f, 0.72f), 16f);
            TMP_Text Cell(string name, float x, float wide) => BB.Text(name, m_Hud, "", BBTheme.Type.Headline, new Vector2(x, 0f), new Vector2(wide, 28f), BBTheme.OnSurface);
            m_Place = Cell("Place", -208f, 50f);
            m_LapText = Cell("Lap", -140f, 80f);
            m_TimeText = Cell("Time", -38f, 124f);
            m_Gap = Cell("Gap", 82f, 110f);
            m_Car = Cell("Car", 184f, 90f);
            m_Said = BB.Text("Call", m_Hud, "", BBTheme.Type.Title1, new Vector2(0f, 42f), new Vector2(640f, 40f), BBTheme.OnSurface);
        }

        static string Clock(float seconds) => $"{(int)seconds / 60}:{seconds % 60f:00.00}";

        static string Ordinal(int place) => place switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => place + "th" };

        int Place() => m_Times.Place(0, m_Time, m_Referee.Penalty);

        void Describe()
        {
            float best = PlayerPrefs.GetFloat(k_Best + m_Condition, 0f), race = PlayerPrefs.GetFloat(k_Race + m_Condition, 0f);
            var done = m_Mode == Mode.Done;
            m_Title.text = m_Mode switch { Mode.Paused => "Paused", Mode.Done => Place() == 1 ? "You won" : $"Finished {Ordinal(Place())}", _ => "Night Circuit: Royal Park" };
            m_Detail.text = done ? $"Your best lap {(m_Times.BestLap[0] > 0f ? Clock(m_Times.BestLap[0]) : "didn't count")}{(m_Record ? "   New record" : "")}"
                : $"{Laps} laps, 3 rivals\n{(best > 0f ? "Best lap " + Clock(best) : "No lap time set yet")}{(race > 0f ? "   Best race " + Clock(race) : "")}";
            m_Go.Text = m_Mode == Mode.Paused ? "Resume" : done ? "Race again" : "Race";
            m_End.Text = m_Mode == Mode.Paused ? "End race" : done ? "Change race" : "Leave";
            m_WeatherButton.Text = s_Weather[m_Condition];
            m_LevelButton.Text = "Rivals: " + s_Levels[m_Level];
            // The weather and the others can't change halfway round.
            m_WeatherButton.gameObject.SetActive(m_Mode == Mode.Ready);
            m_LevelButton.gameObject.SetActive(m_Mode == Mode.Ready);
            m_Hint.gameObject.SetActive(!done);
            m_Results.SetActive(done);
            if (done)
                Results();
            m_Hint.text = (Gamepad.current != null
                ? "Right trigger: accelerate    Left trigger: brake    Left stick: steer\nX: drift    Y: back on the road    Start: pause    R1: outside view"
                : "W: accelerate    S: brake    A and D: steer    Space: drift\nR: back on the road    Esc: pause    C: outside view    Mouse: look round")
                + "\nCut a corner or knock somebody off: 5 seconds. Every hit slows your car.";
        }

        // In the order they finish; those still out show no time yet.
        void Results()
        {
            var penalty = m_Referee.Penalty;
            for (var i = 0; i < 4; i++)
            {
                var row = m_Times.Place(i, m_Time, penalty) - 1;
                // Two level to the last digit would share a row.
                for (var j = 0; j < i; j++)
                    row += m_Times.Place(j, m_Time, penalty) - 1 == row ? 1 : 0;
                float home = m_Times.Home[i], best = m_Times.BestLap[i];
                var fastest = m_Times.FastestBy == i;
                var cells = new[] { (row + 1).ToString(), s_Names[i], home > 0f ? Clock(home + penalty[i]) : "racing", best > 0f ? (fastest ? "Fastest " : "") + Clock(best) : "", penalty[i] > 0f ? $"+{penalty[i]:0} s" : "" };
                for (var column = 0; column < 5; column++)
                {
                    m_Rows[row, column].text = cells[column];
                    m_Rows[row, column].color = column == 3 && fastest ? s_Fastest : column == 4 ? s_Bad : i == 0 ? BBTheme.OnSurface : BBTheme.OnSurfaceVariant;
                }
            }
        }

        void Say(string text, float seconds = 1.2f, Color? color = null) => (m_Said.text, m_SaidFor, m_Said.color) = (text, seconds, color ?? BBTheme.OnSurface);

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

        void Update()
        {
            if (m_Core == null)
                return;
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            var system = GazePointer.SystemInputActive;
            if (!system)
                Buttons();
            if (m_Core == null)
                return;
            if (m_Mode != Mode.Paused && !system)
            {
                m_Clock += dt;
                if (m_Mode == Mode.Countdown)
                    Counting(dt);
                if (m_Mode is Mode.Racing or Mode.Done)
                    m_Time += dt;
                m_Stage.Step(dt, m_Mode == Mode.Done ? null : Drive);
                if (m_Mode is Mode.Racing or Mode.Done)
                    Follow(dt);
            }
            Listen(system);
            if ((m_SaidFor -= dt) <= 0f)
                (m_Said.text, m_Said.color) = (m_Stuck > 2.5f ? Gamepad.current != null ? "Press Y to go back on the road" : "Press R to go back on the road" : "", BBTheme.OnSurface);
            Status();
        }

        void Status()
        {
            var you = m_Stage.Cars[0];
            int place = Place(), lap = Mathf.Min(m_Times.Lap[0] + 1, Laps), whole = Mathf.CeilToInt(you.Health * 100f);
            float ahead = m_Times.Ahead(0, you.Speed), penalty = m_Referee.Penalty[0];
            var marks = m_Times.Marks;
            (m_Stage.Race, m_Stage.Parts) = (new Vector4(place, lap, ahead, Laps), new Vector4((int)marks[0], (int)marks[1], (int)marks[2], 0f));
            // Ten times a second is as fast as anybody reads.
            if (Choosing || (m_Shown -= Time.deltaTime) > 0f)
                return;
            m_Shown = 0.1f;
            m_Place.text = Ordinal(place);
            m_LapText.text = $"Lap {lap}/{Laps}";
            m_TimeText.text = Clock(m_Times.LapTime(m_Time)) + (penalty > 0f ? $"  <color=#FF6B5C>+{penalty:0}</color>" : "");
            m_Gap.text = ahead < 0f ? "Leading" : $"Gap {Mathf.Min(ahead, 99.9f):0.0} s";
            m_Car.text = m_Outside ? $"{you.Speed * 3.6f:0} km/h" : $"Car {whole}%";
            m_Car.color = m_Outside || whole > 60 ? BBTheme.OnSurface : whole > 35 ? s_Warn : s_Bad;
        }

        // After the head has moved, so the circuit is drawn round where it is now.
        void LateUpdate()
        {
            if (m_Core == null)
                return;
            var from = m_Outside ? Matrix4x4.TRS(new Vector3(0f, 2.1f, -9.6f), Quaternion.Euler(2f, 0f, 0f), Vector3.one)
                : BBFade.ReduceMotion ? Matrix4x4.Translate(CircuitStage.Seat)
                : Matrix4x4.TRS(CircuitStage.Seat + m_Stage.Head.Off, Quaternion.Euler(0f, 0f, m_Stage.Head.Tip * Mathf.Rad2Deg), Vector3.one);
            m_Stage.Show(m_Clock, Matrix4x4.Translate(m_Core.Head.position) * from.inverse, m_Outside);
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
            m_Stuck = you.Speed < 3f && m_Time > 4f ? m_Stuck + dt : 0f;
            if (!lapped)
                return;
            float lap = m_Times.LastLap, best = PlayerPrefs.GetFloat(k_Best + m_Condition, 0f), own = m_Times.BestLap[0];
            var mark = m_Times.LastMark;
            if (own > 0f && (best == 0f || own < best))
            {
                PlayerPrefs.SetFloat(k_Best + m_Condition, own);
                m_Record = true;
            }
            if (m_Times.Home[0] > 0f)
            {
                float total = m_Times.Home[0] + m_Referee.Penalty[0], race = PlayerPrefs.GetFloat(k_Race + m_Condition, 0f);
                if (race == 0f || total < race)
                {
                    PlayerPrefs.SetFloat(k_Race + m_Condition, total);
                    m_Record = true;
                }
                PlayerPrefs.Save();
                Show(Mode.Done);
                return;
            }
            var word = mark == CircuitTimes.Mark.Fastest ? "   Fastest lap" : mark == CircuitTimes.Mark.Best ? "   Your best" : "";
            Say(Clock(lap) + word + (m_Times.Lap[0] == Laps - 1 ? "   Final lap" : ""), 3f, mark == CircuitTimes.Mark.Fastest ? s_Fastest : mark == CircuitTimes.Mark.Best ? s_Better : null);
        }

        void Listen(bool system)
        {
            var you = m_Stage.Cars[0];
            for (var i = 0; i < 3; i++)
            {
                var other = m_Stage.Cars[i + 1];
                var gap = other.At - you.At;
                gap.y = 0f;
                var far = Mathf.Max(1f, gap.magnitude);
                m_Others[i] = new CircuitSound.Other { Revs = other.Revs, Near = far, Side = Vector3.Dot(gap, you.Right) / far, Closing = -Vector3.Dot(other.Going - you.Going, gap) / far };
            }
            m_Voice.Hear(you, m_Condition == 2 ? 1f : 0f, m_Others, m_Mode == Mode.Paused || system ? 0f : m_Mode is Mode.Ready or Mode.Done ? 0.25f : 0.8f);
            you.Hit = 0f;
        }

        void Buttons()
        {
            var pad = Gamepad.current;
            var keys = Application.isMobilePlatform ? null : Keyboard.current;
            bool Either(bool? a, bool? b) => a == true || b == true;
            var pause = Either(pad?.startButton.wasPressedThisFrame, keys?.escapeKey.wasPressedThisFrame);
            if (!Choosing)
            {
                if (pause || pad?.buttonEast.wasPressedThisFrame == true)
                    Show(Mode.Paused);
                else if (m_Mode == Mode.Racing && Either(pad?.buttonNorth.wasPressedThisFrame, keys?.rKey.wasPressedThisFrame))
                    Back();
                // From outside is for trying it on a flat screen only: in a headset it would drag your eyes about.
                else if (!Application.isMobilePlatform && Either(pad?.rightShoulder.wasPressedThisFrame, keys?.cKey.wasPressedThisFrame))
                    m_Outside = !m_Outside;
                return;
            }
            if (pause)
            {
                Go();
                return;
            }
            // The menu without pointing at it.
            var press = Either(pad?.buttonSouth.wasPressedThisFrame, keys?.enterKey.wasPressedThisFrame);
            if (press && !GazePointer.IsInteractive(m_Core.Gaze.Target))
                Go();
            else if (pad?.leftShoulder.wasPressedThisFrame == true && m_Mode == Mode.Ready)
                Next(ref m_Condition, 3, k_Weather);
        }

        // Back on the road where you left it, rolling.
        void Back()
        {
            var you = m_Stage.Cars[0];
            you.Put(you.Round, Mathf.Clamp(you.Across, -3f, 3f), 14f);
            m_Stuck = 0f;
            m_Hands = new CircuitHands();
        }

        void Drive(CircuitCar car, CircuitPilot pilot)
        {
            float turn = 0f, gas = 0f, brake = 0f;
            var slide = false;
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
            m_Hands.Take(car, pilot.Held, turn, gas, brake, slide, Mathf.Min(Time.deltaTime, 0.05f));
        }
    }
}
