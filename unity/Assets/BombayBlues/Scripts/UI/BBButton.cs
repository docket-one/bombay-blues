using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BombayBlues.UI
{
    // A Bombay Blues button (design.md 6.4), built on Material 3's button model: pill-shaped, colored by its variant, with a state layer for hover and press
    // and Material's disabled look. A toggle shows "selected". The variants:
    //   Filled, Tonal, Outlined, Text: Material's common buttons, label and optional leading icon.
    //   Toolbar: a navigation-bar item for an orbiter toolbar, an icon in a pill indicator over a
    //     label; the indicator fills when selected.
    //   Swatch: a circle of a chosen color, ringed when selected.
    //   Segment: one choice of a button group (Material 3 Expressive's connected buttons), filled
    //     with the highest surface container, and with the primary color when it's the one chosen.
    //   (A swatch shows a check when selected, dark or light for contrast with its color.)
    //   ListItem: a row of a list, clear until hovered, the secondary container when selected.
    // Built by BB.Button and friends. Clicks go through the Button, which the gaze pointer presses.
    public class BBButton : MonoBehaviour
    {
        public enum Variant
        {
            Filled,
            Tonal,
            Outlined,
            Text,
            Toolbar,
            Swatch,
            Segment,
            ListItem,
        }

        [SerializeField] Variant m_Variant;
        [SerializeField] bool m_Selected;
        [SerializeField] Button m_Button;
        [Tooltip("The shape behind the content: the whole button, or a toolbar item's indicator.")]
        [SerializeField] Image m_Container;
        [Tooltip("Drawn behind the container, a dp larger: an outlined button's line, a swatch's ring.")]
        [SerializeField] Image m_Outline;
        [SerializeField] TMP_Text m_Label;
        [SerializeField] Image m_Icon;
        [SerializeField] BBStateLayer m_StateLayer;
        [SerializeField] Color m_SwatchColor = Color.white;

        bool m_Applied;
        bool m_WasInteractable;

        public Button Button => m_Button;
        public TMP_Text Label => m_Label;

        public bool Selected
        {
            get => m_Selected;
            set
            {
                m_Selected = value;
                Apply();
            }
        }

        public bool Interactable
        {
            get => m_Button.interactable;
            set
            {
                m_Button.interactable = value;
                Apply();
            }
        }

        public string Text
        {
            get => m_Label != null ? m_Label.text : "";
            set
            {
                if (m_Label != null)
                    m_Label.text = value;
            }
        }

        // An icon by name (see BBIcons).
        public string Icon
        {
            set
            {
                if (m_Icon != null)
                    m_Icon.sprite = BBIcons.Get(value);
            }
        }

        public void Initialize(Variant variant, Button button, Image container, Image outline, TMP_Text label, Image icon,
            BBStateLayer stateLayer, Color swatchColor)
        {
            m_Variant = variant;
            m_Button = button;
            m_Container = container;
            m_Outline = outline;
            m_Label = label;
            m_Icon = icon;
            m_StateLayer = stateLayer;
            m_SwatchColor = swatchColor;
            Apply();
        }

        void OnEnable() => Apply();

        void Update()
        {
            if (m_Button != null && m_Button.interactable != m_WasInteractable)
                Apply();
        }

        // The colors for the variant and state: container, outline (clear for none), and content.
        public static (Color container, Color outline, Color content) Colors(Variant variant, bool selected, bool interactable,
            Color swatch)
        {
            if (!interactable && variant != Variant.Swatch)
            {
                var content = BBTheme.WithAlpha(BBTheme.OnSurface, BBTheme.k_DisabledContent);
                var container = BBTheme.WithAlpha(BBTheme.OnSurface, BBTheme.k_DisabledContainer);
                return variant switch
                {
                    Variant.Filled or Variant.Tonal => (container, Color.clear, content),
                    Variant.Outlined => (Color.clear, container, content),
                    Variant.Segment => (container, Color.clear, content),
                    _ => (Color.clear, Color.clear, content),
                };
            }
            return variant switch
            {
                Variant.Filled => (BBTheme.Primary, Color.clear, BBTheme.OnPrimary),
                // A selected tonal toggle turns filled.
                Variant.Tonal => selected
                    ? (BBTheme.Primary, Color.clear, BBTheme.OnPrimary)
                    : (BBTheme.SecondaryContainer, Color.clear, BBTheme.OnSecondaryContainer),
                Variant.Outlined => selected
                    ? (BBTheme.InverseSurface, Color.clear, BBTheme.InverseOnSurface)
                    : (Color.clear, BBTheme.Outline, BBTheme.AccentText),
                Variant.Text => (Color.clear, Color.clear, BBTheme.AccentText),
                Variant.Toolbar => selected
                    ? (BBTheme.SecondaryContainer, Color.clear, BBTheme.OnSecondaryContainer)
                    : (Color.clear, Color.clear, BBTheme.OnSurfaceVariant),
                Variant.Segment => selected
                    ? (BBTheme.Primary, Color.clear, BBTheme.OnPrimary)
                    : (BBTheme.SurfaceContainerHighest, Color.clear, BBTheme.OnSurfaceVariant),
                Variant.ListItem => selected
                    ? (BBTheme.SecondaryContainer, Color.clear, BBTheme.OnSecondaryContainer)
                    : (Color.clear, Color.clear, BBTheme.OnSurface),
                _ => (swatch, selected ? BBTheme.Primary : Color.clear, BBTheme.OnSurface),
            };
        }

        public void Apply()
        {
            if (m_Button == null)
                return;
            m_WasInteractable = m_Button.interactable;
            var (container, outline, content) = Colors(m_Variant, m_Selected, m_WasInteractable, m_SwatchColor);
            if (m_Container != null)
                m_Container.color = container;
            if (m_Outline != null)
                m_Outline.color = outline;
            if (m_Icon != null)
                m_Icon.color = m_Variant != Variant.Swatch ? content
                    : !m_Selected ? Color.clear
                    : BBTheme.Contrast(m_SwatchColor, Color.black) > BBTheme.Contrast(m_SwatchColor, Color.white) ? BBTheme.Surface : Color.white;
            if (m_Label != null)
                // A toolbar item's label sits under its indicator, on the toolbar itself.
                m_Label.color = m_Variant == Variant.Toolbar && m_WasInteractable
                    ? (m_Selected ? BBTheme.OnSurface : BBTheme.OnSurfaceVariant)
                    : content;
            if (m_StateLayer != null)
                m_StateLayer.SetColor(m_Variant == Variant.Swatch ? BBTheme.OnSurface : content);
            m_Applied = true;
        }

        void OnValidate()
        {
            if (m_Applied)
                Apply();
        }
    }
}
