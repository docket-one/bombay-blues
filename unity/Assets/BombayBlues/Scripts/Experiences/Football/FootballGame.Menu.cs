using System;
using BombayBlues.UI;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BombayBlues.Experiences
{
    // The pages round a match. Both teams line up on the ground you are about to play, your player on your left and the
    // rivals' best on your right, with the page between them. One amber button on each page: the way on.
    public sealed partial class FootballGame
    {
        const float k_Wide = 680f, k_Inner = 620f;
        const int k_Comets = 6;                                 // our place on the sheet of badges
        static readonly Color s_Face = new(0.075f, 0.115f, 0.235f), s_Chosen = new(0.13f, 0.36f, 0.92f), s_Quiet = new(0.66f, 0.74f, 0.90f);
        static readonly Color s_WonAt = new(0.16f, 0.72f, 0.38f), s_LostAt = new(0.84f, 0.20f, 0.28f), s_DrawnAt = new(0.45f, 0.52f, 0.66f);
        static readonly string[] s_Grounds = { "Grass", "Neon city" }, s_Falls = { "Clear", "Rain", "Snow" };

        [SerializeField] Texture2D m_BadgeArt, m_LogoArt, m_BackArt, m_GroundArt;

        // A button with a face of our own blue, or amber for the one that matters.
        sealed class Key
        {
            public GameObject Root;
            public Image Face;
            public TMP_Text Label, Value;
            public Action Does;
            public void Choose(bool chosen) => Face.color = chosen ? s_Chosen : s_Face;
        }

        RectTransform m_Menu;
        readonly RectTransform[] m_Pages = new RectTransform[7];
        Action m_First;                                         // what A or Escape does without pointing
        bool m_LinedUp;
        FootballMotion[] m_Line;

        // Home
        Key m_Go, m_TrailerKey;
        TMP_Text m_Kicker, m_Middle, m_Ground, m_Rival;
        RawImage m_RivalBadge;
        readonly RawImage[] m_Path = new RawImage[6];
        readonly Image[] m_PathDot = new Image[6];
        readonly TMP_Text[] m_PathMark = new TMP_Text[6];
        TMP_Text m_Promise;
        // Quick match
        readonly RawImage[] m_GroundPicture = new RawImage[2];
        readonly Image[] m_GroundRing = new Image[2];
        readonly Key[] m_WeatherKeys = new Key[3], m_LevelKeys = new Key[3], m_MinuteKeys = new Key[4];
        // Settings
        readonly Key[] m_Rows = new Key[10];
        TMP_Text m_Note;
        // Pause, half-time and full time
        TMP_Text m_PauseScore, m_PauseNote, m_Result, m_Big, m_ResultRival, m_Next;
        RawImage m_PauseRival, m_ResultBadge;
        Image m_ResultPill;
        Key m_ResultGo, m_ResultSettings;
        readonly TMP_Text[] m_Ours = new TMP_Text[4], m_Theirs = new TMP_Text[4];
        readonly RectTransform[] m_OurBar = new RectTransform[4];
        readonly Image[] m_TheirBar = new Image[4];
        // Controls
        readonly TMP_Text[] m_Caps = new TMP_Text[8];

        // ---- Parts ----

        static TMP_Text Words(RectTransform on, string text, BBTheme.Type type, float x, float y, float wide, float high, Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.Center)
            => BB.Text("Words", on, text, type, new Vector2(x, y), new Vector2(wide, high), color ?? BBTheme.OnSurface, align);

        static RawImage Picture(RectTransform on, Texture2D art, float x, float y, float wide, float high)
        {
            var picture = new GameObject("Picture", typeof(RectTransform)).AddComponent<RawImage>();
            picture.transform.SetParent(on, false);
            picture.texture = art;
            picture.raycastTarget = false;
            picture.rectTransform.anchoredPosition = new Vector2(x, y);
            picture.rectTransform.sizeDelta = new Vector2(wide, high);
            return picture;
        }

        RawImage Badge(RectTransform on, int club, float x, float y, float size)
        {
            var badge = Picture(on, m_BadgeArt, x, y, size, size);
            Wear(badge, club);
            return badge;
        }

        static void Wear(RawImage badge, int club) => badge.uvRect = new Rect(club % 4 * 0.25f, club < 4 ? 0.5f : 0f, 0.25f, 0.5f);

        static int Number(FootballSeason.Club club) => Mathf.Max(0, Array.FindIndex(FootballSeason.Clubs, c => c.Name == club.Name));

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
            key.Label = Words(root, text, main ? BBTheme.Type.Title2 : BBTheme.Type.Callout, room, 0f, wide - 24f - 2f * room, high, ink);
            if (main)
                key.Label.fontStyle = FontStyles.Bold;          // thin dark letters wash out on amber
            if (icon != null)
                BB.Icon("Icon", root, icon, 22f, new Vector2(-wide / 2f + 27f, 0f), ink);
            return key;
        }

        // A setting: its name on the left, what it is now on the right.
        static Key Row(RectTransform on, string text, float x, float y, float wide)
        {
            var key = Press(on, text, x, y, wide, BBTheme.k_Target, null);
            key.Label.alignment = TextAlignmentOptions.Left;
            key.Label.color = s_Quiet;
            key.Value = Words((RectTransform)key.Root.transform, "", BBTheme.Type.Headline, 0f, 0f, wide - 32f, BBTheme.k_Target, null, TextAlignmentOptions.Right);
            return key;
        }

        // ---- Building ----

        void BuildMenu()
        {
            const float distance = 2.1f;
            m_Menu = BB.Canvas("GFC menu", transform, new Vector2(k_Wide, k_Wide * 832f / 1024f), distance);
            Above(m_Menu);
            m_Menu.gameObject.AddComponent<GazeCanvas>();
            m_Menu.localPosition = new Vector3(0f, -0.06f, distance);
            Picture(m_Menu, m_BackArt, 0f, 0f, k_Wide, k_Wide * 832f / 1024f);
            for (var i = 0; i < m_Pages.Length; i++)
                m_Pages[i] = BB.Group("Page " + i, m_Menu);
            BuildHome(m_Pages[0]);
            BuildQuick(m_Pages[1]);
            BuildSettings(m_Pages[2]);
            BuildControls(m_Pages[3]);
            BuildPause(m_Pages[4]);
            BuildResult(m_Pages[5]);
        }

        void BuildHome(RectTransform page)
        {
            Picture(page, m_LogoArt, 0f, 196f, 460f, 144f);
            var card = BB.Surface("Match", page, new Vector2(0f, 46f), new Vector2(k_Inner, 140f), new Color(0.045f, 0.075f, 0.165f), BBTheme.k_ShapeCard).rectTransform;
            Badge(card, k_Comets, -240f, 12f, 100f);
            Words(card, "Comets", BBTheme.Type.Headline, -240f, -52f, 140f, 24f);
            m_RivalBadge = Badge(card, 0, 240f, 12f, 100f);
            m_Rival = Words(card, "", BBTheme.Type.Headline, 240f, -52f, 140f, 24f);
            m_Kicker = Words(card, "", BBTheme.Type.Callout, 0f, 46f, 330f, 24f, s_Quiet);
            m_Middle = Words(card, "", BBTheme.Type.LargeTitle, 0f, 4f, 330f, 84f);
            m_Middle.fontSize = 46f;
            m_Ground = Words(card, "", BBTheme.Type.Callout, 0f, -42f, 330f, 24f, s_Quiet);
            m_Go = Press(page, "", 0f, -64f, k_Inner, 60f, PlaySeason, main: true);
            for (var i = 0; i < 6; i++)
            {
                var x = (i - 2.5f) * 104f;
                m_Path[i] = Badge(page, i, x, -128f, 48f);
                m_PathDot[i] = BB.Surface("Result", page, new Vector2(x + 26f, -142f), new Vector2(24f, 24f), s_DrawnAt, 12f);
                m_PathMark[i] = Words(m_PathDot[i].rectTransform, "", BBTheme.Type.Caption, 0f, 0f, 24f, 24f);
                if (i > 0)
                    BB.Surface("Way", page, new Vector2(x - 52f, -128f), new Vector2(26f, 3f), s_Face, 0f);
            }
            m_Promise = Words(page, "", BBTheme.Type.Callout, 0f, -171f, k_Inner, 22f, s_Quiet);
            Press(page, "Quick match", -232.5f, -221f, 155f, 58f, () => Show(Mode.Quick), "play");
            Press(page, "Settings", -77.5f + 0f, -221f, 145f, 58f, () => Options(Mode.Menu), "settings");
            m_TrailerKey = Press(page, "Trailer", 77.5f, -221f, 145f, 58f, PlayTrailer, "cinema");
            Press(page, "Home", 232.5f, -221f, 155f, 58f, Leave, "home");
        }

        void BuildQuick(RectTransform page)
        {
            Words(page, "Quick match", BBTheme.Type.Title1, 0f, 243f, k_Inner, 40f);
            for (var i = 0; i < 2; i++)
            {
                var ground = i;
                var x = (i - 0.5f) * 316f;
                m_GroundRing[i] = BB.Surface("Ring", page, new Vector2(x, 130f), new Vector2(312f, 179f), s_Chosen, 20f);
                var card = BB.Card(s_Grounds[i], page, new Vector2(x, 130f), new Vector2(304f, 171f), BBButton.Variant.Text, () => Choose(k_City, ground));
                var root = (RectTransform)card.transform;
                m_GroundPicture[i] = Picture(root, m_GroundArt, 0f, 0f, 304f, 171f);
                m_GroundPicture[i].transform.SetSiblingIndex(1);
                BB.Surface("Name back", root, new Vector2(-92f, -64f), new Vector2(104f, 28f), new Color(0.02f, 0.03f, 0.08f, 0.92f), 14f);
                Words(root, s_Grounds[i], BBTheme.Type.Callout, -92f, -64f, 104f, 28f);
            }
            void Choices(string name, float y, string[] texts, Key[] keys, string setting)
            {
                Words(page, name, BBTheme.Type.Headline, -250f, y, 120f, 30f, s_Quiet, TextAlignmentOptions.Left);
                var wide = (490f - (texts.Length - 1) * 8f) / texts.Length;
                for (var i = 0; i < texts.Length; i++)
                {
                    var pick = i;
                    keys[i] = Press(page, texts[i], -180f + wide / 2f + i * (wide + 8f), y, wide, 52f, () => Choose(setting, pick));
                }
            }
            Choices("Weather", 5f, s_Falls, m_WeatherKeys, k_Weather);
            Choices("Rivals", -55f, s_Levels, m_LevelKeys, k_Level);
            Choices("Each half", -115f, Array.ConvertAll(s_Minutes, m => m + " min"), m_MinuteKeys, k_Minutes);
            Press(page, "Back", -230f, -214f, 160f, 60f, () => Show(Mode.Menu), "back");
            Press(page, "Kick off", 85f, -214f, 450f, 60f, PlayQuick, main: true);
        }

        void BuildSettings(RectTransform page)
        {
            Words(page, "Settings", BBTheme.Type.Title1, 0f, 243f, k_Inner, 40f);
            var names = new[] { "Camera", "Running bounce", "Aim with", "Each half", "Offside", "Pulse shot", "Music", "Effects", "Controls", "Season" };
            for (var i = 0; i < names.Length; i++)
                m_Rows[i] = Row(page, names[i], (i % 2 - 0.5f) * 314f, 180f - i / 2 * 64f, 306f);
            m_Note = Words(page, "", BBTheme.Type.Callout, 0f, -140f, k_Inner, 44f, s_Quiet);
            Press(page, "Done", 0f, -214f, k_Inner, 60f, () => Show(m_Behind), main: true);
        }

        void BuildControls(RectTransform page)
        {
            Words(page, "Controls", BBTheme.Type.Title1, 0f, 243f, k_Inner, 40f);
            var does = new[] { "Run", "Sprint", "Pass, or call for it", "Long pass", "Shoot", "Skill or tackle", "Pulse, then its moment", "Camera" };
            for (var i = 0; i < does.Length; i++)
            {
                var y = 192f - i * 46f;
                if (i % 2 == 0)
                    BB.Surface("Band", page, new Vector2(0f, y), new Vector2(k_Inner, 44f), new Color(0.045f, 0.075f, 0.165f), 12f);
                Words(page, does[i], BBTheme.Type.Body, -170f, y, 250f, 40f, null, TextAlignmentOptions.Left);
                m_Caps[i] = Words(page, "", BBTheme.Type.Headline, 130f, y, 330f, 40f, new Color(0.55f, 0.80f, 1f), TextAlignmentOptions.Right);
            }
            Press(page, "Done", 0f, -214f, k_Inner, 60f, () => Show(m_Under), main: true);
        }

        void BuildPause(RectTransform page)
        {
            Words(page, "Paused", BBTheme.Type.Title1, 0f, 243f, k_Inner, 40f);
            Badge(page, k_Comets, -200f, 142f, 110f);
            m_PauseRival = Badge(page, 0, 200f, 142f, 110f);
            m_PauseScore = Words(page, "", BBTheme.Type.LargeTitle, 0f, 146f, 280f, 90f);
            m_PauseScore.fontSize = 68f;
            m_PauseNote = Words(page, "", BBTheme.Type.Callout, 0f, 68f, k_Inner, 24f, s_Quiet);
            Press(page, "Resume", 0f, 10f, k_Inner, 64f, () => Show(Mode.Playing), main: true);
            Press(page, "Restart", -210f, -66f, 200f, 64f, Again, "restart");
            Press(page, "Settings", 0f, -66f, 200f, 64f, () => Options(Mode.Paused), "settings");
            Press(page, "Controls", 210f, -66f, 200f, 64f, () => ShowControls(Mode.Paused), "arcade");
            Press(page, "Leave match", -157.5f, -142f, 305f, 64f, ToMenu, "back");
            Press(page, "Home", 157.5f, -142f, 305f, 64f, Leave, "home");
        }

        void BuildResult(RectTransform page)
        {
            m_ResultPill = BB.Surface("Result", page, new Vector2(0f, 240f), new Vector2(200f, 40f), s_Chosen, 20f);
            m_Result = Words(m_ResultPill.rectTransform, "", BBTheme.Type.Title2, 0f, 0f, 190f, 40f);
            Badge(page, k_Comets, -210f, 156f, 124f);
            Words(page, "Comets", BBTheme.Type.Headline, -210f, 80f, 200f, 26f);
            m_ResultBadge = Badge(page, 0, 210f, 156f, 124f);
            m_ResultRival = Words(page, "", BBTheme.Type.Headline, 210f, 80f, 200f, 26f);
            m_Big = Words(page, "", BBTheme.Type.LargeTitle, 0f, 150f, 260f, 110f);
            m_Big.fontSize = 88f;
            var names = new[] { "Shots", "Passes", "Tackles", "Saves" };
            for (var i = 0; i < 4; i++)
            {
                var y = 38f - i * 36f;
                Words(page, names[i], BBTheme.Type.Callout, 0f, y + 8f, 200f, 22f, s_Quiet);
                m_Ours[i] = Words(page, "", BBTheme.Type.Headline, -270f, y, 60f, 30f, null, TextAlignmentOptions.Left);
                m_Theirs[i] = Words(page, "", BBTheme.Type.Headline, 270f, y, 60f, 30f, null, TextAlignmentOptions.Right);
                m_TheirBar[i] = BB.Surface("Theirs", page, new Vector2(0f, y - 9f), new Vector2(440f, 6f), Color.white, 3f);
                m_OurBar[i] = BB.Surface("Ours", page, new Vector2(0f, y - 9f), new Vector2(220f, 6f), new Color(0.25f, 0.60f, 1f), 3f).rectTransform;
            }
            m_Next = Words(page, "", BBTheme.Type.Callout, 0f, -112f, k_Inner, 24f, s_Quiet);
            m_ResultGo = Press(page, "", 0f, -158f, k_Inner, 58f, null, main: true);
            m_ResultSettings = Press(page, "Settings", -157.5f, -226f, 305f, 56f, () => Options(m_Mode), "settings");
            Press(page, "Menu", 157.5f, -226f, 305f, 56f, ToMenu, "back");
        }

        // ---- Showing ----

        Mode m_Under;

        void ShowControls(Mode from)
        {
            m_Under = from;
            Show(Mode.Controls);
        }

        int Page => m_Mode switch { Mode.Quick => 1, Mode.Settings => 2, Mode.Controls => 3, Mode.Paused => 4, Mode.Half or Mode.Done => 5, _ => 0 };

        static string Sky(bool city, Weather weather) => s_Grounds[city ? 1 : 0] + ", " + s_Falls[(int)weather].ToLowerInvariant();

        void Describe()
        {
            for (var i = 0; i < m_Pages.Length; i++)
                m_Pages[i].gameObject.SetActive(i == Page);
            switch (m_Mode)
            {
                case Mode.Menu: Home(); break;
                case Mode.Quick: Quick(); break;
                case Mode.Settings: Settings(); break;
                case Mode.Controls:
                    m_First = () => Show(m_Under);
                    for (var i = 0; i < m_Caps.Length; i++)
                        m_Caps[i].text = s_Controls[i].Split('|')[UnityEngine.InputSystem.Gamepad.current != null ? 0 : AtDesk ? 1 : 2];
                    break;
                case Mode.Paused:
                    m_First = () => Show(Mode.Playing);
                    m_PauseScore.text = $"{m_Match.HomeGoals} : {m_Match.AwayGoals}";
                    Wear(m_PauseRival, Number(m_Club));
                    m_PauseNote.text = !m_InSeason ? "Quick match" : m_Match.Half >= 2 ? "Leave now and the second half waits for you" : "Season match. Saved from half-time on";
                    break;
                case Mode.Half:
                case Mode.Done: Result(); break;
            }
        }

        static readonly string[] s_Controls =
        {
            "Left stick|W A S D|Raise a hand and push", "Right trigger|Shift|Push further", "A|J or Space|Quick pinch", "Right shoulder|L|Pinch, looking far",
            "Hold B|Hold K|Hold a pinch", "X|I|Swipe", "Y|U|Close your fist, then open it", "Right stick click|V|In Settings",
        };

        void Home()
        {
            m_First = PlaySeason;
            var season = m_Season;
            var clubs = FootballSeason.Clubs;
            var club = clubs[Mathf.Min(season.Round, clubs.Length - 1)];
            m_RivalBadge.gameObject.SetActive(!season.Over);
            Wear(m_RivalBadge, Number(club));
            m_Rival.text = season.Over ? "" : club.Name;
            m_Kicker.text = season.Over ? "Season complete" : season.Halfway ? $"Match {season.Round + 1} of {clubs.Length}, half-time" : $"Match {season.Round + 1} of {clubs.Length}";
            m_Middle.text = season.Over ? $"{season.Points} points" : season.Halfway ? $"{season.HalfHome} : {season.HalfAway}" : "vs";
            m_Ground.text = season.Over ? $"Your best is {season.Best}" : Sky(club.City, club.Weather);
            m_Go.Label.text = season.Over ? "New season" : season.Halfway ? "Play the second half" : season.Round == 0 ? "Start the season" : "Continue the season";
            for (var i = 0; i < clubs.Length; i++)
            {
                var played = i < season.Round;
                var how = played && i < season.Results.Length ? season.Results[i] : ' ';
                m_Path[i].color = played || i == season.Round ? Color.white : new Color(0.34f, 0.38f, 0.48f);
                m_PathDot[i].gameObject.SetActive(played && how != ' ');
                m_PathDot[i].color = how == 'W' ? s_WonAt : how == 'L' ? s_LostAt : s_DrawnAt;
                m_PathMark[i].text = how.ToString();
            }
            m_Promise.text = !season.HasRedLocal ? "Win two matches to earn the Red Local shot" : season.Yours == 0 ? "No goals of your own yet" : season.Yours == 1 ? "1 goal of your own this season" : $"{season.Yours} goals of your own this season";
            m_TrailerKey.Root.SetActive(m_Trailer != null);
        }

        void Quick()
        {
            m_First = PlayQuick;
            for (var i = 0; i < 2; i++)
            {
                m_GroundPicture[i].uvRect = new Rect((int)Falling / 3f, i == 0 ? 0.5f : 0f, 1f / 3f, 0.5f);
                m_GroundRing[i].color = City == (i == 1) ? BBTheme.Primary : Color.clear;
            }
            void Mark(Key[] keys, int now)
            {
                for (var i = 0; i < keys.Length; i++)
                    keys[i].Choose(i == now);
            }
            Mark(m_WeatherKeys, (int)Falling);
            Mark(m_LevelKeys, Level);
            Mark(m_MinuteKeys, Array.IndexOf(s_Minutes, Minutes));
        }

        void Settings()
        {
            m_First = () => Show(m_Behind);
            void Set(int row, string value, string note, Action does)
            {
                m_Rows[row].Value.text = value;
                m_Rows[row].Does = () =>
                {
                    if (row != 9)
                        m_Sure = false;
                    does();
                    Describe();
                    m_Note.text = note;
                };
            }
            void Next(string key, int now, int count) => PlayerPrefs.SetInt(key, (now + 1) % count);
            m_Note.text = "Music: " + m_Sound.Credit;
            Set(0, m_Camera == View.Pro ? "Pro" : "Your eyes", "Pro follows behind your player. Your eyes puts you in their boots.", NextCamera);
            Set(1, s_Bounces[Bounce], "How much your view rises and falls as you run in Your eyes.", () => Next(k_Bounce, Bounce, 3));
            Set(2, AimByEyes ? "Your look" : "Stick", "Where passes and shots go.", () => Next(k_Aim, AimByEyes ? 0 : 1, 2));
            Set(3, $"{Minutes} min", "From the next match.", () => Next(k_Minutes, Array.IndexOf(s_Minutes, Minutes), 4));
            var offside = PlayerPrefs.GetInt(k_Offside, 0);
            Set(4, offside == 1 ? "On" : "Off", "From the next match.", () => Next(k_Offside, offside, 2));
            var red = PlayerPrefs.GetInt(k_Shot, 0) == 1 && m_Season.HasRedLocal;
            Set(5, red ? "Red Local" : "Monsoon Dive", m_Season.HasRedLocal ? "Monsoon Dive climbs, then drops. Red Local is flat, and the fastest." : "Win two season matches to earn Red Local: flat, and the fastest.", () =>
            {
                if (m_Season.HasRedLocal)
                    PlayerPrefs.SetInt(k_Shot, red ? 0 : 1);
                m_Match.RedLocal = m_Season.HasRedLocal && !red;
            });
            Set(6, BBMusic.Level == 0 ? "Off" : BBMusic.Level.ToString(), "Music: " + m_Sound.Credit, () => BBMusic.Level = (BBMusic.Level + 1) % (BBMusic.Most + 1));
            Set(7, FootballSound.Effects == 0 ? "Off" : FootballSound.Effects.ToString(), "The ball, the crowd and the weather.", () =>
            {
                FootballSound.Effects = (FootballSound.Effects + 2) % 12;
                m_Sound.Play(FootballSound.Cue.Kick, m_Core.Head.position + m_Core.Head.forward);
            });
            m_Rows[8].Value.text = "Show";
            m_Rows[8].Does = () => ShowControls(Mode.Settings);
            Set(9, m_Sure ? "Sure?" : "Clear", m_Sure ? "" : "This forgets your season and the shot you earned. Press again to clear it.", Clear);
        }

        void Result()
        {
            var match = m_Match;
            var (ours, theirs, done) = (match.HomeGoals, match.AwayGoals, m_Mode == Mode.Done);
            m_Result.text = !done ? "Half-time" : ours > theirs ? "Won" : ours < theirs ? "Lost" : "Drawn";
            m_ResultPill.color = !done ? s_Chosen : ours > theirs ? s_WonAt : ours < theirs ? s_LostAt : s_DrawnAt;
            m_Big.text = $"{ours} : {theirs}";
            Wear(m_ResultBadge, Number(m_Club));
            m_ResultRival.text = m_Club.Name;
            var counts = new[] { match.Shots, match.Passes, match.Tackles, match.Saves };
            for (var i = 0; i < 4; i++)
            {
                var (a, b) = (counts[i][0], counts[i][1]);
                m_Ours[i].text = a.ToString();
                m_Theirs[i].text = b.ToString();
                var part = a + b == 0 ? 0.5f : Mathf.Clamp((float)a / (a + b), 0.02f, 0.98f);
                m_OurBar[i].sizeDelta = new Vector2(440f * part, 6f);
                m_OurBar[i].anchoredPosition = new Vector2(-220f + 220f * part, m_OurBar[i].anchoredPosition.y);
                m_TheirBar[i].color = m_Club.Pulse;
            }
            var yours = m_YourGoals == 0 ? "No goals of your own" : m_YourGoals == 1 ? "1 goal of your own" : $"{m_YourGoals} goals of your own";
            m_Next.text = !done || !m_InSeason ? yours : m_Season.Over ? $"{yours}. Season complete with {m_Season.Points} points" : $"{yours}. Next: {FootballSeason.Clubs[m_Season.Round].Name}";
            m_ResultGo.Label.text = !done ? "Second half" : !m_InSeason ? "Play again" : m_Season.Over ? "New season" : "Next match";
            m_ResultGo.Does = m_First = !done ? SecondHalf : m_InSeason ? PlaySeason : PlayQuick;
        }

        // ---- The teams behind the page ----

        // Lined up on the ground of the match to come, so choosing it is seeing it.
        void LineUp(bool season)
        {
            season &= !m_Season.Over;
            var club = season ? FootballSeason.Clubs[m_Season.Round] : Opponent;
            if (m_Line == null)
            {
                m_Line = new FootballMotion[14];
                for (var i = 0; i < 14; i++)
                    m_Line[i] = new FootballMotion(i);
            }
            var was = (m_LinedUp, m_InSeason, m_Club.Name);
            (m_LinedUp, m_InSeason, m_Club) = (true, season, club);
            if (was != (true, season, club.Name))
            {
                m_Dark = 1f;
                m_View.Clear();
                m_View.Dress(club.Pulse);
                m_Bowl.SetColor(s_Away, Color.Lerp(club.Pulse, new Color(0.8f, 0.05f, 0.22f), 0.35f));
                int left = 1, right = 1;
                for (var i = 0; i < 14; i++)
                {
                    var home = i < 7;
                    // The first of each side stands forward; the rest go back in a slanting line.
                    var place = i % 7 == m_Match.Yours ? 0 : home ? left++ : right++;
                    var deep = place == 0 ? 2.75f : 3.7f + place * 1.15f;
                    var turn = (place == 0 ? 33.5f : place % 2 == 0 ? 39f : 31f) * Mathf.Deg2Rad;
                    var at = s_LineEye + new Vector3((home ? -1f : 1f) * Mathf.Tan(turn) * deep, 0f, deep);
                    at.y = 0f;
                    var motion = m_Line[i];
                    motion.Position = at;
                    motion.Velocity = Vector3.zero;
                    motion.Heading = Mathf.Atan2(s_LineEye.x - at.x, s_LineEye.z - at.z) * Mathf.Rad2Deg + (home ? -14f : 14f);
                    motion.LookAt = s_LineEye;
                    var figure = m_View.Figures[i];
                    figure.Motion = motion;
                    figure.Pulse = place == 0 ? 0.10f : 0f;       // lit suits, faces clear of flame
                    figure.Body.Pose(motion, 0f);
                }
                m_View.Cut();
                Settle();
            }
            Stage();
        }

        static readonly Vector3 s_LineEye = new(0f, 1.62f, -9f);

        void Stand(float dt)
        {
            foreach (var motion in m_Line)
                motion.Step(dt, Vector3.zero, motion.Heading);
            var ball = m_Match.Ball;
            ball.Position = m_Line[m_Match.Yours].Position + new Vector3(0.42f, BallFlight.Radius, -0.34f);
            ball.Velocity = Vector3.zero;
            m_View.Ball = ball;
            m_View.Flying = false;
            m_View.Charge = m_View.Streak = m_View.Pillar = 0f;
            m_View.Cheer = 0.35f;
            m_View.Step(dt);
        }
    }
}
