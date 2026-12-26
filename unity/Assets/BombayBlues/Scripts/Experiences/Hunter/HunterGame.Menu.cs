using System;
using System.Collections.Generic;
using BombayBlues.Input;
using BombayBlues.UI;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Cue = BombayBlues.Experiences.HunterMatch.Cue;
using Phase = BombayBlues.Experiences.HunterMatch.Phase;

namespace BombayBlues.Experiences
{
    // The pages round a round, between the monkey you are and the monster you would be; and the little you read while you
    // play. One amber button on each page: the way on.
    public sealed partial class HunterGame
    {
        const float k_Wide = 690f, k_High = 570f, k_Inner = 634f;
        static readonly Color s_Back = new(0.085f, 0.055f, 0.045f, 0.96f), s_Face = new(0.17f, 0.115f, 0.090f), s_Chosen = new(0.60f, 0.20f, 0.06f), s_Quiet = new(0.80f, 0.70f, 0.60f), s_Bad = new(1f, 0.42f, 0.34f), s_Good = new(0.50f, 0.88f, 0.55f);
        static readonly string[] s_Modes = { "Hunt", "Shapeshifter", "Night shift", "Free play" }, s_Edges = { "Off", "Soft", "Full" }, s_Rivals = { "Easy", "Fair", "Clever" }, s_Sides = { "Take turns", "Monkey", "Monster" };
        static readonly string[] s_About =
        {
            "Stay alive until the clock runs out, or be what they run from.", "One of you isn't a monkey. Watch, ring the bell, and vote.", "Twelve nights. Find what is hidden, start the show, get out.", "No clock and no score. Be anything, try everything.",
        };

        sealed class Key
        {
            public GameObject Root;
            public Image Face;
            public TMP_Text Label, Value;
            public Action Does;
            public void Choose(bool chosen) => Face.color = chosen ? s_Chosen : s_Face;
        }

        RectTransform m_Menu, m_Hud, m_Screen;
        readonly RectTransform[] m_Pages = new RectTransform[6];
        // What A or Escape does without pointing, and what B does.
        Action m_First, m_Back;
        bool m_Sure;

        // Home
        TMP_Text m_Points, m_About, m_Note, m_PlaceName;
        readonly Key[] m_ModeKeys = new Key[4];
        Key m_GoKey, m_YouKey, m_OtherKey, m_TrailerKey, m_LearnKey;
        // You
        readonly Key[] m_SideKeys = new Key[3], m_PowerKeys = new Key[7], m_KindKeys = new Key[7];
        readonly BBButton[] m_FurKeys = new BBButton[HunterCast.Furs.Length];
        TMP_Text m_YouNote;
        // Settings
        readonly Key[] m_Rows = new Key[13];
        // Controls
        readonly TMP_Text[] m_Caps = new TMP_Text[9], m_Does = new TMP_Text[9];
        // Pause and the end
        TMP_Text m_PauseNote, m_Big, m_EndNote, m_EndPoints;
        Key m_Change, m_AgainKey;
        readonly TMP_Text[] m_Columns = new TMP_Text[3];

        // ---- Parts ----

        static TMP_Text Words(RectTransform on, string text, BBTheme.Type type, float x, float y, float wide, float high, Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.Center)
            => BB.Text("Words", on, text, type, new Vector2(x, y), new Vector2(wide, high), color ?? BBTheme.OnSurface, align);

        static Key Press(RectTransform on, string text, float x, float y, float wide, float high, Action does, string icon = null, bool main = false)
        {
            var key = new Key { Does = does };
            var card = BB.Card(text, on, new Vector2(x, y), new Vector2(wide, high), main ? BBButton.Variant.Filled : BBButton.Variant.Text, () => key.Does?.Invoke());
            var root = (RectTransform)card.transform;
            key.Root = card.gameObject;
            if (!main)
            {
                key.Face = BB.Surface("Face", root, Vector2.zero, new Vector2(wide, high), s_Face, BBTheme.k_ShapeCard);
                key.Face.transform.SetSiblingIndex(1);          // under the light a pointer throws on it
            }
            var ink = main ? BBTheme.OnPrimary : BBTheme.OnSurface;
            var room = icon == null ? 0f : 15f;
            key.Label = Words(root, text, main ? BBTheme.Type.Title2 : BBTheme.Type.Callout, room, 0f, wide - 20f - 2f * room, high, ink);
            if (main)
                key.Label.fontStyle = FontStyles.Bold;          // thin dark letters wash out on amber
            if (icon != null)
                BB.Icon("Icon", root, icon, 22f, new Vector2(-wide / 2f + 27f, 0f), ink);
            return key;
        }

        static Key Row(RectTransform on, string text, float x, float y, float wide, float high)
        {
            var key = Press(on, text, x, y, wide, high, null);
            key.Label.alignment = TextAlignmentOptions.Left;
            key.Label.color = s_Quiet;
            key.Value = Words((RectTransform)key.Root.transform, "", BBTheme.Type.Headline, 0f, 0f, wide - 28f, high, null, TextAlignmentOptions.Right);
            return key;
        }

        // Drawn over whatever stands nearer: a panel can't be cut by a wall you stand at. It comes before the pointer.
        void Over(Transform all, int queue)
        {
            foreach (var graphic in all.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic is TMP_Text text)
                    text.fontMaterial = new Material(text.fontSharedMaterial) { shader = m_OverText, renderQueue = queue };
                else if (graphic is not RawImage)
                    graphic.material = new Material(m_OverShape) { renderQueue = queue };
            }
        }

        // ---- Building ----

        void BuildMenu()
        {
            const float distance = 2.1f;
            m_Menu = BB.Canvas("Hunter menu", m_Rig, new Vector2(k_Wide, k_High), distance, s_Back);
            m_Menu.gameObject.AddComponent<GazeCanvas>();
            for (var i = 0; i < m_Pages.Length; i++)
                m_Pages[i] = BB.Group("Page " + i, m_Menu, Vector2.zero, new Vector2(k_Wide, k_High));
            BuildHome(m_Pages[0]);
            BuildYou(m_Pages[1]);
            BuildSettings(m_Pages[2]);
            BuildControls(m_Pages[3]);
            BuildPause(m_Pages[4]);
            BuildEnd(m_Pages[5]);
            Over(m_Menu, 3900);
        }

