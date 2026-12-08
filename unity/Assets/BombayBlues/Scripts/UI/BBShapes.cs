using UnityEngine;
using UnityEngine.UI;

namespace BombayBlues.UI
{
    // Rounded rectangles of any corner radius from one generated sprite: an anti-aliased white circle,
    // nine-sliced at its middle, so the corners are its quarters and the rest stretches. An Image's
    // pixelsPerUnitMultiplier sets how big the corners are drawn (Apply). The editor saves one as an
    // asset (BBAssets.Round), which UI saved in a scene needs; otherwise one is made at runtime.
    public static class BBShapes
    {
        public const int k_Size = 128;
        public const float k_Radius = k_Size / 2f;

        static Sprite s_Round;
        static Sprite s_Squircle;

        // Superellipse exponent for panels and cards: Apple-style continuous corners, where the curve
        // eases into the straight edge instead of meeting it at a hard tangent (a circle is 2).
        const float k_SquircleExponent = 5f;

        // Continuous-corner version of Round, for rounded rectangles; pills and circles stay true
        // circles (Apply picks).
        public static Sprite Squircle
        {
            get
            {
                if (s_Squircle != null)
                    return s_Squircle;
                var assets = BBAssets.Instance;
                if (assets != null && assets.Squircle != null)
                    return s_Squircle = assets.Squircle;
                s_Squircle = CreateRound(k_SquircleExponent);
                s_Squircle.hideFlags = s_Squircle.texture.hideFlags = HideFlags.DontSave;
                return s_Squircle;
            }
        }

        public static Sprite Round
        {
            get
            {
                if (s_Round != null)
                    return s_Round;
                var assets = BBAssets.Instance;
                if (assets != null && assets.Round != null)
                    return s_Round = assets.Round;
                s_Round = CreateRound();
                s_Round.hideFlags = s_Round.texture.hideFlags = HideFlags.DontSave;
                return s_Round;
            }
        }

        static Sprite s_FadeUp;

        // White, opaque at the bottom and clear at the top, eased: the scrim under a tile's title.
        public static Sprite FadeUp
        {
            get
            {
                if (s_FadeUp != null)
                    return s_FadeUp;
                const int height = 64;
                var texture = new Texture2D(4, height, TextureFormat.RGBA32, false)
                {
                    name = "BB Fade Up",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontSave,
                };
                var pixels = new Color32[4 * height];
                for (var y = 0; y < height; y++)
                {
                    var t = 1f - y / (height - 1f);
                    var alpha = (byte)Mathf.RoundToInt(255f * t * t * (3f - 2f * t));
                    for (var x = 0; x < 4; x++)
                        pixels[y * 4 + x] = new Color32(255, 255, 255, alpha);
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                s_FadeUp = Sprite.Create(texture, new Rect(0, 0, 4, height), new Vector2(0.5f, 0.5f), 100f);
                s_FadeUp.hideFlags = HideFlags.DontSave;
                return s_FadeUp;
            }
        }

        public static Sprite CreateRound() => CreateRound(2f);

        public static Sprite CreateRound(float exponent)
        {
            var name = exponent == 2f ? "BB Round" : "BB Squircle";
            var texture = new Texture2D(k_Size, k_Size, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
            };
            var pixels = new Color32[k_Size * k_Size];
            for (var y = 0; y < k_Size; y++)
            {
                for (var x = 0; x < k_Size; x++)
                {
                    var dx = x + 0.5f - k_Radius;
                    var dy = y + 0.5f - k_Radius;
                    var distance = Mathf.Pow(Mathf.Pow(Mathf.Abs(dx), exponent) + Mathf.Pow(Mathf.Abs(dy), exponent), 1f / exponent);
                    var coverage = Mathf.Clamp01(k_Radius - distance + 0.5f);
                    pixels[y * k_Size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, k_Size, k_Size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(k_Radius, k_Radius, k_Radius, k_Radius));
            sprite.name = name;
            return sprite;
        }

        // Gives the image rounded corners of this radius in canvas units (dp), never more than half its
        // shorter side, so BBTheme.k_ShapeFull makes a pill or a circle.
        public static void Apply(Image image, float radius)
        {
            var size = image.rectTransform.rect.size;
            if (size.x <= 0f || size.y <= 0f)
            size = image.rectTransform.sizeDelta;
            var half = Mathf.Min(size.x, size.y) / 2f;
            var clamped = Mathf.Max(0.01f, Mathf.Min(radius, half));
            // A pill or circle keeps true round ends; anything with straight sides between its corners
            // gets continuous corners, drawn a little larger so the visible curve matches the radius.
            var pill = clamped >= half - 0.5f;
            if (!pill)
                clamped = Mathf.Min(clamped * 1.25f, half);
            image.sprite = pill ? Round : Squircle;
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
            // The canvas's reference pixels per unit (100) and the sprite's (100) cancel, so the corner,
            // k_Radius pixels of the sprite, is drawn k_Radius / multiplier units across.
            image.pixelsPerUnitMultiplier = PixelsPerUnitMultiplier(clamped);
        }

        public static float PixelsPerUnitMultiplier(float radius) => k_Radius / radius;
    }
}
