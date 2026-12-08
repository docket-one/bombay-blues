using UnityEngine;

namespace BombayBlues.UI
{
    // Bombay Blues' design tokens as the app uses them (docs/design.md, design/tokens.json v2): the
    // colour scheme, the type scale, shapes, and how big a dp is in the world, sized the way Material
    // Design for XR sizes panels.
    //   Android XR sizes UI in dp, at 0.868 dmm each; a dmm is a millimeter seen from a meter away, so
    //   1 dp at distance d is 0.868 d mm. A phone in a Cardboard viewer has about half a headset's
    //   pixels per degree, so everything is CardboardScale times bigger than that: 14 dp text, XR's
    //   smallest, would otherwise be about 9 pixels tall per eye. Proportions are untouched.
    // World-space canvases here use one canvas unit per dp (see BBCanvas), so sizes in code are dp.
    public static class BBTheme
    {
        public const float k_DpToDmm = 0.868f;
        public const float k_DefaultCardboardScale = 1.6f;

        // Set at startup from the "uiScale" launch option (percent); see UiScaleOption.
        public static float CardboardScale { get; set; } = k_DefaultCardboardScale;

        // Where Android XR puts a panel: 1.75 m away, its middle 5 degrees below eye level.
        public const float k_PanelDistance = 1.75f;
        public const float k_PanelPitch = -5f;
        // Nearer than that, for the app's own overlay (the settings panel), so it's always in front of
        // a scene's panels rather than cutting through them. Sizes are angular, so it looks the same.
        public const float k_OverlayDistance = 1.25f;

        public static float DpToMeters(float dp, float distance) => dp * k_DpToDmm * 1e-3f * distance * CardboardScale;

        // Bombay Blues' "Monsoon Penthouse" scheme (docs/design.md 4, design/tokens.json "color", v2): smoked
        // warm glass, warm labels and one accent, Necklace Amber, named for Marine Drive's street lights.
        // The Material role names are kept so every screen built with BB picks it up.
        public static readonly Color Primary = Hex(0xE9A23B);              // accent.fill "Necklace Amber"
        public static readonly Color OnPrimary = Hex(0x1B1206);            // label.onAccent
        public static readonly Color AccentText = Hex(0xF2BE73);           // accent.text: links, rings, text buttons
        public static readonly Color AccentGlow = HexA(0xF2A65A, 0.35f);   // accent.glow: bloom behind a focused tile
        public static readonly Color PrimaryContainer = Hex(0x3A2B17);
        public static readonly Color OnPrimaryContainer = Hex(0xF7E3C4);
        public static readonly Color SecondaryContainer = HexA(0x2C2622, 0.78f); // glass.thin: chips, dock, toasts
        public static readonly Color OnSecondaryContainer = Hex(0xF7F3EE);
        public static readonly Color Surface = HexA(0x171412, 0.94f);      // glass.thick: reading surfaces
        public static readonly Color SurfaceContainer = HexA(0x1F1B18, 0.86f); // glass.regular: windows, the launcher
        public static readonly Color SurfaceContainerHigh = Hex(0x2A2420);
        public static readonly Color SurfaceContainerHighest = Hex(0x352E29);
        public static readonly Color OnSurface = Hex(0xF7F3EE);            // label.primary
        public static readonly Color OnSurfaceVariant = Hex(0xBDB3A7);     // label.secondary
        public static readonly Color Tertiary = Hex(0x7C7268);             // label.tertiary: disabled, decorative
        public static readonly Color Outline = HexA(0xFFF4E6, 0.22f);
        public static readonly Color OutlineVariant = HexA(0xFFFFFF, 0.10f); // separator
        public static readonly Color Rim = HexA(0xFFF4E6, 0.16f);          // glass.rim, brightest at the top
        public static readonly Color Scrim = HexA(0x000000, 0.45f);
        public static readonly Color Error = Hex(0xFF6B6B);
        public static readonly Color Success = Hex(0x3DD68C);
        public static readonly Color Warning = Hex(0xFFB340);
        public static readonly Color InverseSurface = Hex(0xF7F3EE);
        public static readonly Color InverseOnSurface = Hex(0x171412);

        // The penthouse's own light (environment.monsoonPenthouse) and the game palette.
        public static readonly Color SkyNavy = Hex(0x0B1020);
        public static readonly Color Sea = Hex(0x12304A);
        public static readonly Color LampAmber = Hex(0xF2A65A);
        public static readonly Color LampGlow = Hex(0xF2C27A);
        public static readonly Color GameTeal = Hex(0x3FB8AF);
        public static readonly Color GameCoral = Hex(0xF2705E);

        // State layers: the content color at these opacities over the container. Twice Material's 8% and
        // 10%: through a phone in a viewer, at about half a headset's pixels per degree, those were
        // too faint to tell hovered from not.
        public const float k_HoverOpacity = 0.16f;
        public const float k_PressedOpacity = 0.2f;
        // Disabled: content at 38%, container at 12% of on-surface.
        public const float k_DisabledContent = 0.38f;
        public const float k_DisabledContainer = 0.12f;

        // Corner radii, in dp. Full rounds a shape's shorter side.
        public const float k_ShapeFull = 1000f;
        public const float k_ShapePanel = 32f;
        public const float k_ShapeDialog = 32f;
        public const float k_ShapeLarge = 20f;
        public const float k_ShapeCard = 16f;
        public const float k_ShapeSmall = 12f;

        // Spatial elevation, in dp toward the viewer.
        public const float k_ElevationOrbiter = 16f;
        public const float k_ElevationPopup = 32f;
        public const float k_ElevationDialog = 56f;

        // Targets: 56 dp, 8 dp apart.
        public const float k_Target = 56f;
        public const float k_TargetGap = 8f;

        // design.md 5.2's scale. Display styles are set in Fraunces SemiBold, the rest in Instrument Sans.
        public enum Type
        {
            LargeTitle,
            Title1,
            Title2,
            Headline,
            Body,
            Callout,
            Caption,
        }

        public enum Face
        {
            Regular,
            Medium,
            SemiBold,
            Display,
        }

        // Size in dp and the face. Nothing under 14 dp, XR's minimum.
        public static (float size, Face face) Style(Type type) => type switch
        {
            Type.LargeTitle => (34f, Face.Display),
            Type.Title1 => (28f, Face.Display),
            Type.Title2 => (22f, Face.SemiBold),
            Type.Headline => (17f, Face.SemiBold),
            Type.Body => (17f, Face.Regular),
            Type.Callout => (16f, Face.Medium),
            _ => (14f, Face.Medium),
        };

        // Tracking per style: design/tokens.json gives it in points, TMP takes hundredths of an em.
        public static float Tracking(Type type)
        {
            var points = type switch
            {
                Type.LargeTitle => -0.4f,
                Type.Title1 => -0.3f,
                Type.Title2 => -0.2f,
                Type.Headline or Type.Body => -0.1f,
                _ => 0f,
            };
            return points / Style(type).size * 100f;
        }

        // WCAG contrast ratio between two colors, for checking pairs of roles.
        public static float Contrast(Color a, Color b)
        {
            var la = Luminance(a);
            var lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        static float Luminance(Color c)
        {
            static float Channel(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * Channel(c.r) + 0.7152f * Channel(c.g) + 0.0722f * Channel(c.b);
        }

        public static Color WithAlpha(Color color, float alpha) => new(color.r, color.g, color.b, alpha);

        static Color HexA(int rgb, float alpha) => WithAlpha(Hex(rgb), alpha);

        static Color Hex(int rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
