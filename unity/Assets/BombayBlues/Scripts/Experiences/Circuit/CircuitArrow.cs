using UnityEngine;
using UnityEngine.UI;

namespace BombayBlues.Experiences
{
    // An arrow that bends as far as the road does, drawn to fill its place; or only its head, for a car on the map.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CircuitArrow : MaskableGraphic
    {
        const int k_Pieces = 20;
        const float k_Wide = 0.13f, k_Head = 0.26f, k_Soft = 0.02f;
        float m_Turn;
        bool m_Bare;

        // Degrees, right positive.
        public float Turn
        {
            set
            {
                // Under a few degrees nobody can tell; beyond a half turn it would run into itself.
                var to = Mathf.Clamp(Mathf.Round(value / 5f) * 5f, -180f, 180f);
                if (to == m_Turn)
                    return;
                m_Turn = to;
                SetVerticesDirty();
            }
        }

        public bool Bare
        {
            set
            {
                m_Bare = value;
                SetVerticesDirty();
            }
        }

        // The way it runs, from the bottom up, in shares of nothing in particular: the box it needs is found after.
        static Vector2[] Way(float turn)
        {
            var way = new Vector2[k_Pieces + 2];
            float bend = Mathf.Abs(turn) * Mathf.Deg2Rad, radius = bend < 0.05f ? 0f : Mathf.Max(0.24f, 0.62f / bend);
            var at = new Vector2(0f, 0.42f);
            for (var i = 0; i <= k_Pieces; i++)
            {
                var a = bend * i / k_Pieces;
                way[i + 1] = at + (radius > 0f ? new Vector2((1f - Mathf.Cos(a)) * radius * Mathf.Sign(turn), Mathf.Sin(a) * radius) : new Vector2(0f, 0.6f * i / k_Pieces));
            }
            return way;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var box = rectTransform.rect;
            Color32 full = color, none = new Color(color.r, color.g, color.b, 0f);
            if (m_Bare)
            {
                float x = box.width / 2f, y = box.height / 2f;
                mesh.AddVert(new Vector3(0f, y), full, Vector2.zero);
                mesh.AddVert(new Vector3(x * 0.8f, -y), full, Vector2.zero);
                mesh.AddVert(new Vector3(0f, -y * 0.5f), full, Vector2.zero);
                mesh.AddVert(new Vector3(-x * 0.8f, -y), full, Vector2.zero);
                mesh.AddTriangle(0, 1, 2);
                mesh.AddTriangle(0, 2, 3);
                return;
            }
            var way = Way(m_Turn);
            var on = Quaternion.Euler(0f, 0f, -m_Turn) * Vector2.up;
            var tip = way[^1] + (Vector2)on * k_Head;
            Vector2 low = tip, high = tip;
            foreach (var p in way)
                (low, high) = (Vector2.Min(low, p), Vector2.Max(high, p));
            low -= Vector2.one * k_Head * 0.75f;
            high += Vector2.one * k_Head * 0.75f;
            var scale = Mathf.Min(box.width / (high.x - low.x), box.height / (high.y - low.y));
            Vector2 middle = (low + high) / 2f;
            void Put(Vector2 p, Color32 ink) => mesh.AddVert((p - middle) * scale, ink, Vector2.zero);
            for (var i = 0; i < way.Length; i++)
            {
                var along = (way[Mathf.Min(i + 1, way.Length - 1)] - way[Mathf.Max(i - 1, 0)]).normalized;
                var side = new Vector2(along.y, -along.x);
                // Clear at the very edge, so it is smooth on any screen.
                Put(way[i] - side * (k_Wide / 2f + k_Soft), none);
                Put(way[i] - side * k_Wide / 2f, full);
                Put(way[i] + side * k_Wide / 2f, full);
                Put(way[i] + side * (k_Wide / 2f + k_Soft), none);
                for (var k = 0; i > 0 && k < 3; k++)
                {
                    int a = (i - 1) * 4 + k, b = i * 4 + k;
                    mesh.AddTriangle(a, b, b + 1);
                    mesh.AddTriangle(a, b + 1, a + 1);
                }
            }
            var across = new Vector2(on.y, -on.x);
            var n = way.Length * 4;
            Put(tip, full);
            Put(way[^1] + across * k_Head * 0.72f, full);
            Put(way[^1] - across * k_Head * 0.72f, full);
            mesh.AddTriangle(n, n + 1, n + 2);
        }
    }
}
