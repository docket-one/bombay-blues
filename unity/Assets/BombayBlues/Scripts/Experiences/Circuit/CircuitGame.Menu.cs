using System.Text;
using BombayBlues.UI;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BombayBlues.Experiences
{
    // What you read in Night Circuit: the menu with its map, the results, the one row low in your view, and the calls above it.
    public sealed partial class CircuitGame
    {
        static readonly string[] s_Weather = { "Day", "Night", "Rain" }, s_Tyres = { "Soft", "Hard", "Rain" }, s_Corners = { "Front left", "Front right", "Back left", "Back right" };
        static readonly Color s_Fastest = new(0.76f, 0.55f, 1f), s_Better = new(0.40f, 0.87f, 0.52f), s_Bad = new(1f, 0.42f, 0.36f), s_Warn = new(1f, 0.72f, 0.30f), s_None = new(1f, 1f, 1f, 0.10f);
        const int k_Map = 256;

        RectTransform m_Menu, m_Hud;
        TMP_Text m_Title, m_Detail, m_Hint, m_Place, m_LapText, m_TimeText, m_Gap, m_FuelText, m_Car, m_Said;
        Image m_Under;
        readonly Image[] m_Rubber = new Image[4];
        readonly TMP_Text[] m_Columns = new TMP_Text[8];
        GameObject m_Results, m_Choices, m_Givings;
        RawImage m_Map;
        Texture2D m_Drawn;
        int m_Mapped = -1;
        BBButton m_Go, m_End, m_WeatherButton, m_LengthButton, m_TyreButton, m_RetireButton, m_AgainButton;

        void BuildMenu()
        {
            const float distance = 2.1f;
            m_Menu = BB.Canvas("Night Circuit menu", transform, new Vector2(680f, 430f), distance, new Color(0.07f, 0.08f, 0.10f, 0.93f));
            m_Menu.gameObject.AddComponent<GazeCanvas>();
            // Clear of the car, and with straight ahead below the buttons, so Enter starts the race.
            m_Menu.localPosition = new Vector3(0f, 0.52f, distance);
            m_Title = BB.Text("Title", m_Menu, "", BBTheme.Type.Title1, new Vector2(-90f, 178f), new Vector2(430f, 44f), BBTheme.OnSurface, TextAlignmentOptions.Left);
            m_Detail = BB.Text("Detail", m_Menu, "", BBTheme.Type.Body, new Vector2(-90f, 114f), new Vector2(430f, 76f), BBTheme.OnSurfaceVariant, TextAlignmentOptions.TopLeft);
            var map = new GameObject("Map", typeof(RectTransform));
            map.transform.SetParent(m_Menu, false);
            m_Map = map.AddComponent<RawImage>();
            m_Map.raycastTarget = false;
            m_Map.rectTransform.anchoredPosition = new Vector2(236f, 130f);
            m_Map.rectTransform.sizeDelta = new Vector2(140f, 140f);
            m_Drawn = new Texture2D(k_Map, k_Map, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            m_Map.texture = m_Drawn;
            m_Go = BB.Button("Go", m_Menu, "Race", BBButton.Variant.Filled, new Vector2(-155f, 22f), Go, width: 302f);
            m_End = BB.Button("End", m_Menu, "Leave", BBButton.Variant.Outlined, new Vector2(155f, 22f), End, width: 302f);
            var choices = BB.Group("Choices", m_Menu, Vector2.zero, new Vector2(620f, 460f));
            m_Choices = choices.gameObject;
            BB.Button("Before", choices, "Circuit before", BBButton.Variant.Outlined, new Vector2(-155f, -44f), () => Turn(-1), width: 302f);
            BB.Button("After", choices, "Next circuit", BBButton.Variant.Outlined, new Vector2(155f, -44f), () => Turn(1), width: 302f);
            m_WeatherButton = BB.Button("Weather", choices, "", BBButton.Variant.Outlined, new Vector2(-207f, -110f), NextWeather, width: 199f);
            m_LengthButton = BB.Button("Length", choices, "", BBButton.Variant.Outlined, new Vector2(0f, -110f), NextLength, width: 199f);
            m_TyreButton = BB.Button("Tyres", choices, "", BBButton.Variant.Outlined, new Vector2(207f, -110f), NextTyre, width: 199f);
            var givings = BB.Group("Giving up", m_Menu, Vector2.zero, new Vector2(620f, 460f));
            m_Givings = givings.gameObject;
            m_RetireButton = BB.Button("Retire", givings, "", BBButton.Variant.Outlined, new Vector2(-155f, -44f), Retire, width: 302f);
            m_AgainButton = BB.Button("Again", givings, "", BBButton.Variant.Outlined, new Vector2(155f, -44f), Again, width: 302f);
            m_Hint = BB.Text("Controls", m_Menu, "", BBTheme.Type.Caption, new Vector2(0f, -177f), new Vector2(640f, 66f), BBTheme.OnSurfaceVariant);
            // After the flag, all twenty-one in two halves: place, who, time, and what else there is to say.
            var results = BB.Group("Results", m_Menu, new Vector2(0f, -108f), new Vector2(640f, 204f));
            m_Results = results.gameObject;
            for (var half = 0; half < 2; half++)
                for (var column = 0; column < 4; column++)
                {
                    var (x, wide) = column switch { 0 => (-150f, 26f), 1 => (-94f, 74f), 2 => (-16f, 78f), _ => (92f, 128f) };
                    var text = m_Columns[half * 4 + column] = BB.Text("Column", results, "", BBTheme.Type.Caption, new Vector2(x + (half == 0 ? -160f : 164f), 0f), new Vector2(wide, 208f), BBTheme.OnSurface, column is 0 or 2 ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft);
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                    text.overflowMode = TextOverflowModes.Overflow;
                    text.lineSpacing = 1f;
                }
        }

        void OnDestroy()
        {
            if (m_Drawn != null)
                Destroy(m_Drawn);
        }

        CircuitAhead m_Ahead;
        const float k_Margin = 0.89f;      // how much of its square the map fills

        // The circuit from above, slow bends in red, middling ones in amber, and a bar across the start. The menu and the race
        // show the same picture.
        void Chart()
        {
            var one = m_Which * 2 + (m_Condition == 2 ? 1 : 0);
            if (m_Mapped == one)
                return;
            m_Mapped = one;
            var line = Circuit.Line;
            m_Ahead = new CircuitAhead(line, m_Condition == 2 ? 1f : 0f);
            var ink = new Color32[k_Map * k_Map];
            for (var i = 0; i < ink.Length; i++)
                ink[i] = new Color32(247, 243, 238, 0);
            void Dot(Vector3 p, float reach, Color32 color)
            {
                var at = (m_Ahead.Spot(p) * k_Margin + Vector2.one * 0.5f) * k_Map;
                for (var y = Mathf.Max(0, (int)(at.y - reach - 1f)); y <= Mathf.Min(k_Map - 1, at.y + reach + 1f); y++)
                    for (var x = Mathf.Max(0, (int)(at.x - reach - 1f)); x <= Mathf.Min(k_Map - 1, at.x + reach + 1f); x++)
                    {
                        var alpha = (byte)(255f * Mathf.Clamp01(reach + 0.5f - (new Vector2(x, y) - at).magnitude));
                        ref var here = ref ink[y * k_Map + x];
                        if (alpha >= here.a && alpha > 0)
                            here = new Color32(color.r, color.g, color.b, alpha);
                    }
            }
            // The road itself is quiet, so the cars on it stand out.
            Color32[] colours = { new(158, 156, 160, 255), s_Warn, s_Bad };
            var start = new Color32(247, 243, 238, 255);
            // The slowest last, so no straight close by is drawn over them.
            for (var colour = 0; colour < 3; colour++)
                for (var s = 0f; s < line.Length; s += 3f)
                    if (m_Ahead.Colour(s) == colour)
                        Dot(line.Middle(s), colour == 0 ? 3f : 4f, colours[colour]);
            var across = Vector3.Cross(Vector3.up, line.Along(0f)) * (m_Ahead.Wide / k_Map);
            for (var k = -10f; k <= 10f; k += 0.5f)
                Dot(line.Middle(0f) + across * k, 1.8f, start);
            m_Drawn.SetPixels32(ink);
            m_Drawn.Apply();
        }

        // ---- Where you are and what comes next: two plates over the front tyres, which hide the road there anyway ----

        const string k_Shows = "bb.circuit.map";
        static readonly Color s_You = new(0.36f, 0.80f, 1f), s_Rival = new(1f, 1f, 1f, 0.95f), s_Rim = new(0.02f, 0.03f, 0.06f, 0.9f), s_Plate = new(0.02f, 0.03f, 0.06f, 0.78f);
        bool m_Shows;
        RectTransform m_Where, m_Next;
        Image[] m_Dots;
        CircuitArrow m_Mine, m_Round, m_Bend, m_After;
        TMP_Text m_Far, m_Fast;
        Image m_Sign;

        void BuildPlates()
        {
            m_Shows = PlayerPrefs.GetInt(k_Shows, 1) == 1;
            // A canvas of its own for each: what moves there must not redraw the row.
            RectTransform Plate(string name, float x)
            {
                var plate = BB.Group(name, m_Hud, new Vector2(x, -1f), Vector2.one * k_Plate);
                plate.gameObject.AddComponent<Canvas>();
                // As large as the mirror above and the row beside it leave room for.
                plate.localScale = Vector3.one * 1.16f;
                plate.localRotation = Quaternion.Euler(0f, x < 0f ? -20f : 20f, 0f);
                return plate;
            }
            CircuitArrow Arrow(RectTransform on, string name, Vector2 at, float size, Color color)
            {
                var arrow = new GameObject(name, typeof(RectTransform)).AddComponent<CircuitArrow>();
                arrow.transform.SetParent(on, false);
                (arrow.rectTransform.anchoredPosition, arrow.rectTransform.sizeDelta, arrow.color, arrow.raycastTarget) = (at, Vector2.one * size, color, false);
                return arrow;
            }
            m_Where = Plate("Map", -k_Aside);
            BB.Surface("Back", m_Where, Vector2.zero, Vector2.one * k_Plate, s_Plate, 18f);
            var map = new GameObject("Circuit", typeof(RectTransform)).AddComponent<RawImage>();
            map.transform.SetParent(m_Where, false);
            (map.texture, map.raycastTarget, map.rectTransform.sizeDelta) = (m_Drawn, false, Vector2.one * k_Plate);
            m_Dots = new Image[m_Stage.Most];
            for (var i = m_Dots.Length - 1; i > 0; i--)
                m_Dots[i] = BB.Surface("Rival", m_Where, Vector2.zero, Vector2.one * 8f, s_Rival, 4f);
            m_Round = Arrow(m_Where, "Rim", Vector2.zero, 44f, s_Rim);
            m_Mine = Arrow(m_Where, "You", Vector2.zero, 32f, s_You);
            m_Mine.Bare = m_Round.Bare = true;
            m_Next = Plate("Next curve", k_Aside);
            m_Sign = BB.Surface("Back", m_Next, Vector2.zero, Vector2.one * k_Plate, s_Plate, 18f);
            m_Bend = Arrow(m_Next, "Curve", new Vector2(-14f, 32f), 112f, BBTheme.OnSurface);
            m_After = Arrow(m_Next, "And then", new Vector2(66f, 62f), 46f, BBTheme.OnSurfaceVariant);
            m_Far = BB.Text("How far", m_Next, "", BBTheme.Type.Title2, new Vector2(0f, -41f), new Vector2(k_Plate, 42f), BBTheme.OnSurface);
            m_Far.fontSize = 32f;
            m_Fast = BB.Text("How fast", m_Next, "", BBTheme.Type.Headline, new Vector2(0f, -73f), new Vector2(k_Plate, 28f), BBTheme.OnSurface);
            m_Fast.fontSize = 20f;
        }

        const float k_Plate = 190f, k_Aside = 396f;

        void Plates()
        {
            var you = m_Stage.Cars[0];
            m_Where.gameObject.SetActive(m_Shows);
            // Behind the pit wall there is nothing to steer for but your box.
            m_Next.gameObject.SetActive(m_Shows && m_Mode is Mode.Racing or Mode.Countdown && m_Halt.Why == CircuitEnd.None && !m_Line.InPits(you.Round, you.Across));
            if (!m_Shows)
                return;
            Vector2 Spot(CircuitCar car) => m_Ahead.Spot(car.At) * (k_Margin * k_Plate);
            for (var i = 1; i < m_Dots.Length; i++)
            {
                var car = i < m_Stage.Cars.Length ? m_Stage.Cars[i] : null;
                m_Dots[i].enabled = car is { Gone: false };
                if (m_Dots[i].enabled)
                    m_Dots[i].rectTransform.anchoredPosition = Spot(car);
            }
            m_Mine.rectTransform.anchoredPosition = m_Round.rectTransform.anchoredPosition = Spot(you);
            m_Mine.rectTransform.localRotation = m_Round.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -you.Yaw * Mathf.Rad2Deg);
            m_Ahead.Look(you);
            // Turned round after a spin, no curve matters before that.
            var wrong = Vector3.Dot(you.Ahead, m_Line.Along(you.Round)) < -0.3f && !you.Reverse;
            var call = wrong ? CircuitAhead.Call.Soon : m_Ahead.Now;
            var ink = call == CircuitAhead.Call.Clear ? BBTheme.OnSurface : call == CircuitAhead.Call.Soon ? s_Warn : Color.white;
            m_Sign.color = call == CircuitAhead.Call.Brake ? new Color(0.80f, 0.10f, 0.08f, 0.94f) : s_Plate;
            (m_Bend.Turn, m_Bend.color, m_Far.color) = (wrong ? 180f : m_Ahead.Next.Turn, ink, ink);
            m_After.enabled = !wrong && m_Ahead.Then != null;
            if (m_Ahead.Then is { } then)
                m_After.Turn = then.Turn;
            var left = m_Ahead.Left;
            m_Far.text = wrong ? "Turn round" : call == CircuitAhead.Call.Brake ? "Brake" : left <= 0f ? "Now" : $"{(left > 100f ? Mathf.Round(left / 10f) * 10f : Mathf.Ceil(left / 5f) * 5f):0} m";
            m_Fast.text = wrong ? "Wrong way" : m_Ahead.Flat ? "Full speed" : $"{Mathf.Round(m_Ahead.Speed * 0.72f) * 5f:0} km/h";
            m_Fast.color = call == CircuitAhead.Call.Brake ? Color.white : BBTheme.OnSurface;
        }

        // Everything you need while racing in one slim row, low in the view, over the car's nose and never over the road.
        // It keeps still while the car shakes.
        void BuildHud()
        {
            const float distance = 0.62f;
            m_Hud = BB.Canvas("Race display", transform, new Vector2(700f, 120f), distance);
            m_Hud.localPosition = Quaternion.Euler(15.2f, 0f, 0f) * new Vector3(0f, 0f, distance);
            m_Hud.localRotation = Quaternion.Euler(15.2f, 0f, 0f);
            BB.Surface("Back", m_Hud, Vector2.zero, new Vector2(566f, 32f), new Color(0.02f, 0.03f, 0.06f, 0.72f), 16f);
            TMP_Text Cell(string name, float x, float wide) => BB.Text(name, m_Hud, "", BBTheme.Type.Headline, new Vector2(x, 0f), new Vector2(wide, 28f), BBTheme.OnSurface);
            m_Place = Cell("Place", -242f, 60f);
            m_LapText = Cell("Lap", -172f, 76f);
            m_TimeText = Cell("Time", -76f, 116f);
            m_Gap = Cell("Gap", 24f, 84f);
            m_FuelText = Cell("Fuel", 114f, 92f);
            // The four tyres, seen from above.
            for (var i = 0; i < 4; i++)
                m_Rubber[i] = BB.Surface("Tyre", m_Hud, new Vector2(i % 2 == 0 ? 173f : 187f, i < 2 ? 6.5f : -6.5f), new Vector2(11f, 11f), s_Better, 3f);
            m_Car = Cell("Car", 236f, 80f);
            m_Under = BB.Surface("Under", m_Hud, new Vector2(0f, 41f), new Vector2(300f, 40f), new Color(0.02f, 0.03f, 0.06f, 0.78f), 20f);
            m_Said = BB.Text("Call", m_Hud, "", BBTheme.Type.Title1, new Vector2(0f, 42f), new Vector2(700f, 40f), BBTheme.OnSurface);
            BuildPlates();
            // The car leans and shakes under the row and must never cut into it; spray and smoke must not hide the menu.
            Over(m_Hud, 4000);
            Over(m_Menu, 3030);
        }

        // Drawn over whatever stands nearer. The menu comes before the pointer, which has 4000.
        void Over(Transform all, int queue)
        {
            // One for every shape: a material each would cost the phone a separate draw for every dot on the map.
            var shape = new Material(m_OverShape) { renderQueue = queue };
            foreach (var graphic in all.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic is TMP_Text text)
                    text.fontMaterial = new Material(text.fontSharedMaterial) { shader = m_OverText, renderQueue = queue };
                else
                    graphic.material = shape;
            }
        }

        static string Clock(float seconds) => $"{(int)seconds / 60}:{seconds % 60f:00.00}";

        static string Ordinal(int place) => place + (place % 100 is 11 or 12 or 13 ? "th" : (place % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

        void Describe()
        {
            float best = PlayerPrefs.GetFloat(LapKey, 0f), race = PlayerPrefs.GetFloat(RaceKey, 0f);
            bool done = m_Mode == Mode.Done, ready = m_Mode == Mode.Ready, here = m_Loaded == m_Which;
            bool broken = m_Mode == Mode.Broken, racing = broken || m_Mode == Mode.Paused;
            m_Title.text = m_Mode switch { Mode.Paused => "Paused", Mode.Broken => "This car can't go on", Mode.Done => m_Times.Home[0] <= 0f ? "Retired" : Place() == 1 ? "You won" : $"Finished {Ordinal(Place())}", _ => Circuit.Name };
            m_Detail.text = broken ? $"{CircuitHalt.Say(m_Stage.Cars[0], m_Stage.Cars[0].Unfit, s_Corners)}.\nA tow costs {CircuitPits.Towing:0} s and the repair.\n{(m_Pits.Way(0) < 0f ? "You drive this lap again from the pits." : "You keep your lap and race on from the pits.")}"
                : done ? $"{Circuit.Name}, {Laps} laps\nYour best lap {(m_Times.BestLap[0] > 0f ? Clock(m_Times.BestLap[0]) : "didn't count")}{(m_Record ? "   New record" : "")}"
                : $"{Circuit.Known}\n{Circuit.Line.Length / 1000f:0.0} km, {Laps} laps, 20 rivals, one pit stop each\n{(best > 0f ? "Best lap " + Clock(best) : "No lap time set yet")}{(race > 0f ? "   Best race " + Clock(race) : "")}";
            m_Go.Text = broken ? "Tow to pits" : m_Mode == Mode.Paused ? "Resume" : done ? "Race again" : m_Eager && !here ? "Loading" : "Race";
            m_End.Text = racing ? m_Asked == End ? "Press again to leave" : "Change race" : done ? "Change race" : "Leave";
            m_WeatherButton.Text = s_Weather[m_Condition];
            m_LengthButton.Text = m_Long ? $"Race: {Circuit.Laps} laps" : $"Sprint: {k_Sprint} laps";
            m_TyreButton.Text = "Tyres: " + s_Tyres[(int)m_Tyre];
            // None of it can change halfway round.
            m_Choices.SetActive(ready);
            m_Givings.SetActive(racing);
            m_RetireButton.Text = m_Asked == Retire ? "Press again to retire" : "Retire";
            m_AgainButton.Text = m_Asked == Again ? "Press again to restart" : "Race again";
            m_Hint.gameObject.SetActive(!done);
            m_Results.SetActive(done);
            Chart();
            if (done)
                Results();
            if (racing)
            {
                var pad = Gamepad.current != null;
                m_Hint.text = $"{(pad ? "A" : "Enter")}: {(broken ? "tow to pits" : "resume")}    {(pad ? "X" : "T")} twice: retire    {(pad ? "Y" : "R")} twice: race again"
                    + (broken ? "" : "\nPits for tyres, fuel and repairs: left, before the start line. Under 80 km/h, and stop on the marks.");
                return;
            }
            m_Hint.text = (Gamepad.current != null
                ? "Right trigger: accelerate    Left trigger: brake, hold to reverse    Left stick: steer    X: drift\nY: back on the road    D-pad down: pit limiter    D-pad up: next tyres    Start: pause    R1: outside view    D-pad left: map off"
                : "Arrows or W A S D: drive    Down or S when stopped: reverse    Space: drift\nR: back on the road    L: pit limiter    T: next tyres    Esc: pause    C: outside view    M: map off")
                + $"\nEverybody pits once, or gets +{CircuitPits.Missed:0} s: left, before the start line. Under 80 km/h, and stop on the marks.";
        }

        // In the order they finish; those still out show no time yet.
        void Results()
        {
            var penalty = m_Referee.Penalty;
            var n = m_Stage.Cars.Length;
            var order = new int[n];
            for (var i = 0; i < n; i++)
            {
                var row = m_Times.Place(i, m_Time, penalty) - 1;
                // Two level to the last digit would share a row.
                for (var j = 0; j < i; j++)
                    row += m_Times.Place(j, m_Time, penalty) - 1 == row ? 1 : 0;
                order[Mathf.Min(row, n - 1)] = i;
            }
            var columns = new StringBuilder[8];
            for (var c = 0; c < 8; c++)
                columns[c] = new StringBuilder();
            for (var row = 0; row < n; row++)
            {
                int i = order[row], half = row < 11 ? 0 : 4;
                float home = m_Times.Home[i], best = m_Times.BestLap[i];
                var fastest = m_Times.FastestBy == i;
                void Put(int column, string text, string color) => columns[half + column].Append("<color=#").Append(color).Append('>').Append(text).Append("</color>\n");
                var ink = i == 0 ? "F2BE73" : "F7F3EE";
                Put(0, (row + 1).ToString(), ink);
                Put(1, s_Names[i], ink);
                Put(2, home > 0f ? Clock(home + penalty[i]) : m_Times.Out[i] ? "retired" : "racing", home > 0f ? ink : "BDB3A7");
                Put(3, (fastest ? "Fastest " : best > 0f ? "Best " : "") + (best > 0f ? Clock(best) : " ") + (penalty[i] > 0f ? $" <color=#FF6B5C>+{penalty[i]:0}</color>" : ""), fastest ? "C28CFF" : "BDB3A7");
            }
            for (var c = 0; c < 8; c++)
                m_Columns[c].text = columns[c].ToString();
        }

        void Say(string text, float seconds = 1.2f, Color? color = null) => (m_Said.text, m_SaidFor, m_Said.color) = (text, seconds, color ?? BBTheme.OnSurface);

        // What the car wants you to know, once each time it starts; how whole it was, and since when it has a new knock.
        int m_Told, m_Whole = 100, m_Struck;

        void Warn(CircuitCar you)
        {
            var many = 0;
            void If(bool now, string text, Color color)
            {
                var bit = 1 << many++;
                if (now && (m_Told & bit) == 0 && !m_Watch.On)
                {
                    m_Told |= bit;
                    Say(text, 3.2f, color);
                }
                else if (!now)
                    m_Told &= ~bit;
            }
            float disc = 0f, pads = 1f, arm = 1f, bent = 0f;
            for (var i = 0; i < 4; i++)
            {
                ref var wheel = ref you.Wheels[i];
                (disc, pads) = (Mathf.Max(disc, wheel.Disc), Mathf.Min(pads, wheel.Pads));
                if (wheel.Arm < arm && !wheel.Lost)
                    (arm, bent) = (wheel.Arm, wheel.Toe);
                If(wheel.Burst && !wheel.Lost, s_Corners[i] + " tyre burst", s_Bad);
            }
            var need = m_Pits.Needs(0) - 1.5f;
            If(you.Rubber is > 0f and < 0.25f, "Tyres nearly finished", s_Warn);
            var bald = false;
            foreach (var wheel in you.Wheels)
                bald |= wheel.Wear >= 1f && !wheel.Burst;
            If(bald, "Tyre finished: pit before it bursts", s_Bad);
            If(you.Fuel < need / 1.1f && you.Fuel < m_Line.Length * CircuitPits.PerMetre * 1.4f, "Fuel for one more lap", s_Warn);
            If(you.Fuel <= 0f, "Out of fuel", s_Bad);
            If(you.FrontWing < 0.6f, "Front wing broken: it won't turn in", s_Bad);
            If(you.RearWing < 0.6f, "Rear wing broken: the tail is loose", s_Bad);
            If(arm < 0.75f, bent > 0f ? "Bent: it pulls to the right" : "Bent: it pulls to the left", s_Warn);
            If(arm < 0.45f, "Badly bent: pit before a wheel goes", s_Bad);
            If(disc > 1000f, "Brakes too hot: they are fading", s_Warn);
            If(pads < 0.2f, "Brakes are going", s_Bad);
            If(you.Hot > 123f && you.Fire <= 0f, "Engine too hot: ease off", s_Warn);
            If(you.Baked > 0.2f && you.Fire <= 0f, "Engine about to burn: lift off or pit", s_Bad);
            If(you.Fire > 0f, "Fire. Pits or pull over", s_Bad);
        }

        // Metres to the way into the pits when it is just ahead, else -1.
        float ToPits(CircuitCar you) => Mathf.Repeat(m_Line.PitIn - you.Round, m_Line.Length) is var left && left < 420f ? left : -1f;

        // What stands there while nothing else is being said.
        (string, Color) Standing()
        {
            if (m_Mode != Mode.Racing || m_Watch.On)
                return ("", BBTheme.OnSurface);
            var you = m_Stage.Cars[0];
            var pad = Gamepad.current != null;
            ref var stop = ref m_Pits.Stops[0];
            if (stop.Now == CircuitPits.Step.Work)
                return ($"{Mathf.Max(0f, stop.Need - stop.Time):0.0}   Fuel {you.Fuel / CircuitCar.Tank * 100f:0}%", BBTheme.OnSurface);
            if (stop.Now == CircuitPits.Step.Wait)
                return ("Wait: car coming", s_Warn);
            if (stop.Now == CircuitPits.Step.Lane)
            {
                if (you.Speed > CircuitPits.Limit && !m_Limiter)
                    return (pad ? "80 km/h. D-pad down: limiter" : "80 km/h. L: limiter", s_Warn);
                var (along, _) = m_Pits.Miss(0);
                if (!m_Stage.Pilots[0].Been)
                    return (along < -3.5f ? $"Your box {-along:0} m, on the left" : along < 3.5f ? "Stop here" : pad ? "Past your box: left trigger reverses" : "Past your box: Down reverses", BBTheme.OnSurface);
                return ("Go", s_Better);
            }
            if (m_Limiter && m_Line.Pits(you.Round) < 0f && ToPits(you) < 0f)
                return (pad ? "Limiter is on. D-pad down" : "Limiter is on. L", s_Warn);
            var arm = 1f;
            foreach (var wheel in you.Wheels)
                arm = Mathf.Min(arm, wheel.Arm);
            var wants = m_Pits.Owes(0) || you.Rubber < 0.3f || you.Fuel < m_Pits.Needs(0) / 1.1f - 1.5f && you.Fuel < m_Line.Length * CircuitPits.PerMetre * 1.6f || you.FrontWing < 0.6f || you.RearWing < 0.6f || arm < 0.6f || you.Fire > 0f || you.Hot > 126f;
            if (wants && m_Times.Lap[0] < Laps - 1 && ToPits(you) is var left && left > 0f)
                return ($"Pits on the left {left:0} m", s_Warn);
            return (m_Stuck > 2.5f ? pad ? "Left trigger: reverse    Y: back on the road" : "Hold Down: reverse    R: back on the road" : "", BBTheme.OnSurface);
        }

        void Status()
        {
            // A dark plate as long as what is said, or none.
            m_Under.enabled = m_Said.text.Length > 0;
            m_Under.rectTransform.sizeDelta = new Vector2(m_Said.preferredWidth + 40f, 40f);
            var you = m_Stage.Cars[0];
            int place = Place(), lap = Mathf.Min(m_Times.Lap[0] + 1, Laps), whole = Mathf.CeilToInt(you.Health * 100f);
            float ahead = m_Times.Ahead(0, you.Speed), penalty = m_Referee.Penalty[0], fuel = you.Fuel / CircuitCar.Tank;
            var marks = m_Times.Marks;
            (m_Stage.Race, m_Stage.Parts) = (new Vector4(place, lap, ahead, Laps), new Vector4((int)marks[0], (int)marks[1], (int)marks[2], 0f));
            // Ten times a second is as fast as anybody reads.
            if (Choosing || (m_Shown -= Time.deltaTime) > 0f)
                return;
            m_Shown = 0.1f;
            Plates();
            m_Place.text = $"{place}<size=72%>/{m_Stage.Cars.Length}</size>";
            m_LapText.text = $"Lap {lap}/{Laps}";
            m_TimeText.text = Clock(m_Times.LapTime(m_Time)) + (penalty > 0f ? $" <color=#FF6B5C>+{penalty:0}</color>" : "");
            m_Gap.text = ahead < 0f ? "Leading" : $"+{Mathf.Min(ahead, 99.9f):0.0} s";
            m_FuelText.text = $"Fuel {fuel * 100f:0}%";
            m_FuelText.color = fuel > 0.2f || you.Fuel > m_Pits.Needs(0) / 1.1f - 1.5f ? BBTheme.OnSurface : fuel > 0.1f ? s_Warn : s_Bad;
            for (var i = 0; i < 4; i++)
            {
                ref var wheel = ref you.Wheels[i];
                m_Rubber[i].color = wheel.Lost ? s_None : wheel.Burst ? Mathf.Repeat(m_Clock * 3f, 1f) < 0.5f ? s_Bad : s_None : wheel.Wear < 0.5f ? Color.Lerp(s_Better, s_Warn, wheel.Wear * 1.2f) : Color.Lerp(s_Warn, s_Bad, wheel.Wear * 2f - 1f);
            }
            m_Car.text = m_Outside ? $"{you.Speed * 3.6f:0} km/h" : $"Car {whole}%";
            // A knock shows here for a moment.
            m_Struck = whole < m_Whole - 1 ? 16 : Mathf.Max(0, m_Struck - 1);
            m_Whole = m_Struck is 0 or 16 ? whole : m_Whole;
            m_Car.color = m_Outside || whole > 60 ? m_Struck > 0 ? s_Warn : BBTheme.OnSurface : whole > 35 ? s_Warn : s_Bad;
        }
    }
}
