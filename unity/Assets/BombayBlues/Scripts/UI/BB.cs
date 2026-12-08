using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BombayBlues.UI
{
    // Builds Material 3 components, styled after Material Design for XR, on uGUI canvases. Sizes and
    // positions are in canvas units, which on world canvases made by Canvas are dp (see BBCanvas);
    // positions are of each element's middle, from its parent's middle, as the rest of the app's UI
    // is laid out. Works at runtime and in the editor, so UI saved in a scene is built the same way.
    // Making a canvas work with the gaze pointer (a GazeCanvas) is up to the caller, since that lives
    // in the interaction assembly.
    public static class BB
    {
        // Buttons are as tall as XR's recommended target.
        public const float k_ButtonHeight = BBTheme.k_Target;
        // A two-line list row, as Material's list items.
        public const float k_ListItemHeight = 64f;
        const float k_ButtonPadding = 24f;
        const float k_IconSize = 20f;
        const float k_IconGap = 8f;

        // A world-space canvas whose units are dp at the distance, with an optional rounded surface.
        public static RectTransform Canvas(string name, Transform parent, Vector2 size, float distance,
            Color? surface = null, float radius = BBTheme.k_ShapePanel)
        {
            var canvasObject = new GameObject(name, typeof(RectTransform));
            canvasObject.transform.SetParent(parent, false);
            canvasObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)canvasObject.transform;
            rect.sizeDelta = size;
            canvasObject.AddComponent<BBCanvas>().SetDistance(distance);
            // Fades in when shown and, hidden with BBFade.Hide, out.
            canvasObject.AddComponent<BBFade>();
            if (surface.HasValue)
            {
                var image = canvasObject.AddComponent<Image>();
                image.color = surface.Value;
                BBShapes.Apply(image, radius);
                // Glass: a top-lit rim on every panel (docs/design.md 4.1); pills stay plain.
                if (radius < Mathf.Min(size.x, size.y) / 2f)
                {
                    var rim = NewRect("Rim", rect);
                    rim.anchorMin = Vector2.zero;
                    rim.anchorMax = Vector2.one;
                    rim.sizeDelta = Vector2.zero;
                    rim.gameObject.AddComponent<Image>().color = BBTheme.Rim;
                    rim.gameObject.AddComponent<BBRim>().SetRadius(radius);
                }
            }
            return rect;
        }

        // An empty area to group elements, filling its parent unless given a size.
        public static RectTransform Group(string name, RectTransform parent, Vector2? position = null, Vector2? size = null)
        {
            var rect = NewRect(name, parent);
            if (size.HasValue)
            {
                rect.anchoredPosition = position ?? Vector2.zero;
                rect.sizeDelta = size.Value;
            }
            else
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.sizeDelta = Vector2.zero;
            }
            return rect;
        }

        // A rounded rectangle of a color: a card's or a panel's surface, a divider, an indicator.
        public static Image Surface(string name, RectTransform parent, Vector2 position, Vector2 size, Color color, float radius,
            bool raycastTarget = false)
        {
            var rect = NewRect(name, parent);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycastTarget;
            if (radius > 0f)
                BBShapes.Apply(image, radius);
            return image;
        }

        public static TextMeshProUGUI Text(string name, RectTransform parent, string content, BBTheme.Type type, Vector2 position,
            Vector2 size, Color? color = null, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var rect = NewRect(name, parent);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            var (fontSize, medium) = BBTheme.Style(type);
            var assets = BBAssets.Instance;
            if (assets != null)
                text.font = medium && assets.Medium != null ? assets.Medium : assets.Regular;
            text.fontSize = fontSize;
            text.characterSpacing = BBTheme.Tracking(fontSize);
            text.color = color ?? BBTheme.OnSurface;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        // A Material icon by name, size in dp.
        public static TextMeshProUGUI Icon(string name, RectTransform parent, string icon, float size, Vector2 position, Color color)
        {
            var rect = NewRect(name, parent);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(size, size);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            var assets = BBAssets.Instance;
            if (assets != null)
                text.font = assets.Icons;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.text = BBIcons.Glyph(icon);
            return text;
        }

        // How wide a button is for its label and icon, in dp.
        public static float ButtonWidth(string label, string icon)
        {
            var assets = BBAssets.Instance;
            var labelWidth = label.Length * 8.2f;
            if (assets != null && assets.Medium != null)
            {
                var (size, _) = BBTheme.Style(BBTheme.Type.LabelLarge);
                labelWidth = PreferredWidth(assets.Medium, label, size);
            }
            return Mathf.Ceil(k_ButtonPadding * 2f + labelWidth + (string.IsNullOrEmpty(icon) ? 0f : k_IconSize + k_IconGap));
        }

        // A common button: a pill k_ButtonHeight tall, as wide as its label needs unless given a width.
        public static BBButton Button(string name, RectTransform parent, string label, BBButton.Variant variant, Vector2 position,
            UnityAction onClick, string icon = null, float width = 0f)
        {
            if (width <= 0f)
                width = ButtonWidth(label, icon);
            var size = new Vector2(width, k_ButtonHeight);
            var (root, button, container, outline) = ButtonBase(name, parent, position, size, BBTheme.k_ShapeFull,
                variant == BBButton.Variant.Outlined);
            var contentWidth = string.IsNullOrEmpty(icon) ? 0f : k_IconSize + k_IconGap;
            TMP_Text iconText = null;
            if (!string.IsNullOrEmpty(icon))
            {
                var labelWidth = width - k_ButtonPadding * 2f - contentWidth;
                iconText = Icon("Icon", root, icon, k_IconSize, new Vector2(-(labelWidth + k_IconGap) / 2f, 0f), BBTheme.OnSurface);
            }
            var labelText = Text("Label", root, label, BBTheme.Type.LabelLarge, new Vector2(contentWidth / 2f, 0f),
                new Vector2(width - k_ButtonPadding * 2f - contentWidth + 4f, k_ButtonHeight));
            return Finish(root, variant, button, container, outline, labelText, iconText, onClick, Color.white);
        }

        // A card that is one big button, such as a library tile: its content goes on it as children.
        public static BBButton Card(string name, RectTransform parent, Vector2 position, Vector2 size, BBButton.Variant variant,
            UnityAction onClick)
        {
            var (root, button, container, outline) = ButtonBase(name, parent, position, size, BBTheme.k_ShapeCard, false);
            return Finish(root, variant, button, container, outline, null, null, onClick, Color.white, BBTheme.k_ShapeCard);
        }

        // A round button holding only an icon, k_ButtonHeight across.
        public static BBButton IconButton(string name, RectTransform parent, string icon, BBButton.Variant variant, Vector2 position,
            UnityAction onClick, float size = BBTheme.k_Target)
        {
            var (root, button, container, outline) = ButtonBase(name, parent, position, new Vector2(size, size), BBTheme.k_ShapeFull,
                variant == BBButton.Variant.Outlined);
            var iconText = Icon("Icon", root, icon, size * 0.45f, Vector2.zero, BBTheme.OnSurface);
            return Finish(root, variant, button, container, outline, null, iconText, onClick, Color.white);
        }

        // A navigation-bar item for an orbiter toolbar: an icon in a pill indicator, over a label.
        public static BBButton ToolbarItem(string name, RectTransform parent, string icon, string label, Vector2 position, float width,
            UnityAction onClick)
        {
            const float height = 76f;
            var root = NewRect(name, parent);
            root.anchoredPosition = position;
            root.sizeDelta = new Vector2(width, height);
            // The whole item is the target, though only the indicator shows.
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = root.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.transition = Selectable.Transition.None;
            var indicator = Surface("Indicator", root, new Vector2(0f, 14f), new Vector2(64f, 36f), Color.clear, BBTheme.k_ShapeFull);
            var stateImage = Surface("State Layer", indicator.rectTransform, Vector2.zero, new Vector2(64f, 36f), Color.clear,
                BBTheme.k_ShapeFull);
            var iconText = Icon("Icon", root, icon, 24f, new Vector2(0f, 14f), BBTheme.OnSurfaceVariant);
            var labelText = Text("Label", root, label, BBTheme.Type.LabelLarge, new Vector2(0f, -22f), new Vector2(width, 24f));
            labelText.textWrappingMode = TextWrappingModes.NoWrap;
            labelText.overflowMode = TextOverflowModes.Overflow;
            var state = root.gameObject.AddComponent<BBStateLayer>();
            state.Initialize(stateImage, button, BBTheme.OnSurfaceVariant);
            var m3 = root.gameObject.AddComponent<BBButton>();
            m3.Initialize(BBButton.Variant.Toolbar, button, indicator, null, labelText, iconText, state, Color.white);
            if (onClick != null)
                AddListener(button.onClick, onClick);
            return m3;
        }

        // A button group for one choice: a row of filled segments, segmentWidth dp each with a small gap,
        // the chosen one in the primary color. onPick gets the index; the caller sets Selected. Positioned by the row's middle.
        public static BBButton[] Segments(string name, RectTransform parent, string[] labels, Vector2 position, float segmentWidth,
            System.Action<int> onPick)
        {
            const float gap = 4f;
            var row = Group(name, parent, position, new Vector2(labels.Length * (segmentWidth + gap) - gap, k_ButtonHeight));
            var buttons = new BBButton[labels.Length];
            for (var i = 0; i < labels.Length; i++)
            {
                var index = i;
                var x = -row.sizeDelta.x / 2f + segmentWidth / 2f + i * (segmentWidth + gap);
                var size = new Vector2(segmentWidth, k_ButtonHeight);
                var (root, button, container, outline) = ButtonBase(labels[i], row, new Vector2(x, 0f), size, BBTheme.k_ShapeFull, false);
                var label = Text("Label", root, labels[i], BBTheme.Type.LabelLarge, Vector2.zero, size);
                buttons[i] = Finish(root, BBButton.Variant.Segment, button, container, outline, label, null,
                    onPick != null ? () => onPick(index) : null, Color.white);
            }
            return buttons;
        }

        // A list row k_ListItemHeight tall: a leading icon, a headline and a supporting line under it.
        // The headline is the button's Text; the supporting line is returned to set separately.
        public static (BBButton item, TMP_Text supporting) ListItem(string name, RectTransform parent, string icon, Vector2 position,
            float width, UnityAction onClick)
        {
            const float padding = 16f;
            const float iconSize = 24f;
            var size = new Vector2(width, k_ListItemHeight);
            var (root, button, container, outline) = ButtonBase(name, parent, position, size, BBTheme.k_ShapeLarge, false);
            var iconText = Icon("Icon", root, icon, iconSize, new Vector2(-width / 2f + padding + iconSize / 2f, 0f), BBTheme.OnSurfaceVariant);
            var textLeft = padding + iconSize + padding;
            var textWidth = width - textLeft - padding;
            var textX = -width / 2f + textLeft + textWidth / 2f;
            var headline = Text("Headline", root, "", BBTheme.Type.BodyLarge, new Vector2(textX, 11f), new Vector2(textWidth, 24f),
                alignment: TextAlignmentOptions.Left);
            headline.textWrappingMode = TextWrappingModes.NoWrap;
            var supporting = Text("Supporting", root, "", BBTheme.Type.BodyMedium, new Vector2(textX, -12f), new Vector2(textWidth, 20f),
                BBTheme.OnSurfaceVariant, TextAlignmentOptions.Left);
            supporting.textWrappingMode = TextWrappingModes.NoWrap;
            var m3 = Finish(root, BBButton.Variant.ListItem, button, container, outline, headline, iconText, onClick, Color.white,
                BBTheme.k_ShapeLarge);
            return (m3, supporting);
        }

        // A circle of a color to pick, ringed and checked when chosen.
        public static BBButton Swatch(string name, RectTransform parent, Color color, Vector2 position, float diameter, UnityAction onClick)
        {
            var (root, button, container, outline) = ButtonBase(name, parent, position, new Vector2(diameter, diameter),
                BBTheme.k_ShapeFull, true, ring: 4f);
            var check = Icon("Check", root, "check", diameter * 0.5f, Vector2.zero, Color.clear);
            return Finish(root, BBButton.Variant.Swatch, button, container, outline, null, check, onClick, color);
        }

        // A slider as wide as given, its target k_ButtonHeight tall around a track.
        public static BBSlider Slider(string name, RectTransform parent, Vector2 position, float width)
        {
            const float trackHeight = 12f;
            const float handle = 24f;
            var root = NewRect(name, parent);
            root.anchoredPosition = position;
            root.sizeDelta = new Vector2(width, k_ButtonHeight);
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var track = Surface("Track", root, Vector2.zero, new Vector2(width, trackHeight), BBTheme.SecondaryContainer, BBTheme.k_ShapeFull);
            var active = Surface("Active", track.rectTransform, Vector2.zero, new Vector2(trackHeight, trackHeight), BBTheme.Primary,
                BBTheme.k_ShapeFull);
            var activeRect = active.rectTransform;
            activeRect.anchorMin = activeRect.anchorMax = new Vector2(0f, 0.5f);
            activeRect.pivot = new Vector2(0f, 0.5f);
            activeRect.anchoredPosition = Vector2.zero;
            var knob = Surface("Handle", track.rectTransform, Vector2.zero, new Vector2(handle, handle), BBTheme.Primary, BBTheme.k_ShapeFull);
            var slider = root.gameObject.AddComponent<BBSlider>();
            slider.Initialize(track.rectTransform, activeRect, knob.rectTransform, handle);
            return slider;
        }

        static (RectTransform root, Button button, Image container, Image outline) ButtonBase(string name, RectTransform parent,
            Vector2 position, Vector2 size, float radius, bool withOutline, float ring = 1f)
        {
            var root = NewRect(name, parent);
            root.anchoredPosition = position;
            root.sizeDelta = size;
            Image outline = null;
            if (withOutline)
                outline = Surface("Outline", root, Vector2.zero, size, Color.clear, radius);
            // The container takes the gaze's ray: the root's own image would be on top of nothing.
            var container = Surface("Container", root, Vector2.zero, withOutline ? size - Vector2.one * (2f * ring) : size, Color.clear,
                radius, raycastTarget: true);
            var button = root.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = container;
            return (root, button, container, outline);
        }

        static BBButton Finish(RectTransform root, BBButton.Variant variant, Button button, Image container, Image outline, TMP_Text label,
            TMP_Text icon, UnityAction onClick, Color swatch, float radius = BBTheme.k_ShapeFull)
        {
            var stateImage = Surface("State Layer", root, Vector2.zero, root.sizeDelta, Color.clear, radius);
            // Over the container, under the content.
            stateImage.transform.SetSiblingIndex(container.transform.GetSiblingIndex() + 1);
            var state = root.gameObject.AddComponent<BBStateLayer>();
            // Wide rows change color only: 4% of a wide surface reads as a jump (docs/design.md 7).
            var wide = variant == BBButton.Variant.ListItem || variant == BBButton.Variant.Segment;
            state.Initialize(stateImage, button, Color.white, lift: !wide, pressScale: !wide);
            var m3 = root.gameObject.AddComponent<BBButton>();
            m3.Initialize(variant, button, container, outline, label, icon, state, swatch);
            if (onClick != null)
                AddListener(button.onClick, onClick);
            return m3;
        }

        // A listener that's saved with the scene when built in the editor, as a plain one isn't.
        static void AddListener(UnityEvent onClick, UnityAction action)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying && action.Target is Object)
            {
                UnityEditor.Events.UnityEventTools.AddPersistentListener(onClick, action);
                return;
            }
#endif
            onClick.AddListener(action);
        }

        static float PreferredWidth(TMP_FontAsset font, string text, float size)
        {
            // Font units to dp: the font's em is size dp.
            var width = 0f;
            var faceInfo = font.faceInfo;
            var scale = size / faceInfo.pointSize * faceInfo.scale;
            foreach (var c in text)
            {
                if (font.characterLookupTable.TryGetValue(c, out var character) ||
                    font.TryAddCharacters(c.ToString()) && font.characterLookupTable.TryGetValue(c, out character))
                    width += character.glyph.metrics.horizontalAdvance * scale;
                else
                    width += size * 0.55f;
            }
            return width;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }
    }
}