        void BuildHome(RectTransform page)
        {
            Words(page, "Hunter Inbound", BBTheme.Type.LargeTitle, 0f, 234f, k_Inner, 72f).fontSize = 46f;
            m_Points = Words(page, "", BBTheme.Type.Callout, 0f, 191f, k_Inner, 24f, s_Quiet);
            for (var i = 0; i < 4; i++)
            {
                var mode = i;
                m_ModeKeys[i] = Press(page, s_Modes[i], (i - 1.5f) * 160.5f, 140f, 152.5f, 56f, () => Choose(() => m_Save.Mode = mode));
            }
            m_About = Words(page, "", BBTheme.Type.Body, 0f, 90f, k_Inner, 28f);
            var card = BB.Surface("Place", page, new Vector2(0f, 28f), new Vector2(k_Inner, 76f), new Color(0.045f, 0.030f, 0.026f), BBTheme.k_ShapeCard).rectTransform;
            m_PlaceName = Words(card, "", BBTheme.Type.Title2, 0f, 16f, k_Inner - 190f, 30f);
            m_Note = Words(card, "", BBTheme.Type.Caption, 0f, -16f, k_Inner - 190f, 34f, s_Quiet);
            Press(card, "Before", -271f, 0f, 76f, 60f, () => Step(-1));
            m_OtherKey = Press(card, "Next", 271f, 0f, 76f, 60f, () => Step(1));
            m_YouKey = Press(page, "", 0f, -46f, k_Inner, 56f, () => Show(Mode.You), "profile");
            m_GoKey = Press(page, "Play", 0f, -118f, k_Inner, 70f, () => Play(), main: true);
            m_LearnKey = Press(page, "Learn", -252f, -193f, 130f, 58f, () => Play(true), "play");
            Press(page, "Settings", -118f, -193f, 130f, 58f, () => Options(Mode.Menu), "settings");
            m_TrailerKey = Press(page, "Trailer", 16f, -193f, 130f, 58f, PlayTrailer, "cinema");
            Press(page, "Home", 201f, -193f, 232f, 58f, Leave, "home");
            Words(page, "Frightening, with blood. Settings can turn the blood into cotton.", BBTheme.Type.Caption, 0f, -247f, k_Inner, 22f, s_Quiet);
        }

        void BuildYou(RectTransform page)
        {
            Words(page, "You", BBTheme.Type.Title1, 0f, 248f, k_Inner, 40f);
            for (var i = 0; i < 3; i++)
            {
                var side = i;
                m_SideKeys[i] = Press(page, s_Sides[i], (i - 1f) * 213.5f, 196f, 205.5f, 56f, () => Choose(() => m_Save.Side = side));
            }
            for (var i = 0; i < m_FurKeys.Length; i++)
            {
                var fur = i;
                m_FurKeys[i] = BB.Swatch(HunterCast.Furs[i].name, page, Color.Lerp(HunterCast.Furs[i].fur, HunterCast.Furs[i].tips, 0.45f), new Vector2((i - 6f) * 48.5f, 136f), 40f, () => Choose(() => m_Save.Fur = fur));
            }
            Words(page, "What a monkey can do, once in a while", BBTheme.Type.Callout, 0f, 96f, k_Inner, 24f, s_Quiet);
            Words(page, "What you hunt as. Points open them, and are never spent", BBTheme.Type.Callout, 0f, -46f, k_Inner, 24f, s_Quiet);
            for (var i = 0; i < 7; i++)
            {
                var one = i;
                var (x, y) = i < 4 ? ((i - 1.5f) * 160.5f, 56f) : ((i - 5f) * 160.5f, -6f);
                m_PowerKeys[i] = Press(page, HunterMatch.Powers[i].name, x, y, 152.5f, 54f, () => Choose(() => m_Save.Power = one));
                m_KindKeys[i] = Press(page, "", x, y - 142f, 152.5f, 54f, () => Kind(HunterCast.Monsters[one]));
            }
            m_YouNote = Words(page, "", BBTheme.Type.Callout, 0f, -192f, k_Inner, 24f);
            Press(page, "Done", 0f, -243f, k_Inner, 56f, () => Show(m_Match == null ? Mode.Menu : Mode.Paused), main: true);
        }

        void BuildSettings(RectTransform page)
        {
            Words(page, "Settings", BBTheme.Type.Title1, 0f, 251f, k_Inner, 40f);
            var names = new[] { "Music", "Effects", "Voices", "Subtitles", "Blood", "Speed", "Dark edges", "Turning", "Rivals", "Monkeys", "Monsters", "Microphone", "Progress" };
            for (var i = 0; i < names.Length; i++)
                m_Rows[i] = Row(page, names[i], (i % 2 - 0.5f) * 321f, 199f - i / 2 * 58f, 313f, 52f);
            m_SetNote = Words(page, "", BBTheme.Type.Caption, 0f, -197f, k_Inner, 42f, s_Quiet);
            Press(page, "Controls", -164.5f, -245f, 305f, 54f, () => ShowControls(Mode.Settings), "arcade");
            Press(page, "Done", 160.5f, -245f, 313f, 54f, () => Show(m_Behind), main: true);
        }

        TMP_Text m_SetNote;

