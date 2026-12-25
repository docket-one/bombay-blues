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
                    s_Made[name] = (StereoBuilder.SaveAsset(mesh, $"{HunterBodies.Folder}/{mesh.name}.asset"), pivot);
                }
                made = s_Made[part];
            }
            return Put(part, parent, made.mesh, made.pivot, HunterBodies.Metal());
        }

        static GameObject Put(string name, Transform parent, Mesh mesh, Vector3 at, Material paint)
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
            return Put("Door", parent, StereoBuilder.SaveAsset(shaper.Mesh(), HunterBodies.Folder + "/Door.asset"), Vector3.zero, HunterBodies.Metal()).transform;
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
            var shutter = Put("Shutter", parent, StereoBuilder.SaveAsset(shaper.Mesh(), HunterBodies.Folder + "/Shutter.asset"), Vector3.zero, HunterBodies.Metal()).transform;
            shaper = new NatureKit.Shaper();
            var iron = new Color(0.10f, 0.15f, 0.14f);
            foreach (var x in new[] { -1.38f, 1.38f })
                Box(shaper, new Vector3(x, 1.65f, 0f), new Vector3(0.26f, 3.3f, 0.34f), iron);
            Box(shaper, new Vector3(0f, 3.05f, 0.24f), new Vector3(3.0f, 0.8f, 0.14f), iron);
            Box(shaper, new Vector3(0f, 3.05f, -0.24f), new Vector3(3.0f, 0.8f, 0.14f), iron);
            Box(shaper, new Vector3(1.38f, 1.35f, -0.22f), new Vector3(0.16f, 0.34f, 0.10f), new Color(0.55f, 0.03f, 0.02f));
            return (shutter, Put("Frame", parent, StereoBuilder.SaveAsset(shaper.Mesh(), HunterBodies.Folder + "/Shutter frame.asset"), Vector3.zero, HunterBodies.Metal()).transform);
        }

        // A sheet of black water, its middle at the root.
        internal static Renderer Water(Transform parent, float wide, float deep)
        {
            var shaper = new NatureKit.Shaper();
            for (var i = 0; i < 4; i++)
                shaper.Add(new Vector3(i is 0 or 3 ? -wide : wide, 0f, i < 2 ? -deep : deep) * 0.5f, Vector3.up, Color.white);
            shaper.Triangle(0, 2, 1);
            shaper.Triangle(0, 3, 2);
            return Put("Water", parent, StereoBuilder.SaveAsset(shaper.Mesh(), HunterBodies.Folder + "/Water.asset"), Vector3.zero, NatureKit.Material("Water", "BombayBlues/Hunter Water", HunterBodies.Folder)).GetComponent<Renderer>();
        }
    }
}
