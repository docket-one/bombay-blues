using System.Collections.Generic;
using System.IO;
using BombayBlues.Experiences;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // What somebody can die of besides a monster's arm: the thing in the cellar, a present, a door, a fire shutter; and a bear's ears.
    // The shapes are what tools/art/hunter/beasts.py made.
    internal static class HunterProps
    {
        static readonly Dictionary<string, (Mesh mesh, Vector3 pivot)> s_Made = new();

        internal static GameObject Make(string part, Transform parent)
        {
            if (!s_Made.TryGetValue(part, out var made) || made.mesh == null)
            {
                using var file = new BinaryReader(File.OpenRead("Assets/Editor/ProjectBootstrap/Hunter/beasts.bytes"));
                Vector3 Three() => new(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
                for (var n = file.ReadInt32(); n > 0; n--)
                {
                    var name = System.Text.Encoding.ASCII.GetString(file.ReadBytes(8)).TrimEnd('\0');
                    var pivot = Three();
                    int points = file.ReadInt32(), faces = file.ReadInt32();
                    var (at, normals, colors, order) = (new Vector3[points], new Vector3[points], new Color[points], new int[faces * 3]);
                    for (var i = 0; i < points; i++) at[i] = Three();
                    for (var i = 0; i < points; i++) normals[i] = Three();
                    for (var i = 0; i < points; i++) colors[i] = new Color(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
                    for (var i = 0; i < order.Length; i++) order[i] = file.ReadInt32();
                    var mesh = new Mesh { name = "Beast " + name, vertices = at, normals = normals, colors = colors, triangles = order };
                    mesh.RecalculateBounds();
                    s_Made[name] = (HunterBodies.Save(mesh, $"{HunterBodies.Folder}/{mesh.name}.asset"), pivot);
                }
                made = s_Made[part];
            }
            return Put(part, parent, made.mesh, made.pivot, HunterBodies.Metal());
        }

        // One mesh for all that look the same.
        static readonly Dictionary<string, Mesh> s_Kept = new();

        internal static Mesh Keep(string name, NatureKit.Shaper shaper)
        {
            if (!s_Kept.TryGetValue(name, out var mesh) || mesh == null)
                mesh = s_Kept[name] = HunterBodies.Save(shaper.Mesh(), $"{HunterBodies.Folder}/{name}.asset");
            return mesh;
        }

        internal static GameObject Put(string name, Transform parent, Mesh mesh, Vector3 at, Material paint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var skin = go.AddComponent<MeshRenderer>();
            (skin.sharedMaterial, skin.shadowCastingMode, skin.receiveShadows) = (paint, UnityEngine.Rendering.ShadowCastingMode.Off, false);
            return go;
        }

        // Nose along forward, its middle at the root.
        internal static HunterBeast Shark(Transform parent)
        {
            var root = new GameObject("Shark");
            root.transform.SetParent(parent, false);
            Make("Body", root.transform);
            var beast = root.AddComponent<HunterBeast>();
            beast.Set(Make("Jaw", root.transform).transform, Make("Tail", root.transform).transform);
            EditorUtility.SetDirty(beast);
            return beast;
        }

        // Turned on a lathe: (radius, how far along).
        internal static void Round(NatureKit.Shaper shaper, Vector3 at, Vector3 along, (float wide, float far)[] shape, int sides, Color color)
        {
            var turn = Quaternion.FromToRotation(Vector3.up, along);
            for (var k = 0; k + 1 < shape.Length; k++)
            {
                var (a, b) = (shape[k], shape[k + 1]);
                var slope = new Vector2(b.far - a.far, a.wide - b.wide).normalized;
                var first = shaper.Points.Count;
                for (var i = 0; i <= sides; i++)
                {
                    var angle = 2f * Mathf.PI * i / sides;
                    var out_ = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    var n = turn * (out_ * slope.x + Vector3.up * slope.y).normalized;
                    shaper.Add(at + turn * (out_ * a.wide + Vector3.up * a.far), n, color);
                    shaper.Add(at + turn * (out_ * b.wide + Vector3.up * b.far), n, color);
                }
                for (var i = 0; i < sides; i++)
                {
                    var j = first + i * 2;
                    shaper.Triangle(j, j + 1, j + 3);
                    shaper.Triangle(j, j + 3, j + 2);
                }
            }
        }

        // Something to pick up, its middle at the root: how big, how heavy (kg), and whether it rolls.
        internal static (Vector3 size, float mass, bool round) Thing(string name, Transform parent)
        {
            if (name == "Dynamite")
            {
                Make("Stick", parent).transform.localPosition = Vector3.zero;
                return (new Vector3(0.16f, 0.34f, 0.16f), 2f, false);
            }
            var shaper = new NatureKit.Shaper();
            Color brass = new(0.62f, 0.41f, 0.11f), iron = new(0.12f, 0.13f, 0.14f), wood = new(0.28f, 0.14f, 0.055f), dark = new(0.13f, 0.055f, 0.025f), red = new(0.55f, 0.03f, 0.03f), white = new(0.75f, 0.73f, 0.68f);
            var (size, mass, round) = (Vector3.one * 0.4f, 6f, false);
            switch (name)
            {
                case "Bucket":
                    size = new Vector3(0.36f, 0.36f, 0.36f);
                    Round(shaper, Vector3.down * 0.18f, Vector3.up, new[] { (0f, 0f), (0.13f, 0f), (0.18f, 0.36f), (0.16f, 0.36f), (0.12f, 0.03f), (0f, 0.03f) }, 14, red);
                    Round(shaper, Vector3.up * 0.14f, Vector3.up, new[] { (0.18f, 0f), (0.195f, 0.02f), (0.18f, 0.04f) }, 14, iron);
                    break;
                case "Crate":
                    (size, mass) = (Vector3.one * 0.42f, 9f);
                    Box(shaper, Vector3.zero, Vector3.one * 0.40f, wood);
                    foreach (var y in new[] { -0.17f, 0.17f })
                        Box(shaper, Vector3.up * y, new Vector3(0.43f, 0.07f, 0.43f), dark);
                    foreach (var x in new[] { -0.18f, 0.18f })
                        foreach (var z in new[] { -0.18f, 0.18f })
                            Box(shaper, new Vector3(x, 0f, z), new Vector3(0.07f, 0.42f, 0.07f), dark);
                    break;
                case "Ball":
                    (size, mass, round) = (Vector3.one * 0.42f, 3f, true);
                    for (var i = 0; i < 6; i++)
                    {
                        float a = Mathf.PI * i / 6f, b = Mathf.PI * (i + 1) / 6f;
                        Round(shaper, Vector3.zero, Vector3.up, new[] { (0.21f * Mathf.Sin(a), -0.21f * Mathf.Cos(a)), (0.21f * Mathf.Sin(b), -0.21f * Mathf.Cos(b)) }, 16, i % 2 == 0 ? red : white);
                    }
                    break;
                case "Basketball":
                    (size, mass, round) = (Vector3.one * 0.42f, 3f, true);
                    for (var i = 0; i < 10; i++)
                    {
                        float a = Mathf.PI * i / 10f, b = Mathf.PI * (i + 1) / 10f;
                        Round(shaper, Vector3.zero, Vector3.up, new[] { (0.21f * Mathf.Sin(a), -0.21f * Mathf.Cos(a)), (0.21f * Mathf.Sin(b), -0.21f * Mathf.Cos(b)) }, 20, new Color(0.72f, 0.21f, 0.035f));
                    }
                    // Its seams: three rings round the middle, two beside.
                    foreach (var (axis, off) in new[] { (Vector3.up, 0f), (Vector3.right, 0f), (Vector3.forward, 0f), (Vector3.right, 0.12f), (Vector3.right, -0.12f) })
                    {
                        var wide = Mathf.Sqrt(0.2125f * 0.2125f - off * off);
                        Round(shaper, axis * (off - 0.006f), axis, new[] { (wide, 0f), (wide, 0.012f) }, 24, iron);
                    }
                    break;
                case "Lantern":
                    (size, mass) = (new Vector3(0.26f, 0.46f, 0.26f), 5f);
                    Round(shaper, Vector3.down * 0.23f, Vector3.up, new[] { (0f, 0f), (0.13f, 0f), (0.13f, 0.07f), (0.07f, 0.10f) }, 12, brass);
                    Round(shaper, Vector3.down * 0.13f, Vector3.up, new[] { (0.07f, 0f), (0.11f, 0.10f), (0.07f, 0.22f) }, 12, new Color(0.95f, 0.70f, 0.32f));
                    Round(shaper, Vector3.up * 0.09f, Vector3.up, new[] { (0.10f, 0f), (0.05f, 0.08f), (0.02f, 0.14f), (0f, 0.14f) }, 12, brass);
                    break;
                case "Stool":
                    (size, mass) = (new Vector3(0.40f, 0.46f, 0.40f), 8f);
                    Round(shaper, Vector3.up * 0.16f, Vector3.up, new[] { (0f, 0f), (0.20f, 0f), (0.21f, 0.04f), (0.19f, 0.07f), (0f, 0.07f) }, 14, wood);
                    foreach (var x in new[] { -0.12f, 0.12f })
                        foreach (var z in new[] { -0.12f, 0.12f })
                            Box(shaper, new Vector3(x, -0.03f, z), new Vector3(0.05f, 0.40f, 0.05f), dark);
                    break;
                case "Medicine":
                    (size, mass) = (new Vector3(0.44f, 0.30f, 0.22f), 4f);
                    Box(shaper, Vector3.zero, new Vector3(0.44f, 0.28f, 0.20f), white);
                    foreach (var z in new[] { -0.105f, 0.105f })
                    {
                        Box(shaper, Vector3.forward * z, new Vector3(0.20f, 0.06f, 0.012f), red);
                        Box(shaper, Vector3.forward * z, new Vector3(0.06f, 0.20f, 0.012f), red);
                    }
                    Box(shaper, Vector3.up * 0.155f, new Vector3(0.16f, 0.04f, 0.05f), iron);
                    break;
                case "Reel":
                    (size, mass) = (new Vector3(0.50f, 0.12f, 0.50f), 5f);
                    Round(shaper, Vector3.down * 0.05f, Vector3.up, new[] { (0f, 0f), (0.25f, 0f), (0.25f, 0.015f), (0.20f, 0.015f), (0.20f, 0.085f), (0.25f, 0.085f), (0.25f, 0.10f), (0f, 0.10f) }, 20, brass);
                    Round(shaper, Vector3.down * 0.03f, Vector3.up, new[] { (0.21f, 0f), (0.21f, 0.06f) }, 20, new Color(0.05f, 0.04f, 0.05f));
                    for (var i = 0; i < 5; i++)
                        Round(shaper, Quaternion.Euler(0f, 72f * i, 0f) * new Vector3(0.14f, 0.052f, 0f), Vector3.up, new[] { (0.045f, 0f), (0f, 0.001f) }, 10, new Color(0.05f, 0.04f, 0.05f));
                    break;
                case "Register":
                    (size, mass) = (new Vector3(0.46f, 0.12f, 0.34f), 3f);
                    Box(shaper, new Vector3(0.01f, 0f, 0f), new Vector3(0.43f, 0.085f, 0.31f), white);
                    foreach (var y in new[] { -0.05f, 0.05f })
                        Box(shaper, new Vector3(0f, y, 0f), new Vector3(0.46f, 0.02f, 0.34f), red);
                    Box(shaper, new Vector3(-0.222f, 0f, 0f), new Vector3(0.02f, 0.12f, 0.34f), dark);
                    Box(shaper, new Vector3(0.03f, 0.062f, 0.03f), new Vector3(0.22f, 0.006f, 0.12f), brass);
                    break;
                case "Key":
                    (size, mass) = (new Vector3(0.58f, 0.10f, 0.26f), 3f);
                    Box(shaper, new Vector3(0.06f, 0f, 0f), new Vector3(0.40f, 0.05f, 0.05f), brass);
                    foreach (var x in new[] { 0.16f, 0.24f })
                        Box(shaper, new Vector3(x, 0f, 0.06f), new Vector3(0.045f, 0.045f, 0.12f), brass);
                    for (var i = 0; i < 10; i++)
                        Box(shaper, new Vector3(-0.23f, 0f, 0f) + Quaternion.Euler(0f, 36f * i, 0f) * Vector3.forward * 0.095f, new Vector3(0.062f, 0.05f, 0.062f), brass);
                    Box(shaper, new Vector3(-0.36f, 0f, 0.06f), new Vector3(0.10f, 0.03f, 0.16f), red);
                    break;
            }
            Put(name, parent, Keep("Thing " + name, shaper), Vector3.zero, HunterBodies.Metal());
            return (size, mass, round);
        }

        internal static void Box(NatureKit.Shaper shaper, Vector3 at, Vector3 size, Color color)
        {
            foreach (var n in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                Vector3 u = n.y != 0f ? Vector3.right : Vector3.up, v = Vector3.Cross(n, u);
                var first = shaper.Points.Count;
                for (var i = 0; i < 4; i++)
                    shaper.Add(at + Vector3.Scale(n + u * (i is 1 or 2 ? 1 : -1) + v * (i > 1 ? 1 : -1), size * 0.5f), n, color);
                shaper.Triangle(first, first + 1, first + 2);
                shaper.Triangle(first, first + 2, first + 3);
            }
        }

        // Stands on its foot, which is the root: thick planks, two iron bands, a ring, and the hinges it came off.
        internal static Transform Door(Transform parent)
        {
            var shaper = new NatureKit.Shaper();
            for (var i = 0; i < 6; i++)
                Box(shaper, new Vector3((i - 2.5f) * 0.30f, 1.45f, 0f), new Vector3(0.285f, 2.9f, 0.13f), Color.Lerp(new Color(0.20f, 0.085f, 0.030f), new Color(0.30f, 0.14f, 0.05f), Mathf.Repeat(i * 0.62f, 1f)));
            foreach (var y in new[] { 0.45f, 2.40f })
            {
                Box(shaper, new Vector3(0f, y, 0f), new Vector3(1.86f, 0.20f, 0.19f), new Color(0.07f, 0.07f, 0.08f));
                for (var i = 0; i < 6; i++)
                    foreach (var z in new[] { -0.1f, 0.1f })
                        Box(shaper, new Vector3((i - 2.5f) * 0.30f, y, z), new Vector3(0.06f, 0.06f, 0.05f), new Color(0.24f, 0.22f, 0.20f));
                Box(shaper, new Vector3(-0.99f, y, 0f), new Vector3(0.16f, 0.13f, 0.09f), new Color(0.30f, 0.12f, 0.05f));
            }
            Box(shaper, new Vector3(0.68f, 1.35f, 0f), new Vector3(0.10f, 0.26f, 0.26f), new Color(0.50f, 0.32f, 0.09f));
            return Put("Door", parent, Keep("Door", shaper), Vector3.zero, HunterBodies.Metal()).transform;
        }

        // Slats with a heavy lip at the foot, which is the root. Comes down between two posts.
        internal static (Transform shutter, Transform frame) Shutter(Transform parent)
        {
            var shaper = new NatureKit.Shaper();
            for (var i = 0; i < 15; i++)
                Box(shaper, new Vector3(0f, 0.26f + i * 0.17f, i % 2 * 0.012f), new Vector3(2.5f, 0.155f, 0.05f), new Color(0.27f, 0.29f, 0.30f) * (0.85f + 0.2f * Mathf.Repeat(i * 0.62f, 1f)));
            Box(shaper, new Vector3(0f, 0.09f, 0f), new Vector3(2.5f, 0.18f, 0.12f), new Color(0.60f, 0.42f, 0.02f));
            for (var i = 0; i < 7; i++)
                Box(shaper, new Vector3((i - 3) * 0.36f, 0.09f, 0f), new Vector3(0.17f, 0.182f, 0.125f), new Color(0.03f, 0.03f, 0.03f));
            var shutter = Put("Shutter", parent, Keep("Shutter", shaper), Vector3.zero, HunterBodies.Metal()).transform;
            shaper = new NatureKit.Shaper();
            var iron = new Color(0.10f, 0.15f, 0.14f);
            foreach (var x in new[] { -1.38f, 1.38f })
                Box(shaper, new Vector3(x, 1.65f, 0f), new Vector3(0.26f, 3.3f, 0.34f), iron);
            Box(shaper, new Vector3(0f, 3.05f, 0.24f), new Vector3(3.0f, 0.8f, 0.14f), iron);
            Box(shaper, new Vector3(0f, 3.05f, -0.24f), new Vector3(3.0f, 0.8f, 0.14f), iron);
            Box(shaper, new Vector3(1.38f, 1.35f, -0.22f), new Vector3(0.16f, 0.34f, 0.10f), new Color(0.55f, 0.03f, 0.02f));
            return (shutter, Put("Frame", parent, Keep("Shutter frame", shaper), Vector3.zero, HunterBodies.Metal()).transform);
        }

        // A sheet of black water, its middle at the root.
        internal static Renderer Water(Transform parent, float wide, float deep, string name = "Water")
        {
            var shaper = new NatureKit.Shaper();
            for (var i = 0; i < 4; i++)
                shaper.Add(new Vector3(i is 0 or 3 ? -wide : wide, 0f, i < 2 ? -deep : deep) * 0.5f, Vector3.up, Color.white);
            shaper.Triangle(0, 2, 1);
            shaper.Triangle(0, 3, 2);
            return Put("Water", parent, Keep(name, shaper), Vector3.zero, HunterBodies.Paint(name == "Pool" ? name : "Water", "BombayBlues/Hunter Water")).GetComponent<Renderer>();
        }
    }
}
