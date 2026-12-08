using System.Collections;
using System.Collections.Generic;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BombayBlues.Shell
{
    // Home (design.md 3.3): two glass windows, world-locked at the zero frame, 1.75 m away and 5 degrees
    // below eye level, a 4 degree gap between them, each facing the user. Nothing here follows the
    // head. The left window is ours and needs no screen share: Library, Explore and Settings pages.
    // The right window is Phone apps. Built at runtime from the catalog. Logs [Home].
    public class BBHome : MonoBehaviour
    {
        // Sized so both windows sit inside the comfort cone (35 degrees either side; design.md 3.2).
        static readonly Vector2 k_WindowSize = new(420f, 340f);
        const float k_Distance = BBTheme.k_PanelDistance;
        const float k_Pitch = BBTheme.k_PanelPitch;
        const float k_GapDegrees = 4f;
        const float k_HeaderHeight = 64f;
        const float k_Padding = 16f;
        static readonly Vector2 k_TileSize = new(120f, 116f);
        const float k_TileGap = 10f;

        // The launch bundle still to come, shown honestly as coming (plan M4), never as a fake launch.
        static readonly (string title, string icon, string line)[] k_Coming =
        {
            ("Balloon Pop", "celebration", "Pop balloons with a pinch"),
            ("Cinema", "theaters", "Your videos on a giant screen"),
            ("Teleport", "travel_explore", "Stand inside famous places"),
            ("Penalty", "sports_soccer", "Take the winning kick"),
            ("Rain Room", "water_drop", "Relax under the monsoon"),
        };

        DemoManager m_Demos;
        Transform m_Root;
        RectTransform m_Left;
        RectTransform m_Right;
        BBButton[] m_Tabs;
        readonly List<RectTransform> m_Pages = new();
        int m_Page;
        bool m_Shown;

        public enum Page
        {
            Library,
            Explore,
            Settings,
        }

        // Opened from the Settings page.
        public event System.Action RecenterRequested;
        public event System.Action HeadsetSetupRequested;

        public void Initialize(DemoManager demos)
        {
            m_Demos = demos;
            m_Root = new GameObject("Home Windows").transform;
            m_Root.SetParent(transform, false);
            BuildLeft();
            BuildRight();
            ShowPage(Page.Library);
            m_Root.gameObject.SetActive(false);
        }

        // Puts the windows at the zero frame: the user's position and heading as the countdown ended.
        public void PlaceAt(Vector3 center, float yaw)
        {
            var width = BBTheme.DpToMeters(k_WindowSize.x, k_Distance);
            var offset = BBPlace.Degrees(width, k_Distance) / 2f + k_GapDegrees / 2f;
            BBPlace.Around(m_Left, center, yaw - offset, k_Pitch, k_Distance);
            BBPlace.Around(m_Right, center, yaw + offset, k_Pitch, k_Distance);
            Debug.Log($"[Home] Windows placed at heading {yaw:F0}, {offset * 2f:F0} degrees apart");
        }

        // The build-in (design.md 7, onboarding moment): left window, then right, 120 ms apart.
        public void Show(bool reveal)
        {
            if (m_Shown && !reveal)
                return;
            m_Shown = true;
            m_Root.gameObject.SetActive(true);
            StartCoroutine(Reveal());
        }

        public void Hide()
        {
            if (!m_Shown)
                return;
            m_Shown = false;
            BBFade.Hide(m_Left.gameObject);
            BBFade.Hide(m_Right.gameObject);
        }

        IEnumerator Reveal()
        {
            m_Left.gameObject.SetActive(false);
            m_Right.gameObject.SetActive(false);
            BBFade.Show(m_Left.gameObject);
            yield return new WaitForSecondsRealtime(0.12f);
            BBFade.Show(m_Right.gameObject);
        }

        public void ShowPage(Page page)
        {
            m_Page = (int)page;
            for (var i = 0; i < m_Pages.Count; i++)
                m_Pages[i].gameObject.SetActive(i == m_Page);
            for (var i = 0; i < m_Tabs.Length; i++)
                m_Tabs[i].Selected = i == m_Page;
        }

        // A window: the glass canvas, clickable by the hand cursor (GazeCanvas), with a header.
        static RectTransform Window(string name, Transform parent, string title, string icon)
        {
            var window = BB.Canvas(name, parent, k_WindowSize, k_Distance, BBTheme.SurfaceContainer, BBTheme.k_ShapePanel);
            window.gameObject.AddComponent<GazeCanvas>();
            var top = k_WindowSize.y / 2f - k_HeaderHeight / 2f;
            BB.Icon("Title Icon", window, icon, 22f, new Vector2(-k_WindowSize.x / 2f + k_Padding + 14f, top), BBTheme.AccentText);
            BB.Text("Title", window, title, BBTheme.Type.TitleMedium, new Vector2(-k_WindowSize.x / 2f + k_Padding + 36f + 90f, top),
                new Vector2(180f, 28f), alignment: TextAlignmentOptions.Left);
            return window;
        }

        void BuildLeft()
        {
            m_Left = Window("Bombay Blues Window", m_Root, "Bombay Blues", "auto_awesome");
            var top = k_WindowSize.y / 2f - k_HeaderHeight / 2f;
            m_Tabs = BB.Segments("Tabs", m_Left, new[] { "Library", "Explore", "Settings" }, new Vector2(k_WindowSize.x / 2f - k_Padding - 117f, top),
                76f, i => ShowPage((Page)i));
            var body = new Vector2(k_WindowSize.x - 2f * k_Padding, k_WindowSize.y - k_HeaderHeight - k_Padding);
            var bodyCenter = new Vector2(0f, -k_HeaderHeight / 2f + k_Padding / 2f - k_Padding / 2f);
            m_Pages.Add(BuildLibrary(BB.Group("Library", m_Left, bodyCenter, body), body));
            m_Pages.Add(BuildExplore(BB.Group("Explore", m_Left, bodyCenter, body), body));
            m_Pages.Add(BuildSettings(BB.Group("Settings", m_Left, bodyCenter, body), body));
        }

        RectTransform BuildLibrary(RectTransform page, Vector2 size)
        {
            var tiles = new List<(string title, string icon, string line, bool ready, System.Action open)>();
            if (m_Demos != null && m_Demos.Catalog != null)
            {
                foreach (var entry in m_Demos.Catalog.Demos)
                {
                    var e = entry;
                    tiles.Add((e.Title, string.IsNullOrEmpty(e.Icon) ? "auto_awesome" : e.Icon, e.Tagline, true, () => m_Demos.Enter(e)));
                }
            }
            foreach (var (title, icon, line) in k_Coming)
            {
                var t = title;
                tiles.Add((title, icon, line, false, () => BBToasts.Show("schedule", $"{t} is coming in the next update")));
            }

            const int columns = 3;
            var gridWidth = columns * k_TileSize.x + (columns - 1) * k_TileGap;
            for (var i = 0; i < tiles.Count && i < 6; i++)
            {
                var (title, icon, line, ready, open) = tiles[i];
                var column = i % columns;
                var row = i / columns;
                var position = new Vector2(-gridWidth / 2f + k_TileSize.x / 2f + column * (k_TileSize.x + k_TileGap),
                    size.y / 2f - k_TileSize.y / 2f - row * (k_TileSize.y + k_TileGap));
                Tile(page, title, icon, ready ? "Open" : "Coming soon", ready, position, open);
            }
            return page;
        }

        // A library tile: an icon in a squircle, the title, and whether it opens or is coming.
        static void Tile(RectTransform parent, string title, string icon, string status, bool ready, Vector2 position, System.Action open)
        {
            var tile = BB.Card(title, parent, position, k_TileSize, ready ? BBButton.Variant.Tonal : BBButton.Variant.Text, () => open());
            var rect = (RectTransform)tile.transform;
            var art = BB.Surface("Art", rect, new Vector2(0f, 22f), new Vector2(52f, 52f),
                ready ? BBTheme.Primary : BBTheme.SurfaceContainerHighest, BBTheme.k_ShapeSmall);
            BB.Icon("Icon", art.rectTransform, icon, 28f, Vector2.zero, ready ? BBTheme.OnPrimary : BBTheme.OnSurfaceVariant);
            BB.Text("Name", rect, title, BBTheme.Type.LabelLarge, new Vector2(0f, -20f), new Vector2(k_TileSize.x - 12f, 22f));
            BB.Text("Status", rect, status, BBTheme.Type.BodyMedium, new Vector2(0f, -40f), new Vector2(k_TileSize.x - 12f, 20f),
                ready ? BBTheme.AccentText : BBTheme.OnSurfaceVariant);
        }

        static RectTransform BuildExplore(RectTransform page, Vector2 size)
        {
            BB.Icon("Icon", page, "explore", 40f, new Vector2(0f, 60f), BBTheme.AccentText);
            BB.Text("Headline", page, "Explore arrives soon", BBTheme.Type.TitleMedium, new Vector2(0f, 14f), new Vector2(size.x, 28f));
            BB.Text("Body", page, "Featured worlds, festival skies and a daily Teleport will appear here.", BBTheme.Type.BodyMedium,
                new Vector2(0f, -30f), new Vector2(size.x - 48f, 48f), BBTheme.OnSurfaceVariant);
            return page;
        }

        RectTransform BuildSettings(RectTransform page, Vector2 size)
        {
            var width = size.x;
            var y = size.y / 2f - BB.k_ListItemHeight / 2f;
            Row(page, "my_location", "Recenter", "Make where you look forward", new Vector2(0f, y), width, () => RecenterRequested?.Invoke());
            y -= BB.k_ListItemHeight + 4f;
            Row(page, "headset", "Headset", "Scan your viewer's QR code", new Vector2(0f, y), width, () => HeadsetSetupRequested?.Invoke());
            y -= BB.k_ListItemHeight + 4f;
            var sounds = Row(page, "volume_up", "UI sounds", BBSound.Enabled ? "On" : "Off", new Vector2(0f, y), width, null);
            sounds.item.Button.onClick.AddListener(() =>
            {
                BBSound.Enabled = !BBSound.Enabled;
                sounds.supporting.text = BBSound.Enabled ? "On" : "Off";
                BBSound.Play(BBSound.Enabled ? BBSound.Event.ToggleOn : BBSound.Event.ToggleOff);
            });
            y -= BB.k_ListItemHeight + 4f;
            Row(page, "info", "About", $"Bombay Blues {Application.version}", new Vector2(0f, y), width, null);
            return page;
        }

        static (BBButton item, TMP_Text supporting) Row(RectTransform parent, string icon, string title, string supporting, Vector2 position,
            float width, System.Action onClick)
        {
            var row = BB.ListItem(title, parent, icon, position, width, onClick != null ? () => onClick() : null);
            row.item.Text = title;
            row.supporting.text = supporting;
            return row;
        }

        void BuildRight()
        {
            m_Right = Window("Phone Apps Window", m_Root, "Phone apps", "phone_android");
            BB.Icon("Icon", m_Right, "smartphone", 40f, new Vector2(0f, 50f), BBTheme.AccentText);
            BB.Text("Headline", m_Right, "Your phone's apps, here", BBTheme.Type.TitleMedium, new Vector2(0f, 4f),
                new Vector2(k_WindowSize.x - 48f, 28f));
            BB.Text("Body", m_Right, "Watch your installed apps live in VR. Arrives in the next build.", BBTheme.Type.BodyMedium,
                new Vector2(0f, -40f), new Vector2(k_WindowSize.x - 64f, 48f), BBTheme.OnSurfaceVariant);
        }
    }
}
