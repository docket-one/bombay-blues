using System.Collections;
using System.Collections.Generic;
using BombayBlues.UI;
using BombayBlues.World;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BombayBlues.Shell
{
    // The launcher (Bible V3 BB-02, docs/design.md 3.3): a curved band of artwork tiles, 42 degrees wide at
    // 2 m and 6 degrees below eye level, four across and two down, opened where you're looking and
    // world-locked there. Each tile is its own small canvas on the arc, facing you, so the band curves
    // round you like a wall of posters. Over it, a greeting in the display face. While it's open the
    // penthouse dims 35%.
    //   Top level: Cinema, Arcade, Escape, Memories, Your room, Settings (and Phone apps and Record once
    //   they're built: design.md 1.1, no "coming soon" tiles). A category with nothing in it is hidden.
    //   Arcade and Escape open a page of their experiences, with a back button.
    //   Settings opens a glass panel in the band's place.
    // Logs [Launcher].
    public class BBLauncher : MonoBehaviour
    {
        public const float k_Distance = 2.0f;
        const float k_Pitch = -6f;
        const float k_WidthDegrees = 42f;
        const int k_Columns = 4;
        const float k_GapDegrees = 1.4f;
        const float k_Stagger = 0.04f;

        // A tile's size in dp at the launcher's distance; square art over a title strip.
        static float TileDegrees => (k_WidthDegrees - (k_Columns - 1) * k_GapDegrees) / k_Columns;
        static float DegreesToDp(float degrees) => 2f * k_Distance * Mathf.Tan(degrees * Mathf.Deg2Rad / 2f) /
                                                  BBTheme.DpToMeters(1f, k_Distance);

        public struct Tile
        {
            public string Title;
            public string Line;
            public Sprite Art;
            public System.Action Open;
        }

        DemoManager m_Demos;
        Transform m_Root;
        RectTransform m_Header;
        TMP_Text m_Greeting;
        TMP_Text m_Subtitle;
        BBButton m_Back;
        RectTransform m_Settings;
        readonly List<RectTransform> m_Tiles = new();
        Tile[] m_TopLevel;
        Vector3 m_Center;
        float m_Yaw;
        bool m_Open;
        string m_Page = "";

        public bool IsOpen => m_Open;

        // Settings page actions, set by the shell.
        public System.Action Recenter;
        public System.Action ScanHeadset;
        public System.Action ToggleHands;
        public System.Func<bool> HandsOn;

        public void Initialize(DemoManager demos, Tile[] topLevel)
        {
            m_Demos = demos;
            m_TopLevel = topLevel;
            m_Root = new GameObject("Launcher").transform;
            m_Root.SetParent(transform, false);
            BuildHeader();
            BuildSettings();
        }

        // Opens facing yaw from center; the page resets to the top level.
        public void Open(Vector3 center, float yaw)
        {
            m_Center = center;
            m_Yaw = yaw;
            m_Open = true;
            BBEnvironment.SetDim(BBEnvironment.k_LauncherDim);
            ShowPage("", m_TopLevel, null);
            Debug.Log($"[Launcher] Opened at heading {yaw:F0}");
        }

        public void Close()
        {
            if (!m_Open)
                return;
            m_Open = false;
            BBEnvironment.SetDim(0f);
            BBFade.Hide(m_Header.gameObject);
            BBFade.Hide(m_Settings.gameObject);
            foreach (var tile in m_Tiles)
                BBFade.Hide(tile.gameObject);
            Debug.Log("[Launcher] Closed");
        }

        // A category page: its experiences from the catalog, in catalog order.
        public void OpenCategory(string category, string title)
        {
            var tiles = new List<Tile>();
            foreach (var entry in m_Demos.Catalog.Demos)
            {
                if (entry.Category != category)
                    continue;
                var e = entry;
                tiles.Add(new Tile { Title = e.Title, Line = e.Tagline, Art = e.Art, Open = () => m_Demos.Enter(e) });
            }
            ShowPage(category, tiles.ToArray(), title);
        }

        public bool HasCategory(string category)
        {
            if (m_Demos == null || m_Demos.Catalog == null)
                return false;
            foreach (var entry in m_Demos.Catalog.Demos)
                if (entry.Category == category)
                    return true;
            return false;
        }

        public DemoCatalog.Entry First(string category)
        {
            foreach (var entry in m_Demos.Catalog.Demos)
                if (entry.Category == category)
                    return entry;
            return null;
        }

        public void OpenSettings()
        {
            m_Page = "settings";
            foreach (var tile in m_Tiles)
                BBFade.Hide(tile.gameObject);
            SetHeader("Settings", "Comfort, controls and your headset", back: true);
            BBPlace.Around(m_Settings, m_Center, m_Yaw, k_Pitch - 4f, k_Distance);
            BBFade.Show(m_Settings.gameObject);
            RefreshSettings();
            Debug.Log("[Launcher] Settings");
        }

        void ShowPage(string page, Tile[] tiles, string title)
        {
            m_Page = page;
            BBFade.Hide(m_Settings.gameObject);
            foreach (var tile in m_Tiles)
                Destroy(tile.gameObject);
            m_Tiles.Clear();
            if (title == null)
                SetHeader(Greeting(System.DateTime.Now.Hour), "Bombay Blues", back: false);
            else
                SetHeader(title, tiles.Length == 1 ? "1 to choose from" : $"{tiles.Length} to choose from", back: true);
            StartCoroutine(Build(tiles));
        }

        IEnumerator Build(Tile[] tiles)
        {
            var rows = Mathf.CeilToInt(tiles.Length / (float)k_Columns);
            var tileDeg = TileDegrees;
            for (var i = 0; i < tiles.Length; i++)
            {
                var row = i / k_Columns;
                var inRow = Mathf.Min(k_Columns, tiles.Length - row * k_Columns);
                var column = i % k_Columns;
                // Rows that aren't full are centred.
                var yawOffset = (column - (inRow - 1) / 2f) * (tileDeg + k_GapDegrees);
                var pitch = k_Pitch + ((rows - 1) / 2f - row) * (tileDeg + k_GapDegrees);
                var tile = BuildTile(tiles[i]);
                BBPlace.Around(tile, m_Center, m_Yaw + yawOffset, pitch, k_Distance);
                m_Tiles.Add(tile);
            }
            // The entrance (design.md 7.3): copies of one element 40 ms apart, top-left first.
            foreach (var tile in m_Tiles)
            {
                if (!m_Open)
                    yield break;
                BBFade.Show(tile.gameObject);
                yield return new WaitForSecondsRealtime(k_Stagger);
            }
        }

        static string Greeting(int hour) => hour < 5 ? "Good night" : hour < 12 ? "Good morning" : hour < 17 ? "Good afternoon" : "Good evening";

        void SetHeader(string title, string subtitle, bool back)
        {
            m_Greeting.text = title;
            m_Subtitle.text = subtitle;
            m_Back.gameObject.SetActive(back);
            // Above the two rows of tiles.
            var top = k_Pitch + TileDegrees + 3.5f;
            BBPlace.Around(m_Header, m_Center, m_Yaw, top, k_Distance);
            BBFade.Show(m_Header.gameObject);
        }

        void BuildHeader()
        {
            var width = DegreesToDp(k_WidthDegrees);
            m_Header = BB.Canvas("Launcher Header", m_Root, new Vector2(width, 64f), k_Distance);
            m_Header.gameObject.AddComponent<GazeCanvas>();
            m_Back = BB.IconButton("Back", m_Header, "chevron-left", BBButton.Variant.Tonal, new Vector2(-width / 2f + 28f, 0f), Back);
            m_Greeting = BB.Text("Greeting", m_Header, "", BBTheme.Type.Title1, new Vector2(64f / 2f, 10f), new Vector2(width - 64f, 40f),
                alignment: TextAlignmentOptions.Left);
            m_Subtitle = BB.Text("Subtitle", m_Header, "", BBTheme.Type.Callout, new Vector2(64f / 2f, -22f), new Vector2(width - 64f, 22f),
                BBTheme.OnSurfaceVariant, TextAlignmentOptions.Left);
            m_Header.gameObject.SetActive(false);
        }

        void Back()
        {
            BBSound.Play(BBSound.Event.PanelClose, m_Header.position);
            ShowPage("", m_TopLevel, null);
        }

        // A tile: the art with rounded corners, a dark fade at its foot under the title and line, lifting
        // and glowing amber when the cursor is on it.
        RectTransform BuildTile(Tile tile)
        {
            var size = DegreesToDp(TileDegrees);
            var canvas = BB.Canvas(tile.Title, m_Root, new Vector2(size, size), k_Distance);
            canvas.gameObject.AddComponent<GazeCanvas>();
            var open = tile.Open;
            var title = tile.Title;
            var button = BB.Card("Tile", canvas, Vector2.zero, new Vector2(size, size), BBButton.Variant.Text, () =>
            {
                Debug.Log($"[Launcher] Open {title}");
                open?.Invoke();
            });
            var rect = (RectTransform)button.transform;
            // Under the state layer: the art, masked to the card's corners.
            var mask = BB.Surface("Art Mask", rect, Vector2.zero, new Vector2(size, size), Color.white, BBTheme.k_ShapeCard);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            mask.transform.SetSiblingIndex(1);
            var art = BB.Surface("Art", mask.rectTransform, Vector2.zero, new Vector2(size, size), Color.white, 0f);
            art.sprite = tile.Art;
            art.color = tile.Art != null ? Color.white : BBTheme.SurfaceContainerHigh;
            var shade = BB.Surface("Shade", mask.rectTransform, new Vector2(0f, -size * 0.3f), new Vector2(size, size * 0.4f), Color.white, 0f);
            shade.sprite = BBShapes.FadeUp;
            shade.color = new Color(0.06f, 0.04f, 0.03f, 0.92f);
            var hasLine = !string.IsNullOrEmpty(tile.Line);
            BB.Text("Title", rect, tile.Title, BBTheme.Type.Headline, new Vector2(0f, -size / 2f + (hasLine ? 34f : 22f)),
                new Vector2(size - 20f, 24f), alignment: TextAlignmentOptions.BottomLeft);
            if (hasLine)
            {
                var line = BB.Text("Line", rect, tile.Line, BBTheme.Type.Caption, new Vector2(0f, -size / 2f + 14f),
                    new Vector2(size - 20f, 20f), BBTheme.OnSurfaceVariant, TextAlignmentOptions.BottomLeft);
                line.textWrappingMode = TextWrappingModes.NoWrap;
            }
            // The rim that lights amber on hover (BBStateLayer's lift plays with it).
            var rim = BB.Surface("Hover Rim", rect, Vector2.zero, new Vector2(size + 6f, size + 6f), BBTheme.AccentGlow,
                BBTheme.k_ShapeCard + 3f);
            rim.transform.SetSiblingIndex(0);
            rim.color = new Color(BBTheme.AccentText.r, BBTheme.AccentText.g, BBTheme.AccentText.b, 0.9f);
            rect.gameObject.AddComponent<BBHoverGlow>().Initialize(button.Button, rim);
            canvas.gameObject.SetActive(false);
            return canvas;
        }

        // Settings: a list on glass, where the tiles were.
        void BuildSettings()
        {
            var size = new Vector2(DegreesToDp(30f), 360f);
            m_Settings = BB.Canvas("Settings", m_Root, size, k_Distance, BBTheme.SurfaceContainer, BBTheme.k_ShapePanel);
            m_Settings.gameObject.AddComponent<GazeCanvas>();
            var width = size.x - 32f;
            var y = size.y / 2f - 16f - BB.k_ListItemHeight / 2f;
            Row("recenter", "Recenter", "Make where you look forward", ref y, width, () => Recenter?.Invoke());
            m_HandsRow = Row("hand", "Hands", "", ref y, width, () => { ToggleHands?.Invoke(); RefreshSettings(); });
            m_SoundsRow = Row("volume", "Interface sounds", "", ref y, width, () =>
            {
                BBSound.Enabled = !BBSound.Enabled;
                BBSound.Play(BBSound.Enabled ? BBSound.Event.ToggleOn : BBSound.Event.ToggleOff);
                RefreshSettings();
            });
            Row("eye", "Headset", "Scan your viewer's QR code", ref y, width, () => ScanHeadset?.Invoke());
            Row("profile", "About", $"Bombay Blues {Application.version}", ref y, width, null);
            m_Settings.gameObject.SetActive(false);
        }

        (BBButton item, TMP_Text supporting) m_HandsRow;
        (BBButton item, TMP_Text supporting) m_SoundsRow;

        (BBButton item, TMP_Text supporting) Row(string icon, string title, string supporting, ref float y, float width, System.Action onClick)
        {
            var row = BB.ListItem(title, m_Settings, icon, new Vector2(0f, y), width, onClick != null ? () => onClick() : null);
            row.item.Text = title;
            row.supporting.text = supporting;
            y -= BB.k_ListItemHeight + 4f;
            return row;
        }

        void RefreshSettings()
        {
            var hands = HandsOn == null || HandsOn();
            m_HandsRow.supporting.text = hands ? "On: point and pinch" : "Off: look and tap";
            m_SoundsRow.supporting.text = BBSound.Enabled ? "On" : "Off";
        }
    }
}
