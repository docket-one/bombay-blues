using System;
using System.Collections.Generic;
using System.Linq;
using BombayBlues.Experiences;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace ProjectBootstrap
{
    // Builds one of Night Circuit's nine places round its line (CircuitPlace): road, barriers, stands, the pits, and what
    // makes each one itself. CircuitScenery adds the houses, ships, dunes and towers.
    internal sealed partial class CircuitPlaceSetup
    {
        const float k_Paint = 0f, k_People = 1f, k_Board = 2f, k_Lamp = 3f, k_Window = 4f, k_Water = 5f, k_Neon = 6f, k_House = 7f, k_Ribs = 8f;
        const float k_Chunk = 120f, k_Row = 6f, k_Cell = 3f;
        static readonly Vector3 s_Sun = new(0.800f, 0.400f, 0.447f);
        static readonly Color s_Navy = new(0.075f, 0.10f, 0.26f), s_Steel = new(0.50f, 0.52f, 0.55f);

        // What sets a place apart before anything is built. Hills' alpha: how high; Trees: how thick the woods; Palms: metres between.
        struct Look
        {
            public Color Ground, Dry, Stones, Hills, Low, High;
            public float Trees, Slim, Palms, City;
            public bool Sea, Lake;
        }

        static Look Of(CircuitStyle style)
        {
            var park = new Look
            {
                Ground = new Color(0.060f, 0.092f, 0.024f), Dry = new Color(0.150f, 0.165f, 0.058f), Stones = new Color(0.42f, 0.35f, 0.26f), Hills = new Color(0.075f, 0.125f, 0.070f, 1f),
                Low = new Color(0.78f, 0.86f, 0.80f), High = new Color(1.18f, 1.10f, 0.92f), Trees = 1f, Slim = 0.06f,
            };
            switch (style)
            {
                case CircuitStyle.Harbour:
                    (park.Ground, park.Dry, park.Hills) = (new Color(0.10f, 0.10f, 0.05f), new Color(0.24f, 0.21f, 0.13f), new Color(0.15f, 0.16f, 0.11f, 2.3f));
                    (park.Trees, park.Slim, park.Palms, park.Sea) = (0.25f, 0.6f, 46f, true);
                    break;
                case CircuitStyle.Sea:
                    (park.Ground, park.Dry, park.Hills) = (new Color(0.13f, 0.12f, 0.07f), new Color(0.30f, 0.25f, 0.16f), new Color(0.10f, 0.13f, 0.12f, 0.35f));
                    (park.Trees, park.Palms, park.Sea, park.City) = (0f, 17f, true, 1f);
                    break;
                case CircuitStyle.Hills:
                    (park.Ground, park.Dry, park.Stones, park.Hills) = (new Color(0.075f, 0.080f, 0.026f), new Color(0.21f, 0.105f, 0.045f), new Color(0.42f, 0.19f, 0.10f), new Color(0.135f, 0.085f, 0.050f, 2.6f));
                    (park.Low, park.High, park.Trees, park.Slim) = (new Color(0.70f, 0.78f, 0.72f), new Color(1.40f, 0.92f, 0.62f), 1.25f, 0.55f);
                    break;
                case CircuitStyle.Temple:
                    (park.Ground, park.Dry, park.Hills) = (new Color(0.055f, 0.105f, 0.030f), new Color(0.125f, 0.165f, 0.060f), new Color(0.080f, 0.120f, 0.085f, 1.7f));
                    // Above 1.6 the shader makes blossom of it.
                    (park.Low, park.High, park.Trees) = (new Color(1.95f, 1.42f, 1.60f), new Color(2.00f, 1.66f, 1.74f), 0.75f);
                    break;
                case CircuitStyle.Air:
                    (park.Ground, park.Dry, park.Hills) = (new Color(0.085f, 0.110f, 0.034f), new Color(0.210f, 0.200f, 0.085f), new Color(0.10f, 0.14f, 0.08f, 0.35f));
                    park.Trees = 0.45f;
                    break;
                case CircuitStyle.Lake:
                    (park.Ground, park.Hills) = (new Color(0.052f, 0.100f, 0.030f), new Color(0.070f, 0.115f, 0.085f, 1.9f));
                    (park.Trees, park.Slim, park.Lake) = (0.7f, 0.25f, true);
                    break;
                case CircuitStyle.Docks:
                    (park.Ground, park.Dry, park.Hills) = (new Color(0.10f, 0.10f, 0.095f), new Color(0.16f, 0.155f, 0.14f), new Color(0.10f, 0.11f, 0.13f, 0.2f));
                    (park.Trees, park.Sea, park.City) = (0f, true, 1f);
                    break;
                case CircuitStyle.Desert:
                    (park.Ground, park.Dry, park.Stones, park.Hills) = (new Color(0.42f, 0.28f, 0.145f), new Color(0.56f, 0.40f, 0.22f), new Color(0.46f, 0.37f, 0.27f), new Color(0.36f, 0.22f, 0.12f, 0.8f));
                    (park.Trees, park.Palms) = (0f, 120f);
                    break;
            }
            return park;
        }

        struct Tree { public Vector3 Foot; public float Size; public int Kind; }

        readonly CircuitPlace m_Place;
        readonly CircuitLine m_Line;
        readonly CircuitStyle m_Style;
        readonly Look m_Look;
        readonly Random m_Random;
        readonly Transform m_Root;
        readonly List<Vector3> m_Rows = new();
        readonly Dictionary<(int, int), float> m_Tall = new();
        readonly Dictionary<(int, int), List<Tree>> m_Near = new();
        readonly List<Tree> m_Trees = new();
        readonly List<(Vector3 at, float reach)> m_Taken = new();
        readonly SortedDictionary<(int, int), NatureKit.Shaper> m_Town = new();
        readonly List<(float at, int side)> m_Corners = new();     // the hard ones, and which side is outside
        readonly bool[,] m_Stands;
        readonly float m_Length;
        Vector2 m_Low = Vector2.one * 9999f, m_High = Vector2.one * -9999f;
        Vector3 m_Way;             // to the open sea
        float m_Shore, m_Level, m_Tunnel = -1f;
        Vector4 m_Lake;            // where (x, z), how wide, how high

        const float k_Tunnel = 130f;

        float Next(float a, float b) => Mathf.Lerp(a, b, (float)m_Random.NextDouble());
        float Wall(float at, int side) => m_Line.Wall(at, side);
        bool Pitted(float at, int side, float more = 0f) => side < 0 && Mathf.Repeat(at - m_Line.PitIn + more, m_Length) < m_Line.PitLong + 2f * more;
        bool Stand(float at, int side) => m_Stands[(int)(Mathf.Repeat(at, m_Length) / 10f) % m_Stands.GetLength(0), side < 0 ? 0 : 1];
        bool Covered(float at) => m_Tunnel >= 0f && Mathf.Repeat(at - m_Tunnel, m_Length) < k_Tunnel;
        bool AtSea(Vector3 p, float over = 0f) => m_Look.Sea && Vector3.Dot(p, m_Way) > m_Shore + over;
        bool InLake(Vector3 p, float over = 0f) => m_Look.Lake && new Vector2(p.x - m_Lake.x, p.z - m_Lake.y).magnitude < m_Lake.z + over;

        internal static CircuitTrack Place(CircuitPlace place, Transform root) => new CircuitPlaceSetup(place, root).Make();

        CircuitPlaceSetup(CircuitPlace place, Transform root)
        {
            (m_Place, m_Line, m_Style, m_Look, m_Length, m_Random) = (place, place.Line, place.Style, Of(place.Style), place.Line.Length, new Random(26));
            m_Root = new GameObject("Circuit " + place.Id).transform;
            m_Root.SetParent(root, false);
            m_Stands = new bool[Mathf.CeilToInt(m_Length / 10f), 2];
        }

        // Water just beyond: nothing is put in the way of the view.
        bool Open(float at, int side) => m_Line.Point(at, side * (Wall(at, side) + 75f)) is var p && (InLake(p, 35f) || m_Style == CircuitStyle.Sea && AtSea(p));

        // How far the nearest piece of road is, and where on it.
        (float far, float at) Nearest(Vector3 p)
        {
            var close = float.MaxValue;
            var which = 0;
            for (var i = 0; i < m_Rows.Count; i++)
            {
                float x = m_Rows[i].x - p.x, z = m_Rows[i].z - p.z, far = x * x + z * z;
                if (far < close)
                    (close, which) = (far, i);
            }
            return (Mathf.Sqrt(close), which * k_Row);
        }

        // Nothing but this stretch of road is near: room for something this wide, this far out from the middle.
        bool Room(Vector3 p, float across, float reach)
        {
            if (Nearest(p).far < Mathf.Min(Mathf.Abs(across) - 1.5f, 200f) || AtSea(p, 9f) || InLake(p, 9f))
                return false;
            foreach (var (at, wide) in m_Taken)
                if ((at - p).sqrMagnitude < (wide + reach) * (wide + reach))
                    return false;
            return true;
        }

        // The land follows the road: just under it beside the track, and rolling off between one stretch and the next.
        float Land(Vector3 p)
        {
            float sum = 0f, total = 0f, close = float.MaxValue;
            var which = 0;
            for (var i = 0; i < m_Rows.Count; i++)
            {
                float x = m_Rows[i].x - p.x, z = m_Rows[i].z - p.z, far = x * x + z * z, w = 1f / ((far + 30f) * (far + 30f));
                (sum, total) = (sum + m_Rows[i].y * w, total + w);
                if (far < close)
                    (close, which) = (far, i);
            }
            close = Mathf.Sqrt(close);
            var (at, across) = m_Line.Locate(p, which * k_Row);
            var high = Mathf.Lerp(m_Line.Height(at, across), sum / total, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(26f, 80f, close))) - 0.65f;
            var free = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(55f, 230f, close));
            if (m_Style == CircuitStyle.Desert)
                high += free * 26f * Mathf.Pow(NatureKit.Ridges(p.x * 0.0045f + 3f, p.z * 0.0075f, 4), 1.4f);
            else if (m_Style is CircuitStyle.Hills or CircuitStyle.Harbour or CircuitStyle.Temple)
                high += free * 34f * NatureKit.Fbm(p.x * 0.005f + 9f, p.z * 0.005f, 4);
            if (m_Look.Sea)
                high = Mathf.Lerp(high, m_Level - 5f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(m_Shore, m_Shore + 16f, Vector3.Dot(p, m_Way))));
            if (m_Look.Lake)
                high = Mathf.Lerp(m_Lake.w - 4f, high, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(m_Lake.z - 6f, m_Lake.z + 16f, new Vector2(p.x - m_Lake.x, p.z - m_Lake.y).magnitude)));
            return high;
        }

        // How much sun reaches a spot between trees, houses and stands.
        float Sun(Vector3 p)
        {
            var shade = 0f;
            for (var x = -1; x <= 2; x++)
                for (var z = -1; z <= 2; z++)
                    if (m_Near.TryGetValue((Mathf.FloorToInt(p.x / 24f) + x, Mathf.FloorToInt(p.z / 24f) + z), out var list))
                        foreach (var tree in list)
                        {
                            var crown = tree.Foot + Vector3.up * tree.Size * 0.55f - p;
                            var off = (crown - s_Sun * Vector3.Dot(crown, s_Sun)).magnitude / (tree.Size * (tree.Kind == 3 ? 0.12f : 0.30f));
                            shade = Mathf.Max(shade, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1.25f, off)));
                        }
            if (m_Tall.Count > 0)
                for (var far = 1.5f; far < 90f && shade < 1f; far += 2f)
                {
                    var q = p + s_Sun * (far / 0.9165f);
                    if (m_Tall.TryGetValue((Mathf.FloorToInt(q.x / k_Cell), Mathf.FloorToInt(q.z / k_Cell)), out var high) && high > q.y)
                        shade = Mathf.Max(shade, Mathf.Clamp01((high - q.y) / 1.2f));
                }
            return 1f - shade * 0.92f;
        }

        // Something this high stands on these corners and throws a shadow.
        void Rise(Vector3 a, Vector3 b, Vector3 c, float high)
        {
            float u = (b - a).magnitude, v = (c - a).magnitude;
            for (var i = 0f; i <= u; i += 2f)
                for (var j = 0f; j <= v; j += 2f)
                {
                    var p = a + (b - a) * (i / Mathf.Max(u, 0.1f)) + (c - a) * (j / Mathf.Max(v, 0.1f));
                    var key = (Mathf.FloorToInt(p.x / k_Cell), Mathf.FloorToInt(p.z / k_Cell));
                    m_Tall[key] = m_Tall.TryGetValue(key, out var was) ? Mathf.Max(was, high) : high;
                }
        }

        void Survey()
        {
            for (var at = 0f; at < m_Length; at += k_Row)
            {
                var p = m_Line.Middle(at);
                m_Rows.Add(p);
                (m_Low, m_High) = (Vector2.Min(m_Low, new Vector2(p.x, p.z)), Vector2.Max(m_High, new Vector2(p.x, p.z)));
            }
            if (m_Look.Sea)
            {
                // The sea lies where most of the road can run along it.
                var best = -1;
                for (var d = 0; d < 48; d++)
                {
                    var way = Quaternion.Euler(0f, d * 7.5f, 0f) * Vector3.forward;
                    var edge = m_Rows.Max(p => Vector3.Dot(p, way));
                    var along = m_Rows.Count(p => Vector3.Dot(p, way) > edge - 28f);
                    if (along > best)
                        (best, m_Way, m_Shore) = (along, way, edge + m_Line.Base + 9f);
                }
                m_Level = m_Rows.Where(p => Vector3.Dot(p, m_Way) > m_Shore - 70f).Min(p => p.y) - 2.6f;
            }
            if (m_Look.Lake)
            {
                var wide = 0f;
                for (var x = m_Low.x; x < m_High.x; x += 12f)
                    for (var z = m_Low.y; z < m_High.y; z += 12f)
                        if (Nearest(new Vector3(x, 0f, z)).far is var far && far > wide)
                            (wide, m_Lake) = (far, new Vector4(x, z, 0f, 0f));
                var middle = new Vector3(m_Lake.x, 0f, m_Lake.y);
                m_Lake.w = m_Rows.Where(p => new Vector2(p.x - middle.x, p.z - middle.z).magnitude < wide + 90f).Min(p => p.y) - 1.6f;
                m_Lake.z = Mathf.Min(wide - 36f, 170f);
            }
            // The corners cars brake hardest for.
            var pilot = new CircuitPilot(m_Line, 0f);
            var drops = new List<(float drop, float at)>();
            for (var at = 0f; at < m_Length; at += 5f)
                if (pilot.Fast(at) < pilot.Fast(at - 5f) && pilot.Fast(at) <= pilot.Fast(at + 5f))
                    drops.Add((Enumerable.Range(1, 40).Max(k => pilot.Fast(at - k * 5f)) - pilot.Fast(at), at));
            foreach (var (_, at) in drops.OrderByDescending(d => d.drop))
                if (m_Corners.Count < 4 && m_Corners.All(c => Mathf.Abs(Mathf.Repeat(c.at - at + m_Length / 2f, m_Length) - m_Length / 2f) > 330f))
                    m_Corners.Add((at, m_Line.Bend(at) > 0f ? -1 : 1));
            void Seats(float from, float to, int side)
            {
                for (var at = from; at < to; at += 10f)
                {
                    var across = side * (Wall(at + 5f, side) + 11f);
                    var p = m_Line.Point(at + 5f, across);
                    if (!Pitted(at + 5f, side, 30f) && Nearest(p).far > Mathf.Abs(across) - 2.5f && !AtSea(p) && !InLake(p, 12f))
                        m_Stands[(int)(Mathf.Repeat(at + 5f, m_Length) / 10f) % m_Stands.GetLength(0), side < 0 ? 0 : 1] = true;
                }
            }
            Seats(m_Length - (m_Style == CircuitStyle.Park ? 230f : 180f), m_Length + (m_Style == CircuitStyle.Park ? 330f : 110f), 1);
            foreach (var (at, side) in m_Corners.Take(3))
                Seats(at - 60f, at + 20f, side);
            // They shade the road less than they would: the start is better in the sun.
            for (var i = 0; i < m_Stands.GetLength(0); i++)
                for (var j = 0; j < 2; j++)
                    if (m_Stands[i, j])
                    {
                        float at = i * 10f, side = j == 0 ? -1f : 1f, wall = Wall(at + 5f, j == 0 ? -1 : 1);
                        Rise(m_Line.Point(at, side * (wall + 3.2f)), m_Line.Point(at + 10f, side * (wall + 3.2f)), m_Line.Point(at, side * (wall + 19f)), m_Line.Middle(at).y + 6f);
                        m_Taken.Add((m_Line.Point(at + 5f, side * (wall + 11f)), 11f));
                    }
            for (var b = 0; b < CircuitLine.PitBoxes; b++)
            {
                float at = m_Line.Box(b), front = -(m_Line.Base + CircuitLine.PitWide);
                Rise(m_Line.Point(at - 6f, front), m_Line.Point(at + 6f, front), m_Line.Point(at - 6f, front - 12f), m_Line.Middle(at).y + 8.8f);
                m_Taken.Add((m_Line.Point(at, front - 6f), 9f));
            }
            if (m_Style == CircuitStyle.Harbour)
            {
                // Under the hotel: the straightest stretch away from the start.
                var least = float.MaxValue;
                for (var at = 420f; at < m_Length - 520f; at += 20f)
                {
                    var bend = Enumerable.Range(0, 14).Max(k => Mathf.Abs(m_Line.Bend(at + k * 10f)));
                    if (bend < least && !Stand(at, 1) && !Stand(at, -1) && !Stand(at + k_Tunnel, 1) && !Stand(at + k_Tunnel, -1))
                        (least, m_Tunnel) = (bend, at);
                }
                for (var at = m_Tunnel; at < m_Tunnel + k_Tunnel; at += 5f)
                    Rise(m_Line.Point(at, -m_Line.Base - 1f), m_Line.Point(at + 5f, -m_Line.Base - 1f), m_Line.Point(at, m_Line.Base + 1f), m_Line.Middle(at).y + 30f);
            }
        }

        void Plant()
        {
            for (var at = 0f; at < m_Length; at += 4.2f)
                foreach (var side in new[] { -1, 1 })
                {
                    if (Pitted(at, side, 20f) || m_Look.Trees <= 0f || Open(at, side))
                        continue;
                    // Woods, with clearings.
                    var thick = NatureKit.Fbm(at * 0.006f + side * 31f, 3f, 3) - (1f - Mathf.Min(1f, m_Look.Trees)) * 0.22f;
                    var count = thick < 0.40f ? 0 : thick < 0.50f ? 1 : m_Look.Trees > 1.1f ? 4 : 3;
                    for (var i = 0; i < count; i++)
                    {
                        var across = side * (Wall(at, side) + (Stand(at, side) ? 34f : 5f) + (i == 0 ? Next(0f, 5f) : Next(6f, 46f)));
                        var foot = m_Line.Point(at + Next(-2f, 2f), across, -0.2f);
                        var (roll, which, last) = (m_Random.NextDouble(), m_Random.NextDouble(), m_Random.NextDouble());
                        if (Nearest(foot).far < Mathf.Min(17f, Mathf.Abs(across) - 1f) || !Room(foot, 0f, 1.5f))
                            continue;
                        foot.y = Land(foot) + 0.35f;
                        var kind = roll < m_Look.Slim ? 3 : m_Style == CircuitStyle.Temple ? which < 0.5 ? 0 : 1 : which < 0.62 ? 0 : last < 0.6 ? 1 : 2;
                        m_Trees.Add(new Tree { Foot = foot, Size = kind == 0 ? Next(13f, 20f) : kind == 3 ? Next(12f, m_Style == CircuitStyle.Hills ? 24f : 16f) : Next(12f, 18f) * (m_Style == CircuitStyle.Temple ? 0.7f : 1f), Kind = kind });
                    }
                }
            foreach (var tree in m_Trees)
            {
                var key = (Mathf.FloorToInt(tree.Foot.x / 24f), Mathf.FloorToInt(tree.Foot.z / 24f));
                if (!m_Near.TryGetValue(key, out var list))
                    m_Near[key] = list = new List<Tree>();
                list.Add(tree);
            }
        }

        static void Quad(NatureKit.Shaper into, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float kind, float lamp, Vector2 u0, Vector2 u1, float sun)
        {
            var n = Vector3.Cross(b - a, d - a).normalized;
            color.a = sun;
            var first = into.Points.Count;
            into.Add(a, n, color, new Vector2(u0.x, u0.y), new Vector2(kind, lamp));
            into.Add(b, n, color, new Vector2(u1.x, u0.y), new Vector2(kind, lamp));
            into.Add(c, n, color, new Vector2(u1.x, u1.y), new Vector2(kind, lamp));
            into.Add(d, n, color, new Vector2(u0.x, u1.y), new Vector2(kind, lamp));
            into.Triangle(first, first + 1, first + 2);
            into.Triangle(first, first + 2, first + 3);
        }

        // Meshes are kept inside the scene, not as files, and only on the graphics side once loaded.
        void Piece(string name, NatureKit.Shaper shape, Material material)
        {
            if (shape.Points.Count == 0)
                return;
            Piece(name, shape.Mesh(), material);
        }

        void Piece(string name, Mesh mesh, Material material)
        {
            mesh.name = name;
            var readable = new SerializedObject(mesh);
            readable.FindProperty("m_IsReadable").boolValue = false;
            readable.ApplyModifiedPropertiesWithoutUndo();
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(m_Root, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var seen = go.GetComponent<MeshRenderer>();
            (seen.sharedMaterial, seen.shadowCastingMode, seen.receiveShadows) = (material, UnityEngine.Rendering.ShadowCastingMode.Off, false);
        }

        // The land beyond: fine squares near the track, wide ones out to the hills.
        void Spread(Material road, Material sides)
        {
            var land = new NatureKit.Shaper();
            List<float> Lines(float from, float to)
            {
                var lines = new List<float> { from - 2600f, from - 1100f, from - 450f, from - 180f, from - 70f };
                for (var x = from; x <= to; x += 13f)
                    lines.Add(x);
                lines.AddRange(new[] { to + 80f, to + 200f, to + 500f, to + 1200f, to + 2700f });
                return lines;
            }
            List<float> xs = Lines(m_Low.x - 90f, m_High.x + 90f), zs = Lines(m_Low.y - 90f, m_High.y + 90f);
            for (var i = 0; i < xs.Count; i++)
                for (var j = 0; j < zs.Count; j++)
                {
                    var p = new Vector3(xs[i], 0f, zs[j]);
                    p.y = Land(p);
                    land.Add(p, Vector3.up, new Color(0.9f, 0f, 1f, 1f), new Vector2(0f, 60f));
                    if (i == 0 || j == 0)
                        continue;
                    int d = land.Points.Count - 1, c = d - 1, b = d - zs.Count, a = b - 1;
                    land.Triangle(a, d, b);
                    land.Triangle(a, c, d);
                }
            Piece("Land", land, road);
            var water = new NatureKit.Shaper();
            var deep = m_Style == CircuitStyle.Lake ? new Color(0.020f, 0.060f, 0.055f) : m_Style == CircuitStyle.Harbour ? new Color(0.010f, 0.075f, 0.110f) : new Color(0.030f, 0.070f, 0.080f);
            if (m_Look.Sea)
            {
                Vector3 side = Vector3.Cross(Vector3.up, m_Way), from = m_Way * m_Shore + side * Vector3.Dot(new Vector3((m_Low.x + m_High.x) / 2f, 0f, (m_Low.y + m_High.y) / 2f), side) + Vector3.up * m_Level;
                Quad(water, from - side * 4500f, from + side * 4500f, from + side * 4500f + m_Way * 5000f, from - side * 4500f + m_Way * 5000f, deep, k_Water, 0f, Vector2.zero, Vector2.one, 1f);
            }
            if (m_Look.Lake)
            {
                Vector3 c = new(m_Lake.x, m_Lake.w, m_Lake.y), x = Vector3.right * (m_Lake.z + 14f), z = Vector3.forward * (m_Lake.z + 14f);
                Quad(water, c - x - z, c + x - z, c + x + z, c - x + z, deep, k_Water, 0f, Vector2.zero, Vector2.one, 1f);
            }
            Piece("Water", water, sides);
        }

        CircuitTrack Make()
        {
            StereoBuilder.EnsureFolder(CircuitSetup.Folder);
            Survey();
            Dress();
            Plant();
            var road = CircuitSetup.Dress("Road " + m_Place.Id, "Circuit Road");
            road.SetFloat("_Length", m_Length);
            road.SetVector("_Pits", new Vector4(m_Line.PitIn, m_Line.PitLong, m_Line.Base, 0f));
            var sides = CircuitSetup.Dress("Side", "Circuit Side", ("_Boards", CircuitSetup.Picture("boards")), ("_Crowd", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BombayBlues/Art/Football/crowd.png")));
            var rain = CircuitSetup.Dress("Rain", "Circuit Rain");      // glows here; rain, smoke and marks for whoever drives
            var wire = CircuitSetup.Dress("Fence", "Circuit Fence");
            var woods = CircuitSetup.Dress("Trees", "Circuit Tree", ("_Trees", CircuitSetup.Picture("trees", cover: true)), ("_Facing", CircuitSetup.Picture("trees-facing", linear: true)));
            // Everything in 120 m pieces, so what is behind you costs nothing.
            var pieces = Mathf.CeilToInt(m_Length / k_Chunk);
            for (var piece = 0; piece < pieces; piece++)
            {
                float from = piece * k_Chunk, to = Mathf.Min(m_Length, from + k_Chunk);
                (m_Built, m_Glows, m_Wire) = (new NatureKit.Shaper(), new NatureKit.Shaper(), new NatureKit.Shaper());
                Piece($"Road {piece}", Pave(from, to), road);
                Fence(from, to);
                Light(from, to);
                Seat(from, to);
                Arch(from, to);
                Tunnel(from, to);
                Garages(from, to);
                Piece($"Side {piece}", m_Built, sides);
                Piece($"Glow {piece}", m_Glows, rain);
                Piece($"Fence {piece}", m_Wire, wire);
            }
            foreach (var ((x, z), town) in m_Town)
                Piece($"Town {x} {z}", town, sides);
            Grow(woods);
            Spread(road, sides);

            var track = m_Root.gameObject.AddComponent<CircuitTrack>();
            (track.Id, track.Ground, track.Dry, track.Stones, track.Hills) = (m_Place.Id, m_Look.Ground, m_Look.Dry, m_Look.Stones, m_Look.Hills);
            track.Sea = new Vector4(m_Way.x, m_Look.City, m_Way.z, m_Look.Sea ? 0.72f : 0f);
            var rows = Mathf.FloorToInt(m_Length / CircuitStage.ShadeStep);
            track.Shade = new byte[rows * CircuitStage.ShadeAcross];
            for (var i = 0; i < track.Shade.Length; i++)
                track.Shade[i] = (byte)(255f * Sun(m_Line.Point(i / CircuitStage.ShadeAcross * CircuitStage.ShadeStep, (i % CircuitStage.ShadeAcross - (CircuitStage.ShadeAcross - 1) / 2) * CircuitStage.ShadeWide, 0.6f)));
            Debug.Log($"[Circuit] {m_Place.Name}: {m_Length:F0} m round, {m_Trees.Count} trees, {m_Town.Values.Sum(t => t.Points.Count / 4)} town sides, {pieces} pieces, corners {string.Join(" ", m_Corners.Select(c => $"{c.at:F0}"))}, tunnel {m_Tunnel:F0}, lake {m_Lake.z:F0}");
            return track;
        }

        void Grow(Material woods)
        {
            var groves = new SortedDictionary<(int, int), NatureKit.Shaper>();
            foreach (var tree in m_Trees)
            {
                var key = (Mathf.FloorToInt(tree.Foot.x / 160f), Mathf.FloorToInt(tree.Foot.z / 160f));
                if (!groves.TryGetValue(key, out var grove))
                    groves[key] = grove = new NatureKit.Shaper();
                var first = grove.Points.Count;
                var tint = tree.Kind == 3 && m_Style == CircuitStyle.Temple ? new Color(0.8f, 0.9f, 0.8f) : Color.Lerp(m_Look.Low, m_Look.High, Next(0f, 1f));
                tint.a = 0.92f;
                var lamp = 0.30f * Mathf.InverseLerp(60f, 14f, Nearest(tree.Foot).far);
                foreach (var corner in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) })
                    grove.Add(tree.Foot, new Vector3(0f, tree.Size, 0f), tint, corner, new Vector2(tree.Kind + 0.5f, lamp));
                grove.Triangle(first, first + 1, first + 2);
                grove.Triangle(first, first + 2, first + 3);
            }
            foreach (var ((x, z), grove) in groves)
            {
                var mesh = grove.Mesh();
                var bounds = mesh.bounds;
                bounds.Expand(new Vector3(22f, 44f, 22f));
                mesh.bounds = bounds;
                Piece($"Trees {x} {z}", mesh, woods);
            }
        }
    }
}