        void BuildControls(RectTransform page)
        {
            Words(page, "Controls", BBTheme.Type.Title1, 0f, 251f, k_Inner, 40f);
            for (var i = 0; i < s_Controls.Length; i++)
            {
                var y = 202f - i * 46f;
                if (i % 2 == 0)
                    BB.Surface("Band", page, new Vector2(0f, y), new Vector2(k_Inner, 44f), new Color(0.045f, 0.030f, 0.026f), 12f);
                m_Does[i] = Words(page, s_Controls[i].Split('|')[0], BBTheme.Type.Body, -170f, y, 262f, 40f, null, TextAlignmentOptions.Left);
                m_Caps[i] = Words(page, "", BBTheme.Type.Headline, 106f, y, 386f, 40f, BBTheme.AccentText, TextAlignmentOptions.Right);
            }
            Press(page, "Done", 0f, -243f, k_Inner, 56f, () => Show(m_Under), main: true);
        }

        void BuildPause(RectTransform page)
        {
            Words(page, "Paused", BBTheme.Type.LargeTitle, 0f, 210f, k_Inner, 60f);
            m_PauseNote = Words(page, "", BBTheme.Type.Body, 0f, 140f, k_Inner, 60f, s_Quiet);
            Press(page, "Resume", 0f, 60f, k_Inner, 70f, () => Show(Mode.Playing), main: true);
            Press(page, "Start again", -213.5f, -20f, 205.5f, 60f, () => Play(m_Learning), "restart");
            Press(page, "Settings", 0f, -20f, 205.5f, 60f, () => Options(Mode.Paused), "settings");
            Press(page, "Controls", 213.5f, -20f, 205.5f, 60f, () => ShowControls(Mode.Paused), "arcade");
            m_Change = Press(page, "Be something else", 0f, -92f, k_Inner, 60f, () => Show(Mode.You), "profile");
            Press(page, "Leave to the menu", -160.5f, -164f, 313f, 60f, ToMenu, "back");
            Press(page, "Home", 160.5f, -164f, 313f, 60f, Leave, "home");
            Words(page, "Your points are kept when you leave", BBTheme.Type.Caption, 0f, -222f, k_Inner, 24f, s_Quiet);
        }

        void BuildEnd(RectTransform page)
        {
            m_Big = Words(page, "", BBTheme.Type.LargeTitle, 0f, 226f, k_Inner, 60f);
            m_EndNote = Words(page, "", BBTheme.Type.Body, 0f, 176f, k_Inner, 34f, s_Quiet);
            var columns = new[] { (-215f, 200f, TextAlignmentOptions.TopLeft), (34f, 320f, TextAlignmentOptions.TopLeft), (262f, 110f, TextAlignmentOptions.TopRight) };
            for (var i = 0; i < 3; i++)
            {
                var (x, wide, align) = columns[i];
                m_Columns[i] = Words(page, "", BBTheme.Type.Callout, x, 14f, wide, 280f, null, align);
                m_Columns[i].textWrappingMode = TextWrappingModes.NoWrap;
            }
            m_EndPoints = Words(page, "", BBTheme.Type.Headline, 0f, -140f, k_Inner, 44f, BBTheme.AccentText);
            m_AgainKey = Press(page, "Again", 0f, -188f, k_Inner, 56f, () => Play(), main: true);
            Press(page, "Menu", -160.5f, -249f, 313f, 54f, ToMenu, "back");
            Press(page, "Home", 160.5f, -249f, 313f, 54f, Leave, "home");
        }

        // ---- Going from page to page ----

        void Show(Mode mode)
        {
            m_Mode = mode;
            BBHandEvents.InGame = PowerBudget.HandsFirst = mode == Mode.Playing;
            m_Menu.gameObject.SetActive(Choosing);
            m_Hud.gameObject.SetActive(mode == Mode.Playing);
            m_Screen.gameObject.SetActive(mode == Mode.Trailer);
            if (mode != Mode.Settings)
                m_Sure = false;
            if (mode != Mode.Playing)
                m_Hands.Rest();
            if (m_Match == null)
                m_Sound.Music(HunterSound.Song.Menu);
            m_Sound.Hold(Choosing && m_Match != null && mode != Mode.Done);
            // Straight ahead of wherever you look, and it stays there.
            var ahead = Quaternion.Euler(0f, m_Match == null ? BeforeYou : Level, 0f);
            foreach (var (canvas, at) in new[] { (m_Menu, new Vector3(0f, 0.02f, 2.1f)), (m_Screen, new Vector3(0f, 0.05f, 2.6f)) })
                canvas.SetLocalPositionAndRotation(ahead * at, ahead);
            Describe();
        }

        // The building is turned so that its best side is before you.
        float BeforeYou => m_Arrive ? Level : -m_Yaw;

        Mode m_Under;

        void Options(Mode from)
        {
            m_Behind = from;
            Show(Mode.Settings);
        }

        void ShowControls(Mode from)
        {
            m_Under = from;
            Show(Mode.Controls);
        }

        void ToMenu()
        {
            Keep();
            Clear();
            m_Learning = false;
            m_Arrive = true;
            Go(Place);
            Stand();
            Show(Mode.Menu);
        }

        void Leave()
        {
            Keep();
            m_Core.Demos.ExitToLobby();
        }

        void Choose(Action what)
        {
            what();
            m_Save.Keep();
            if (m_Match == null)
            {
                m_Arrive |= !Place.gameObject.activeSelf;
                Go(Place);
                Stand();
            }
            else if (m_Match.Rule.Mode == HunterMode.FreePlay && !m_Match.You.IsBeast)
            {
                HunterCast.Plain(m_Match.You.Monkey.Body, m_Save.Fur);
                m_Match.You.Power = (HunterPower)m_Save.Power;
            }
            Describe();
        }

        // In free play a press on a monster makes you one there and then; on the one you are, a monkey again.
        void Kind(string kind)
        {
            if (!m_Save.Has(kind))
            {
                m_YouNote.text = $"{kind} opens at {HunterSave.Price(kind):N0} points. You have {m_Save.Points:N0}";
                return;
            }
            if (m_Match != null)
                m_Match.Become(m_Match.You, m_Match.You.IsBeast && m_Match.You.Kind == kind ? null : kind);
            Choose(() => m_Save.Kind = kind);
        }

