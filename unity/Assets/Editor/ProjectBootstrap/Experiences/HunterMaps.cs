using System;
using System.Collections.Generic;
using System.IO;
using BombayBlues.Experiences;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectBootstrap
{
    // Hunter Inbound's places, built and lit in Blender (tools/art/regal, lodge and school), read here into meshes, solids and light.
    public static class HunterMaps
    {
        const string k_From = "Assets/Editor/ProjectBootstrap/Hunter/";
        // Where this one's meshes and pictures go.
        static string k_To;

        public static GameObject Regal() => Build("Regal", new[] { "Lobby", "Hall", "Stage" }, new Color(0.30f, 0.17f, 0.10f, 0.0035f));
        public static GameObject Lodge() => Build("Lodge", new[] { "Ground", "First", "Second" }, new Color(0.20f, 0.13f, 0.09f, 0.004f));

        public static GameObject School() => Build("School", new[] { "Assembly", "Gym", "Road west", "Road east", "Above west", "Above east", "Back", "Court" }, new Color(0.17f, 0.17f, 0.15f, 0.0025f));

        static GameObject Build(string place, string[] rooms, Color haze)
        {
            k_To = $"Assets/_Project/Demos/Hunter/{place}/";
            StereoBuilder.EnsureFolder(k_To.TrimEnd('/'));
            var material = HunterBodies.Paint(place, "BombayBlues/Hunter Map", k_To.TrimEnd('/'));
            material.SetTexture("_Art", Picture(place.ToLowerInvariant() + "-art.jpg", true));
            material.SetTexture("_Lit", Picture(place.ToLowerInvariant() + "-light.png", false));
            material.SetFloat("_Film", place == "Regal" ? 1f : 0f);
            var root = new GameObject(place);
            using var read = new BinaryReader(File.OpenRead($"{k_From}{place.ToLowerInvariant()}.bytes"));
            var parts = read.ReadInt32();
            for (var part = 0; part < parts; part++)
            {
                var name = rooms[part % rooms.Length] + (part < rooms.Length ? " walls" : " things");
                var mesh = Pieces(read, name);
                var piece = new GameObject(name) { isStatic = true };
                piece.transform.SetParent(root.transform, false);
                piece.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = piece.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                (renderer.shadowCastingMode, renderer.receiveShadows) = (ShadowCastingMode.Off, false);
                (renderer.lightProbeUsage, renderer.reflectionProbeUsage) = (LightProbeUsage.Off, ReflectionProbeUsage.Off);
            }
            var solids = new GameObject("Solids") { layer = HunterMover.Layer };
            solids.transform.SetParent(root.transform, false);
            for (var i = read.ReadInt32(); i > 0; i--)
            {
                var box = solids.AddComponent<BoxCollider>();
                (box.center, box.size) = (Vector(read), Vector(read));
            }
            for (var i = read.ReadInt32(); i > 0; i--)
            {
                // Stairs are a slope to a hand and a body.
                float x = read.ReadSingle(), right = read.ReadSingle(), z = read.ReadSingle(), far = read.ReadSingle(), low = read.ReadSingle(), high = read.ReadSingle();
                var slope = new GameObject("Stairs") { layer = HunterMover.Layer };
                slope.transform.SetParent(root.transform, false);
                Vector3 from = new((x + right) / 2f, low, z), to = new(from.x, high, far);
                slope.transform.localRotation = Quaternion.LookRotation(to - from);
                slope.transform.localPosition = (from + to) / 2f - slope.transform.up * 0.25f;
                slope.AddComponent<BoxCollider>().size = new Vector3(right - x, 0.5f, (to - from).magnitude);
            }
            int wide = read.ReadInt32(), tall = read.ReadInt32(), deep = read.ReadInt32();
            var corner = Vector(read);
            var colors = new Color[wide * tall * deep];
            for (var i = 0; i < colors.Length; i++)
                colors[i] = new Color(read.ReadSingle(), read.ReadSingle(), read.ReadSingle(), 1f);
            var air = new Texture3D(wide, tall, deep, TextureFormat.RGBAHalf, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Air" };
            air.SetPixels(colors);
            air.Apply(false);
            air = HunterBodies.Save(air, k_To + "Air.asset");
            var light = root.AddComponent<HunterLight>();
            light.Set(air, corner, new Vector3(wide, tall, deep), haze);
            return root;
        }

        static Vector3 Vector(BinaryReader read) => new(read.ReadSingle(), read.ReadSingle(), read.ReadSingle());

        static Mesh Pieces(BinaryReader read, string name)
        {
            var count = read.ReadInt32() * 4;
            List<Vector3> at = new(count), normals = new(count), light = new(count);
            List<Vector4> art = new(count);
            List<Vector2> lit = new(count);
            for (var i = 0; i < count; i++)
            {
                at.Add(Vector(read));
                normals.Add(Vector(read));
                art.Add(new Vector4(read.ReadSingle(), read.ReadSingle(), read.ReadSingle(), read.ReadSingle()));
                lit.Add(new Vector2(read.ReadSingle(), read.ReadSingle()));
                light.Add(Vector(read));
            }
            var corners = new int[count / 4 * 6];
            for (int i = 0, j = 0; i < count; i += 4)
                foreach (var k in new[] { 0, 2, 1, 0, 3, 2 })
                    corners[j++] = i + k;
            var mesh = new Mesh { name = name, indexFormat = count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(at);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, art);
            mesh.SetUVs(1, lit);
            mesh.SetUVs(2, light);
            mesh.SetTriangles(corners, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return HunterBodies.Save(mesh, k_To + name + ".asset");
        }

        static Texture Picture(string file, bool stack)
        {
            var path = k_To + file;
            AssetDatabase.ImportAsset(path);
            var import = (TextureImporter)AssetImporter.GetAtPath(path);
            var settings = new TextureImporterSettings();
            import.ReadTextureSettings(settings);
            settings.textureShape = stack ? TextureImporterShape.Texture2DArray : TextureImporterShape.Texture2D;
            (settings.flipbookColumns, settings.flipbookRows) = (4, 4);
            (settings.sRGBTexture, settings.mipmapEnabled) = (stack, stack);
            (settings.wrapMode, settings.filterMode, settings.aniso) = (stack ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, stack ? FilterMode.Trilinear : FilterMode.Bilinear, stack ? 6 : 1);
            import.SetTextureSettings(settings);
            import.maxTextureSize = 4096;
            import.textureCompression = TextureImporterCompression.CompressedHQ;
            import.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 4096, format = stack ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4 });
            import.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture>(path);
        }

        // Unity -batchmode -executeMethod ProjectBootstrap.HunterMaps.Shots -shots <folder> [-spots gym,pool]: the game's scene is made, and each room of it, or those named, seen in six directions.
        public static void Shots()
        {
            try
            {
                var arguments = Environment.GetCommandLineArgs();
                var folder = arguments[Array.IndexOf(arguments, "-shots") + 1];
                Directory.CreateDirectory(folder);
                var setup = new HunterSetup();
                DemoScenes.BuildScene(setup);
                AssetDatabase.SaveAssets();
                // Seen as the game will load it: Unity keeps drawing a mesh it has just replaced as it was before.
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
                UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
                EditorUtility.UnloadUnusedAssetsImmediate(true);
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scene);
                foreach (var place in UnityEngine.Object.FindObjectsByType<HunterPlace>(FindObjectsInactive.Include))
                    Shots(place, folder, Array.IndexOf(arguments, "-spots") is var i && i > 0 ? arguments[i + 1].Split(',') : null);
                Debug.Log("[Hunter] shots done");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Hunter] {exception}");
                EditorApplication.Exit(1);
            }
        }

        static void Shots(HunterPlace place, string folder, string[] only)
        {
            place.gameObject.SetActive(true);
            place.GetComponent<HunterLight>().Apply();
            var camera = new GameObject("Camera").AddComponent<Camera>();
            (camera.nearClipPlane, camera.farClipPlane, camera.fieldOfView) = (0.05f, 120f, 75f);
            (camera.clearFlags, camera.backgroundColor) = (CameraClearFlags.SolidColor, Color.magenta);
            var target = new RenderTexture(960, 640, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var image = new Texture2D(960, 640, TextureFormat.RGB24, false);
            camera.targetTexture = target;
            var spots = place.name == "Regal"
                ? new (string name, Vector3 at)[] { ("lobby", new(0, 1.1f, -9.5f)), ("gallery", new(-1, 5.9f, -2.2f)), ("hall", new(4.1f, 1.1f, 19)), ("pit", new(0, 1.1f, 28.8f)), ("balcony", new(-5.5f, 6.0f, 7.5f)), ("backstage", new(1.5f, 2.2f, 41.8f)) }
                : place.name == "School"
                ? new (string name, Vector3 at)[]
                {
                    ("front", new(0, 1.1f, -22)), ("hall", new(-22, 1.1f, -12)), ("court", new(8, 1.1f, -6)), ("assembly", new(-27, 1.1f, 2)), ("stage", new(-28, 2.2f, 24)), ("gym", new(24, 1.1f, 6)), ("pool", new(18.6f, 1.1f, 22)), ("library", new(7, 1.1f, 18.2f)), ("canteen", new(-6, 1.1f, 22)),
                    ("class", new(-14, 1.1f, -18)), ("fallen", new(17.5f, 1.1f, -18)), ("music", new(-28, 1.1f, -20)), ("washroom", new(29, 1.1f, -18)), ("science", new(-26, 5.5f, -20)), ("staff", new(-7, 5.5f, 19)), ("old-hall", new(20, 5.5f, -12)), ("old-class", new(18.5f, 5.5f, -18.5f)), ("walk", new(-13, 5.5f, 10)),
                }
                : new (string name, Vector3 at)[] { ("hall", new(1.3f, 1.1f, -1)), ("dining", new(-9, 1.1f, 2)), ("kitchen", new(9.5f, 1.1f, 1.5f)), ("verandah", new(0.8f, 1.1f, 10.4f)), ("gallery", new(6.3f, 5.1f, 1.5f)), ("room", new(-9.5f, 5.1f, -4)), ("above", new(9.5f, 9.1f, 0)) };
            var ways = new (string name, Quaternion turn)[] { ("ahead", Quaternion.identity), ("right", Quaternion.Euler(0, 90, 0)), ("behind", Quaternion.Euler(0, 180, 0)), ("left", Quaternion.Euler(0, 270, 0)), ("up", Quaternion.Euler(-80, 0, 0)), ("down", Quaternion.Euler(75, 0, 0)) };
            foreach (var (spot, at) in spots)
                foreach (var (way, turn) in ways)
                {
                    if (only != null && Array.IndexOf(only, spot) < 0)
                        continue;
                    camera.transform.SetPositionAndRotation(at, turn);
                    camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 960, 640), 0, 0);
                    var pixels = image.GetPixels32();
                    var holes = 0;
                    foreach (var pixel in pixels)
                        if (pixel.r > 240 && pixel.g < 20 && pixel.b > 240)
                            holes++;
                    if (holes > 40)
                        Debug.Log($"[Hunter] {spot} {way}: {holes} points see out of the building");
                    File.WriteAllBytes($"{folder}/{place.name}-{spot}-{way}.jpg", image.EncodeToJPG(92));
                }
            UnityEngine.Object.DestroyImmediate(camera.gameObject);
            place.gameObject.SetActive(false);
        }
    }
}
