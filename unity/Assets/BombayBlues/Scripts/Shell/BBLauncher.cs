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
    // The launcher (Bible V3 BB-02, docs/design.md 3.3): a band of wide artwork tiles on smoked glass, 64
    // degrees wide at 2 m and 6 degrees below eye level, four across and two down, opened where you're
    // looking and world-locked there. The sizes match the old probe's on the phone's screen (founder,
    // 11 Dec). Each tile is its own small canvas on the arc, facing you, so the band curves round you like
    // a wall of posters; one flat glass panel sits just behind them. Over it, a greeting in the display
    // face. While it's open the penthouse dims 50%.
    //   Top level: Cinema, Escapes, Memories, Your room, Settings (and Phone apps and Record once
    //   they're built: design.md 1.1, no "coming soon" tiles). A category with nothing in it is hidden.
    //   Escapes opens a page of its experiences, with a back button.
    //   Settings opens a glass panel in the band's place.
    // Logs [Launcher].
    public class BBLauncher : MonoBehaviour
    {
        public const float k_Distance = 2.0f;
        const float k_Pitch = -6f;
        const float k_WidthDegrees = 64f;
        const int k_Columns = 4;
        const float k_GapDegrees = 1.6f;
        const float k_TileAspect = 9f / 16f;
        const float k_Stagger = 0.04f;
        // Type sizes in dp (tokens space3d.launcher).
        const float k_TileTitleDp = 28f;
        const float k_TileLineDp = 20f;
        const float k_GreetingDp = 44f;
        const float k_SubtitleDp = 22f;
        const float k_HeaderDp = 100f;
        // The glass sits a little behind the tiles and reaches past them by this much on every side.
        const float k_GlassDistance = k_Distance + 0.12f;
        const float k_GlassMarginDegrees = 2.2f;

        // A tile's size in degrees: 16:9, art filling it, the name on a fade at its foot.
        static float TileDegrees => (k_WidthDegrees - (k_Columns - 1) * k_GapDegrees) / k_Columns;
        static float TileHeightDegrees => TileDegrees * k_TileAspect;
        // The header's centre, above two rows of tiles centred on k_Pitch.
        static float HeaderPitch => k_Pitch + TileHeightDegrees + k_GapDegrees / 2f + 1f + DpToDegrees(k_HeaderDp) / 2f;
        static float DpToDegrees(float dp) => 2f * Mathf.Atan(BBTheme.DpToMeters(dp, k_Distance) / 2f / k_Distance) * Mathf.Rad2Deg;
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
        BBWindow window;
        Vector3 localCentre;
        public BBWindow Window => window;
        public bool Room { get; private set; }
        public void SetRoom(bool value)
        {
            Room = value;
            m_Glass.GetComponent<Image>().color = value ? new Color(.045f,.065f,.10f,.63f) : BBTheme.SurfaceContainer;
        }

        void Layout(Transform child, Vector3 centre, float yaw, float pitch, float distance)
        {
            BBPlace.Around(child, centre, yaw, pitch, distance);
            if (!Room) return;
            // Reapply the dragged or pinned group transform when switching pages.
            var local = transform.InverseTransformPoint(child.position);
            var rotation = Quaternion.Inverse(transform.rotation) * child.rotation;
            child.SetLocalPositionAndRotation(local, rotation);
        }

        void ResetWindow()
        {
            if (Room) return;
            window.Restore();
            m_Root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            localCentre = m_Root.InverseTransformPoint(m_Center + BBPlace.Direction(m_Yaw, k_Pitch) * k_Distance);
        }
        RectTransform m_Header;
        TMP_Text m_Greeting;
        TMP_Text m_Subtitle;
        BBButton m_Back;
        RectTransform m_Settings;
        RectTransform m_Glass;
        readonly List<RectTransform> m_Tiles = new();
        BBButton m_PrevPage;
        BBButton m_NextPage;
        Tile[] m_CategoryTiles;
        string m_CategoryTitle;
        int m_CategoryIndex;
        const int k_PageSize = k_Columns * 2;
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

        // topLevel is called once the catalog is set, since its tiles ask HasCategory.
        public void Initialize(DemoManager demos, System.Func<Tile[]> topLevel)
        {
            m_Demos = demos;
            m_TopLevel = topLevel();
            m_Root = new GameObject("Launcher").transform;
            m_Root.SetParent(transform, false);
            window = m_Root.gameObject.AddComponent<BBWindow>();
            window.GroupCentre = () => m_Root.TransformPoint(localCentre);
            window.Page = step =>
            {
                var button = step > 0 ? m_NextPage : m_PrevPage;
                if (button.gameObject.activeInHierarchy) SetCategoryPage(m_Page, m_CategoryIndex + step);
            };
            BuildGlass();
            BuildHeader();
            BuildSettings();
            Debug.Log($"[Launcher] {m_TopLevel.Length} top-level tiles");
        }

        // Opens facing yaw from center; the page resets to the top level.
        public void Open(Vector3 center, float yaw)
        {
            window.Restore();
            m_Root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            localCentre = m_Root.InverseTransformPoint(center + BBPlace.Direction(yaw, k_Pitch) * k_Distance);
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
            if (detail) Destroy(detail.gameObject);
            BBEnvironment.SetDim(0f);
            BBFade.Hide(m_Glass.gameObject);
            BBFade.Hide(m_Header.gameObject);
            BBFade.Hide(m_Settings.gameObject);
            foreach (var tile in m_Tiles)
                BBFade.Hide(tile.gameObject);
            Debug.Log("[Launcher] Closed");
        }

        // A category page: its experiences from the catalog, in catalog order.
        public void OpenCategory(string category, string title, int initialPage = 0)
        {
            var tiles = new List<Tile>();
            foreach (var entry in m_Demos.Catalog.Demos)
            {
                if (category == "+" ? !StoreFiles.Ready(entry.Id) : category != "*" && entry.Category != category)
                    continue;
                var e = entry;
                tiles.Add(new Tile { Title = e.Title, Line = e.Tagline, Art = e.Art, Open = () => { if (category == "*" || category == "+") Details(e); else m_Demos.Enter(e); } });
            }
            if (tiles.Count == 0)
            {
                if (m_Open && category == "+")
                    ShowPage("+", new[] { new Tile { Title = "Open Store", Line = "No apps installed yet", Art = BBArt.Tile("cinema"), Open = () => OpenCategory("*", "Store") } }, "Library");
                else if (m_Open) ShowPage("", m_TopLevel, null);
                return;
            }
            m_CategoryTiles = tiles.ToArray();
            m_CategoryTitle = title;
            SetCategoryPage(category, initialPage);
        }

        void SetCategoryPage(string category, int index)
        {
            if (!m_Open || m_CategoryTiles == null || m_CategoryTiles.Length == 0)
                return;
            var count = Mathf.CeilToInt(m_CategoryTiles.Length / (float)k_PageSize);
            m_CategoryIndex = Mathf.Clamp(index, 0, count - 1);
            var from = m_CategoryIndex * k_PageSize;
            var visible = new Tile[Mathf.Min(k_PageSize, m_CategoryTiles.Length - from)];
            System.Array.Copy(m_CategoryTiles, from, visible, 0, visible.Length);
            var subtitle = count > 1 ? $"Page {m_CategoryIndex + 1} / {count} · {m_CategoryTiles.Length} experiences" : null;
            ShowPage(category, visible, m_CategoryTitle, subtitle);
            m_PrevPage.gameObject.SetActive(m_CategoryIndex > 0);
            m_NextPage.gameObject.SetActive(m_CategoryIndex + 1 < count);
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
            ResetWindow();
            window.Confirm = null;
            m_Page = "settings";
            // Settings has its own glass.
            BBFade.Hide(m_Glass.gameObject);
            foreach (var tile in m_Tiles)
                BBFade.Hide(tile.gameObject);
            SetHeader("Settings", "Comfort, controls and your headset", back: true);
            Layout(m_Settings, m_Center, m_Yaw, k_Pitch - 4f, k_Distance);
            BBFade.Show(m_Settings.gameObject);
            RefreshSettings();
            Debug.Log("[Launcher] Settings");
        }

        RectTransform detail;
        void Details(DemoCatalog.Entry entry)
        {
            StopAllCoroutines();
            ResetWindow();
            window.Confirm = null;
            m_Page = "detail";
            foreach (var tile in m_Tiles) BBFade.Hide(tile.gameObject);
            BBFade.Hide(m_Glass.gameObject);
            SetHeader(entry.Title, entry.Tagline, true);
            detail = BB.Canvas("App detail", m_Root, new Vector2(740,390), k_Distance, BBTheme.SurfaceContainer, BBTheme.k_ShapePanel);
            detail.gameObject.AddComponent<GazeCanvas>();
            Layout(detail, m_Center, m_Yaw, k_Pitch, k_Distance);
            var art = BB.Surface("Artwork", detail, new Vector2(-195,62), new Vector2(300,170), Color.white, BBTheme.k_ShapeCard);
            art.sprite = entry.Art;
            var summary = BB.Text("Description", detail, entry.Description, BBTheme.Type.Callout, new Vector2(148,90), new Vector2(336,150));
            var indicator = BB.Text("Progress", detail, "", BBTheme.Type.Caption, new Vector2(0,-50), new Vector2(700,55));
            string action = "";
            bool confirm = false;
            var primary = BB.Button("Action", detail, "Checking", BBButton.Variant.Filled, new Vector2(-210,-125), () => {
                if (action == "open") m_Demos.Enter(entry);
                else if (action != "") StoreFiles.Request(entry.Id, action);
            }, width: 190);
            var open = BB.Button("Play", detail, "Open", BBButton.Variant.Tonal, new Vector2(0,-125), () => m_Demos.Enter(entry), width: 178);
            window.Confirm = () =>
            {
                if (m_Open && m_Page == "detail" && action == "open" && primary.Interactable) m_Demos.Enter(entry);
            };
            BBButton remove = null;
            remove = BB.Button("Remove", detail, "Remove", BBButton.Variant.Tonal, new Vector2(210,-125), () => {
                if (confirm) StoreFiles.Request(entry.Id, "remove");
                confirm = !confirm;
                remove.Text = confirm ? "Confirm" : "Remove";
            }, width: 190);
            StartCoroutine(Poll());
            IEnumerator Poll()
            {
                while (m_Open && m_Page == "detail")
                {
                    var item = StoreFiles.Request(entry.Id);
                    var running = entry.Id == StoreFiles.Active;
                    if (!string.IsNullOrEmpty(item.description)) summary.text = item.description;
                    (action, primary.Text) = item.state switch
                    {
                        "available" => ("install", "Install"),
                        "installed" => ("open", "Open"),
                        "update" => ("install", "Update"),
                        "downloading" => ("pause", "Pause"),
                        "paused" => ("resume", "Resume"),
                        "failed" => ("resume", "Retry"),
                        "incompatible" => ("", "Unsupported"),
                        _ => ("refresh", "Refresh")
                    };
                    primary.Interactable = !running && action != "";
                    open.gameObject.SetActive(item.Installed && !running && action != "open");
                    remove.gameObject.SetActive(!running && (item.Installed || item.state == "paused" || item.state == "failed"));
                    indicator.text = running ? "Currently open" : item.message + (item.total > 0 ?
                        $"   ·   {item.bytes / 1e6:F1} / {item.total / 1e6:F1} MB" : "") + (item.version > 0 ? $"   ·   v{item.version}" : "");
                    yield return new WaitForSecondsRealtime(.45f);
                }
            }
        }

        void ShowPage(string page, Tile[] tiles, string title, string subtitle = null)
        {
            StopAllCoroutines(); // A page switch can interrupt the staggered tile entrance.
            ResetWindow();
            window.Confirm = null;
            m_Page = page;
            if (detail) Destroy(detail.gameObject);
            BBFade.Hide(m_Settings.gameObject);
            if (m_Open)
                ShowGlass(tiles.Length);
            foreach (var tile in m_Tiles)
                Destroy(tile.gameObject);
            m_Tiles.Clear();
            if (title == null)
                SetHeader(Room ? "Your Room" : Greeting(System.DateTime.Now.Hour),
                    Room ? "Pinch and drag this bar to move" : "Bombay Blues", back: false);
            else
                SetHeader(title, subtitle ?? (tiles.Length == 1 ? "1 to choose from" : $"{tiles.Length} to choose from"), back: true);
            StartCoroutine(Build(tiles));
        }

        IEnumerator Build(Tile[] tiles)
        {
            var tileDeg = TileDegrees;
            var tileHeightDeg = TileHeightDegrees;
            for (var i = 0; i < tiles.Length; i++)
            {
                var row = i / k_Columns;
                var inRow = Mathf.Min(k_Columns, tiles.Length - row * k_Columns);
                var column = i % k_Columns;
                // Rows that aren't full are centred; the rows fill from the top of the glass.
                var yawOffset = (column - (inRow - 1) / 2f) * (tileDeg + k_GapDegrees);
                var pitch = k_Pitch + (0.5f - row) * (tileHeightDeg + k_GapDegrees);
                var tile = BuildTile(tiles[i]);
                Layout(tile, m_Center, m_Yaw + yawOffset, pitch, k_Distance);
                m_Tiles.Add(tile);
            }
            // The entrance (design.md 7.3): copies of one element 40 ms apart, top-left first.
            foreach (var tile in m_Tiles)
            {
                if (!m_Open)
                    yield break;
                BBFade.Show(tile.gameObject);
                if (!BBFade.ReduceMotion) yield return new WaitForSecondsRealtime(k_Stagger);
            }
        }

        static string Greeting(int hour) => hour < 5 ? "Good night" : hour < 12 ? "Good morning" : hour < 17 ? "Good afternoon" : "Good evening";

        void SetHeader(string title, string subtitle, bool back)
        {
            m_PrevPage.gameObject.SetActive(false);
            m_NextPage.gameObject.SetActive(false);
            m_Greeting.text = title;
            m_Subtitle.text = subtitle;
            m_Back.gameObject.SetActive(back);
            // Above the two rows of tiles, on the glass.
            Layout(m_Header, m_Center, m_Yaw, HeaderPitch, k_Distance);
            BBFade.Show(m_Header.gameObject);
        }

        void BuildHeader()
        {
            var width = DegreesToDp(k_WidthDegrees);
            m_Header = BB.Canvas("Launcher Header", m_Root, new Vector2(width, k_HeaderDp), k_Distance);
            m_Header.gameObject.AddComponent<GazeCanvas>();
            m_Header.gameObject.AddComponent<Image>().color = Color.clear;
            m_Back = BB.IconButton("Back", m_Header, "chevron-left", BBButton.Variant.Tonal, new Vector2(-width / 2f + 28f, 0f), Back);
            m_PrevPage = BB.IconButton("Previous page", m_Header, "chevron-left", BBButton.Variant.Tonal,
                new Vector2(width / 2f - 88f, 0f), () => SetCategoryPage(m_Page, m_CategoryIndex - 1));
            m_NextPage = BB.IconButton("Next page", m_Header, "chevron-right", BBButton.Variant.Tonal,
                new Vector2(width / 2f - 28f, 0f), () => SetCategoryPage(m_Page, m_CategoryIndex + 1));
            m_Greeting = BB.Text("Greeting", m_Header, "", BBTheme.Type.Title1, new Vector2(72f / 2f, 16f), new Vector2(width - 72f, 56f),
                alignment: TextAlignmentOptions.Left);
            m_Greeting.fontSize = k_GreetingDp;
            m_Subtitle = BB.Text("Subtitle", m_Header, "", BBTheme.Type.Callout, new Vector2(72f / 2f, -30f), new Vector2(width - 72f, 30f),
                BBTheme.OnSurfaceVariant, TextAlignmentOptions.Left);
            m_Subtitle.fontSize = k_SubtitleDp;
            m_Header.gameObject.SetActive(false);
        }

        // One panel of smoked glass behind the header and both rows of tiles, so the art and names read
        // against it rather than against the bright city (design.md 3.3).
        void BuildGlass()
        {
            var top = HeaderPitch + DpToDegrees(k_HeaderDp) / 2f + k_GlassMarginDegrees / 2f;
            var bottom = k_Pitch - TileHeightDegrees - k_GapDegrees / 2f - k_GlassMarginDegrees;
            var size = new Vector2(DegreesToDp(k_WidthDegrees + 2f * k_GlassMarginDegrees), DegreesToDp(top - bottom));
            m_Glass = BB.Canvas("Launcher Glass", m_Root, size, k_GlassDistance, BBTheme.SurfaceContainer, BBTheme.k_ShapePanel);
            m_Glass.gameObject.SetActive(false);
        }

        void ShowGlass(int count)
        {
            var top = HeaderPitch + DpToDegrees(k_HeaderDp) / 2f + k_GlassMarginDegrees / 2f;
            var bottom = k_Pitch - TileHeightDegrees - k_GapDegrees / 2f - k_GlassMarginDegrees;
            // Fit the background to the visible rows so a smaller catalog reveals more of Home.
            if (count <= k_Columns)
                bottom += TileHeightDegrees + k_GapDegrees;
            m_Glass.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, DegreesToDp(top - bottom));
            Layout(m_Glass, m_Center, m_Yaw, (top + bottom) / 2f, k_GlassDistance);
            BBFade.Show(m_Glass.gameObject);
        }

        public bool TryBack()
        {
            if (!m_Open || m_Page == "") return false;
            Back();
            return true;
        }

        public void TurnPage(int step) => window.Page?.Invoke(step);

        void Back()
        {
            BBSound.Play(BBSound.Event.PanelClose, m_Header.position);
            ShowPage("", m_TopLevel, null);
        }

        // A tile: the art with rounded corners, a dark fade at its foot under the title and line, lifting
        // and glowing amber when the cursor is on it.
        RectTransform BuildTile(Tile tile)
        {
            var width = DegreesToDp(TileDegrees);
            var height = DegreesToDp(TileHeightDegrees);
            var size = new Vector2(width, height);
            var canvas = BB.Canvas(tile.Title, m_Root, size, k_Distance);
            canvas.gameObject.AddComponent<GazeCanvas>();
            var open = tile.Open;
            var title = tile.Title;
            var button = BB.Card("Tile", canvas, Vector2.zero, size, BBButton.Variant.Text, () =>
            {
                Debug.Log($"[Launcher] Open {title}");
                open?.Invoke();
            });
            var rect = (RectTransform)button.transform;
            if (Room && m_Page == "" && title is "Store" or "Library" or "Settings" or "Your room")
            {
                var icon = title switch { "Store" => "apps", "Library" => "cinema", "Settings" => "settings", _ => "home" };
                var tint = title switch {
                    "Store" => new Color(.18f,.32f,.72f), "Library" => new Color(.44f,.25f,.68f),
                    "Settings" => new Color(.23f,.31f,.42f), _ => new Color(.03f,.43f,.41f) };
                BB.Surface("Badge", rect, new Vector2(0,16), new Vector2(61,61), tint, 18f);
                BB.Icon("Symbol", rect, icon, 32f, new Vector2(0,16), Color.white);
                BB.Text("Title",rect,title == "Your room" ? "Penthouse" : title, BBTheme.Type.Callout,
                    new Vector2(0,-31),new Vector2(width-8,28),Color.white);
                canvas.gameObject.SetActive(false);
                return canvas;
            }
            // Under the state layer: the art, masked to the card's corners. It covers the tile at its own
            // shape, cropped top and bottom (or at the sides), never stretched.
            var mask = BB.Surface("Art Mask", rect, Vector2.zero, size, Color.white, BBTheme.k_ShapeCard);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            mask.transform.SetSiblingIndex(1);
            var artAspect = tile.Art != null ? tile.Art.rect.height / tile.Art.rect.width : 1f;
            var artSize = artAspect * width >= height ? new Vector2(width, width * artAspect) : new Vector2(height / artAspect, height);
            var art = BB.Surface("Art", mask.rectTransform, Vector2.zero, artSize, Color.white, 0f);
            art.sprite = tile.Art;
            art.color = tile.Art != null ? Color.white : BBTheme.SurfaceContainerHigh;
            var shade = BB.Surface("Shade", mask.rectTransform, new Vector2(0f, -height * 0.25f), new Vector2(width, height * 0.5f), Color.white, 0f);
            shade.sprite = BBShapes.FadeUp;
            shade.color = new Color(0.06f, 0.04f, 0.03f, 0.92f);
            var hasLine = !string.IsNullOrEmpty(tile.Line);
            var name = BB.Text("Title", rect, tile.Title, BBTheme.Type.Headline,
                new Vector2(0f, -height / 2f + (hasLine ? 52f : 30f)), new Vector2(width - 32f, 38f), alignment: TextAlignmentOptions.BottomLeft);
            name.fontSize = k_TileTitleDp;
            if (hasLine)
            {
                var line = BB.Text("Line", rect, tile.Line, BBTheme.Type.Caption, new Vector2(0f, -height / 2f + 20f),
                    new Vector2(width - 32f, 28f), BBTheme.OnSurfaceVariant, TextAlignmentOptions.BottomLeft);
                line.fontSize = k_TileLineDp;
                line.textWrappingMode = TextWrappingModes.NoWrap;
            }
            // The rim that lights amber on hover (BBStateLayer's lift plays with it).
            var rim = BB.Surface("Hover Rim", rect, Vector2.zero, size + new Vector2(6f, 6f), BBTheme.AccentGlow,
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
            var size = new Vector2(776f, 360f);
            m_Settings = BB.Canvas("Settings", m_Root, size, k_Distance, BBTheme.SurfaceContainer, BBTheme.k_ShapePanel);
            m_Settings.gameObject.AddComponent<GazeCanvas>();
            var width = size.x / 2 - 32f;
            var y = size.y / 2f - 16f - BB.k_ListItemHeight / 2f;
            BB.Surface("Divider", m_Settings, Vector2.zero, new Vector2(1,310), BBTheme.OutlineVariant,0);
            BB.Text("Penthouse",m_Settings,"Penthouse",BBTheme.Type.Headline,
                new Vector2(194,145),new Vector2(342,34),BBTheme.AccentText,TextAlignmentOptions.Left);
            RoomRow("Marine Drive", BBEnvironment.Setting.View, new[] { "Rain", "Sunset" }, 101);
            RoomRow("Floor lamps", BBEnvironment.Setting.Lamps, new[] { "Off", "Dim", "Bright" }, 5);
            RoomRow("Curtains", BBEnvironment.Setting.Curtains, new[] { "Open", "Drawn" }, -91);
            BBEnvironment.Changed += RefreshRoom;
            Row("recenter", "Recenter", "Make where you look forward", ref y, width, () => Recenter?.Invoke());
            m_HandsRow = Row("hand", "Hands", "", ref y, width, () => { ToggleHands?.Invoke(); RefreshSettings(); });
            m_SoundsRow = Row("volume", "Interface sounds", "", ref y, width, () =>
            {
                BBSound.Enabled = !BBSound.Enabled;
                BBSound.Play(BBSound.Enabled ? BBSound.Event.ToggleOn : BBSound.Event.ToggleOff);
                RefreshSettings();
            });
            Row("eye", "Headset", "Scan your viewer's QR code", ref y, width, () => ScanHeadset?.Invoke());
            var dwell = Row("eye", "Gaze selection", $"{GazePointer.DwellSeconds:F1} seconds", ref y, width, null);
            dwell.item.Button.interactable = true;
            dwell.item.Button.onClick.AddListener(() => {
                GazePointer.DwellSeconds = GazePointer.DwellSeconds >= 3f ? 1.2f : GazePointer.DwellSeconds + .6f;
                dwell.supporting.text = $"{GazePointer.DwellSeconds:F1} seconds";
            });
            m_Settings.gameObject.SetActive(false);
        }

        (BBButton item, TMP_Text supporting) m_HandsRow;
        (BBButton item, TMP_Text supporting) m_SoundsRow;

        (BBButton item, TMP_Text supporting) Row(string icon, string title, string supporting, ref float y, float width, System.Action onClick)
        {
            var row = BB.ListItem(title, m_Settings, icon, new Vector2(-194f, y), width, onClick != null ? () => onClick() : null);
            row.item.Text = title;
            row.supporting.text = supporting;
            y -= BB.k_ListItemHeight + 4f;
            return row;
        }

        readonly BBButton[][] roomButtons = new BBButton[3][];
        void RoomRow(string label, BBEnvironment.Setting group, string[] options, float y)
        {
            BB.Text(label, m_Settings, label, BBTheme.Type.Callout, new Vector2(194,y),
                new Vector2(342,30), BBTheme.OnSurfaceVariant, TextAlignmentOptions.Left);
            roomButtons[(int)group] = BB.Segments(label, m_Settings, options,
                new Vector2(194,y-41), 344f / options.Length - 4f, value => BBEnvironment.Select(group,value));
        }

        void OnDestroy() => BBEnvironment.Changed -= RefreshRoom;

        void RefreshRoom()
        {
            if (!m_Settings || !m_Settings.gameObject.activeInHierarchy) return;
            for (int i=0;i<roomButtons.Length;i++)
            {
                var selected = BBEnvironment.Choice((BBEnvironment.Setting)i);
                var row = roomButtons[i];
                for (int k=0;k<row.Length;k++) row[k].Selected = k == selected;
            }
        }

        void RefreshSettings()
        {
            RefreshRoom();
            var hands = HandsOn == null || HandsOn();
            m_HandsRow.supporting.text = hands ? "On: point and pinch" : "Off: look and hold";
            m_SoundsRow.supporting.text = BBSound.Enabled ? "On" : "Off";
        }
    }
}
