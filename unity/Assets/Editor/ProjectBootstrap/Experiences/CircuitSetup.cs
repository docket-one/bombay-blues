using System;
using System.Collections.Generic;
using BombayBlues.Experiences;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace ProjectBootstrap
{
    // Builds Night Circuit's places and cars from CircuitLine and the art in Art/Circuit. Not in the app yet: the
    // founder judges the look first (CircuitFilm).
    internal static class CircuitSetup
    {
        internal const string Folder = "Assets/_Project/Demos/NightCircuit", Art = "Assets/BombayBlues/Art/Circuit/";
        const float k_Paint = 0f, k_People = 1f, k_Board = 2f, k_Lamp = 3f, k_Window = 4f;
        const float k_Chunk = 120f;
        static readonly Vector3 s_Sun = new(0.800f, 0.400f, 0.447f);

        internal static Texture2D Picture(string name, bool linear = false, bool cover = false)
        {
            var path = Art + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var most = name.StartsWith("trees") ? 4096 : 2048;
            if (importer.maxTextureSize != most || importer.sRGBTexture == linear || importer.anisoLevel != 8)
            {
                (importer.maxTextureSize, importer.sRGBTexture, importer.anisoLevel, importer.mipmapEnabled) = (most, !linear, 8, true);
                (importer.alphaIsTransparency, importer.mipMapsPreserveCoverage, importer.alphaTestReferenceValue) = (false, cover, 0.42f);
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        internal static Material Dress(string name, string shader, params (string slot, Texture picture)[] pictures)
        {
            var material = NatureKit.Material(name, "BombayBlues/" + shader, Folder);
            foreach (var (slot, picture) in pictures)
                material.SetTexture(slot, picture);
            if (material.HasProperty("_Detail"))
                material.SetTexture("_Detail", NatureKit.Detail());
            return material;
        }

        // How much sun reaches a spot between the trees, once Place has planted them.
        internal static Func<Vector3, float> Shade = _ => 1f;

        // Films need nothing kept: saving some 150 pieces takes half a minute.
        internal static bool Keep = true;

        static void Piece(string name, Transform parent, Mesh mesh, Material material)
        {
            if (Keep)
            {
                NatureKit.Place(name, parent, mesh, material, Folder);
                return;
            }
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        struct Tree { public Vector3 Foot; public float Size; public int Kind; }

        static float Wall(CircuitLine line, float at, int side) => line.Wall(at, side);

        internal static Transform Place(CircuitLine line, Transform root)
        {
            StereoBuilder.EnsureFolder(Folder);
            var random = new Random(26);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            var length = line.Length;
            float Lamp(float at, float across)
            {
                var s = (Mathf.Repeat(at / 46f, 1f) - 0.5f) * 46f;
                var x = across - 4.2f;
                return 0.16f + 1.05f * Mathf.Exp(-(s * s / 225f + x * x / 169f));
            }
            bool Stand(float at, int side) => side > 0 && (at > length - 230f || at < 330f) || side > 0 && at is > 2380f and < 2470f;
            bool Pits(float at, int side) => side < 0 && (at > length - 260f || at < 190f);

            // ---- Trees first: they cast the shadows ----
            var rows = new List<Vector3>();
            for (var at = 0f; at < length; at += 6f)
                rows.Add(line.Middle(at));
            // The land follows the road: just under it beside the track, and rolling off between one stretch and the next.
            float Land(Vector3 p)
            {
                float sum = 0f, total = 0f, close = float.MaxValue;
                var which = 0;
                for (var i = 0; i < rows.Count; i++)
                {
                    float x = rows[i].x - p.x, z = rows[i].z - p.z, far = x * x + z * z, w = 1f / ((far + 30f) * (far + 30f));
                    (sum, total) = (sum + rows[i].y * w, total + w);
                    if (far < close)
                        (close, which) = (far, i);
                }
                var (at, across) = line.Locate(p, which * 6f);
                return Mathf.Lerp(line.Height(at, across), sum / total, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(26f, 80f, Mathf.Sqrt(close)))) - 0.65f;
            }
            var trees = new List<Tree>();
            for (var at = 0f; at < length; at += 4.2f)
                foreach (var side in new[] { -1, 1 })
                {
                    if (Pits(at, side))
                        continue;
                    // Woods, with clearings.
                    var thick = NatureKit.Fbm(at * 0.006f + side * 31f, 3f, 3);
                    var count = thick < 0.40f ? 0 : thick < 0.50f ? 1 : 3;
                    for (var i = 0; i < count; i++)
                    {
                        var across = side * (Wall(line, at, side) + (Stand(at, side) ? 34f : 5f) + (i == 0 ? Next(0f, 5f) : Next(6f, 46f)));
                        var foot = line.Point(at + Next(-2f, 2f), across, -0.2f);
                        var clear = true;
                        foreach (var p in rows)
                            clear &= (p - foot).sqrMagnitude > 17f * 17f || Mathf.Abs(across) < 22f && (p - foot).sqrMagnitude > 14f * 14f;
                        if (!clear)
                            continue;
                        foot.y = Land(foot) + 0.35f;
                        var kind = random.NextDouble() < 0.60 ? 0 : random.NextDouble() < 0.5 ? 1 : random.NextDouble() < 0.7 ? 2 : 3;
                        trees.Add(new Tree { Foot = foot, Size = (kind == 0 ? Next(13f, 20f) : kind == 3 ? Next(12f, 16f) : Next(12f, 18f)), Kind = kind });
                    }
                }
            var near = new Dictionary<(int, int), List<Tree>>();
            foreach (var tree in trees)
            {
                var key = (Mathf.FloorToInt(tree.Foot.x / 24f), Mathf.FloorToInt(tree.Foot.z / 24f));
                if (!near.TryGetValue(key, out var list))
                    near[key] = list = new List<Tree>();
                list.Add(tree);
            }
            float Sun(Vector3 p)
            {
                var shade = 0f;
                for (var x = -1; x <= 2; x++)
                    for (var z = -1; z <= 2; z++)
                        if (near.TryGetValue((Mathf.FloorToInt(p.x / 24f) + x, Mathf.FloorToInt(p.z / 24f) + z), out var list))
                            foreach (var tree in list)
                            {
                                var crown = tree.Foot + Vector3.up * tree.Size * 0.55f - p;
                                var off = (crown - s_Sun * Vector3.Dot(crown, s_Sun)).magnitude / (tree.Size * (tree.Kind == 3 ? 0.12f : 0.30f));
                                shade = Mathf.Max(shade, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1.25f, off)));
                            }
                return 1f - shade * 0.92f;
            }

            Shade = Sun;
            var circuit = new GameObject("Royal Park").transform;
            circuit.SetParent(root, false);
            var road = Dress("Road", "Circuit Road");
            road.SetFloat("_Length", length);
            var sides = Dress("Side", "Circuit Side", ("_Boards", Picture("boards")), ("_Crowd", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BombayBlues/Art/Football/crowd.png")));
            var rain = Dress("Rain", "Circuit Rain"); // glows here; rain, smoke and marks for whoever drives
            var wire = Dress("Fence", "Circuit Fence");
            var woods = Dress("Trees", "Circuit Tree", ("_Trees", Picture("trees", cover: true)), ("_Facing", Picture("trees-facing", linear: true)));

            // Everything in 120 m pieces, so what is behind you costs nothing.
            var pieces = Mathf.CeilToInt(length / k_Chunk);
            var stops = new[] { -1f, -9.6f, -7.75f, -6.5f, -4.4f, -2.2f, 0f, 2.2f, 4.4f, 6.5f, 7.75f, 9.6f, 1f };
            for (var piece = 0; piece < pieces; piece++)
            {
                float from = piece * k_Chunk, to = Mathf.Min(length, from + k_Chunk);
                var ground = new NatureKit.Shaper();
                var built = new NatureKit.Shaper();
                var glows = new NatureKit.Shaper();
                var fence = new NatureKit.Shaper();
                var steps = Mathf.RoundToInt((to - from) / 2.5f);
                for (var i = 0; i <= steps; i++)
                {
                    var at = Mathf.Lerp(from, to, i / (float)steps);
                    float left = Wall(line, at, -1) + 7f, right = Wall(line, at, 1) + 7f, bend = line.Bend(at);
                    var kerbs = 0f;
                    for (var k = -24f; k <= 24f; k += 8f)
                        if (Mathf.Abs(line.Bend(at + k)) > Mathf.Abs(kerbs))
                            kerbs = line.Bend(at + k);
                    var edge = Mathf.Abs(kerbs) > 0.0045f ? Mathf.Sign(kerbs) : 0f;
                    for (var j = 0; j < stops.Length; j++)
                    {
                        var x = j == 0 ? -left : j == stops.Length - 1 ? right : stops[j];
                        var p = line.Point(at, x, Mathf.Abs(x) is > 7f and < 8f && edge * x > 0f ? 0.045f : j == 0 || j == stops.Length - 1 ? -0.10f : 0f);
                        var trap = Mathf.InverseLerp(14f, 20f, x < 0f ? left - 7f : right - 7f) * (Mathf.Abs(x) > 9f ? 1f : 0f);
                        ground.Add(p, Vector3.up, new Color(Sun(p), trap, 0f, 1f), new Vector2(at, x), new Vector2(line.Line(at), edge));
                        if (i == 0 || j == 0)
                            continue;
                        int c = ground.Points.Count - 1, d = c - 1, a = c - stops.Length, b = d - stops.Length;
                        ground.Triangle(b, d, c);
                        ground.Triangle(b, c, a);
                    }
                }
                Piece($"Road {piece}", circuit, ground.Mesh(), road);

                void Quad(NatureKit.Shaper into, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float kind, float lamp, Vector2 u0, Vector2 u1, float sun)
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
                // A box in track terms: along from..to, across from..to, height from..to.
                void Box(float a0, float a1, float x0, float x1, float y0, float y1, Color color, float lamp, float sun = 0.8f, float kind = k_Paint)
                {
                    Vector3 P(int a, int x, int y) => line.Point(a == 0 ? a0 : a1, x == 0 ? x0 : x1, y == 0 ? y0 : y1);
                    void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => Quad(built, a, b, c, d, color, kind, lamp, Vector2.zero, Vector2.one, sun);
                    Face(P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1));
                    Face(P(1, 1, 0), P(1, 0, 0), P(1, 0, 1), P(1, 1, 1));
                    Face(P(0, 0, 0), P(0, 0, 1), P(1, 0, 1), P(1, 0, 0));
                    Face(P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1));
                    Face(P(0, 0, 1), P(0, 1, 1), P(1, 1, 1), P(1, 0, 1));
                }

                foreach (var side in new[] { -1, 1 })
                {
                    // Walls with boards on them, a rail, and wire above.
                    var bays = Mathf.Max(1, Mathf.RoundToInt((to - from) / 6f));
                    for (var i = 0; i < bays; i++)
                    {
                        float a = Mathf.Lerp(from, to, i / (float)bays), b = Mathf.Lerp(from, to, (i + 1f) / bays);
                        float xa = side * Wall(line, a, side), xb = side * Wall(line, b, side), lamp = Lamp((a + b) / 2f, xa);
                        Vector3 pa = line.Point(a, xa, -0.05f), pb = line.Point(b, xb, -0.05f), up = Vector3.up * 1.05f;
                        var sun = Sun((pa + pb) / 2f + up * 0.6f);
                        // The boards run three bays each, and change every few.
                        var group = (int)(a / 18f);
                        var which = new Random(group * 7 + side).Next(8);
                        var third = (int)(a / 6f) % 3;
                        var v = 1f - (which + 1f) / 8f;
                        float u0 = third / 3f, u1 = (third + 1f) / 3f;
                        if (side < 0)
                            Quad(built, pa, pb, pb + up, pa + up, Color.white, k_Board, lamp, new Vector2(u0, v + 0.004f), new Vector2(u1, v + 0.121f), sun);
                        else
                            Quad(built, pb, pa, pa + up, pb + up, Color.white, k_Board, lamp, new Vector2(1f - u1, v + 0.004f), new Vector2(1f - u0, v + 0.121f), sun);
                        var outward = line.Point(a, xa + side * 0.35f, -0.05f) - pa;
                        Quad(built, pa + up, pb + up, pb + up + outward, pa + up + outward, new Color(0.55f, 0.55f, 0.53f), k_Paint, lamp, Vector2.zero, Vector2.one, sun);
                        // The posts lean in at the top, as real ones do.
                        Vector3 foot = pa + outward * 0.6f, knee = foot + Vector3.up * 3.5f, tip = knee - outward * 2.2f + Vector3.up * 0.8f;
                        Vector3 foot2 = pb + outward * 0.6f, knee2 = foot2 + Vector3.up * 3.5f, tip2 = knee2 - outward * 2.2f + Vector3.up * 0.8f;
                        var forward = (pb - pa).normalized * 0.05f;
                        var steel = new Color(0.50f, 0.52f, 0.55f);
                        Quad(built, foot - forward, foot + forward, knee + forward, knee - forward, steel, k_Paint, lamp, Vector2.zero, Vector2.one, sun);
                        Quad(built, foot - outward * 0.14f, foot + outward * 0.14f, knee + outward * 0.14f, knee - outward * 0.14f, steel, k_Paint, lamp, Vector2.zero, Vector2.one, sun);
                        Quad(built, knee - forward, knee + forward, tip + forward, tip - forward, steel, k_Paint, lamp, Vector2.zero, Vector2.one, sun);
                        Quad(fence, foot + up, foot2 + up, knee2, knee, Color.white, 0f, lamp, new Vector2(a, 1f), new Vector2(b, 3.5f), sun);
                        Quad(fence, knee, knee2, tip2, tip, Color.white, 0f, lamp, new Vector2(a, 3.5f), new Vector2(b, 4.4f), sun);
                    }
                }
                // Floodlights, both sides in turn with the pools the road shows.
                for (var at = Mathf.Ceil(from / 46f) * 46f + 23f - 46f; at < to; at += 46f)
                {
                    if (at < from)
                        continue;
                    foreach (var side in new[] { -1, 1 })
                    {
                        if (Stand(at, side))
                            continue;
                        var x = side * (Wall(line, at, side) + 1.6f);
                        Box(at - 0.11f, at + 0.11f, x - 0.11f, x + 0.11f, 0f, 13f, new Color(0.42f, 0.44f, 0.47f), 0.5f);
                        Box(at - 1.5f, at + 1.5f, x - side * 1.1f - 0.12f, x - side * 1.1f + 0.12f, 12.6f, 13.3f, new Color(0.30f, 0.31f, 0.33f), 0.5f);
                        Glow(glows, line.Point(at, x - side * 1.3f, 12.95f), 3.2f, 2f);
                        for (var i = -1; i <= 1; i++)
                            Box(at + i * 0.95f - 0.38f, at + i * 0.95f + 0.38f, x - side * 1.26f - 0.02f, x - side * 1.26f + 0.02f, 12.66f, 13.24f, Color.white, 1f, 1f, k_Lamp);
                    }
                }
                // Stands: rows of people under a roof held from behind.
                for (var a = from; a < to - 0.1f; a += 10f)
                {
                    var b = Mathf.Min(a + 10f, to);
                    if (Stand((a + b) / 2f, 1))
                    {
                        float x = Wall(line, a, 1) + 3.2f, lamp = 0.62f;
                        Box(a, b, x, x + 0.3f, -0.1f, 2.2f, new Color(0.55f, 0.56f, 0.58f), lamp);
                        const int tiers = 14;
                        for (var t = 0; t < tiers; t++)
                        {
                            float x0 = x + 0.3f + t * 1.05f, y0 = 1.7f + t * 0.80f;
                            var shade = Mathf.Lerp(0.95f, 0.15f, t / 9f);
                            Quad(built, line.Point(b, x0, y0), line.Point(a, x0, y0), line.Point(a, x0 + 0.55f, y0 + 0.98f), line.Point(b, x0 + 0.55f, y0 + 0.98f), t % 5 == 4 ? new Color(0.75f, 0.74f, 0.70f) : new Color(0.10f, 0.14f, 0.34f), k_People, lamp,
                                new Vector2(-b / 0.56f, t * 2f), new Vector2(-a / 0.56f, t * 2f + 1f), shade);
                            Quad(built, line.Point(b, x0 + 0.5f, y0 + 0.80f), line.Point(a, x0 + 0.5f, y0 + 0.80f), line.Point(a, x0 + 1.05f, y0 + 0.80f), line.Point(b, x0 + 1.05f, y0 + 0.80f), new Color(0.36f, 0.36f, 0.37f), k_Paint, lamp, Vector2.zero, Vector2.one, shade);
                        }
                        float back = x + 0.3f + tiers * 1.05f, high = 1.7f + tiers * 0.80f;
                        Box(a, b, back, back + 0.4f, -0.1f, high + 3.2f, new Color(0.13f, 0.16f, 0.30f), 0.3f, 0.25f);
                        // The roof slopes up toward the track.
                        Vector3 r0 = line.Point(a, x + 1f, high + 4.4f), r1 = line.Point(b, x + 1f, high + 4.4f), r2 = line.Point(b, back + 0.6f, high + 2.8f), r3 = line.Point(a, back + 0.6f, high + 2.8f);
                        Quad(built, r1, r0, r3, r2, new Color(0.78f, 0.79f, 0.80f), k_Paint, 0.55f, Vector2.zero, Vector2.one, 1f);
                        Quad(built, r0 - Vector3.up * 0.4f, r1 - Vector3.up * 0.4f, r2 - Vector3.up * 0.4f, r3 - Vector3.up * 0.4f, new Color(0.30f, 0.32f, 0.36f), k_Paint, 0.30f, Vector2.zero, Vector2.one, 0.05f);
                        Quad(built, r1 - Vector3.up * 0.5f, r0 - Vector3.up * 0.5f, r0 + Vector3.up * 0.25f, r1 + Vector3.up * 0.25f, new Color(0.075f, 0.10f, 0.26f), k_Paint, 0.9f, Vector2.zero, Vector2.one, 1f);
                        Box(a - 0.15f, a + 0.15f, x + 1f, back, high + 3.15f, high + 3.7f, new Color(0.70f, 0.71f, 0.72f), 0.6f, 0.2f);
                        Box(a - 0.16f, a + 0.16f, back - 5f, back - 4.7f, high - 2.6f, high + 3.1f, new Color(0.70f, 0.71f, 0.72f), 0.6f, 0.2f);
                    }
                    if (Pits((a + b) / 2f, -1))
                    {
                        var x = -(Wall(line, a, -1) + 12f);
                        // Garages below, glass above, a deck of umbrellas on top.
                        Box(a, b, x - 12f, x, -0.1f, 4.2f, new Color(0.80f, 0.80f, 0.79f), 0.6f, 0.9f);
                        Quad(built, line.Point(a + 1f, x + 0.05f, 0f), line.Point(b - 1f, x + 0.05f, 0f), line.Point(b - 1f, x + 0.05f, 3.3f), line.Point(a + 1f, x + 0.05f, 3.3f), new Color(0.10f, 0.11f, 0.13f), k_Paint, 1f, Vector2.zero, Vector2.one, 0.2f);
                        Box(a, b, x - 11f, x + 1.4f, 4.2f, 4.7f, new Color(0.075f, 0.10f, 0.26f), 0.7f, 0.9f);
                        Quad(built, line.Point(a, x, 4.7f), line.Point(b, x, 4.7f), line.Point(b, x + 0.4f, 8.4f), line.Point(a, x + 0.4f, 8.4f), new Color(0.72f, 0.73f, 0.74f), k_Window, 0.6f, new Vector2(a / 2.5f, 0f), new Vector2(b / 2.5f, 2f), 0.9f);
                        Box(a, b, x - 11f, x + 2.6f, 8.4f, 8.9f, new Color(0.84f, 0.84f, 0.83f), 0.6f, 1f);
                        Box(a, b, x + 7f, x + 7.25f, 0f, 1.1f, new Color(0.80f, 0.79f, 0.75f), 0.8f, 0.9f);
                    }
                }
                // Our own arch over the start, and one over the way out of the trees.
                foreach (var at in new[] { 26f, 1960f, 2900f })
                    if (at >= from && at < to)
                    {
                        float xl = -Wall(line, at, -1) - 1f, xr = Wall(line, at, 1) + 1f;
                        Box(at, at + 1.2f, xl - 0.9f, xl, 0f, 8.6f, new Color(0.075f, 0.10f, 0.26f), 0.8f);
                        Box(at, at + 1.2f, xr, xr + 0.9f, 0f, 8.6f, new Color(0.075f, 0.10f, 0.26f), 0.8f);
                        Box(at + 0.1f, at + 1.1f, xl, xr, 6.6f, 8.6f, new Color(0.075f, 0.10f, 0.26f), 0.8f);
                        foreach (var (row, x0, x1) in new[] { (0, -12.6f, 12.6f) })
                        {
                            var v = 1f - (row + 1f) / 8f;
                            Quad(built, line.Point(at + 0.06f, x0, 6.85f), line.Point(at + 0.06f, x1, 6.85f), line.Point(at + 0.06f, x1, 8.4f), line.Point(at + 0.06f, x0, 8.4f), Color.white, k_Board, 1f, new Vector2(0f, v + 0.004f), new Vector2(1f, v + 0.121f), 1f);
                        }
                    }
                // Boards that count down to the hard corners.
                foreach (var corner in new[] { 700f, 1740f })
                    for (var i = 1; i <= 3; i++)
                        if (corner - i * 50f is var at && at >= from && at < to)
                            for (var bar = 0; bar < i; bar++)
                                Box(at, at + 0.06f, 9.3f + bar * 0.42f, 9.55f + bar * 0.42f, 0.5f, 1.7f, new Color(0.85f, 0.15f, 0.05f), 0.9f, 1f);
                Piece($"Side {piece}", circuit, built.Mesh(), sides);
                Piece($"Glow {piece}", circuit, glows.Mesh(), rain);
                Piece($"Fence {piece}", circuit, fence.Mesh(), wire);
            }

            var groves = new SortedDictionary<(int, int), NatureKit.Shaper>();
            foreach (var tree in trees)
            {
                var key = (Mathf.FloorToInt(tree.Foot.x / 160f), Mathf.FloorToInt(tree.Foot.z / 160f));
                if (!groves.TryGetValue(key, out var grove))
                    groves[key] = grove = new NatureKit.Shaper();
                var first = grove.Points.Count;
                var tint = Color.Lerp(new Color(0.78f, 0.86f, 0.80f), new Color(1.18f, 1.10f, 0.92f), Next(0f, 1f));
                tint.a = 0.92f;
                var lamp = 0.30f;
                var gap = float.MaxValue;
                foreach (var p in rows)
                    gap = Mathf.Min(gap, (p - tree.Foot).sqrMagnitude);
                lamp *= Mathf.InverseLerp(60f, 14f, Mathf.Sqrt(gap));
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
                Piece($"Trees {x} {z}", circuit, mesh, woods);
            }
            // The land beyond: fine squares near the track, wide ones out to the hills.
            var land = new NatureKit.Shaper();
            List<float> Lines(float from, float to)
            {
                var lines = new List<float> { from - 2600f, from - 1100f, from - 450f, from - 180f, from - 70f };
                for (var x = from; x <= to; x += 13f)
                    lines.Add(x);
                lines.AddRange(new[] { to + 80f, to + 200f, to + 500f, to + 1200f, to + 2700f });
                return lines;
            }
            List<float> xs = Lines(-70f, 890f), zs = Lines(-520f, 1280f);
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
            Piece("Land", circuit, land.Mesh(), road);
            Debug.Log($"[Circuit] Royal Park: {length:F0} m round, {trees.Count} trees, {pieces} pieces");
            return circuit;
        }

        // One square for the Circuit Rain shader: a lamp's glow (2), a tail light's (3) or the shade under a car (4).
        internal static void Glow(NatureKit.Shaper into, Vector3 place, float size, float kind)
        {
            var first = into.Points.Count;
            foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) })
                into.Add(place, Vector3.up, Color.white, corner, new Vector2(size, kind));
            into.Triangle(first, first + 1, first + 2);
            into.Triangle(first, first + 2, first + 3);
        }

        // Where the steering wheel sits.
        internal static readonly Vector3 Wheel = new(0f, 0.600f, -1.225f);
        // Your wrists, in the wheel's own space, and your elbows, which stay where they are (make_car.py prints both).
        static readonly Vector3 k_Wrist = new(0.2004f, -0.0273f, -0.1049f), k_Elbow = new(0.232f, 0.395f, -1.560f);

        internal sealed class Car
        {
            public Transform Root;
            public Transform[] Wheels = new Transform[4], Fins = new Transform[2];
            public Transform Steering;
            public Transform[] Arms;

            // Forearms follow the hands on the wheel.
            public void Reach()
            {
                for (var i = 0; i < 2 && Arms != null; i++)
                {
                    var side = new Vector3(i == 0 ? -1f : 1f, 1f, 1f);
                    var wrist = Steering.localPosition + Steering.localRotation * Vector3.Scale(k_Wrist, side);
                    var along = wrist - Vector3.Scale(k_Elbow, side);
                    Arms[i].localPosition = wrist;
                    Arms[i].localRotation = Quaternion.LookRotation(along, Vector3.up);
                    Arms[i].localScale = new Vector3(1f, 1f, along.magnitude / 0.3065f);
                }
            }
            public Renderer[] Parts;
        }

        internal static Car Build(string name, Transform parent, Material paint, bool yours)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Car.fbx");
            Transform Part(string part, Transform under, Vector3 at, bool mirrored = false)
            {
                var from = Array.Find(model.GetComponentsInChildren<MeshFilter>(), f => f.name == part) ?? throw new Exception($"No {part} in Car.fbx");
                var go = new GameObject(part, typeof(MeshFilter), typeof(MeshRenderer));
                go.GetComponent<MeshFilter>().sharedMesh = from.sharedMesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = paint;
                go.transform.SetParent(under, false);
                go.transform.localPosition = at;
                go.transform.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
                return go.transform;
            }
            var car = new Car { Root = new GameObject(name).transform };
            car.Root.SetParent(parent, false);
            Part("Body", car.Root, Vector3.zero);
            for (var i = 0; i < 4; i++)
            {
                var side = i % 2 == 0 ? -1f : 1f;
                var hub = new GameObject("Hub").transform;
                hub.SetParent(car.Root, false);
                hub.localPosition = new Vector3(side * (i < 2 ? 0.80f : 0.76f), 0.36f, i < 2 ? 0f : -3.6f);
                car.Wheels[i] = Part(i < 2 ? "WheelFront" : "WheelRear", hub, Vector3.zero, side < 0f);
                if (i < 2)
                    car.Fins[i] = Part("Fin", hub, Vector3.zero, side < 0f).parent;
            }
            car.Steering = Part("Steering", car.Root, Wheel);
            car.Steering.localRotation = Quaternion.Euler(14f, 0f, 0f);
            if (yours)
            {
                Part("Hands", car.Steering, Vector3.zero);
                Part("Cockpit", car.Root, Vector3.zero);
                car.Arms = new[] { Part("ArmLeft", car.Root, Vector3.zero), Part("ArmRight", car.Root, Vector3.zero) };
                car.Reach();
            }
            else
            {
                // Someone has to be driving: a helmet.
                var helmet = new NatureKit.Shaper();
                NatureKit.Ball(helmet, 18, 12, d => (new Vector3(d.x * 0.135f, 0.80f + d.y * 0.15f, -1.66f + d.z * 0.165f), d.z > 0.55f && Mathf.Abs(d.y - 0.12f) < 0.34f ? new Color(0.01f, 0.01f, 0.015f) : new Color(0.80f, 0.80f, 0.78f), new Vector2(1f, 1f)));
                var mesh = helmet.Mesh();
                var kind = new Vector2[mesh.vertexCount];
                Array.Fill(kind, new Vector2(1.5f, 0f));
                mesh.uv2 = kind;
                var go = new GameObject("Helmet", typeof(MeshFilter), typeof(MeshRenderer));
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = paint;
                go.transform.SetParent(car.Root, false);
            }
            car.Parts = car.Root.GetComponentsInChildren<Renderer>();
            return car;
        }
    }
}
