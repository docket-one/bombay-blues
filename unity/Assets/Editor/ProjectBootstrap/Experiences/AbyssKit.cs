using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;
using static ProjectBootstrap.NatureKit;

namespace ProjectBootstrap
{
    // The things of Abyss, each drawn into a Shaper: Jugnu's cabin, the reef, the freighter and the Long One.
    // Colour alpha: how open to the light (in the cabin: how glossy). uv0.x sways it in the current.
    internal static class AbyssKit
    {
        internal static float Next(Random random, float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
        static Color Of(float r, float g, float b, float a = 1f) => new(r, g, b, a);

        static void Into(Shaper into, Shaper from, Matrix4x4 by)
        {
            var first = into.Points.Count;
            for (var i = 0; i < from.Points.Count; i++)
                into.Add(by.MultiplyPoint3x4(from.Points[i]), by.MultiplyVector(from.Normals[i]).normalized, from.Colors[i], from.Uv0[i], from.Uv1[i]);
            foreach (var t in from.Triangles)
                into.Triangles.Add(first + t);
        }

        // A smooth path through these places.
        internal static List<Vector3> Curve(int steps, params Vector3[] through)
        {
            var path = new List<Vector3>();
            for (var s = 0; s <= steps; s++)
            {
                var at = s / (float)steps * (through.Length - 1);
                var i = Mathf.Min((int)at, through.Length - 2);
                var t = at - i;
                Vector3 P(int k) => through[Mathf.Clamp(k, 0, through.Length - 1)];
                Vector3 a = P(i - 1), b = P(i), c = P(i + 1), d = P(i + 2);
                path.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t));
            }
            return path;
        }

        // A surface given by a rule, u across and v along, both 0..1; hole leaves parts out.
        static void Sheet(Shaper shaper, int across, int along, Func<float, float, Vector3> at, Func<float, float, Color> color, Func<Vector3, bool> hole = null, Vector2 uv1 = default)
        {
            var first = shaper.Points.Count;
            for (var c = 0; c <= across; c++)
                for (var r = 0; r <= along; r++)
                {
                    float u = c / (float)across, v = r / (float)along;
                    const float e = 0.002f;
                    var normal = Vector3.Cross(at(u, v + e) - at(u, v - e), at(u + e, v) - at(u - e, v)).normalized;
                    shaper.Add(at(u, v), normal, color(u, v), default, uv1);
                }
            for (var c = 0; c < across; c++)
                for (var r = 0; r < along; r++)
                {
                    var a = first + c * (along + 1) + r;
                    var b = a + along + 1;
                    if (hole != null && hole((shaper.Points[a] + shaper.Points[b + 1]) / 2f))
                        continue;
                    shaper.Triangle(a, a + 1, b);
                    shaper.Triangle(b, a + 1, b + 1);
                }
        }

        // ---- The reef ----

