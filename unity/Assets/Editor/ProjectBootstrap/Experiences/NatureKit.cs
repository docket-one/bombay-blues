using System;
using System.Collections.Generic;
using System.IO;
using BombayBlues.Experiences;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace ProjectBootstrap
{
    // What the Escapes are grown from: land from a height function, weathered rock, palms with every
    // leaflet, grass, and the one detail texture they share. All made here in code, so there is nothing
    // to license or download and each is real geometry with its own depth in each eye.
    internal static class NatureKit
    {
        // A mesh being put together: many things in one draw call.
        internal sealed class Shaper
        {
            public readonly List<Vector3> Points = new();
            public readonly List<Vector3> Normals = new();
            public readonly List<Color> Colors = new();
            public readonly List<Vector2> Uv0 = new();
            public readonly List<Vector2> Uv1 = new();
            public readonly List<int> Triangles = new();

            public int Add(Vector3 point, Vector3 normal, Color color, Vector2 uv0 = default, Vector2 uv1 = default)
            {
                Points.Add(point);
                Normals.Add(normal);
                Colors.Add(color);
                Uv0.Add(uv0);
                Uv1.Add(uv1);
                return Points.Count - 1;
            }

            public void Triangle(int a, int b, int c)
            {
                Triangles.Add(a);
                Triangles.Add(b);
                Triangles.Add(c);
            }

            public Mesh Mesh()
            {
                var mesh = new Mesh { indexFormat = Points.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                mesh.SetVertices(Points);
                mesh.SetNormals(Normals);
                mesh.SetColors(Colors);
                mesh.SetUVs(0, Uv0);
                mesh.SetUVs(1, Uv1);
                mesh.SetTriangles(Triangles, 0);
                mesh.RecalculateBounds();
                // Waves, wind and flutter move things a little past where they were built.
                var bounds = mesh.bounds;
                bounds.Expand(1f);
                mesh.bounds = bounds;
                return mesh;
            }
        }

        internal static Vector3 Toward(float yaw, float pitch) => Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;

        internal static Vector3 Polar(float yaw, float r) => new(Mathf.Sin(yaw * Mathf.Deg2Rad) * r, 0f, Mathf.Cos(yaw * Mathf.Deg2Rad) * r);

        // Smooth noise, 0..1, with finer and finer detail.
        internal static float Fbm(float x, float y, int octaves = 5)
        {
            float sum = 0f, size = 0.5f, total = 0f;
            for (var i = 0; i < octaves; i++)
            {
                sum += Mathf.Clamp01(Mathf.PerlinNoise(x + 137.3f + i * 19.7f, y + 211.9f + i * 7.3f)) * size;
                total += size;
                size *= 0.5f;
                x *= 2.03f;
                y *= 2.03f;
            }
            return sum / total;
        }

        // Sharp crests with worn sides, as mountains have: 0..1.
        internal static float Ridges(float x, float y, int octaves = 6)
        {
            float sum = 0f, size = 0.5f, total = 0f, carry = 1f;
            for (var i = 0; i < octaves; i++)
            {
                var n = 1f - Mathf.Abs(Mathf.PerlinNoise(x + 71.1f + i * 31.7f, y + 93.7f + i * 11.9f) * 2f - 1f);
                n *= n * carry;
                carry = Mathf.Clamp01(n * 1.8f);
                sum += n * size;
                total += size;
                size *= 0.5f;
                x *= 2.07f;
                y *= 2.07f;
            }
            return sum / total;
        }

        internal static float Step(float from, float to, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

        internal static GameObject Place(string name, Transform parent, Mesh mesh, Material material, string folder)
        {
            var go = WorldBuilder.Shape(name, parent, mesh, material, folder);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        internal static Material Material(string name, string shader, string folder)
        {
            var found = Shader.Find(shader);
            if (found == null)
                throw new ArgumentException($"No shader {shader}");
            return StereoBuilder.SaveAsset(new Material(found) { name = name }, $"{folder}/{name}.mat");
        }

        internal static void Sky(Transform parent, string folder, Color lit, Color dark, Vector3 river)
        {
            var material = Material("Sky", "BombayBlues/Nature Sky", folder);
            material.SetColor("_CloudLit", lit);
            material.SetColor("_CloudDark", dark);
            material.SetVector("_River", river.normalized);
            var sky = new Shaper();
            Ball(sky, 24, 16, d => (d * 500f, Color.white, default));
            Place("Sky", parent, sky.Mesh(), material, folder);
        }

        // ---- Land ----

        // Rings of ground out from the seat, finer where it's nearer. height: metres from eye level.
        internal static Mesh Ground(int columns, float reach, float grow, Func<float, float, float> height,
            Func<Vector3, Vector3, Color> color, Func<float, float, Vector2> shore = null)
        {
            var radii = new List<float> { 0.02f };
            while (radii[^1] < reach)
                radii.Add(Mathf.Min(reach, radii[^1] + Mathf.Max(0.17f, radii[^1] * grow)));
            var shaper = new Shaper();
            for (var c = 0; c <= columns; c++)
            {
                var yaw = -180f + 360f * c / columns;
                foreach (var r in radii)
                {
                    var p = Polar(yaw, r);
                    p.y = height(p.x, p.z);
                    // As wide as the mesh is here, so far slopes don't sparkle with detail it can't show.
                    var e = Mathf.Max(0.05f, r * grow * 0.4f);
                    var normal = new Vector3(height(p.x - e, p.z) - height(p.x + e, p.z), 2f * e, height(p.x, p.z - e) - height(p.x, p.z + e)).normalized;
                    shaper.Add(p, normal, color(p, normal), shore?.Invoke(p.x, p.z) ?? new Vector2(-99f, 0f));
                }
            }
            Weave(shaper, 0, columns, radii.Count);
            return shaper.Mesh();
        }

        // Joins columns of points, each running outward (or upward), into a surface.
        internal static void Weave(Shaper shaper, int first, int columns, int rows)
        {
            for (var c = 0; c < columns; c++)
            {
                for (var r = 0; r < rows - 1; r++)
                {
                    var a = first + c * rows + r;
                    var b = a + rows;
                    shaper.Triangle(a, a + 1, b);
                    shaper.Triangle(b, a + 1, b + 1);
                }
            }
        }

        // A closed ball of points, each direction placed by shape; normals worked out from the result.
        internal static void Ball(Shaper shaper, int columns, int rows, Func<Vector3, (Vector3 point, Color color, Vector2 uv)> shape)
        {
            var first = shaper.Points.Count;
            for (var c = 0; c <= columns; c++)
            {
                var yaw = c % columns / (float)columns * Mathf.PI * 2f;
                for (var r = 0; r <= rows; r++)
                {
                    var pitch = Mathf.PI * (r / (float)rows - 0.5f);
                    var (point, color, uv) = shape(new Vector3(Mathf.Cos(pitch) * Mathf.Sin(yaw), Mathf.Sin(pitch), Mathf.Cos(pitch) * Mathf.Cos(yaw)));
                    shaper.Add(point, Vector3.zero, color, uv);
                }
            }
            for (var c = 0; c < columns; c++)
            {
                for (var r = 0; r < rows; r++)
                {
                    var a = first + c * (rows + 1) + r;
                    var b = a + rows + 1;
                    shaper.Triangle(a, b, a + 1);
                    shaper.Triangle(b, b + 1, a + 1);
                    foreach (var (i, j, k) in new[] { (a, b, a + 1), (b, b + 1, a + 1) })
                    {
                        var normal = Vector3.Cross(shaper.Points[j] - shaper.Points[i], shaper.Points[k] - shaper.Points[i]);
                        shaper.Normals[i] += normal;
                        shaper.Normals[j] += normal;
                        shaper.Normals[k] += normal;
                    }
                }
            }
            // The seam and the poles are one place each: they share a normal.
            for (var r = 0; r <= rows; r++)
            {
                var last = first + columns * (rows + 1) + r;
                shaper.Normals[first + r] = shaper.Normals[last] = shaper.Normals[first + r] + shaper.Normals[last];
            }
            foreach (var r in new[] { 0, rows })
            {
                var sum = Vector3.zero;
                for (var c = 0; c <= columns; c++)
                    sum += shaper.Normals[first + c * (rows + 1) + r];
                for (var c = 0; c <= columns; c++)
                    shaper.Normals[first + c * (rows + 1) + r] = sum;
            }
            for (var i = first; i < shaper.Points.Count; i++)
                shaper.Normals[i] = shaper.Normals[i].normalized;
        }

        // Rock broken along flat faces and then worn: planes cut from a ball, softened, roughened.
        // Darker toward the ground (alpha: how much sun reaches it). flat: level its top there.
        internal static void Rock(Shaper shaper, Vector3 centre, Vector3 half, int seed, Color color, int columns = 26, int rows = 16, float flat = 9f)
        {
            var random = new Random(seed);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            var cuts = new (Vector3 normal, float at)[9];
            for (var i = 0; i < cuts.Length; i++)
                cuts[i] = (new Vector3(Next(-1f, 1f), Next(-0.7f, flat < 9f ? 0f : 1f), Next(-1f, 1f)).normalized, Next(0.66f, 0.95f));
            var turn = Quaternion.Euler(0f, Next(0f, 360f), 0f);
            Ball(shaper, columns, rows, d =>
            {
                var r = 1.08f;
                foreach (var (normal, at) in cuts)
                {
                    var facing = Vector3.Dot(d, normal);
                    if (facing > 0.05f)
                    {
                        // A soft minimum, so edges are worn round.
                        var cut = at / facing;
                        var h = Mathf.Clamp01(0.5f + 0.5f * (r - cut) / 0.16f);
                        r = Mathf.Lerp(r, cut, h) - 0.16f * h * (1f - h);
                    }
                }
                r += (Fbm(d.x * 2.1f + seed, d.y * 2.1f + d.z * 1.7f) - 0.5f) * 0.22f + (Fbm(d.z * 6f + seed, d.y * 6f - d.x * 5f, 3) - 0.5f) * 0.07f;
                var p = turn * Vector3.Scale(d * r, half);
                if (p.y > flat)
                    p.y = flat + (p.y - flat) * 0.02f;
                var shade = Step(-0.9f, 0.1f, d.y);
                return (centre + p, new Color(color.r, color.g, color.b, 1f) * new Color(1f, 1f, 1f, Mathf.Lerp(0.25f, 1f, shade)), default);
            });
        }

        // A round tube along a path (a trunk, a branch, a log, a pole). uv1.x carries nothing.
        internal static void Tube(Shaper shaper, IReadOnlyList<Vector3> path, Func<float, float> radius, Func<float, Color> color, int sides, Func<float, float> sway = null)
        {
            var first = shaper.Points.Count;
            for (var s = 0; s <= sides; s++)
            {
                var angle = -s % sides / (float)sides * Mathf.PI * 2f;
                for (var i = 0; i < path.Count; i++)
                {
                    var along = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                    var right = Vector3.Cross(Mathf.Abs(along.y) > 0.9f ? Vector3.forward : Vector3.up, along).normalized;
                    var normal = right * Mathf.Cos(angle) + Vector3.Cross(along, right) * Mathf.Sin(angle);
                    var t = i / (path.Count - 1f);
                    shaper.Add(path[i] + normal * radius(t), normal, color(t), new Vector2(sway?.Invoke(t) ?? 0f, 0f));
                }
            }
            Weave(shaper, first, sides, path.Count);
        }

        // A block with its own flat faces: paving, beams, steps.
        internal static void Box(Shaper shaper, Vector3 centre, Vector3 size, Quaternion turn, Color color)
        {
            foreach (var normal in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                var u = Mathf.Abs(normal.y) > 0.5f ? Vector3.right : Vector3.up;
                var v = Vector3.Cross(normal, u);
                int At(float a, float b) => shaper.Add(centre + turn * Vector3.Scale(normal + u * a + v * b, size / 2f), turn * normal, color);
                int p = At(-1f, -1f), q = At(-1f, 1f), r = At(1f, 1f), s = At(1f, -1f);
                shaper.Triangle(p, r, q);
                shaper.Triangle(p, s, r);
            }
        }

        // Something turned on a lathe: outline from the bottom up, x its radius and y its height.
        internal static void Lathe(Shaper shaper, Vector3 foot, IReadOnlyList<Vector2> outline, int sides, Func<int, Color> color)
        {
            var first = shaper.Points.Count;
            for (var s = 0; s <= sides; s++)
            {
                var out3 = Polar(-360f * (s % sides) / sides, 1f);
                for (var i = 0; i < outline.Count; i++)
                {
                    var along = outline[Mathf.Min(i + 1, outline.Count - 1)] - outline[Mathf.Max(i - 1, 0)];
                    shaper.Add(foot + out3 * outline[i].x + Vector3.up * outline[i].y, (out3 * along.y - Vector3.up * along.x).normalized, color(i));
                }
            }
            Weave(shaper, first, sides, outline.Count);
        }

        // A brass temple bell on its chain, within reach of the seat, and what it does. hook: where it hangs.
        internal static EscapeBell Bell(Transform parent, string folder, Vector3 hook, float drop, float note, bool raining)
        {
            var root = new GameObject("Bell");
            root.transform.SetParent(parent, false);
            root.AddComponent<AudioSource>().playOnAwake = false;
            var shaper = new Shaper();
            var brass = new Color(0.72f, 0.48f, 0.17f);
            var tall = 0.17f;
            var foot = Vector3.down * (drop + tall * 0.5f);
            Lathe(shaper, foot, new[]
            {
                new Vector2(0.070f, 0.004f), new Vector2(0.084f, 0f), new Vector2(0.086f, 0.008f), new Vector2(0.076f, 0.022f), new Vector2(0.066f, 0.045f),
                new Vector2(0.060f, 0.075f), new Vector2(0.0615f, 0.080f), new Vector2(0.058f, 0.085f), new Vector2(0.054f, 0.110f), new Vector2(0.046f, 0.134f),
                new Vector2(0.030f, 0.150f), new Vector2(0.012f, 0.156f), new Vector2(0.011f, 0.166f), new Vector2(0.016f, 0.172f), new Vector2(0.001f, 0.180f),
            }, 28, i => brass * (i == 6 || i == 2 ? 1.2f : 1f));
            // The clapper, and the chain up to the hook.
            Ball(shaper, 10, 8, d => (foot + Vector3.up * 0.004f + d * 0.017f, brass * 0.7f, default));
            Tube(shaper, new[] { foot + Vector3.up * 0.01f, foot + Vector3.up * 0.13f }, _ => 0.003f, _ => brass * 0.6f, 6);
            for (var y = -drop + tall * 0.56f; y < 0f; y += 0.024f)
                Box(shaper, new Vector3(0f, y + 0.012f, 0f), new Vector3(0.012f, 0.022f, 0.004f), Quaternion.Euler(0f, Mathf.RoundToInt(y / 0.024f) % 2 * 90f, 0f), brass * 0.65f);
            var material = Material("Brass", "BombayBlues/Nature Stone", folder);
            material.SetColor("_Color", Color.white);
            material.SetFloat("_Scale", 4f);
            material.SetFloat("_Bump", 0.10f);
            material.SetFloat("_Shine", 1f);
            material.SetFloat("_Metal", 0.85f);
            material.SetFloat("_Cull", 0f);
            var swinging = Place("Swinging bell", root.transform, shaper.Mesh(), material, folder);
            swinging.transform.localPosition = hook;
            var collider = swinging.AddComponent<SphereCollider>();
            collider.center = Vector3.down * drop;
            collider.radius = 0.12f;
            var bell = root.AddComponent<EscapeBell>();
            var serialized = new SerializedObject(bell);
            serialized.FindProperty("m_Bell").objectReferenceValue = swinging.transform;
            serialized.FindProperty("m_Drop").floatValue = drop;
            serialized.FindProperty("m_Note").floatValue = note;
            serialized.FindProperty("m_Raining").boolValue = raining;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return bell;
        }

        // Drops (or flakes) for BombayBlues/Nature Rain, and water off the eaves of a shelter.
        internal static Mesh Drops(int count, float eaves, float eavesHeight, int eavesCount)
        {
            var random = new Random(9);
            var shaper = new Shaper();
            void Add(Vector3 place, float seed, float kind)
            {
                var first = shaper.Points.Count;
                foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) })
                    shaper.Add(place, Vector3.up, Color.white, corner, new Vector2(seed, kind));
                shaper.Triangle(first, first + 1, first + 2);
                shaper.Triangle(first, first + 2, first + 3);
            }
            float Next() => (float)random.NextDouble();
            for (var i = 0; i < count; i++)
                Add(new Vector3(Next(), Next(), Next()), Next(), 0f);
            for (var i = 0; i < eavesCount; i++)
            {
                var along = (Next() * 2f - 1f) * eaves;
                var side = i % 4;
                Add(new Vector3(side < 2 ? along : side == 2 ? eaves : -eaves, eavesHeight, side < 2 ? (side == 0 ? eaves : -eaves) : along), Next(), 1f);
            }
            var mesh = shaper.Mesh();
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 40f);
            return mesh;
        }

        // A tree seen from far off: a crown of clumps, each lit from above and dark beneath.
        internal static void Tree(Shaper leaves, Vector3 foot, float size, Color color, Random random, int columns, int rows)
        {
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            var clumps = 3;
            for (var i = 0; i < clumps; i++)
            {
                var centre = foot + Vector3.up * size * (0.45f + 0.22f * i) + Polar(Next(0f, 360f), size * Next(0.12f, 0.34f));
                var half = new Vector3(1f, 0.72f, 1f) * (size * Next(0.36f, 0.50f));
                var seed = Next(0f, 90f);
                var tone = Next(0.8f, 1.15f);
                Ball(leaves, columns, rows, d =>
                {
                    var r = 0.55f + 0.95f * Fbm(d.x * 3.1f + seed, d.z * 3.1f + d.y * 2.7f, 3);
                    var shade = Mathf.Lerp(0.25f, 1f, Step(-0.5f, 0.7f, d.y)) * Mathf.Lerp(0.7f, 1f, r - 0.5f);
                    return (centre + Vector3.Scale(d, half) * r, new Color(color.r * tone, color.g * tone, color.b * tone, shade), new Vector2(0.02f * size, seed));
                });
            }
        }

        // ---- Plants ----

        // A coconut palm: a leaning, ringed trunk and a crown of fronds, every leaflet its own blade.
        internal static void Palm(Shaper trunk, Shaper leaves, Vector3 foot, float height, Vector3 lean, int seed)
        {
            var random = new Random(seed);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            var path = new List<Vector3>();
            const int rings = 22;
            for (var i = 0; i <= rings; i++)
            {
                var t = i / (float)rings;
                // It leans out, then turns up toward the light.
                path.Add(foot + Vector3.up * (height * t - 0.1f) + lean * (Mathf.Sin(t * Mathf.PI * 0.62f) * height * 0.55f));
            }
            Tube(trunk, path, t => (0.115f + 0.13f * Mathf.Exp(-t * 11f) - 0.03f * t) * (1f + (Mathf.RoundToInt(t * rings) % 2 == 0 ? 0.05f : -0.03f)),
                t => new Color(0.30f, 0.26f, 0.22f) * (Mathf.RoundToInt(t * rings) % 2 == 0 ? 1.1f : 0.75f), 9);
            var crown = path[^1];
            const int fronds = 19;
            for (var f = 0; f < fronds; f++)
            {
                var yaw = f * 137.5f + Next(-12f, 12f);
                // The youngest stand up in the middle; the oldest hang.
                var age = f / (fronds - 1f);
                var rise = Mathf.Lerp(72f, -12f, age) + Next(-7f, 7f);
                var length = height * 0.13f + Mathf.Lerp(1.5f, 2.25f, Mathf.Sin(age * 2.6f));
                var droop = Mathf.Lerp(62f, 78f, age) + Next(-8f, 8f);
                var phase = Next(0f, 1f);
                var green = Color.Lerp(new Color(0.16f, 0.27f, 0.07f), new Color(0.30f, 0.27f, 0.09f), age * age * 0.8f) * Next(0.85f, 1.12f);
                const int parts = 24;
                var spine = new Vector3[parts + 1];
                var heading = new Vector3[parts + 1];
                var at = crown;
                for (var i = 0; i <= parts; i++)
                {
                    var t = i / (float)parts;
                    heading[i] = Toward(yaw, rise - droop * t * t * 1.25f - 14f * t);
                    spine[i] = at;
                    at += heading[i] * (length / parts);
                }
                var across = Vector3.Cross(Vector3.up, Polar(yaw, 1f)).normalized;
                for (var i = 1; i <= parts; i++)
                {
                    var t = i / (float)parts;
                    var up = Vector3.Cross(heading[i], across).normalized;
                    var size = length * 0.30f * Mathf.Pow(Mathf.Sin(Mathf.Lerp(0.35f, 3.0f, t)), 0.6f);
                    var bright = Next(0.86f, 1.12f);
                    // The stem between the leaflets.
                    var s0 = leaves.Add(spine[i - 1] + across * 0.014f, up, new Color(0.34f, 0.32f, 0.12f), new Vector2(0.20f * (t - 1f / parts) * (t - 1f / parts), phase));
                    var s1 = leaves.Add(spine[i - 1] - across * 0.014f, up, new Color(0.34f, 0.32f, 0.12f), new Vector2(0.20f * (t - 1f / parts) * (t - 1f / parts), phase));
                    var s2 = leaves.Add(spine[i], up, new Color(0.34f, 0.32f, 0.12f), new Vector2(0.20f * t * t, phase));
                    leaves.Triangle(s0, s1, s2);
                    foreach (var side in new[] { -1f, 1f })
                    {
                        var out3 = (across * side * 0.86f + heading[i] * 0.62f + Vector3.down * (0.18f + 0.30f * age) + up * 0.10f).normalized;
                        var tip = spine[i] + out3 * size + Vector3.down * (size * size * 0.35f);
                        var middle = spine[i] + out3 * (size * 0.45f) + Vector3.up * (0.02f * size);
                        var normal = (up + across * side * 0.45f).normalized;
                        var shade = Mathf.Lerp(0.45f, 1f, t);
                        var color = new Color(green.r * bright, green.g * bright, green.b * bright, shade);
                        var width = heading[i] * 0.022f;
                        var a = leaves.Add(spine[i], normal, color * new Color(0.8f, 0.8f, 0.8f, 0.8f), new Vector2(0.20f * t * t, phase));
                        var b = leaves.Add(middle - width, normal, color, new Vector2(0.20f * t * t + 0.02f, phase));
                        var c = leaves.Add(middle + width, normal, color, new Vector2(0.20f * t * t + 0.02f, phase));
                        var e = leaves.Add(tip, normal, color * new Color(1.12f, 1.05f, 0.9f, 1f), new Vector2(0.20f * t * t + 0.07f, phase));
                        leaves.Triangle(a, b, c);
                        leaves.Triangle(b, e, c);
                    }
                }
            }
            // Coconuts, under the crown.
            for (var i = 0; i < 6; i++)
            {
                var centre = crown + Polar(i * 60f + seed * 13f, 0.17f) + Vector3.down * Next(0.10f, 0.24f);
                Ball(trunk, 8, 6, d => (centre + Vector3.Scale(d, new Vector3(0.10f, 0.13f, 0.10f)), new Color(0.26f, 0.24f, 0.10f), default));
            }
        }

        // A tuft of long grass, each blade bent by its own weight.
        internal static void Grass(Shaper leaves, Vector3 foot, float height, Color root, Color tip, int blades, Random random)
        {
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            for (var i = 0; i < blades; i++)
            {
                var yaw = Next(0f, 360f);
                var out3 = Polar(yaw, 1f);
                var from = foot + out3 * Next(0f, height * 0.16f);
                var tall = height * Next(0.6f, 1.1f);
                var bend = Next(0.15f, 0.65f) * tall;
                var width = Vector3.Cross(Vector3.up, out3) * Mathf.Max(0.004f, height * 0.013f);
                var normal = (Vector3.up * 0.7f + out3 * 0.7f).normalized;
                var phase = Next(0f, 1f);
                var middle = from + Vector3.up * (tall * 0.6f) + out3 * (bend * 0.3f);
                var end = from + Vector3.up * tall * 0.93f + out3 * bend;
                var half = Color.Lerp(root, tip, 0.55f);
                var a = leaves.Add(from - width, normal, new Color(root.r, root.g, root.b, 0.25f), new Vector2(0f, phase));
                var b = leaves.Add(from + width, normal, new Color(root.r, root.g, root.b, 0.25f), new Vector2(0f, phase));
                var c = leaves.Add(middle - width * 0.75f, normal, new Color(half.r, half.g, half.b, 0.8f), new Vector2(height * 0.05f, phase));
                var d = leaves.Add(middle + width * 0.75f, normal, new Color(half.r, half.g, half.b, 0.8f), new Vector2(height * 0.05f, phase));
                var e = leaves.Add(end, normal, new Color(tip.r, tip.g, tip.b, 1f), new Vector2(height * 0.14f, phase));
                leaves.Triangle(a, c, b);
                leaves.Triangle(b, c, d);
                leaves.Triangle(c, e, d);
            }
        }

        // ---- Textures ----

        internal static Texture2D Picture(string path, int width, int height, Color32[] pixels, bool linear)
        {
            var picture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            picture.SetPixels32(pixels);
            var bytes = picture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(picture);
            if (!File.Exists(path) || !((ReadOnlySpan<byte>)File.ReadAllBytes(path)).SequenceEqual(bytes))
            {
                File.WriteAllBytes(path, bytes);
                AssetDatabase.ImportAsset(path);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.sRGBTexture == linear || importer.anisoLevel != 4)
            {
                importer.sRGBTexture = !linear;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = false;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        internal const string DetailPath = WorldBuilder.ArtFolder + "/Nature/Detail.png";

        // The one texture every Nature shader reads, tiling both ways: RG the slope of small waves,
        // B a web of foam, A grain.
        internal static Texture2D Detail()
        {
            StereoBuilder.EnsureFolder(WorldBuilder.ArtFolder + "/Nature");
            var made = AssetDatabase.LoadAssetAtPath<Texture2D>(DetailPath);
            return made != null ? made : Picture(DetailPath, 512, 512, DetailPixels(512), linear: true);
        }

        static Color32[] DetailPixels(int size)
        {
            var random = new Random(26);
            var lattice = new float[8192];
            for (var i = 0; i < lattice.Length; i++)
                lattice[i] = (float)random.NextDouble();
            float At(int x, int y, int cells, int salt)
            {
                var a = (y % cells + cells) % cells * 1013 + (x % cells + cells) % cells * 7919 + salt * 4001;
                a ^= a >> 7;
                return lattice[(a * 31 + (a >> 5)) & 8191];
            }
            float Noise(float u, float v, int cells, int salt)
            {
                var x = u * cells;
                var y = v * cells;
                var xi = Mathf.FloorToInt(x);
                var yi = Mathf.FloorToInt(y);
                var fx = Mathf.SmoothStep(0f, 1f, x - xi);
                var fy = Mathf.SmoothStep(0f, 1f, y - yi);
                return Mathf.Lerp(Mathf.Lerp(At(xi, yi, cells, salt), At(xi + 1, yi, cells, salt), fx),
                    Mathf.Lerp(At(xi, yi + 1, cells, salt), At(xi + 1, yi + 1, cells, salt), fx), fy);
            }
            float Height(float u, float v) => Noise(u, v, 5, 1) * 0.46f + Noise(u, v, 11, 2) * 0.27f + Noise(u, v, 23, 3) * 0.15f + Noise(u, v, 47, 4) * 0.08f + Noise(u, v, 97, 12) * 0.04f;
            float Web(float u, float v, int cells, int salt, float thin)
            {
                var bu = (u + (Noise(u, v, 7, 5 + salt) - 0.5f) * 0.15f + (Noise(u, v, 31, 6 + salt) - 0.5f) * 0.03f) * cells;
                var bv = (v + (Noise(u, v, 7, 7 + salt) - 0.5f) * 0.15f + (Noise(u, v, 31, 8 + salt) - 0.5f) * 0.03f) * cells;
                float first = 9f, second = 9f;
                for (var j = -1; j <= 1; j++)
                {
                    for (var i = -1; i <= 1; i++)
                    {
                        var cx = Mathf.FloorToInt(bu) + i;
                        var cy = Mathf.FloorToInt(bv) + j;
                        var dx = cx + At(cx, cy, cells, 14 + salt) - bu;
                        var dy = cy + At(cx, cy, cells, 15 + salt) - bv;
                        var d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d < first)
                            (first, second) = (d, first);
                        else if (d < second)
                            second = d;
                    }
                }
                return Mathf.Clamp01(1f - (second - first) * thin);
            }
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size, e = 1f / size;
                    var slopeX = (Height(u + e, v) - Height(u - e, v)) * 13f;
                    var slopeY = (Height(u, v + e) - Height(u, v - e)) * 13f;
                    // Big bubbles with small ones in their walls, thick here and gone there.
                    var web = Web(u, v, 8, 0, 2.2f) * 0.62f + Web(u, v, 21, 20, 1.7f) * 0.38f;
                    web *= 0.45f + 0.9f * (Noise(u, v, 4, 9) * 0.6f + Noise(u, v, 13, 13) * 0.4f);
                    var grain = Noise(u, v, 256, 10) * 0.45f + Noise(u, v, 113, 11) * 0.35f + Noise(u, v, 37, 16) * 0.20f;
                    pixels[y * size + x] = new Color(0.5f + slopeX * 0.5f, 0.5f + slopeY * 0.5f, web, Mathf.Clamp01((grain - 0.5f) * 1.7f + 0.5f));
                }
            }
            return pixels;
        }
    }
}
