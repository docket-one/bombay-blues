using System;
using System.Collections.Generic;
using System.IO;
using BombayBlues.Experiences;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Night Circuit's pictures, materials, cars and pit crew, from the art in Art/Circuit. Its places: CircuitPlaceSetup.
    // Not in the app yet: the founder judges the look first (CircuitFilm).
    internal static class CircuitSetup
    {
        internal const string Folder = "Assets/_Project/Demos/NightCircuit", Art = "Assets/BombayBlues/Art/Circuit/";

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
            // One that exists is kept: the circuits' own scenes point at it.
            var material = AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/{name}.mat");
            if (material == null)
                material = NatureKit.Material(name, "BombayBlues/" + shader, Folder);
            material.shader = Shader.Find("BombayBlues/" + shader);
            foreach (var (slot, picture) in pictures)
                material.SetTexture(slot, picture);
            if (material.HasProperty("_Detail"))
                material.SetTexture("_Detail", NatureKit.Detail());
            return material;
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

        internal static CircuitBody Build(string name, Transform parent, Material paint, bool yours)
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
            var car = new GameObject(name).AddComponent<CircuitBody>();
            car.transform.SetParent(parent, false);
            car.Whole = new GameObject("Whole").transform;
            car.Whole.SetParent(car.transform, false);
            Part("Body", car.Whole, Vector3.zero);
            (car.FrontWing, car.RearWing) = (Part("FrontWing", car.Whole, Vector3.zero), Part("RearWing", car.Whole, Vector3.zero));
            car.Pods = new[] { Part("PodLeft", car.Whole, Vector3.zero), Part("PodRight", car.Whole, Vector3.zero) };
            for (var i = 0; i < 4; i++)
            {
                var side = i % 2 == 0 ? -1f : 1f;
                var hub = new GameObject("Hub").transform;
                hub.SetParent(car.Whole, false);
                hub.localPosition = new Vector3(side * (i < 2 ? 0.80f : 0.76f), 0.36f, i < 2 ? 0f : -3.6f);
                car.Wheels[i] = Part(i < 2 ? "WheelFront" : "WheelRear", hub, Vector3.zero, side < 0f);
                if (i < 2)
                    Part("Fin", hub, Vector3.zero, side < 0f);
            }
            car.Steering = Part("Steering", car.Whole, CircuitBody.Wheel);
            car.Steering.localRotation = Quaternion.Euler(14f, 0f, 0f);
            if (yours)
            {
                Part("Hands", car.Steering, Vector3.zero);
                Part("Cockpit", car.Whole, Vector3.zero);
                car.Arms = new[] { Part("ArmLeft", car.Whole, Vector3.zero), Part("ArmRight", car.Whole, Vector3.zero) };
                car.Reach();
                return car;
            }
            car.Far = Part("CarFar", car.transform, Vector3.zero).GetComponent<MeshRenderer>();
            car.Far.enabled = false;
            // Someone has to be driving: a helmet.
            var helmet = new NatureKit.Shaper();
            NatureKit.Ball(helmet, 18, 12, d => (new Vector3(d.x * 0.135f, 0.80f + d.y * 0.15f, -1.66f + d.z * 0.165f), d.z > 0.55f && Mathf.Abs(d.y - 0.12f) < 0.34f ? new Color(0.01f, 0.01f, 0.015f) : new Color(0.80f, 0.80f, 0.78f), new Vector2(1f, 1f)));
            var mesh = helmet.Mesh();
            var kind = new Vector2[mesh.vertexCount];
            Array.Fill(kind, new Vector2(1.5f, 0f));
            mesh.uv2 = kind;
            var go1 = new GameObject("Helmet", typeof(MeshFilter), typeof(MeshRenderer));
            go1.GetComponent<MeshFilter>().sharedMesh = mesh;
            go1.GetComponent<MeshRenderer>().sharedMaterial = paint;
            go1.transform.SetParent(car.Whole, false);
            return car;
        }

        const string k_Crew = "Assets/Editor/ProjectBootstrap/Circuit/crew.bytes";
        static (Mesh mesh, Material material, Vector3[] carried)[] s_Roles;

        // The five kinds of people make_crew.py posed: gun, off, on, jack, fuel. Every pose becomes a row of a picture.
        static (Mesh mesh, Material material, Vector3[] carried)[] Roles()
        {
            if (s_Roles != null && s_Roles[0].mesh != null)
                return s_Roles;
            using var packed = new MemoryStream(File.ReadAllBytes(k_Crew)[2..]);      // past zlib's own two bytes
            using var file = new BinaryReader(new System.IO.Compression.DeflateStream(packed, System.IO.Compression.CompressionMode.Decompress));
            int many = file.ReadInt32(), frames = file.ReadInt32();
            var suit = Picture("crew", linear: true);
            s_Roles = new (Mesh, Material, Vector3[])[many];
            for (var r = 0; r < many; r++)
            {
                int n = file.ReadInt32(), corners = file.ReadInt32();
                Vector2[] cloth = new Vector2[n], what = new Vector2[n];
                for (var i = 0; i < n; i++)
                {
                    what[i] = new Vector2(i, file.ReadSingle());
                    cloth[i] = new Vector2(file.ReadSingle(), file.ReadSingle());
                }
                var triangles = new int[corners];
                for (var i = 0; i < corners; i++)
                    triangles[i] = file.ReadInt32();
                // Each frame is kept as what changed since the one before.
                Vector3[] Steps(float scale, out Vector3[] first)
                {
                    var now = new int[n * 3];
                    var all = new Vector3[n * frames];
                    for (var f = 0; f < frames; f++)
                        for (var i = 0; i < n * 3; i++)
                        {
                            now[i] += file.ReadInt16();
                            all[f * n + i / 3][i % 3] = now[i] / scale;
                        }
                    first = all[..n];
                    return all;
                }
                Vector3[] points = Steps(5000f, out var stand), turns = Steps(120f, out var normals), carried = new Vector3[frames];
                for (var f = 0; f < frames; f++)
                    carried[f] = new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
                Texture2D Sheet(string name, TextureFormat format, Func<Vector3, Color> ink, Vector3[] from)
                {
                    var sheet = new Texture2D(n, frames, format, false, true) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                    sheet.SetPixels(Array.ConvertAll(from, v => ink(v)));
                    sheet.Apply(false, false);
                    return StereoBuilder.SaveAsset(sheet, $"{Folder}/{name}.asset");
                }
                var mesh = new Mesh { name = "Crew " + r, vertices = stand, normals = normals, uv = cloth, uv2 = what, triangles = triangles };
                mesh.bounds = new Bounds(new Vector3(0f, 1f, 0f), new Vector3(9f, 5f, 9f));
                var material = Dress("Crew " + r, "Circuit Crew", ("_Points", Sheet($"Crew points {r}", TextureFormat.RGBAHalf, v => new Color(v.x, v.y, v.z, 1f), points)), ("_Turns", Sheet($"Crew normals {r}", TextureFormat.RGBA32, v => new Color(v.x * 0.5f + 0.5f, v.y * 0.5f + 0.5f, v.z * 0.5f + 0.5f, 1f), turns)), ("_Suit", suit));
                s_Roles[r] = (StereoBuilder.SaveAsset(mesh, $"{Folder}/Crew {r}.asset"), material, carried);
            }
            return s_Roles;
        }

        // Fifteen people round a car, and four fresh wheels.
        internal static CircuitCrew Crew(Transform parent, Material wheels)
        {
            var roles = Roles();
            var crew = new GameObject("Crew").AddComponent<CircuitCrew>();
            crew.transform.SetParent(parent, false);
            MeshRenderer One(int role, Vector3 at, float turn)
            {
                var go = new GameObject("Person", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(crew.transform, false);
                go.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
                go.GetComponent<MeshFilter>().sharedMesh = roles[role].mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = roles[role].material;
                return go.GetComponent<MeshRenderer>();
            }
            var people = new List<MeshRenderer>();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Car.fbx");
            crew.Spares = new MeshRenderer[4];
            for (var w = 0; w < 4; w++)
            {
                var side = w % 2 == 0 ? -1f : 1f;
                var hub = new Vector3(side * (w < 2 ? 0.80f : 0.76f), 0f, w < 2 ? 0f : -3.6f);
                for (var role = 0; role < 3; role++)
                    people.Add(One(role, hub, side < 0f ? 180f : 0f));
                var go = new GameObject("Fresh wheel", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(crew.transform, false);
                go.transform.localScale = new Vector3(side, 1f, 1f);
                go.GetComponent<MeshFilter>().sharedMesh = Array.Find(model.GetComponentsInChildren<MeshFilter>(), f => f.name == (w < 2 ? "WheelFront" : "WheelRear")).sharedMesh;
                (crew.Spares[w] = go.GetComponent<MeshRenderer>()).sharedMaterial = wheels;
            }
            people.Add(One(3, new Vector3(0f, 0f, 0.62f), 0f));
            people.Add(One(3, new Vector3(0f, 0f, -3.72f), 180f));
            people.Add(One(4, Vector3.zero, 0f));
            (crew.People, crew.Off, crew.On) = (people.ToArray(), roles[1].carried, roles[2].carried);
            crew.gameObject.SetActive(false);
            return crew;
        }
    }
}