        // Another building; or in Night Shift another night that is open.
        void Step(int by) => Choose(() =>
        {
            if (Night)
                m_Save.Night = m_Save.Beside(by);
            else
                m_Save.Place = (m_Save.Place + by + m_Places.Length) % m_Places.Length;
        });

        // ---- Showing ----

        void Describe()
        {
            var page = m_Mode switch { Mode.You => 1, Mode.Settings => 2, Mode.Controls => 3, Mode.Paused => 4, Mode.Done => 5, _ => 0 };
            for (var i = 0; i < m_Pages.Length; i++)
                m_Pages[i].gameObject.SetActive(i == page);
            (m_First, m_Back) = (null, null);
            switch (m_Mode)
            {
                case Mode.Menu: Home(); break;
                case Mode.You: You(); break;
                case Mode.Settings: Settings(); break;
                case Mode.Controls:
                    m_First = m_Back = () => Show(m_Under);
                    var with = Gamepad.current != null ? 2 : AtDesk ? 3 : 1;
                    for (var i = 0; i < s_Controls.Length; i++)
                        m_Caps[i].text = s_Controls[i].Split('|')[with];
                    break;
                case Mode.Paused:
                    (m_First, m_Back) = (() => Show(Mode.Playing), () => Show(Mode.Playing));
                    var free = m_Match.Rule.Mode == HunterMode.FreePlay;
                    m_Change.Root.SetActive(free && !m_Learning);
                    m_PauseNote.text = m_Learning ? "Learning to move" : $"{s_Modes[(int)m_Match.Rule.Mode]}, {m_Match.Place.Title}\n{(free ? "" : $"{Mathf.RoundToInt(m_Match.You.Points)} points so far")}";
                    break;
                case Mode.Done: End(); break;
            }
        }

        static bool AtDesk => !Application.isMobilePlatform && Keyboard.current != null;
        // What to press, by what is in your hands.
        string Do(string hands, string pad, string keys, string button) => Gamepad.current != null ? pad : AtDesk ? keys : m_Hands.Now == HunterHands.With.Button ? button : hands;

        static readonly string[] s_Controls =
        {
            "Run where you look|Pull an open hand towards you, again and again|Left stick, all the way|W A S D", "Go quietly|Pull slowly|Left stick, half way|Hold Ctrl", "Jump, and again off walls|Flick your hand up|A|Space",
            "Take, catch, doors|Close your hand on it|Right bumper|Left button", "Throw, or strike|Open it moving; swing your fist|Right trigger|Right button", "Your power|Two quick pinches|X or left bumper|Shift",
            "Shake free, once a round|Close your fist|B|F", "Whistle, or roar|Thumb up|Y|Q", "Turn|Swipe sideways|Right stick|Mouse",
        };

        void Home()
        {
            m_First = m_Save.Learned ? () => Play() : () => Play(true);
            m_Back = null;
            var next = m_Save.Next;
            m_Points.text = m_Save.Points == 0 ? "Everybody is as fast as everybody. Get away by where you go" : next == null ? $"{m_Save.Points:N0} points. Every monster is yours" : $"{m_Save.Points:N0} points. {next} at {HunterSave.Price(next):N0}";
            for (var i = 0; i < 4; i++)
                m_ModeKeys[i].Choose(i == m_Save.Mode);
            m_About.text = s_About[m_Save.Mode];
            m_PlaceName.text = Night ? $"Night {m_Save.Night} of {HunterMatch.Nights}, {Place.Title}" : Place.Title;
            m_Note.text = Night ? $"{Together(HunterMatch.Who(m_Save.Night))} {(HunterMatch.Who(m_Save.Night).Length > 1 ? "are" : "is")} in there" : Place.Known;
            m_YouKey.Label.text = Night ? $"You: {HunterCast.Furs[m_Save.Fur].name}, {HunterMatch.Powers[m_Save.Power].name}" : $"You: {HunterCast.Furs[m_Save.Fur].name}, {HunterMatch.Powers[m_Save.Power].name}. {(m_Save.Side == 1 ? "Always a monkey" : m_Save.Side == 2 ? "Always the monster, " + m_Save.Kind : "As a monster, " + m_Save.Kind)}";
            // Nobody is dropped into the dark without knowing how to run.
            m_GoKey.Label.text = m_Save.Learned ? Night ? $"Play night {m_Save.Night}" : "Play" : "Learn to run first, one minute";
            m_GoKey.Does = m_First;
            m_LearnKey.Label.text = m_Save.Learned ? "Learn" : "Skip it";
            m_LearnKey.Does = m_Save.Learned ? () => Play(true) : () => Play();
            m_TrailerKey.Root.SetActive(m_Trailer != null);
        }

        static string Together(string[] names)
        {
            var many = new List<string>();
            foreach (var name in names)
                if (!many.Contains(name))
                    many.Add(name == "Usher" ? Array.FindAll(names, n => n == name).Length > 1 ? "Two ushers" : many.Count == 0 ? "The usher" : "the usher" : name == "Screamer" ? many.Count == 0 ? "The Screamer" : "the Screamer" : name);
            return many.Count == 1 ? many[0] : string.Join(", ", many.GetRange(0, many.Count - 1)) + " and " + many[^1];
        }

        void You()
        {
            m_First = m_Back = () => Show(m_Match == null ? Mode.Menu : Mode.Paused);
            for (var i = 0; i < 3; i++)
                m_SideKeys[i].Choose(i == m_Save.Side);
            for (var i = 0; i < m_FurKeys.Length; i++)
                m_FurKeys[i].Selected = i == m_Save.Fur;
            for (var i = 0; i < 7; i++)
            {
                var kind = HunterCast.Monsters[i];
                var has = m_Save.Has(kind);
                m_PowerKeys[i].Choose(i == m_Save.Power);
                m_KindKeys[i].Choose(kind == m_Save.Kind);
                m_KindKeys[i].Label.text = has ? kind : $"{kind}\n<size=80%>{HunterSave.Price(kind):N0}</size>";
                m_KindKeys[i].Label.color = has ? BBTheme.OnSurface : BBTheme.Tertiary;
            }
            m_YouNote.text = $"{HunterMatch.Powers[m_Save.Power].name}: {HunterMatch.Powers[m_Save.Power].what}. {m_Save.Kind}: {HunterMatch.Does(m_Save.Kind)}";
        }