        internal static void Kelp(Shaper shaper, Vector3 foot, float height, Random random)
        {
            var lean = new Vector3(Next(random, -1f, 1f), 0f, Next(random, -1f, 1f)) * height * 0.10f;
            var phase = Next(random, 0f, 6f);
            Vector3 At(float t) => foot + Vector3.up * height * t + lean * t * t + new Vector3(Mathf.Sin(t * 5f + phase), 0f, Mathf.Cos(t * 4f + phase)) * 0.35f * t;
            Tube(shaper, Enumerable.Range(0, 11).Select(i => At(i / 10f)).ToList(), t => Mathf.Lerp(0.06f, 0.025f, t), t => Of(0.10f, 0.13f, 0.035f), 5, t => t * t * 1.1f);
            var blades = (int)(height * 3.4f);
            for (var i = 0; i < blades; i++)
            {
                var t = Mathf.Lerp(0.07f, 1f, (i + Next(random, 0f, 1f)) / blades);
                var root = At(t);
                var out3 = Polar(i * 137.5f + Next(random, -25f, 25f), 1f);
                var length = Next(random, 0.9f, 1.7f) * Mathf.Lerp(1f, 0.75f, t);
                var side = Vector3.Cross(Vector3.up, out3);
                var first = shaper.Points.Count;
                var shade = Next(random, 0.75f, 1.25f);
                for (var s = 0; s <= 5; s++)
                {
                    var k = s / 5f;
                    var middle = root + out3 * length * k + Vector3.up * (length * (0.35f * k - 0.75f * k * k)) + side * (0.09f * Mathf.Sin(k * 7f + i));
                    var wide = 0.13f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(k * 0.92f + 0.08f)) + 0.008f;
                    var color = Color.Lerp(Of(0.10f, 0.12f, 0.03f), Of(0.26f, 0.24f, 0.05f), k) * shade;
                    color.a = 1f;
                    var normal = (Vector3.up + out3 * 0.4f).normalized;
                    foreach (var way in new[] { -1f, 1f })
                        shaper.Add(middle + side * wide * way, (normal + side * way * 0.35f).normalized, color, new Vector2(t * t * 1.1f + k * 0.10f, 0.12f), new Vector2(0f, 1f));
                }
                for (var s = 0; s < 5; s++)
                {
                    var a = first + s * 2;
                    shaper.Triangle(a, a + 1, a + 2);
                    shaper.Triangle(a + 1, a + 3, a + 2);
                }
            }
        }

        internal static void Fish(Shaper shaper, Vector3 at, Quaternion facing, float size, Color back, Color belly, float bend)
        {
            var one = new Shaper();
            Ball(one, 6, 7, d =>
            {
                var z = d.z;
                var taper = Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(-1f, 0.3f, z));
                var p = new Vector3(d.x * 0.085f * taper + bend * Mathf.Min(0f, z) * z * 0.16f, d.y * 0.21f * taper, z * 0.5f);
                var color = Color.Lerp(belly, back, Step(-0.35f, 0.35f, d.y));
                return (p, color, new Vector2(0f, 0.7f));
            });
            var tail = new Vector3(bend * 0.16f, 0f, -0.46f);
            void Fin(Vector3 a, Vector3 b, Vector3 c)
            {
                var n = Vector3.Cross(b - a, c - a).normalized;
                int i = one.Add(a, n, back, new Vector2(0f, 0.4f), new Vector2(0f, 1f)), j = one.Add(b, n, back, new Vector2(0f, 0.4f), new Vector2(0f, 1f)), k = one.Add(c, n, back, new Vector2(0f, 0.4f), new Vector2(0f, 1f));
                one.Triangle(i, j, k);
            }
            Fin(tail, tail + new Vector3(bend * 0.08f, 0.20f, -0.24f), tail + new Vector3(bend * 0.04f, 0f, -0.12f));
            Fin(tail, tail + new Vector3(bend * 0.04f, 0f, -0.12f), tail + new Vector3(bend * 0.08f, -0.20f, -0.24f));
            Fin(new Vector3(0f, 0.17f, 0.16f), new Vector3(0f, 0.31f, -0.10f), new Vector3(0f, 0.15f, -0.24f));
            Fin(new Vector3(0f, -0.16f, -0.02f), new Vector3(0f, -0.27f, -0.18f), new Vector3(0f, -0.13f, -0.22f));
            Into(shaper, one, Matrix4x4.TRS(at, facing, Vector3.one * size));
        }

        internal static void School(Shaper shaper, Vector3 middle, Vector3 half, Vector3 toward, int count, float size, Color back, Color belly, Random random)
        {
            for (var i = 0; i < count; i++)
            {
                var d = new Vector3(Next(random, -1f, 1f), Next(random, -1f, 1f), Next(random, -1f, 1f));
                d *= Mathf.Lerp(0.5f, 1f, (float)random.NextDouble()) / Mathf.Max(0.6f, d.magnitude);
                var at = middle + Vector3.Scale(d, half);
                // They turn round the middle, as a real school does.
                var way = (toward + Vector3.Cross(Vector3.up, d) * 0.35f + new Vector3(Next(random, -0.12f, 0.12f), Next(random, -0.08f, 0.08f), Next(random, -0.12f, 0.12f))).normalized;
                Fish(shaper, at, Quaternion.LookRotation(way), size * Next(random, 0.75f, 1.2f), back, belly, Next(random, -1f, 1f));
            }
        }

        // A flat branching fan, standing across the current.
        internal static void Fan(Shaper shaper, Vector3 foot, float size, float yaw, Color color, Random random)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            void Branch(Vector3 from, float angle, float length, float thick, int left)
            {
                var way = turn * new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f);
                var bow = turn * Vector3.forward * Next(random, -0.03f, 0.03f) * size;
                var to = from + way * length + bow;
                Tube(shaper, new[] { from, (from + to) / 2f + bow, to }, t => thick * (1f - 0.35f * t), _ => color, 4, t => 0.03f);
                if (left <= 0)
                    return;
                for (var k = 0; k < (left > 3 ? 3 : 2); k++)
                    Branch(to, angle * 0.9f + (k - (left > 3 ? 1f : 0.5f)) * Next(random, 0.45f, 0.75f), length * Next(random, 0.68f, 0.86f), thick * 0.66f, left - 1);
            }
            Branch(foot, Next(random, -0.1f, 0.1f), size * 0.27f, size * 0.026f, 4);
        }

        internal static void Sponge(Shaper shaper, Vector3 foot, float size, Color color, Random random)
        {
            for (var i = 0; i < 5; i++)
            {
                var tall = size * Next(random, 0.5f, 1.1f);
                var wide = size * Next(random, 0.10f, 0.15f);
                var outline = new List<Vector2> { new(wide * 0.6f, -0.1f), new(wide * 0.85f, tall * 0.3f), new(wide, tall * 0.7f), new(wide * 1.12f, tall * 0.96f), new(wide, tall), new(wide * 0.72f, tall * 0.94f), new(wide * 0.5f, tall * 0.6f) };
                Lathe(shaper, foot + Polar(i * 72f + Next(random, -20f, 20f), size * 0.17f), outline, 8, k => k > 4 ? color * 0.35f + Color.black : color);
            }
        }

        // ---- The freighter, on its own keel line: z along it, y up, the deck at 11 m ----

        internal static void Freighter(Shaper hull, Shaper steel)
        {
            const float half = 46f;
            float Wide(float z) => 7.2f * Mathf.Pow(Mathf.Clamp01((half + 1f - z) / 20f), 0.62f) * Mathf.Lerp(0.72f, 1f, Mathf.InverseLerp(-half, -half + 12f, z));
            float Rise(float z) => 11f + 2.6f * Step(26f, half, z) + 0.8f * Step(-30f, -half, z);
            Vector3 Side(float u, float v)
            {
                var z = Mathf.Lerp(-half, half, v);
                var a = (u - 0.5f) * 2f; // -1 port deck edge, 0 keel, 1 starboard
                var s = Mathf.Sign(a);
                var k = Mathf.Abs(a);
                var y = Rise(z) * Mathf.Pow(k, 1.9f);
                var flare = Mathf.Lerp(1f, 0.35f + 0.65f * k, Step(20f, half, z));
                var x = Wide(z) * Mathf.Min(1f, Mathf.Pow(k * 1.75f, 0.42f)) * flare;
                // The bow leans forward as it rises; plates have buckled a little.
                var dent = (Fbm(z * 0.11f + 3f * s, y * 0.14f) - 0.5f) * 1.1f;
                return new Vector3(s * (x + dent * Mathf.Clamp01(k * 3f - 0.4f)), y, z + 4.5f * Step(30f, half, z) * k);
            }
            Color Paint(float u, float v)
            {
                var y = Side(u, v).y;
                return y < 4.6f ? Of(0.22f, 0.045f, 0.030f) : y < 5.0f ? Of(0.42f, 0.40f, 0.34f) : Of(0.055f, 0.075f, 0.085f);
            }
            // Torn open amidships.
            bool Hole(Vector3 p)
            {
                var d = new Vector2((p.z - 5f) / 8.5f, (p.y - 5.4f) / 3.4f).magnitude + (Fbm(p.z * 0.8f, p.y * 0.9f) - 0.5f) * 0.9f;
                return p.x < 0f && d < 0.95f;
            }
            Sheet(hull, 56, 120, Side, Paint, Hole);
            // Decks and ribs seen through the tear.
            for (var i = 0; i < 9; i++)
                Box(steel, new Vector3(-5.9f, 5.6f, -5f + i * 2.4f), new Vector3(0.25f, 8.6f, 0.22f), Quaternion.Euler(0f, 0f, 4f), Of(0.12f, 0.08f, 0.06f, 0.35f));
            foreach (var y in new[] { 3.2f, 7.1f })
                Box(steel, new Vector3(0f, y, 4f), new Vector3(12f, 0.18f, 26f), Quaternion.identity, Of(0.10f, 0.075f, 0.06f, 0.25f));
            // The deck, its hatches, winches and rails.
            Sheet(hull, 10, 60, (u, v) =>
            {
                var z = Mathf.Lerp(-half, half - 1f, v);
                return new Vector3((u * 2f - 1f) * Wide(z) * 0.97f, Rise(z) - 0.75f, z);
            }, (_, _) => Of(0.13f, 0.115f, 0.09f));
            foreach (var z in new[] { -8f, 8f, 23f })
            {
                Box(steel, new Vector3(0f, 11.1f, z), new Vector3(7.4f, 1.6f, 10f), Quaternion.identity, Of(0.14f, 0.13f, 0.10f));
                Box(steel, new Vector3(0.3f, 12.0f, z + 1.2f), new Vector3(7.6f, 0.25f, 4.2f), Quaternion.Euler(3f, 5f, 2f), Of(0.20f, 0.17f, 0.11f));
            }
            foreach (var z in new[] { 0.5f, 16f })
            {
                Tube(steel, new[] { new Vector3(0f, 10f, z), new Vector3(0f, 18f, z), new Vector3(0f, 25f, z) }, t => Mathf.Lerp(0.42f, 0.22f, t), _ => Of(0.26f, 0.21f, 0.13f), 10);
                foreach (var s in new[] { -1f, 1f })
                {
                    Tube(steel, new[] { new Vector3(s * 0.4f, 12.4f, z), new Vector3(s * 3.2f, 17f, z + s * 4f), new Vector3(s * 6.4f, 21.5f, z + s * 7.5f) }, t => 0.16f, _ => Of(0.26f, 0.21f, 0.13f), 7);
                    for (var k = 0; k < 3; k++)
                        Tube(steel, new[] { new Vector3(0f, 24.5f - k, z), Vector3.Lerp(new Vector3(0f, 24.5f, z), new Vector3(s * 6.4f, 21.5f, z + s * 7.5f), 0.5f) + Vector3.down * (0.5f + k), new Vector3(s * (6.4f - k * 1.2f), 21.5f - k * 2f, z + s * (7.5f - k)) }, t => 0.035f, _ => Of(0.10f, 0.08f, 0.06f), 4);
                }
            }
            foreach (var s in new[] { -1f, 1f })
            {
                for (var level = 0; level < 3; level++)
                {
                    var rail = new List<Vector3>();
                    for (var i = 0; i <= 40; i++)
                    {
                        var z = Mathf.Lerp(-44f, 44f, i / 40f);
                        rail.Add(new Vector3(s * Wide(z) * 0.96f, Rise(z) - 0.1f + level * 0.45f + (Fbm(z * 0.3f, s) - 0.5f) * 0.35f, z));
                    }
                    Tube(steel, rail, t => 0.035f, _ => Of(0.30f, 0.27f, 0.20f), 4);
                }
                for (var i = 0; i <= 50; i++)
                {
                    var z = Mathf.Lerp(-44f, 44f, i / 50f);
                    Box(steel, new Vector3(s * Wide(z) * 0.96f, Rise(z) + 0.2f, z), new Vector3(0.06f, 1.5f, 0.06f), Quaternion.identity, Of(0.30f, 0.27f, 0.20f));
                }
            }
            // The house at the stern: four floors, windows, wings, funnel.
            for (var f = 0; f < 4; f++)
            {
                var y = 12f + f * 2.7f;
                var size = new Vector3(12.4f - f * 1.3f, 2.7f, 13f - f * 2f);
                Box(steel, new Vector3(0f, y, -31f), size, Quaternion.identity, Of(0.36f, 0.34f, 0.27f));
                Box(steel, new Vector3(0f, y + 1.35f, -31f), size + new Vector3(1.6f, -2.55f, 1.4f), Quaternion.identity, Of(0.28f, 0.26f, 0.21f));
                var windows = 7 - f;
                for (var i = 0; i < windows; i++)
                {
                    var x = (i - (windows - 1) / 2f) * 1.5f;
                    Box(steel, new Vector3(x, y + 0.25f, -31f + size.z / 2f), new Vector3(0.85f, 0.95f, 0.10f), Quaternion.identity, Of(0.004f, 0.006f, 0.008f, 0.1f));
                    foreach (var s in new[] { -1f, 1f })
                        Box(steel, new Vector3(s * size.x / 2f, y + 0.25f, -31f + x), new Vector3(0.10f, 0.95f, 0.85f), Quaternion.identity, Of(0.004f, 0.006f, 0.008f, 0.1f));
                }
            }
            Box(steel, new Vector3(0f, 22.2f, -28.5f), new Vector3(15.5f, 0.35f, 3f), Quaternion.identity, Of(0.33f, 0.30f, 0.24f));
            Lathe(steel, new Vector3(0f, 21.5f, -37f), new List<Vector2> { new(2.0f, 0f), new(1.9f, 4f), new(1.85f, 7f), new(2.05f, 7.2f), new(1.7f, 7.2f), new(1.5f, 5f) }, 18, i => i is 1 or 2 ? Of(0.34f, 0.10f, 0.045f) : Of(0.05f, 0.05f, 0.05f));
        }

        // ---- The Long One: a colony on a rope. Swimming bells in front, then feeding polyps with trailing threads ----

        internal static void LongOne(Shaper shaper, IReadOnlyList<Vector3> rope, float awake, Random random)
        {
            Color Cold(float k) => Color.Lerp(Of(0.35f, 0.75f, 1.0f), Of(0.75f, 0.55f, 1.0f), k);
            var total = 0f;
            for (var i = 1; i < rope.Count; i++)
                total += Vector3.Distance(rope[i - 1], rope[i]);
            Tube(shaper, rope, t => Mathf.Lerp(0.20f, 0.07f, t) * (1f + 0.25f * Mathf.Sin(t * 260f)), t => Cold(t) * 0.8f + Of(0f, 0f, 0f, 1f), 7);
            for (var i = shaper.Points.Count - rope.Count * 8; i < shaper.Points.Count; i++)
                shaper.Uv1[i] = new Vector2(0.55f * awake, 1f);
            var step = total / (rope.Count - 1);
            var run = 0f;
            var bell = 0;
            for (var i = 1; i < rope.Count - 1; i++)
            {
                run += step;
                var t = run / total;
                var along = (rope[i - 1] - rope[i + 1]).normalized; // the way it swims
                var right = Vector3.Cross(Mathf.Abs(along.y) > 0.9f ? Vector3.forward : Vector3.up, along).normalized;
                var up = Vector3.Cross(along, right);
                if (t < 0.34f)
                {
                    if (i % 2 == 0)
                        continue;
                    // Swimming bells, packed round the rope like scales, their mouths back.
                    for (var k = 0; k < 2; k++)
                    {
                        var a = (bell++ * 137.5f) * Mathf.Deg2Rad;
                        var out3 = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                        var size = Mathf.Lerp(0.40f, 0.86f, Step(0f, 0.09f, t)) * Next(random, 0.85f, 1.1f);
                        var one = new Shaper();
                        var pulse = Mathf.Sin(i * 0.55f) * 0.12f;
                        var outline = new List<Vector2> { new(0.44f + pulse * 0.4f, -0.12f), new(0.55f + pulse, 0.10f), new(0.56f + pulse, 0.32f), new(0.45f + pulse * 0.6f, 0.58f), new(0.26f, 0.76f), new(0.02f, 0.84f) };
                        var hue = Cold(Next(random, 0f, 0.5f));
                        Lathe(one, Vector3.zero, outline, 11, r => r == 0 ? Of(1f, 0.72f, 0.38f) : Color.Lerp(hue, Of(0.9f, 0.97f, 1f), r / 8f));
                        for (var p = 0; p < one.Uv1.Count; p++)
                            one.Uv1[p] = new Vector2((one.Points[p].y < 0f ? 2.6f : 0.20f + 0.16f * Mathf.Abs(Mathf.Sin(p * 1.7f))) * awake, 1f);
                        Into(shaper, one, Matrix4x4.TRS(rope[i] + out3 * 0.34f, Quaternion.FromToRotation(Vector3.up, (out3 * 0.75f + along * 0.9f).normalized), Vector3.one * size));
                    }
                    continue;
                }
                if (i % 2 == 0)
                    continue;
                var turn = Next(random, 0f, 6.28f);
                var way = (right * Mathf.Cos(turn) + up * Mathf.Sin(turn) + Vector3.down * 0.5f).normalized;
                // A polyp: a flask with a warm light in its throat.
                var flask = new Shaper();
                var warm = Color.Lerp(Of(1f, 0.45f, 0.12f), Of(1f, 0.25f, 0.30f), Next(random, 0f, 1f));
                Lathe(flask, Vector3.zero, new List<Vector2> { new(0.05f, 0f), new(0.16f, 0.16f), new(0.20f, 0.36f), new(0.12f, 0.56f), new(0.17f, 0.66f) }, 8, r => r < 3 ? warm : Cold(0.3f));
                for (var p = 0; p < flask.Uv1.Count; p++)
                    flask.Uv1[p] = new Vector2((p % 5 < 3 ? 3.2f : 0.6f) * awake, 1f);
                Into(shaper, flask, Matrix4x4.TRS(rope[i], Quaternion.FromToRotation(Vector3.up, way), Vector3.one * Next(random, 0.8f, 1.3f)));
                // Its thread, beaded with small lights.
                var from = rope[i] + way * 0.7f;
                var length = Next(random, 3f, 9f);
                var drift = right * Next(random, -1.2f, 1.2f) - along * Next(random, 0.5f, 2.5f);
                var count = shaper.Points.Count;
                Tube(shaper, Enumerable.Range(0, 13).Select(s => from + Vector3.down * length * (s / 12f) + drift * Mathf.Pow(s / 12f, 1.6f) + right * 0.12f * Mathf.Sin(s * 1.3f + i)).ToList(),
                    s => 0.022f * (1.25f - s), s => Cold(0.4f), 3, s => s * 0.35f);
                for (var p = count; p < shaper.Points.Count; p++)
                    shaper.Uv1[p] = new Vector2((p - count) % 13 % 3 == 0 ? 2.2f * awake : 0.45f * awake, 1f);
            }
        }

        // ---- Jugnu's cabin, your eye at zero. Colour alpha is gloss ----

        static readonly Color s_Paint = new(0.075f, 0.105f, 0.105f, 0.30f), s_Rubber = new(0.018f, 0.018f, 0.020f, 0.10f), s_Brass = new(0.50f, 0.30f, 0.10f, 0.9f), s_Yellow = new(0.62f, 0.27f, 0.02f, 0.45f), s_Steel = new(0.24f, 0.25f, 0.25f, 0.8f);

        static void Dial(Shaper shaper, Vector3 at, float radius, float kind, float value)
        {
            var toward = (-at).normalized;
            var right = Vector3.Cross(toward, Vector3.up).normalized;
            var up = Vector3.Cross(right, toward);
            var first = shaper.Points.Count;
            shaper.Add(at, toward, s_Rubber, Vector2.zero, new Vector2(kind, value));
            const int sides = 48;
            for (var i = 0; i <= sides; i++)
            {
                var a = i / (float)sides * Mathf.PI * 2f;
                // Screen right is -right here, since the face looks back at you.
                shaper.Add(at + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius, toward, s_Rubber, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), new Vector2(kind, value));
                if (i > 0)
                    shaper.Triangle(first, first + i, first + i + 1);
            }
            var ring = Enumerable.Range(0, sides + 1).Select(i => at + toward * 0.004f + (right * Mathf.Cos(i / (float)sides * Mathf.PI * 2f) + up * Mathf.Sin(i / (float)sides * Mathf.PI * 2f)) * (radius * 1.05f)).ToList();
            Tube(shaper, ring, _ => radius * 0.085f, _ => s_Brass, 8);
            for (var i = 0; i < 8; i++)
            {
                var a = (i + 0.5f) / 8f * Mathf.PI * 2f;
                var bolt = at + toward * 0.003f + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius * 1.22f;
                Ball(shaper, 6, 4, d => (bolt + d * radius * 0.05f, s_Steel, default));
            }
        }

        internal static void Cabin(Shaper shaper, float air, float depth, bool seen)
        {
            // The dash: a curved shelf that wraps round you, padded along its lip.
            Vector3 Dash(float u, float v)
            {
                var a = Mathf.Lerp(-74f, 74f, u);
                var (r, y) = v < 0.12f ? (0.80f, Mathf.Lerp(-0.40f, -0.335f, v / 0.12f)) : v < 0.30f ? (Mathf.Lerp(0.80f, 0.70f, (v - 0.12f) / 0.18f), -0.335f + 0.012f * Mathf.Sin((v - 0.12f) / 0.18f * Mathf.PI)) : (Mathf.Lerp(0.70f, 0.50f, (v - 0.30f) / 0.70f), Mathf.Lerp(-0.335f, -0.60f, (v - 0.30f) / 0.70f));
                return Polar(a, r) + Vector3.up * y;
            }
            Sheet(shaper, 60, 34, Dash, (u, v) => v < 0.33f ? s_Rubber : Mathf.Abs(Mathf.Repeat(u * 5f, 1f) - 0.5f) > 0.488f ? s_Rubber : s_Paint);
            Dial(shaper, new Vector3(0f, -0.405f, 0.565f), 0.092f, 2f, seen ? 0.9f : 0.2f);
            Dial(shaper, Polar(-25f, 0.585f) + Vector3.up * -0.425f, 0.062f, 1f, air);
            Dial(shaper, Polar(25f, 0.585f) + Vector3.up * -0.425f, 0.062f, 1f, depth);
            foreach (var (yaw, value) in new[] { (-50f, 0.8f), (-58f, 0.55f), (50f, 0.7f), (58f, 0.28f) })
                Dial(shaper, Polar(yaw, 0.60f) + Vector3.up * -0.415f, 0.030f, 1f, value);
            // Switches with guards, between the dials.
            foreach (var side in new[] { -1f, 1f })
                for (var i = 0; i < 4; i++)
                {
                    var at = Polar(side * (11.5f + i * 2.6f), 0.625f) + Vector3.up * -0.395f;
                    if (i > 1)
                        continue;
                    Box(shaper, at, new Vector3(0.018f, 0.030f, 0.010f), Quaternion.LookRotation(-at), s_Steel);
                    Tube(shaper, new[] { at - at.normalized * 0.004f, at - at.normalized * 0.018f + Vector3.up * 0.010f, at - at.normalized * 0.030f + Vector3.up * 0.018f }, _ => 0.004f, _ => i == 0 ? s_Yellow : s_Steel, 8);
                }
            // The glass nose stands on a hoop; two slim ribs run forward low at the sides. Nothing crosses above you.
            var hoop = Enumerable.Range(0, 65).Select(i => new Vector3(Mathf.Sin(i / 64f * Mathf.PI * 2f) * 0.86f, Mathf.Cos(i / 64f * Mathf.PI * 2f) * 0.80f, 0.24f)).ToList();
            Tube(shaper, hoop, _ => 0.045f, _ => s_Paint, 12);
            foreach (var s in new[] { -1f, 1f })
            {
                foreach (var (thick, off, paint) in new[] { (0.018f, 0f, s_Paint), (0.007f, 0.016f, s_Brass) })
                    Tube(shaper, Curve(30, new Vector3(s * (0.86f - off), 0.02f, 0.26f), new Vector3(s * (0.90f - off), -0.20f, 0.62f), new Vector3(s * (0.80f - off), -0.46f, 1.02f), new Vector3(s * 0.52f, -0.78f, 1.36f)), _ => thick, _ => paint, 10);
                // Pipes and a handle down the wall beside you.
                for (var k = 0; k < 3; k++)
                    Tube(shaper, Curve(12, new Vector3(s * 0.80f, -0.75f, 0.05f + k * 0.05f), new Vector3(s * 0.84f, -0.35f, 0.06f + k * 0.05f), new Vector3(s * 0.80f, 0.55f, 0.02f + k * 0.05f)), _ => 0.012f, _ => k == 1 ? s_Brass : s_Steel, 8);
                // Outside: the lamp in its cage, and a folded arm with a claw.
                var lamp = new Vector3(s * 0.56f, -0.80f, 1.55f);
                var housing = new Shaper();
                Lathe(housing, Vector3.zero, new List<Vector2> { new(0.02f, -0.16f), new(0.08f, -0.12f), new(0.10f, 0f), new(0.115f, 0.02f), new(0.095f, 0.03f), new(0.07f, 0f), new(0.01f, -0.01f) }, 18, i => i > 4 ? new Color(0.9f, 0.85f, 0.7f, 0.9f) : s_Yellow);
                Into(shaper, housing, Matrix4x4.TRS(lamp, Quaternion.Euler(84f, 0f, 0f), Vector3.one));
                Tube(shaper, new[] { lamp + new Vector3(0f, -0.02f, -0.12f), lamp + new Vector3(s * 0.08f, -0.14f, -0.35f), new Vector3(s * 0.75f, -1.05f, 0.9f) }, _ => 0.022f, _ => s_Steel, 8);
                var arm = Curve(20, new Vector3(s * 1.05f, -1.05f, 0.9f), new Vector3(s * 1.12f, -0.72f, 1.45f), new Vector3(s * 0.98f, -0.60f, 1.95f), new Vector3(s * 0.74f, -0.70f, 2.30f));
                Tube(shaper, arm, t => Mathf.Lerp(0.050f, 0.030f, t), t => Mathf.Repeat(t * 3f, 1f) < 0.12f ? s_Steel : s_Yellow, 10);
                foreach (var joint in new[] { arm[7], arm[13], arm[20] })
                    Ball(shaper, 12, 8, d => (joint + d * 0.058f, s_Steel, default));
                foreach (var f in new[] { -1f, 0f, 1f })
                    Tube(shaper, Curve(8, arm[20], arm[20] + new Vector3(-s * 0.05f + f * 0.07f, 0.04f - Mathf.Abs(f) * 0.05f, 0.12f), arm[20] + new Vector3(-s * 0.09f + f * 0.03f, -0.01f - Mathf.Abs(f) * 0.03f, 0.25f)), t => Mathf.Lerp(0.017f, 0.007f, t), _ => s_Steel, 7);
            }
            // The front rail she bumps things with.
            Tube(shaper, Curve(30, new Vector3(-0.95f, -1.05f, 0.9f), new Vector3(-0.60f, -0.98f, 1.62f), new Vector3(0f, -0.96f, 1.80f), new Vector3(0.60f, -0.98f, 1.62f), new Vector3(0.95f, -1.05f, 0.9f)), _ => 0.032f, _ => s_Yellow, 10);
            // The stick, and the lever for up and down on the other side.
            Tube(shaper, new[] { new Vector3(0.375f, -0.52f, 0.47f), new Vector3(0.37f, -0.42f, 0.460f), new Vector3(0.365f, -0.275f, 0.445f) }, t => Mathf.Lerp(0.020f, 0.017f, t), _ => s_Rubber, 14);
            Ball(shaper, 14, 8, d => (new Vector3(0.365f, -0.270f, 0.444f) + d * 0.021f, s_Yellow, default));
            Tube(shaper, new[] { new Vector3(-0.375f, -0.54f, 0.49f), new Vector3(-0.375f, -0.42f, 0.48f), new Vector3(-0.375f, -0.33f, 0.47f) }, _ => 0.009f, _ => s_Steel, 10);
            Ball(shaper, 14, 10, d => (new Vector3(-0.375f, -0.315f, 0.468f) + Vector3.Scale(d, new Vector3(0.040f, 0.017f, 0.017f)), s_Yellow, default));
        }
    }
}
