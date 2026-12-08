using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BombayBlues.UI
{
    // The rim light on a glass panel (docs/design.md 4.1): a hairline edge in the same continuous-
    // corner shape as the panel, brightest along the top and fading down its sides, as if lit from
    // above. It's what makes a dark rectangle read as a pane of glass. Goes on a child Image that fills
    // the panel; BB.Canvas adds one to every panel with a surface. The ring sprite is made at runtime
    // (tiny), so nothing extra is saved with scenes.
    [RequireComponent(typeof(Image))]
    public class BBRim : BaseMeshEffect
    {
        // Ring width in the 128 px shape sprite; drawn at about 1.2 dp on a 32 dp corner.
        const float k_RingPixels = 2f;
        const float k_BottomAlpha = 0.2f;

        [SerializeField] float m_Radius = BBTheme.k_ShapePanel;

        static Sprite s_Ring;

        public void SetRadius(float radius)
        {
            m_Radius = radius;
            Apply();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Apply();
        }

        void Apply()
        {
            var image = GetComponent<Image>();
            image.raycastTarget = false;
            // Same corner as BBShapes.Apply's continuous corners, so the ring sits on the panel's edge.
            BBShapes.Apply(image, m_Radius);
            image.sprite = Ring;
            image.fillCenter = false;
        }

        // Fades the rim from full at the top edge to k_BottomAlpha at the bottom.
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0)
                return;
            var vertices = new List<UIVertex>();
            vh.GetUIVertexStream(vertices);
            var rect = ((RectTransform)transform).rect;
            for (var i = 0; i < vertices.Count; i++)
            {
                var v = vertices[i];
                var t = Mathf.InverseLerp(rect.yMin, rect.yMax, v.position.y);
                var color = v.color;
                color.a = (byte)(color.a * Mathf.Lerp(k_BottomAlpha, 1f, t * t));
                v.color = color;
                vertices[i] = v;
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(vertices);
        }

        static Sprite Ring
        {
            get
            {
                if (s_Ring != null)
                    return s_Ring;
                const int size = BBShapes.k_Size;
                const float r = BBShapes.k_Radius;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
                {
                    name = "BB Rim",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear,
                    hideFlags = HideFlags.DontSave,
                };
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var dx = Mathf.Abs(x + 0.5f - r);
                        var dy = Mathf.Abs(y + 0.5f - r);
                        var d = Mathf.Pow(Mathf.Pow(dx, 5f) + Mathf.Pow(dy, 5f), 0.2f);
                        var outer = Mathf.Clamp01(r - d + 0.5f);
                        var inner = Mathf.Clamp01(r - k_RingPixels - d + 0.5f);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt((outer - inner) * 255f));
                    }
                }
                texture.SetPixels32(pixels);
                texture.Apply(true);
                s_Ring = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(r, r, r, r));
                s_Ring.name = "BB Rim";
                s_Ring.hideFlags = HideFlags.DontSave;
                return s_Ring;
            }
        }
    }
}