        void Settings()
        {
            m_First = m_Back = () => Show(m_Behind);
            m_SetNote.text = "Music: " + m_Sound.Credit;
            void Is(int row, string value, string note, Action does)
            {
                m_Rows[row].Value.text = value;
                m_Rows[row].Does = () =>
                {
                    if (row != 12)
                        m_Sure = false;
                    does();
                    Obey();
                    Describe();
                    m_SetNote.text = note;
                };
            }
            void Next(string key, int now, int count, int from = 0) => PlayerPrefs.SetInt(key, from + (now - from + 1) % count);
            static string Loud(int level) => level == 0 ? "Off" : level.ToString();
            Is(0, Loud(BBMusic.Level), "Music: " + m_Sound.Credit, () => BBMusic.Level = (BBMusic.Level + 1) % (BBMusic.Most + 1));
            Is(1, Loud(HunterSound.Effects), "Hands, doors and tools.", () =>
            {
                HunterSound.Effects = (HunterSound.Effects + 2) % 12;
                m_Sound.Tell("piece");
            });
            Is(2, Loud(HunterSound.Voices), "Screams, sobs and roars.", () =>
            {
                HunterSound.Voices = (HunterSound.Voices + 2) % 12;
                m_Sound.Play(Cue.Whimper, m_Core.Head.position + m_Core.Head.forward * 2f, 1f, null, m_Core.Head.position);
            });
            Is(3, Subtitles ? "On" : "Off", "Says what you hear, and from where.", () => PlayerPrefs.SetInt(k_Subtitles, Subtitles ? 0 : 1));
            Is(4, HunterBlood.Shown ? "On" : "Off", "Off: everybody is a soft toy, full of cotton.", () => HunterBlood.Shown = !HunterBlood.Shown);
            Is(5, Calm ? "Calm" : "Full", "From the next round, for everybody in it. Calm is about half as fast, and easier on the stomach.", () => PlayerPrefs.SetInt(k_Calm, Calm ? 0 : 1));
            Is(6, s_Edges[Edges], "Closes the edges of your view while you move fast. Helps against feeling sick.", () => Next(k_Edges, Edges, 3));
            Is(7, Smooth ? "Smooth" : "Steps", "Steps of 30 degrees are easier on the stomach.", () => PlayerPrefs.SetInt(k_Turning, Smooth ? 0 : 1));
            Is(8, s_Rivals[Rivals], "From the next round. How well the others see, hear and think.", () => Next(k_Rivals, Rivals, 3));
            Is(9, Monkeys.ToString(), "From the next round. In Night shift you are always four.", () => Next(k_Monkeys, Monkeys, 8, 3));
            Is(10, Monsters == 0 ? "As many as fit" : Monsters.ToString(), "In Hunt, from the next round. As many as fit: a second one from six monkeys on.", () => Next(k_Monsters, Monsters, 4));
            Is(11, Mic ? "On" : "Off", "On: your mouth moves as you speak, and they can hear you. Nothing is kept or sent.", () => PlayerPrefs.SetInt(k_Mic, Mic ? 0 : 1));
            Is(12, m_Sure ? "Press again" : "Clear", m_Sure ? "Cleared." : "This forgets your points, nights and monsters. Press again to clear them.", Forget);
        }

        void Forget()
        {
            if (!m_Sure)
            {
                m_Sure = true;
                return;
            }
            m_Sure = false;
            HunterSave.Forget();
            m_Save = new HunterSave { Learned = m_Save.Learned };
            if (m_Match == null)
            {
                Go(Place);
                Stand();
            }
        }

        void End()
        {
            m_Back = ToMenu;
            var match = m_Match;
            var you = match.You;
            var night = match.Rule.Mode == HunterMode.NightShift;
            m_Big.text = match.Won ? night ? "You got out" : match.Rule.Mode == HunterMode.Hunt && !you.Chosen ? "You lived" : "You won" : night ? "They kept you" : "You lost";
            m_Big.color = match.Won ? s_Good : s_Bad;
            m_EndNote.text = match.Rule.Mode switch
            {
                HunterMode.Shapeshifter => $"{(match.Shifter.You ? "You were" : match.Shifter.Name + " was")} the shapeshifter",
                HunterMode.NightShift => $"Night {match.Rule.Night}: {match.Got} of {match.Need} {match.Place.Pieces}, {match.Out} of 4 out",
                _ => match.MonkeysWon ? $"{match.Alive} {(match.Alive == 1 ? "monkey" : "monkeys")} left when the time ran out" : $"The last one went after {(int)match.Time / 60}:{(int)match.Time % 60:00}",
            };
            string names = "", fates = "", points = "";
            foreach (var player in match.Players)
            {
                if (player.Fake)
                    continue;
                var ink = player.You ? "F2BE73" : "F7F3EE";
                names += $"<color=#{ink}>{(player.You ? "You" : player.Name)}</color>\n";
                fates += $"<color=#{ink}>{Fate(player)}</color>\n";
                points += player.Monkey == player.Beast ? "\n" : $"<color=#{ink}>{Mathf.RoundToInt(player.Points)}</color>\n";
            }
            (m_Columns[0].text, m_Columns[1].text, m_Columns[2].text) = (names, fates, points);
            var opened = "";
            foreach (var kind in HunterCast.Monsters)
                if (m_Before < HunterSave.Price(kind) && m_Save.Has(kind))
                    opened = $"\n{kind} is yours now: {HunterMatch.Does(kind)}";
            m_EndPoints.text = $"{Mathf.RoundToInt(you.Points)} points, {m_Save.Points:N0} in all{opened}";
            if (opened != "")
                m_Sound.Tell("unlock");
            m_AgainKey.Label.text = !night ? "Again" : match.Won && match.Rule.Night < HunterMatch.Nights ? $"Night {m_Save.Night}" : match.Won ? "Play the last night again" : "Try again";
            m_First = () => Play();
        }

