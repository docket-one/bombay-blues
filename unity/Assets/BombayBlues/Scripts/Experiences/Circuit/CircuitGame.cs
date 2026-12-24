using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BombayBlues.Experiences
{
    // Night Circuit to drive: three laps against three drivers, by day, at night or in rain. A first version to try on a
    // PC (DeskBuild), with a controller or the keyboard; hands on the wheel and the phone come later.
    public sealed class CircuitGame : Demo, IDeskGame
    {
        enum Mode { Ready, Countdown, Racing, Paused, Done }

        public const int Laps = 3;
        static readonly string[] s_Weather = { "Day", "Night", "Rain" }, s_Levels = { "Rookie", "Pro", "Ace" }, s_Help = { "Full", "Some", "Off" };
        static readonly float[] s_Bold = { 0.76f, 0.87f, 0.98f };
        const string k_Weather = "bb.circuit.weather", k_Level = "bb.circuit.level", k_Help = "bb.circuit.help", k_Best = "bb.circuit.best.";

        [SerializeField] CircuitStage m_Stage;
        [SerializeField] CircuitVoice m_Voice;

        readonly CircuitSound.Other[] m_Others = new CircuitSound.Other[3];
        readonly float[] m_Gone = new float[4], m_Last = new float[4], m_Home = new float[4];
        CircuitLine m_Line;
        CircuitHands m_Hands;
        CoreServices m_Core;
        Mode m_Mode;
        int m_Condition, m_Level, m_Help, m_Lap;
        float m_Clock, m_Time, m_LapFrom, m_BestLap, m_Count, m_SaidFor, m_Stuck;
        bool m_Outside;
        RectTransform m_Menu, m_Hud;
        TMP_Text m_Title, m_Detail, m_Hint, m_Place, m_LapText, m_Speed, m_Said;
        BBButton m_Go, m_End, m_WeatherButton, m_LevelButton, m_HelpButton;

        public bool Choosing => m_Mode is not (Mode.Racing or Mode.Countdown);
        bool IDeskGame.OwnKeys => true;
        bool IDeskGame.Drives => true;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Line = CircuitLine.RoyalPark();
            m_Condition = Mathf.Clamp(PlayerPrefs.GetInt(k_Weather, 0), 0, 2);
            m_Level = Mathf.Clamp(PlayerPrefs.GetInt(k_Level, 0), 0, 2);
            m_Help = Mathf.Clamp(PlayerPrefs.GetInt(k_Help, 0), 0, 2);
            m_Stage.Begin(m_Line, core.Head, BBFade.ReduceMotion);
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
            for (var i = 0; i < 4; i++)
            {
                m_Last[i] = m_Stage.Cars[i].Round;
                m_Gone[i] = m_Last[i] - m_Line.Length;
                m_Home[i] = 0f;
                // They pull out to their own side of the road once away.
                m_Stage.Pilots[i].Held = true;
            }
            (m_Time, m_LapFrom, m_BestLap, m_Lap, m_Stuck) = (0f, 0f, 0f, 0, 0f);
            m_Hands = new CircuitHands(m_Line);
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
            if (m_Mode != Mode.Paused)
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
            // The weather and the others can't change halfway round; how much help you get can.
            if (m_Mode != Mode.Paused)
            {
                Line();
                m_Mode = Mode.Ready;
            }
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
            m_WeatherButton = BB.Button("Weather", m_Menu, "", BBButton.Variant.Outlined, new Vector2(-202f, -32f), () => { if (m_Mode != Mode.Paused) Next(ref m_Condition, 3, k_Weather); }, width: 186f);
            m_LevelButton = BB.Button("Rivals", m_Menu, "", BBButton.Variant.Outlined, new Vector2(0f, -32f), () => { if (m_Mode != Mode.Paused) Next(ref m_Level, 3, k_Level); }, width: 186f);
            m_HelpButton = BB.Button("Help", m_Menu, "", BBButton.Variant.Outlined, new Vector2(202f, -32f), () => Next(ref m_Help, 3, k_Help), width: 186f);
            m_Hint = BB.Text("Controls", m_Menu, "", BBTheme.Type.Callout, new Vector2(0f, -122f), new Vector2(600f, 96f), BBTheme.OnSurfaceVariant);
        }

        void BuildHud()
        {
            const float distance = 1.9f;
            m_Hud = BB.Canvas("Race display", transform, new Vector2(620f, 120f), distance);
            m_Hud.localPosition = new Vector3(0f, 0.74f, distance);
            BB.Surface("Back", m_Hud, new Vector2(0f, 0f), new Vector2(560f, 50f), new Color(0.02f, 0.03f, 0.06f, 0.55f), 24f);
            m_Place = BB.Text("Place", m_Hud, "", BBTheme.Type.Title1, new Vector2(-190f, 0f), new Vector2(140f, 44f), BBTheme.OnSurface, TextAlignmentOptions.Left);
            m_LapText = BB.Text("Lap", m_Hud, "", BBTheme.Type.Headline, new Vector2(0f, 0f), new Vector2(260f, 30f), BBTheme.OnSurface);
            m_Speed = BB.Text("Speed", m_Hud, "", BBTheme.Type.Title1, new Vector2(186f, 0f), new Vector2(160f, 44f), BBTheme.OnSurface, TextAlignmentOptions.Right);
            m_Said = BB.Text("Call", m_Hud, "", BBTheme.Type.LargeTitle, new Vector2(0f, -72f), new Vector2(600f, 60f), BBTheme.OnSurface);
        }

        static string Clock(float seconds) => $"{(int)seconds / 60}:{seconds % 60f:00.00}";

        static string Ordinal(int place) => place switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => place + "th" };

        void Describe()
        {
            var best = PlayerPrefs.GetFloat(k_Best + m_Condition, 0f);
            m_Title.text = m_Mode switch { Mode.Paused => "Paused", Mode.Done => Place() == 1 ? "You won" : $"Finished {Ordinal(Place())}", _ => "Night Circuit: Royal Park" };
            m_Detail.text = m_Mode == Mode.Done ? $"{Clock(m_Time)}   Best lap {Clock(m_BestLap)}" : $"{Laps} laps, 3 rivals\n{(best > 0f ? "Your best lap " + Clock(best) : "No lap time set yet")}";
            m_Go.Text = m_Mode == Mode.Paused ? "Resume" : m_Mode == Mode.Done ? "Race again" : "Race";
            m_End.Text = m_Mode == Mode.Paused ? "End race" : "Leave";
            m_WeatherButton.Text = s_Weather[m_Condition];
            m_LevelButton.Text = "Rivals: " + s_Levels[m_Level];
            m_HelpButton.Text = "Help: " + s_Help[m_Help];
            m_Hint.text = (m_Help switch
            {
                0 => "Full help: the car keeps to the road and brakes for corners. You choose when to go and where on the road.",
                1 => "Some help: it brakes if you are too fast for a corner, and steers a little.",
                _ => "No help: brake for every corner yourself. Best with a controller.",
            }) + (Gamepad.current != null
                ? "\nRight trigger: accelerate    Left trigger: brake    Left stick: steer\nX: drift    Y: back on the road    Start: pause    R1: outside view"
                : "\nW: accelerate    S: brake    A and D: steer    Space: drift\nR: back on the road    Esc: pause    C: outside view    Mouse: look round");
        }

        void Say(string text, float seconds = 1.2f) => (m_Said.text, m_SaidFor) = (text, seconds);

        // Whoever is home keeps the place they came home in; the rest are ranked by how far they have gone.
        int Place()
        {
            var place = 1;
            for (var i = 1; i < 4; i++)
                place += m_Home[0] > 0f ? m_Home[i] > 0f && m_Home[i] < m_Home[0] ? 1 : 0 : m_Home[i] > 0f || m_Gone[i] > m_Gone[0] ? 1 : 0;
            return place;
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
                if (m_Mode == Mode.Racing)
                    m_Time += dt;
                m_Stage.Step(dt, m_Mode == Mode.Done ? null : Drive);
                if (m_Mode is Mode.Racing or Mode.Done)
                    Follow(dt);
            }
            Listen(system);
            if ((m_SaidFor -= dt) <= 0f)
                m_Said.text = m_Stuck > 2.5f ? Gamepad.current != null ? "Press Y to go back on the road" : "Press R to go back on the road" : "";
            var you = m_Stage.Cars[0];
            m_Place.text = Ordinal(Place());
            m_LapText.text = $"Lap {Mathf.Min(m_Lap + 1, Laps)} of {Laps}   {Clock(m_Time)}";
            m_Speed.text = $"{you.Speed * 3.6f:0} km/h";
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
            for (var i = 0; i < 4; i++)
            {
                var round = m_Stage.Cars[i].Round;
                var half = m_Line.Length / 2f;
                m_Gone[i] += Mathf.Repeat(round - m_Last[i] + half, half * 2f) - half;
                m_Last[i] = round;
                if (m_Home[i] == 0f && m_Gone[i] >= Laps * m_Line.Length)
                    m_Home[i] = Mathf.Max(m_Time, 0.01f);
            }
            if (m_Mode != Mode.Racing)
                return;
            var you = m_Stage.Cars[0];
            m_Stuck = you.Speed < 3f && m_Time > 4f ? m_Stuck + dt : 0f;
            if (m_Help == 0 && m_Stuck > 2f && Mathf.Abs(you.Across) > 6.5f)
                Back();
            if (m_Gone[0] < (m_Lap + 1) * m_Line.Length)
                return;
            var lap = m_Time - m_LapFrom;
            (m_LapFrom, m_Lap) = (m_Time, m_Lap + 1);
            m_BestLap = m_BestLap == 0f ? lap : Mathf.Min(m_BestLap, lap);
            var best = PlayerPrefs.GetFloat(k_Best + m_Condition, 0f);
            if (best == 0f || lap < best)
                PlayerPrefs.SetFloat(k_Best + m_Condition, lap);
            if (m_Lap >= Laps)
            {
                PlayerPrefs.Save();
                Show(Mode.Done);
            }
            else
                Say(m_Lap == Laps - 1 ? $"{Clock(lap)}   Final lap" : Clock(lap), 2.2f);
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
            else if (pad?.leftShoulder.wasPressedThisFrame == true && m_Mode != Mode.Paused)
                Next(ref m_Condition, 3, k_Weather);
        }

        // Back on the road where you left it, rolling.
        void Back()
        {
            var you = m_Stage.Cars[0];
            you.Put(you.Round, Mathf.Clamp(you.Across, -3f, 3f), 14f);
            m_Stuck = 0f;
            m_Hands = new CircuitHands(m_Line);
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
            m_Hands.Take(car, pilot, turn, gas, brake, slide, m_Help, Mathf.Min(Time.deltaTime, 0.05f));
        }
    }
}
