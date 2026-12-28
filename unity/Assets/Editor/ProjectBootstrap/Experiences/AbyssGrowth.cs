using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;
using static ProjectBootstrap.AbyssKit;
using static ProjectBootstrap.NatureKit;

namespace ProjectBootstrap
{
    // Abyss's living things: what grows is painted once and stood up on cards, so a thick reef costs few triangles;
    // the animals are shaped. All drawn by our own code.
    internal static class AbyssGrowth
    {
        // ---- Pictures of growth: R shade, A shape ----

        sealed class Paper
        {
            public readonly int Size;
            readonly float[] m_Shade, m_Alpha;
            readonly bool m_Wraps;
            public Paper(int size, bool wraps) => (Size, m_Shade, m_Alpha, m_Wraps) = (size, Enumerable.Repeat(0.5f, size * size).ToArray(), new float[size * size], wraps);

            void Dot(float x, float y, float shade)
            {
                int xi = Mathf.RoundToInt(x), yi = Mathf.RoundToInt(y);
                if (m_Wraps)
                    yi = (yi % Size + Size) % Size;
                if (xi < 1 || xi >= Size - 1 || yi < (m_Wraps ? 0 : 1) || yi >= (m_Wraps ? Size : Size - 1))
                    return;
                m_Shade[yi * Size + xi] = shade;
                m_Alpha[yi * Size + xi] = 1f;
            }

            // A stroke along a path, as wide as asked at each point, with a lit rib and darker edges.
            public void Stroke(Func<float, Vector2> path, Func<float, float> half, float length, Func<float, float, float> shade)
            {
                var steps = Mathf.CeilToInt(length * 1.6f);
                for (var i = 0; i <= steps; i++)
                {
                    var t = i / (float)steps;
                    var at = path(t);
                    var along = (path(Mathf.Min(1f, t + 0.01f)) - path(Mathf.Max(0f, t - 0.01f))).normalized;
                    var side = new Vector2(-along.y, along.x);
                    var wide = half(t);
                    for (var w = -wide; w <= wide; w += 0.6f)
                    {
                        var p = at + side * w;
                        Dot(p.x, p.y, shade(t, wide < 0.6f ? 0f : w / wide));
                    }
                }
            }

            public Texture2D Picture(string name, float hold)
            {
                var picture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true) { name = name, wrapModeU = TextureWrapMode.Clamp, wrapModeV = m_Wraps ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, anisoLevel = 4, filterMode = FilterMode.Trilinear };
                picture.SetPixels(m_Shade.Select((s, i) => new Color(s, s, s, m_Alpha[i])).ToArray());
                picture.Apply(true);
                // Thin things vanish as they shrink: hold on to their shape in the small copies.
                for (var level = 1; level < picture.mipmapCount; level++)
                {
                    var pixels = picture.GetPixels(level);
                    for (var i = 0; i < pixels.Length; i++)
                        pixels[i].a = Mathf.Clamp01(pixels[i].a * (1f + level * hold));
                    picture.SetPixels(pixels, level);
                }
                picture.Apply(false);
                return picture;
            }
        }