        static string Fate(HunterPlayer player)
        {
            var caught = player.Catches == 0 ? "" : $", caught {player.Catches}";
            if (player.Monkey == player.Beast)
                return "Lives here" + caught;
            if (player.Safe)
                return "Out of the door";
            if (player.Chosen)
                return player.Kind + caught;
            return player.Last == 0 ? "Alive" + caught : HunterMatch.Ways[(int)player.Last] + caught;
        }

        // ---- What you read while you play ----

        TMP_Text m_Clock, m_Count, m_Life, m_Power, m_Hint, m_Said, m_Sub;
        Image m_HintBack, m_SaidBack, m_SubBack;
        RectTransform m_PowerBar;
        float m_SaidFor, m_SubFor, m_HudYaw, m_HudSpeed, m_Shown;
        bool m_HudFollows;
        readonly List<(RectTransform root, TMP_Text text)> m_Tags = new();

        void BuildHud()
        {
            const float distance = 1.5f;
            m_Hud = BB.Canvas("Hunter display", m_Rig, new Vector2(700f, 330f), distance);
            var back = new Color(0.045f, 0.028f, 0.022f, 0.93f);
            BB.Surface("Back", m_Hud, new Vector2(0f, -120f), new Vector2(560f, 40f), back, 20f);
            TMP_Text Cell(float x, float wide) => Words(m_Hud, "", BBTheme.Type.Headline, x, -120f, wide, 32f);
            (m_Clock, m_Count, m_Life, m_Power) = (Cell(-230f, 76f), Cell(-116f, 146f), Cell(8f, 96f), Cell(168f, 214f));
            BB.Surface("Well", m_Hud, new Vector2(168f, -136f), new Vector2(204f, 4f), new Color(1f, 1f, 1f, 0.12f), 2f);
            m_PowerBar = BB.Surface("Ready", m_Hud, new Vector2(168f, -136f), new Vector2(204f, 4f), BBTheme.Primary, 2f).rectTransform;
            (Image, TMP_Text) Pill(float y, float high, BBTheme.Type type, Color ink) => (BB.Surface("Pill", m_Hud, new Vector2(0f, y), new Vector2(300f, high), back, high / 2f), Words(m_Hud, "", type, 0f, y, 690f, high, ink));
            (m_HintBack, m_Hint) = Pill(-72f, 38f, BBTheme.Type.Headline, BBTheme.AccentText);
            (m_SaidBack, m_Said) = Pill(128f, 50f, BBTheme.Type.Title1, BBTheme.OnSurface);
            (m_SubBack, m_Sub) = Pill(-158f, 30f, BBTheme.Type.Callout, s_Quiet);
            Over(m_Hud, 3950);

            m_Screen = BB.Canvas("Hunter trailer", m_Rig, new Vector2(960f, 600f), 2.6f);
            var film = new GameObject("Film", typeof(RectTransform)).AddComponent<RawImage>();
            film.transform.SetParent(m_Screen, false);
            film.raycastTarget = false;
            film.rectTransform.sizeDelta = new Vector2(960f, 540f);
            Words(m_Screen, "Any press or pinch to skip", BBTheme.Type.Callout, 0f, -290f, 500f, 24f, s_Quiet);
        }

        void Say(string text, float seconds = 2.2f) => (m_Said.text, m_SaidFor) = (text, seconds);

        // A sound in words, with where it came from. Only what matters: one at a time.
        void Subtitle(Cue cue, Vector3 at, HunterPlayer by)
        {
            if (!Subtitles || by?.You == true && cue != Cue.Saw)
                return;
            var what = cue switch
            {
                Cue.Growl => "A growl", Cue.Roar => "A roar", Cue.Bellow => "It bellows", Cue.Warn => "It breathes in", Cue.Saw => "A saw starts", Cue.Slam => "The floor shakes", Cue.Thump => "Heavy steps", Cue.Click => "Clicking", Cue.Rope => "A chain", Cue.Shout => "A shout", Cue.Pounce => "It leaps",
                Cue.Shriek => "Somebody screams", Cue.Break => "A door breaks", Cue.Door => "A door", Cue.Shutter => "The shutter falls", Cue.Boom => "It blows up", Cue.Fuse => "A fuse burns", Cue.Whistle => "A whistle", Cue.Stone => "Stone scrapes", Cue.Splash => "A splash", Cue.Bell => "The bell",
                _ => null,
            };
            var to = at - m_Eye;
            if (what == null || to.magnitude > 45f || m_SubFor > 1.1f && cue is Cue.Growl or Cue.Door or Cue.Shriek or Cue.Whistle or Cue.Thump)
                return;
            var turn = Mathf.DeltaAngle(m_Yaw + Level, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            var where = Mathf.Abs(to.y) > 2.6f ? to.y > 0f ? "above" : "below" : to.magnitude < 1.5f ? "here" : Mathf.Abs(turn) < 35f ? "ahead" : Mathf.Abs(turn) > 135f ? "behind you" : turn < 0f ? "left" : "right";
            (m_Sub.text, m_SubFor) = ($"{what}, {where}", 2.2f);
        }

        static void Fit(Image pill, TMP_Text text)
        {
            pill.enabled = text.text.Length > 0;
            pill.rectTransform.sizeDelta = new Vector2(text.preferredWidth + 36f, pill.rectTransform.sizeDelta.y);
        }

        void Hud(float dt)
        {
            Tags();
            if (m_Mode != Mode.Playing || m_Match == null)
                return;
            // Low in the view, coming along when you look away for long.
            m_HudYaw = BBFollow.Yaw(m_HudYaw, Level, 16f, ref m_HudFollows, ref m_HudSpeed, dt);
            // However fast you turn, it is never out of sight.
            m_HudYaw = Level + Mathf.Clamp(Mathf.DeltaAngle(Level, m_HudYaw), -20f, 20f);
            var turn = Quaternion.Euler(9f, m_HudYaw, 0f);
            m_Hud.SetLocalPositionAndRotation(turn * new Vector3(0f, 0f, 1.5f), turn);
            if ((m_SaidFor -= dt) <= 0f && m_Said.text.Length > 0)
                m_Said.text = "";
            if ((m_SubFor -= dt) <= 0f && m_Sub.text.Length > 0)
                m_Sub.text = "";
            Fit(m_SaidBack, m_Said);
            Fit(m_SubBack, m_Sub);
            m_PowerBar.sizeDelta = new Vector2(204f * m_Match.Ready(m_Match.You), 4f);
            if ((m_Shown -= dt) > 0f)
                return;
            m_Shown = 0.1f;
            var you = m_Match.You;
            var free = m_Match.Rule.Mode == HunterMode.FreePlay;
            var left = m_Match.Now switch { Phase.Play when !free => m_Match.Left, _ => 0f };
            m_Clock.text = left > 0f ? $"{(int)left / 60}:{(int)left % 60:00}" : "";
            m_Clock.color = left is > 0f and < 15f ? s_Bad : BBTheme.OnSurface;
            m_Count.text = m_Match.Rule.Mode switch { HunterMode.NightShift => $"{m_Match.Got} of {m_Match.Need} {m_Match.Place.Pieces}", HunterMode.FreePlay => "Free play", _ => $"{m_Match.Alive} alive" };
            var life = you.Life.Left;
            m_Life.text = you.IsBeast ? you.Kind : you.Ghost ? "Ghost" : you.Helper ? "Helper" : life > 0.99f ? "Unhurt" : life > 0.5f ? "Hurt" : "Badly hurt";
            m_Life.color = you.IsBeast || you.Ghost || you.Helper || life > 0.99f ? BBTheme.OnSurface : life > 0.5f ? BBTheme.Warning : s_Bad;
            m_Power.text = you.Ghost ? "" : m_Match.Offers(you);
            m_Power.color = m_Match.Ready(you) >= 1f ? BBTheme.OnSurface : BBTheme.Tertiary;
            m_Hint.text = m_Learning ? m_Task : Hint(you);
            Fit(m_HintBack, m_Hint);
        }

        // What would help most this moment.
        string Hint(HunterPlayer you)
        {
            var match = m_Match;
            switch (match.Now)
            {
                case Phase.Gather:
                    return match.Rule.Mode == HunterMode.Hunt ? "One of you is about to change" : "Remember who stands where";
                case Phase.Turn: return you.IsBeast ? "It is you" : "Run when it is dark";
                case Phase.Hide: return you.IsBeast ? $"Wait {Mathf.CeilToInt(5f - match.Clock)}" : "Get away from here";
                case Phase.Vote:
                    var seen = match.Pointed(you, m_Core.Head.forward);
                    return !you.Prey ? "" : match.Votes.TryGetValue(you, out var mine) ? $"You said {mine.Name}" : seen != null ? $"{seen.Name}?  {Do("Close your hand", "Right bumper", "Left button", "Tap")}" : "Look at the one you suspect";
                case Phase.Over: return "";
            }
            if (you.Mover.Now == HunterMover.State.Held)
                return you.Shaken ? "It won't let go again" : Do("Close your fist: shake free", "B: shake free", "F: shake free", "Tap: shake free");
            if (you.Life.Dead || you.Busy)
                return "";
            if (match.Dunk(you) is > 0 and var near)
                return near == 1 ? "Bring them to the hoop" : Do("Open your hand moving: dunk", "Right trigger: dunk", "Right button: dunk", "Tap: dunk");
            if (you.Mover.Victim != null && you.IsBeast && !AtDesk && m_Hands.Now == HunterHands.With.Hands)
                return "Swing your fist: finish it";
            if (you.Mover.Thing != null)
                return match.Touches(you) ?? Do("Open your hand moving: throw", "Right trigger: throw", "Right button: throw", "Tap: throw");
            if (match.Touches(you) is { } what)
                return $"{Do("Close your hand", "Right bumper", "Left button", "Tap")}: {what.ToLowerInvariant()}";
            if (you.IsBeast && match.Near(you))
                return $"{Do("Close your hand", "Right bumper", "Left button", "Tap")}: catch";
            if (you.Helper)
                return "Hold on to a monkey, or shriek when you see one";
            return match.Rule.Mode == HunterMode.NightShift && !you.Ghost ? Way(you) : "";
        }

        // Night Shift: the way to what is still missing.
        string Way(HunterPlayer you)
        {
            var match = m_Match;
            if (match.Showing)
                return Where("The way out", match.Place.Exit.center);
            if (match.Got == match.Need)
                return Where(Capital(match.Place.Desk), match.Place.Machine.position);
            HunterThing best = null;
            foreach (var thing in match.Place.Things)
                if (thing.Kind == HunterThing.Sort.Piece && thing.gameObject.activeSelf && !thing.Solid.isKinematic && (best == null || (thing.transform.position - you.At).sqrMagnitude < (best.transform.position - you.At).sqrMagnitude))
                    best = thing;
            return best == null ? "Your friends have the rest" : Where(match.Place.Piece, best.transform.position);
        }

        static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];