        // A hanging column of kelp: long ruffled blades off several stems. Repeats upward.
        internal static Texture2D Fronds()
        {
            var random = new Random(3);
            var paper = new Paper(512, true);
            for (var layer = 0; layer < 3; layer++)
                for (var i = 0; i < 23; i++)
                {
                    var side = random.Next(2) == 0 ? -1f : 1f;
                    var root = new Vector2(256f + Next(random, -52f, 52f), Next(random, 0f, 512f));
                    float length = Next(random, 110f, 215f), droop = Next(random, 0.3f, 1.35f), wide = Next(random, 10f, 19f), ruffle = Next(random, 0f, 6f);
                    var dark = 0.28f + 0.20f * layer + Next(random, -0.08f, 0.10f);
                    Vector2 Path(float t) => root + new Vector2(side * length * (t - 0.12f * t * t), length * (0.42f * t - droop * t * t) + Mathf.Sin(t * 13f + ruffle) * 4f);
                    paper.Stroke(Path, t => wide * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 0.93f + 0.05f)), 0.75f) + 0.8f, length * 1.25f,
                        (t, w) => dark + 0.22f * (1f - Mathf.Abs(w)) * (Mathf.Abs(w) < 0.12f ? 1.5f : 0.6f) + 0.12f * Mathf.Sin(t * 40f + w * 3f) + 0.10f * t);
                }
            for (var i = 0; i < 4; i++)
            {
                var x = 205f + i * 34f;
                paper.Stroke(t => new Vector2(x + 7f * Mathf.Sin(t * Mathf.PI * 2f + i), t * 512f), _ => 2.6f, 512f, (_, w) => 0.42f + 0.25f * (1f - Mathf.Abs(w)));
            }
            return paper.Picture("Fronds", 0.10f);
        }

        // A sea fan: one net of fine branches.
        internal static Texture2D FanNet()
        {
            var random = new Random(8);
            var paper = new Paper(512, false);
            void Branch(Vector2 from, float angle, float length, float wide, int left)
            {
                var bend = Next(random, -0.25f, 0.25f);
                var to = from + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * length;
                var off = new Vector2(to.x - 256f, (to.y - 250f) * 1.02f);
                if (off.magnitude > 238f && from.y > 60f)
                    return;
                var middle = (from + to) / 2f + new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle)) * bend * length;
                paper.Stroke(t => Vector2.Lerp(Vector2.Lerp(from, middle, t), Vector2.Lerp(middle, to, t), t), t => Mathf.Lerp(wide, wide * 0.78f, t), length, (_, w) => 0.45f + 0.35f * (1f - Mathf.Abs(w)) + 0.03f * left);
                if (left <= 0)
                    return;
                var spread = Next(random, 0.34f, 0.62f);
                Branch(to, angle * 0.96f - spread * Next(random, 0.5f, 1f), length * Next(random, 0.84f, 0.96f), Mathf.Max(1.6f, wide * 0.72f), left - 1);
                Branch(to, angle * 0.96f + spread * Next(random, 0.5f, 1f), length * Next(random, 0.84f, 0.96f), Mathf.Max(1.1f, wide * 0.72f), left - 1);
                if (left % 2 == 0)
                    Branch(from + (to - from) * 0.55f, angle + (random.Next(2) == 0 ? -0.9f : 0.9f), length * 0.72f, Mathf.Max(1.1f, wide * 0.5f), left - 2);
            }
            foreach (var a in new[] { -0.75f, -0.38f, 0f, 0.36f, 0.78f })
                Branch(new Vector2(256f, 4f), a, 78f, 8f, 6);
            return paper.Picture("Fan", 0.03f);
        }

        // Turf and soft weed: a low thicket.
        internal static Texture2D Turf()
        {
            var random = new Random(12);
            var paper = new Paper(512, false);
            for (var i = 0; i < 150; i++)
            {
                var x = 256f + Next(random, -190f, 190f);
                var lean = (x - 256f) / 190f * 0.7f + Next(random, -0.35f, 0.35f);
                var tall = Next(random, 110f, 420f) * (1f - 0.45f * Mathf.Abs(x - 256f) / 190f);
                var wide = Next(random, 3f, 8f);
                var curl = Next(random, -0.5f, 0.5f);
                var shade = Mathf.Lerp(0.25f, 0.62f, i / 150f);
                Vector2 Path(float t) => new(x + tall * (lean * t + curl * t * t * 0.4f), 2f + tall * t * (1f - 0.12f * t));
                paper.Stroke(Path, t => wide * (1f - 0.75f * t) + 0.8f, tall, (t, w) => shade * (0.45f + 0.75f * t) + 0.12f * (1f - Mathf.Abs(w)));
                if (i % 3 != 0)
                    continue;
                for (var k = 1; k < 9; k++)
                {
                    var t = k / 9.5f;
                    var from = Path(t);
                    var way = (k % 2 == 0 ? 1f : -1f) * Next(random, 14f, 34f);
                    paper.Stroke(s => from + new Vector2(way * s, Mathf.Abs(way) * 0.8f * s), s => 3.2f * (1f - 0.6f * s), Mathf.Abs(way) * 1.3f, (_, _) => shade * (0.6f + 0.7f * t));
                }
            }
            return paper.Picture("Turf", 0.14f);
        }

        // Branching hard coral, pale at its growing tips.
        internal static Texture2D Staghorn()
        {
            var random = new Random(21);
            var paper = new Paper(512, false);
            void Branch(Vector2 from, float angle, float length, float wide, int left)
            {
                var to = from + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * length;
                paper.Stroke(t => Vector2.Lerp(from, to, t), t => Mathf.Lerp(wide, wide * 0.82f, t), length, (t, w) => 0.34f + 0.30f * (1f - w * w) + (left == 0 ? 0.35f * t : 0f) + 0.05f * Mathf.Sin(t * length * 0.9f + w * 4f));
                if (left <= 0)
                    return;
                for (var k = 0; k < (left > 2 ? 3 : 2); k++)
                    Branch(Vector2.Lerp(from, to, Next(random, 0.65f, 1f)), Mathf.Clamp(angle * 0.85f + Next(random, -0.72f, 0.72f), -1.45f, 1.45f), length * Next(random, 0.66f, 0.92f), wide * 0.78f, left - 1);
            }
            for (var i = 0; i < 6; i++)
                Branch(new Vector2(256f + (i - 2.5f) * 26f, 3f), (i - 2.5f) * 0.36f, 118f, 15f, 4);
            return paper.Picture("Staghorn", 0.08f);
        }

        // ---- Standing it up ----

        static void Card(Shaper shaper, Vector3 foot, Vector3 side, Vector3 up, Vector3 normal, float swayTop, Color color, float from = 0f, float to = 1f)
        {
            int At(float a, float b) => shaper.Add(foot + side * (a - 0.5f) + up * b, (normal + side.normalized * (a - 0.5f) * 0.9f).normalized, color * new Color(1f, 1f, 1f, 0.55f + 0.45f * b), new Vector2(swayTop * b, 0f), new Vector2(a, Mathf.Lerp(from, to, b)));
            int p = At(0f, 0f), q = At(0f, 1f), r = At(1f, 1f), s = At(1f, 0f);
            shaper.Triangle(p, q, r);
            shaper.Triangle(p, r, s);
        }

        // One card, facing this way.
        internal static void Stand(Shaper shaper, Vector3 foot, float wide, float tall, float yaw, float back, Color color, float sway)
        {
            var out3 = Polar(yaw, 1f);
            Card(shaper, foot, Vector3.Cross(Vector3.up, out3) * wide, (Vector3.up + out3 * back) * tall, (out3 * -0.7f + Vector3.up * 0.5f).normalized, sway, color);
        }

        // Two or three crossed cards.
        internal static void Tuft(Shaper shaper, Vector3 foot, float size, float tall, Color color, int cards, float sway, Random random)
        {
            var turn = Next(random, 0f, 180f);
            for (var i = 0; i < cards; i++)
            {
                var out3 = Polar(turn + i * 180f / cards, 1f);
                Card(shaper, foot, Vector3.Cross(Vector3.up, out3) * size, (Vector3.up + out3 * Next(random, -0.25f, 0.25f)) * tall, (Vector3.up * 0.8f + out3 * 0.5f).normalized, sway, color * Next(random, 0.8f, 1.2f) * new Color(1f, 1f, 1f, 0f) + new Color(0f, 0f, 0f, 1f));
            }
        }

        // A kelp plant as crossed ribbons that lean and drift.
        internal static void KelpColumn(Shaper shaper, Vector3 foot, float height, float wide, Random random)
        {
            var lean = new Vector3(Next(random, -0.4f, 1.3f), 0f, Next(random, -1f, 1f)) * height * 0.16f;
            float phase = Next(random, 0f, 6f), start = Next(random, 0f, 1f), turn = Next(random, 0f, 180f), shade = Next(random, 0.75f, 1.15f);
            var parts = Mathf.CeilToInt(height / 1.6f);
            Vector3 At(float t) => foot + Vector3.up * height * t + lean * t * t + new Vector3(Mathf.Sin(t * 5f + phase), 0f, Mathf.Cos(t * 4f + phase)) * 1.1f * t;
            for (var k = 0; k < 2; k++)
            {
                var out3 = Polar(turn + k * 90f, 1f);
                var side = Vector3.Cross(Vector3.up, out3);
                var first = shaper.Points.Count;
                for (var i = 0; i <= parts; i++)
                {
                    var t = i / (float)parts;
                    var half = wide * 0.5f * Mathf.Lerp(0.45f, 1f, Step(0f, 0.22f, t)) * Mathf.Lerp(1f, 0.25f, Step(0.86f, 1f, t)) * (1f + 0.18f * Mathf.Sin(t * 11f + phase));
                    var color = Color.Lerp(new Color(0.12f, 0.052f, 0.009f), new Color(0.44f, 0.19f, 0.02f), t) * shade;
                    color.a = Mathf.Lerp(0.45f, 1f, t);
                    foreach (var way in new[] { -1f, 1f })
                        shaper.Add(At(t) + side * half * way, (out3 * 0.4f + Vector3.up + side * way * 0.5f).normalized, color, new Vector2(t * t * 1.1f, 0f), new Vector2(way * 0.5f + 0.5f, start + t * height / (wide * 1.15f)));
                }
                for (var i = 0; i < parts; i++)
                {
                    var a = first + i * 2;
                    shaper.Triangle(a, a + 1, a + 2);
                    shaper.Triangle(a + 1, a + 3, a + 2);
                }
            }
        }

        // ---- Rock and hard coral. uv0.y below zero: how thickly things grow on it ----

        static void Crusted(Shaper shaper, int from, float much)
        {
            for (var i = from; i < shaper.Points.Count; i++)
                shaper.Uv0[i] = new Vector2(0f, -much);
        }

        // Broken reef rock: ledges, overhangs and holes instead of a pebble.
        internal static void Boulder(Shaper shaper, Vector3 centre, Vector3 half, int seed, float growth, int columns = 24, int rows = 15)
        {
            var first = shaper.Points.Count;
            var turn = Quaternion.Euler(0f, seed * 77f % 360f, 0f);
            Ball(shaper, columns, rows, d =>
            {
                var big = Fbm(d.x * 1.7f + seed, d.z * 1.7f + d.y * 0.9f, 3) - 0.5f;
                var ledge = Mathf.Abs(Mathf.Repeat(d.y * 2.3f + big * 1.6f + seed * 0.37f, 1f) - 0.5f) - 0.25f;
                var lumps = Ridges(d.x * 2.6f + seed * 1.3f, d.z * 2.6f - d.y * 2.1f, 4) - 0.5f;
                var r = 0.92f + big * 0.75f + ledge * 0.34f + lumps * 0.30f;
                var p = turn * Vector3.Scale(d * r, half);
                return (centre + p, new Color(0.17f, 0.155f, 0.12f, Mathf.Lerp(0.30f, 1f, Step(-0.7f, 0.35f, d.y)) * Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(-0.2f, 0.2f, ledge))), default);
            });
            Crusted(shaper, first, growth);
        }

        // A dome of brain coral.
        internal static void Dome(Shaper shaper, Vector3 foot, float size, Color color, int seed)
        {
            Ball(shaper, 16, 9, d =>
            {
                var groove = 0.5f + 0.5f * Mathf.Sin(Fbm(d.x * 2.4f + seed, d.z * 2.4f + d.y, 3) * 42f);
                return (foot + Vector3.Scale(d, new Vector3(1f, 0.72f, 1f)) * size * (1f + 0.035f * groove), color * (0.55f + 0.6f * groove) * new Color(1f, 1f, 1f, 0f) + new Color(0f, 0f, 0f, Mathf.Lerp(0.35f, 1f, Step(-0.4f, 0.4f, d.y))), default);
            });
        }

        // Table coral: plates on a stalk.
        internal static void Table(Shaper shaper, Vector3 foot, float size, Color color, Random random)
        {
            for (var i = 0; i < 2; i++)
            {
                var high = size * (0.35f + 0.28f * i);
                var wide = size * (0.85f - 0.25f * i);
                Lathe(shaper, foot + new Vector3(Next(random, -0.25f, 0.25f), 0f, Next(random, -0.25f, 0.25f)) * size * i,
                    new List<Vector2> { new(wide * 0.10f, -0.2f), new(wide * 0.09f, high * 0.6f), new(wide * 0.45f, high * 0.90f), new(wide, high * 1.05f), new(wide * 0.98f, high * 1.12f), new(wide * 0.5f, high), new(0.01f, high * 0.97f) }, 15, k => (k > 3 ? color : color * 0.55f) * new Color(1f, 1f, 1f, 0f) + new Color(0f, 0f, 0f, k > 3 ? 1f : 0.4f));
            }
        }

        // ---- Animals ----

        static void Flap(Shaper shaper, int across, int along, Func<float, float, Vector3> at, Func<float, float, Color> color)
        {
            var first = shaper.Points.Count;
            for (var c = 0; c <= across; c++)
                for (var r = 0; r <= along; r++)
                {
                    float u = c / (float)across, v = r / (float)along;
                    var normal = Vector3.Cross(at(u, v + 0.01f) - at(u, v - 0.01f), at(u + 0.01f, v) - at(u - 0.01f, v)).normalized;
                    shaper.Add(at(u, v), normal.y < 0f ? -normal : normal, color(u, v), new Vector2(0f, 0.15f), new Vector2(0f, 0.35f));
                }
            Weave(shaper, first, across, along + 1);
        }

        internal static void Turtle(Shaper into, Vector3 place, Quaternion facing, float size)
        {
            var one = new Shaper();
            Color shell = new(0.23f, 0.125f, 0.035f, 1f), line = new(0.56f, 0.42f, 0.17f, 1f), skin = new(0.16f, 0.17f, 0.11f, 1f), belly = new(0.62f, 0.56f, 0.38f, 1f);
            Ball(one, 40, 22, d =>
            {
                var p = new Vector3(d.x * (0.40f + 0.05f * d.z), d.y > 0f ? d.y * 0.185f : d.y * 0.085f, d.z * 0.52f - 0.04f * d.x * d.x);
                // Scutes: a row down the back, a ring of large ones, a rim of small ones.
                var reach = new Vector2(p.x / 0.42f, p.z / 0.52f).magnitude;
                var turn = Mathf.Atan2(p.x, p.z) / (Mathf.PI * 2f);
                float Near(float v) => Mathf.Abs(Mathf.Repeat(v + 0.5f, 1f) - 0.5f);
                var seam = reach > 0.86f ? Near(turn * 22f) * 0.6f : Mathf.Abs(p.x) < 0.115f ? Mathf.Min(Near(p.z * 4.8f + 0.5f), (0.115f - Mathf.Abs(p.x)) * 9f) : Mathf.Min(Near(turn * 9f + 0.25f), Mathf.Min((Mathf.Abs(p.x) - 0.115f) * 9f, (0.86f - reach) * 4f));
                var color = d.y < -0.15f ? belly : Color.Lerp(line, shell * (0.75f + 0.7f * Fbm(p.x * 14f, p.z * 14f)), Mathf.Clamp01(seam * 7f));
                color.a = 1f;
                return (p, color, new Vector2(0f, 0.25f));
            });
            Color Skin(float u, float v)
            {
                var scale = Mathf.Repeat(Fbm(u * 9f, v * 13f, 3) * 6f, 1f);
                var c = Color.Lerp(line * 1.1f, skin, Mathf.Clamp01(scale * 3f));
                c.a = 1f;
                return c;
            }
            Ball(one, 14, 10, d => (new Vector3(d.x * 0.085f, 0.03f + d.y * 0.075f, 0.65f + d.z * 0.135f), Skin(d.x + 2f, d.z), new Vector2(0f, 0.3f)));
            Ball(one, 10, 6, d => (new Vector3(d.x * 0.075f, 0.015f + d.y * 0.06f, 0.52f + d.z * 0.10f), Skin(d.x + 4f, d.z), new Vector2(0f, 0.2f)));
            foreach (var s in new[] { -1f, 1f })
            {
                Ball(one, 8, 6, d => (new Vector3(s * 0.075f, 0.055f, 0.69f) + d * 0.022f, new Color(0.01f, 0.01f, 0.01f, 1f), new Vector2(0f, 1f)));
                // Front flippers, long and swept, one stroke up; the small ones behind.
                Flap(one, 7, 14, (u, v) =>
                {
                    var wide = 0.155f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(v * 0.86f + 0.12f)), 0.6f);
                    return new Vector3(s * (0.30f + 0.70f * v), 0.02f + 0.20f * Mathf.Sin(v * 2.1f) + (s > 0f ? 0.05f : 0f) * v, 0.36f + 0.10f * Mathf.Sin(v * 3f) - 0.52f * v * v + (0.5f - u) * wide);
                }, Skin);
                Flap(one, 5, 7, (u, v) => new Vector3(s * (0.24f + 0.25f * v), -0.01f - 0.03f * v, -0.42f - 0.20f * v + (0.5f - u) * 0.15f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(v * 0.8f + 0.2f))), Skin);
            }
            Into(into, one, Matrix4x4.TRS(place, facing, Vector3.one * size));
        }

        // A manta, wings raised, seen against the light.
        internal static void Manta(Shaper into, Vector3 place, Quaternion facing, float size)
        {
            var one = new Shaper();
            foreach (var under in new[] { 0f, 1f })
                Flap(one, 28, 12, (u, v) =>
                {
                    var x = u * 2f - 1f;
                    var k = Mathf.Abs(x);
                    var front = Mathf.Lerp(0.42f, -0.18f, Mathf.Pow(k, 1.25f)) - (k < 0.09f ? 0.05f : 0f);
                    var back = Mathf.Lerp(-0.42f, -0.24f, Mathf.Pow(k, 0.65f));
                    var thick = 0.085f * (1f - Mathf.Pow(k, 0.55f)) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(v * 0.94f + 0.03f));
                    return new Vector3(x, 0.30f * k * k * (x > 0f ? 1f : 0.75f) + (under > 0f ? -thick : thick), Mathf.Lerp(back, front, v));
                }, (u, v) => under > 0f ? new Color(0.66f, 0.68f, 0.66f, 1f) * (Mathf.Abs(u - 0.5f) > 0.36f ? 0.35f : 1f) : new Color(0.035f, 0.045f, 0.055f, 1f));
            Tube(one, new[] { new Vector3(0f, 0f, -0.40f), new Vector3(0.02f, 0.01f, -0.75f), new Vector3(0.08f, 0.03f, -1.15f) }, t => 0.016f * (1f - 0.8f * t), _ => new Color(0.03f, 0.04f, 0.05f, 1f), 5);
            foreach (var s in new[] { -1f, 1f })
                Tube(one, new[] { new Vector3(s * 0.10f, 0f, 0.36f), new Vector3(s * 0.12f, -0.01f, 0.47f), new Vector3(s * 0.085f, -0.02f, 0.55f) }, t => 0.024f * (1f - 0.5f * t), _ => new Color(0.05f, 0.06f, 0.07f, 1f), 6);
            Into(into, one, Matrix4x4.TRS(place, facing, Vector3.one * size));
        }

        // Fry: too small and far for more than a sliver each.
        internal static void Fry(Shaper shaper, Vector3 middle, Vector3 half, Vector3 toward, int count, float size, Color color, Random random)
        {
            for (var i = 0; i < count; i++)
            {
                var d = new Vector3(Next(random, -1f, 1f), Next(random, -1f, 1f), Next(random, -1f, 1f));
                d = d.normalized * Mathf.Pow((float)random.NextDouble(), 0.45f);
                var at = middle + Vector3.Scale(d, half);
                var way = (toward + new Vector3(Next(random, -0.2f, 0.2f), Next(random, -0.12f, 0.12f), Next(random, -0.2f, 0.2f))).normalized * size;
                var up = Vector3.up * size * 0.19f;
                var shade = color * Next(random, 0.6f, 1.3f);
                shade.a = 1f;
                int A(Vector3 p) => shaper.Add(p, (Vector3.up * 0.6f - way.normalized * 0.1f + Vector3.back * 0.5f).normalized, shade, new Vector2(0f, 0.7f));
                int nose = A(at + way * 0.5f), top = A(at + up), low = A(at - up), tail = A(at - way * 0.38f), high = A(at - way * 0.6f + up * 0.8f), down = A(at - way * 0.6f - up * 0.8f);
                shaper.Triangle(nose, top, low);
                shaper.Triangle(top, tail, low);
                shaper.Triangle(tail, high, down);
            }
        }

        // Specks adrift in the water: they give the eyes something near to measure the dark by.
        internal static void Snow(Shaper shaper, Vector3 eye, Quaternion facing, int count, float near, float far, Color color, Random random)
        {
            for (var i = 0; i < count; i++)
            {
                var way = facing * Toward(Next(random, -72f, 72f), Next(random, -40f, 48f));
                var reach = Mathf.Lerp(near, far, Mathf.Pow((float)random.NextDouble(), 0.8f));
                var at = eye + way * reach;
                var size = Next(random, 0.0016f, 0.0034f) * Mathf.Sqrt(reach);
                var right = Vector3.Cross(Vector3.up, way).normalized * size;
                var up = Vector3.Cross(way, right).normalized * size;
                int A(Vector3 p) => shaper.Add(p, -way, color, new Vector2(0.15f, 0f), new Vector2(0.10f, 1f));
                int a = A(at + right), b = A(at + up), c = A(at - right), d = A(at - up);
                shaper.Triangle(a, b, c);
                shaper.Triangle(a, c, d);
            }
        }
    }
}