        string Where(string what, Vector3 at)
        {
            var to = at - m_Eye;
            var turn = Mathf.DeltaAngle(m_Yaw + Level, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            var where = Mathf.Abs(turn) < 25f ? "ahead" : Mathf.Abs(turn) > 140f ? "behind you" : turn < 0f ? "to the left" : "to the right";
            return $"{what}: {new Vector2(to.x, to.z).magnitude:0} m {where}{(to.y > 2f ? ", upstairs" : to.y < -4f ? ", downstairs" : "")}";
        }

        // Names over heads while you stand together, and who has how many votes.
        void Tags()
        {
            var used = 0;
            if (m_Match != null && m_Mode == Mode.Playing && m_Match.Now is Phase.Gather or Phase.Vote)
            {
                var seen = m_Match.Now == Phase.Vote ? m_Match.Pointed(m_Match.You, m_Core.Head.forward) : null;
                foreach (var player in m_Match.Players)
                {
                    if (player.You || !player.Prey || player.Fake)
                        continue;
                    if (used == m_Tags.Count)
                    {
                        var tag = BB.Canvas("Name", transform, new Vector2(150f, 34f), 2.6f);
                        BB.Surface("Back", tag, Vector2.zero, new Vector2(140f, 32f), new Color(0.045f, 0.028f, 0.022f, 0.9f), 16f);
                        m_Tags.Add((tag, Words(tag, "", BBTheme.Type.Headline, 0f, 0f, 140f, 32f)));
                        Over(tag, 3800);
                    }
                    var (root, text) = m_Tags[used++];
                    var many = 0;
                    foreach (var vote in m_Match.Votes.Values)
                        many += vote == player ? 1 : 0;
                    root.gameObject.SetActive(true);
                    root.SetPositionAndRotation(player.Mover.Body.HeadAt + Vector3.up * 0.42f, Quaternion.LookRotation(player.Mover.Body.HeadAt - m_Eye));
                    text.text = many > 0 ? $"{player.Name}  {many}" : player.Name;
                    text.color = player == seen ? BBTheme.AccentText : BBTheme.OnSurface;
                }
            }
            for (var i = used; i < m_Tags.Count; i++)
                m_Tags[i].root.gameObject.SetActive(false);
        }

        // ---- The first minute: you learn by doing it ----

        int m_Lesson;
        string m_Task = "";
        float m_Gone, m_Rested;

        void Teach()
        {
            m_Task = m_Lesson switch
            {
                0 => Do("Reach out, open hand, and pull the floor towards you. Again!", "Left stick: run where you look", "W: run. The mouse turns you", "Hold the button: run where you look"),
                1 => Do("Now slowly: quiet hands are not heard", "Half the stick: quiet hands are not heard", "Hold Ctrl and W: quiet hands are not heard", "This button can't go quietly. Run on"),
                2 => Do("Flick your hand up: jump", "A: jump", "Space: jump", "Tap: jump"),
                3 => Do("Run at a wall and flick up. Again off it", "Run at a wall and press A. Again off it", "Run at a wall and press Space. Again off it", "Run at a wall, let go and tap"),
                4 => Do("Look down: close your hand on it", "Look down: right bumper takes it", "Look down: left button takes it", "Look down and tap: you take it"),
                5 => Do("Open your hand while it moves: throw", "Right trigger: throw", "Right button: throw", "Tap: throw"),
                6 => Do("Two quick pinches: ", "X: ", "Shift: ", "Two quick taps: ") + HunterMatch.Powers[m_Save.Power].what.ToLowerInvariant(),
                7 => Do("If one takes you: close your fist, once a round. Now run!", "If one takes you: B, once a round. Now run!", "If one takes you: F, once a round. Now run!", "If one takes you: tap, once a round. Now run!"),
                _ => "",
            };
            (m_Gone, m_Rested, m_Laid) = (0f, 0f, 0f);
        }

        // Nobody is kept waiting by a move that doesn't come off: the next one, and this one some other time.
        const float k_Lesson = 14f;
        float m_Laid;

        // Something to take, before your feet, and there again if you went on.
        void Lay(float dt)
        {
            if (m_Lesson != 4 || (m_Laid -= dt) > 0f)
                return;
            m_Laid = 3f;
            var you = m_Match.You;
            var ahead = Vector3.ProjectOnPlane(m_Core.Head.forward, Vector3.up).normalized;
            if (m_Match.Touches(you) != null || ahead == Vector3.zero)
                return;
            for (var i = 0; i < 8; i++)
            {
                var at = you.At + Quaternion.Euler(0f, (i % 2 == 0 ? 22.5f : -22.5f) * i, 0f) * ahead * (you.Mover.Body.Reach * 0.8f);
                if (HunterMover.Blocked(you.At, at))
                    continue;
                foreach (var thing in m_Match.Place.Things)
                    if (thing.Kind == HunterThing.Sort.Toy && thing.gameObject.activeSelf && !thing.Solid.isKinematic)
                    {
                        thing.Put(at, Quaternion.identity);
                        return;
                    }
            }
        }

        void Passed()
        {
            m_Lesson++;
            m_Sound.Tell("piece");
            Say(m_Lesson == 7 ? "That is all of it" : "Good", 1.4f);
            Teach();
        }

        void Did(Cue cue)
        {
            if (m_Lesson == 2 && cue == Cue.Jump || m_Lesson == 5 && cue == Cue.Throw)
                Passed();
        }

        void Learn(float dt)
        {
            var mover = m_Match.You.Mover;
            var speed = Vector3.ProjectOnPlane(mover.Speed, Vector3.up).magnitude;
            m_Rested += dt;
            Lay(dt);
            if (m_Lesson < 7 && m_Rested > k_Lesson)
            {
                // Nothing taken, nothing to throw.
                m_Lesson += m_Lesson == 4 ? 2 : 1;
                Say("On to the next", 1.4f);
                Teach();
                return;
            }
            switch (m_Lesson)
            {
                case 0 when (m_Gone += speed * dt) > 9f:
                case 1 when (m_Gone += speed > 0.6f && (!m_Match.You.Ask.Move.Sprint || m_Hands.Now == HunterHands.With.Button) ? dt : 0f) > 1.6f:
                case 3 when mover.Now == HunterMover.State.Wall && (m_Gone += dt) > 0.12f:
                case 4 when mover.Thing != null:
                case 6 when m_Match.You.Rest > 0f:
                    Passed();
                    break;
                case 7 when m_Rested > 4.5f:
                    m_Save.Learned = true;
                    m_Save.Keep();
                    ToMenu();
                    break;
            }
        }
    }
}
