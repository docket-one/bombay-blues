using System;
using System.IO;
using BombayBlues.Experiences;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectBootstrap
{
    // Shows Night Circuit's look from the driver's seat by day, at night and in rain, before there is a game. The cars
    // follow the racing line at believable speeds; nobody drives.
    //   Unity -batchmode -projectPath unity -executeMethod ProjectBootstrap.CircuitFilm.Run -film <folder> [-clips]
    internal static class CircuitFilm
    {
        static readonly int s_From = Shader.PropertyToID("_CircuitFrom"), s_To = Shader.PropertyToID("_CircuitTo"), s_Velocity = Shader.PropertyToID("_CircuitVelocity"),
            s_Way = Shader.PropertyToID("_CircuitWay"), s_Time = Shader.PropertyToID("_CircuitTime"), s_Night = Shader.PropertyToID("_CircuitNight"), s_Wet = Shader.PropertyToID("_CircuitWet"),
            s_At = Shader.PropertyToID("_CarAt"), s_Sun = Shader.PropertyToID("_CarSun"), s_Brake = Shader.PropertyToID("_CarBrake");
        static readonly Vector3 k_Eye = new(0f, 0.86f, -1.62f);

        public static void Run()
        {
            var all = Environment.GetCommandLineArgs();
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                var folder = all[Array.IndexOf(all, "-film") + 1];
                Directory.CreateDirectory(folder);
                Film(folder, Array.IndexOf(all, "-clips") >= 0);
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Circuit] {exception}");
                EditorApplication.Exit(1);
            }
        }

        // How fast a good driver goes at every metre: the corners' grip, then braking back and pulling away from them.
        static float[] Speeds(CircuitLine line, float grip)
        {
            var n = (int)line.Length;
            var v = new float[n];
            for (var i = 0; i < n; i++)
                v[i] = Mathf.Min(96f, Mathf.Sqrt(grip * 11f / Mathf.Max(0.0002f, Mathf.Abs(line.Bend(i)) * 0.62f)));
            for (var lap = 0; lap < 2; lap++)
            {
                for (var i = n - 1; i >= 0; i--)
                    v[i] = Mathf.Min(v[i], Mathf.Sqrt(v[(i + 1) % n] * v[(i + 1) % n] + 2f * 36f * grip));
                for (var i = 0; i < n; i++)
                    v[i] = Mathf.Min(v[i], Mathf.Sqrt(v[(i + n - 1) % n] * v[(i + n - 1) % n] + 2f * 13f * grip * Mathf.Clamp01(1.03f - v[(i + n - 1) % n] / 98f)));
            }
            return v;
        }

        static Mesh Rain(int drops)
        {
            var random = new System.Random(4);
            var shaper = new NatureKit.Shaper();
            for (var i = 0; i < Mathf.Abs(drops); i++)
            {
                float Next() => (float)random.NextDouble();
                var place = new Vector3(Next(), Next(), Next());
                var seed = new Vector2(Next(), drops > 0 ? 0f : 1f);
                var first = shaper.Points.Count;
                foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) })
                    shaper.Add(place, Vector3.up, Color.white, corner, seed);
                shaper.Triangle(first, first + 1, first + 2);
                shaper.Triangle(first, first + 2, first + 3);
            }
            var mesh = shaper.Mesh();
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 60f);
            return mesh;
        }

        static void Film(string folder, bool clips)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var importer = (ModelImporter)AssetImporter.GetAtPath(CircuitSetup.Art + "Car.fbx");
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importAnimation = false;
                importer.SaveAndReimport();
            }
            var line = CircuitLine.RoyalPark();
            var world = new GameObject("World").transform;
            CircuitSetup.Place(line, world);

            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
            sky.GetComponent<Renderer>().sharedMaterial = CircuitSetup.Dress("Sky", "Circuit Sky");
            sky.localScale = Vector3.one * 6000f;
            sky.position = k_Eye;

            var dashes = new[] { "dash-day", "dash-night", "dash-rain" };
            foreach (var dash in dashes)
                CircuitSetup.Picture(dash);
            var rear = new RenderTexture(512, 256, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 2 };
            var wheel = CircuitSetup.Picture("wheel");
            Material Paint(string name) => CircuitSetup.Dress(name, "Circuit Car", ("_Livery", CircuitSetup.Picture(name)), ("_Face", wheel));
            var mine = Paint("car");
            var you = CircuitSetup.Build("You", null, mine, true);
            var rivals = new CircuitSetup.Car[3];
            var rainMaterial = AssetDatabase.LoadAssetAtPath<Material>(CircuitSetup.Folder + "/Rain.mat");
            void Water(string name, Transform under, int drops)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(under, false);
                go.GetComponent<MeshFilter>().sharedMesh = Rain(drops);
                go.GetComponent<MeshRenderer>().sharedMaterial = rainMaterial;
            }
            void Lights(Transform under, bool tail)
            {
                var shaper = new NatureKit.Shaper();
                CircuitSetup.Glow(shaper, new Vector3(1.38f, 3.2f, -1.6f), 1f, 4f);
                if (tail)
                    CircuitSetup.Glow(shaper, new Vector3(0f, 0.42f, -4.35f), 0.75f, 3f);
                var mesh = shaper.Mesh();
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 12f);
                var go = new GameObject("Lights", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(under, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = rainMaterial;
            }
            Water("Rain", null, 2600);
            Lights(you.Root, false);
            for (var i = 0; i < 3; i++)
            {
                rivals[i] = CircuitSetup.Build("Rival " + i, world, Paint("rival-" + i), false);
                Water("Spray", rivals[i].Root, -110);
                Lights(rivals[i].Root, true);
            }

            var camera = new GameObject("Eye").AddComponent<Camera>();
            (camera.nearClipPlane, camera.farClipPlane, camera.fieldOfView) = (0.05f, 7000f, 72f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var behind = new GameObject("Behind").AddComponent<Camera>();
            (behind.nearClipPlane, behind.farClipPlane, behind.fieldOfView, behind.targetTexture) = (0.3f, 7000f, 22f, rear);
            (behind.clearFlags, behind.backgroundColor) = (CameraClearFlags.SolidColor, Color.black);
            behind.transform.SetPositionAndRotation(new Vector3(0f, 1.05f, -4.8f), Quaternion.Euler(0f, 180f, 0f));
            camera.targetTexture = target;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var block = new MaterialPropertyBlock();

            (Vector3, Quaternion) Pose(float at, float across)
            {
                var a = line.Point(at - 1.8f, line.Line(at - 1.8f) + across);
                var b = line.Point(at + 1.8f, line.Line(at + 1.8f) + across);
                return ((a + b) / 2f, Quaternion.LookRotation(b - a));
            }
            void Dress(CircuitSetup.Car car, float at, float across, float speed, float brake)
            {
                block.Clear();
                block.SetVector(s_At, new Vector4(at, line.Line(at) + across, speed / 2.26f, brake > 0f ? 0.35f : 0.35f + 0.65f * Mathf.Repeat(speed / 14f, 1f)));
                block.SetFloat(s_Sun, CircuitSetup.Shade(line.Point(at, line.Line(at) + across, 0.6f)));
                block.SetFloat(s_Brake, brake);
                foreach (var part in car.Parts)
                    part.SetPropertyBlock(block);
                foreach (var hub in car.Wheels)
                    hub.localRotation = Quaternion.Euler(at / 0.36f * Mathf.Rad2Deg % 360f, 0f, 0f);
                var turn = Mathf.Atan(3.6f * line.Bend(at + 2f)) * Mathf.Rad2Deg;
                foreach (var fin in car.Fins)
                    fin.localRotation = Quaternion.Euler(0f, turn, 0f);
                car.Steering.localRotation = Quaternion.Euler(14f, 0f, 0f) * Quaternion.Euler(0f, 0f, -Mathf.Clamp(turn * 11f, -140f, 140f));
            }
            void Set(int condition)
            {
                Shader.SetGlobalFloat(s_Night, condition == 1 ? 1f : 0f);
                Shader.SetGlobalFloat(s_Wet, condition == 2 ? 1f : 0f);
                Shader.SetGlobalFloat("_BBEnvDim", 0f);
                mine.SetTexture("_Dash", CircuitSetup.Picture(dashes[condition]));
                mine.SetTexture("_Rear", rear);
            }
            void Draw(float at, float across, float[] speeds, float time, (float ahead, float across)[] others, string path, Vector3 look, bool outside = false)
            {
                float V(float s) => speeds[(int)Mathf.Repeat(s, speeds.Length)];
                var (p, q) = Pose(at, across);
                var car = Matrix4x4.TRS(p, q, Vector3.one);
                var back = car.inverse;
                world.SetPositionAndRotation(back.GetColumn(3), back.rotation);
                Shader.SetGlobalMatrix(s_From, car);
                Shader.SetGlobalMatrix(s_To, back);
                Shader.SetGlobalVector(s_Velocity, q * Vector3.forward * V(at));
                var way = line.Along(at);
                Shader.SetGlobalVector(s_Way, new Vector4(way.x, way.y, way.z, at));
                Shader.SetGlobalFloat(s_Time, time);
                float Braking(float s) => V(s + 2f) < V(s) - 0.35f ? 1f : 0f;
                Dress(you, at, across, V(at), Braking(at));
                for (var i = 0; i < 3; i++)
                {
                    var s = at + others[i].ahead;
                    var (rp, rq) = Pose(s, others[i].across);
                    rivals[i].Root.SetLocalPositionAndRotation(rp, rq);
                    Dress(rivals[i], s, others[i].across, V(s), Braking(s));
                }
                behind.Render();
                camera.transform.SetPositionAndRotation(outside ? new Vector3(-4.6f, 1.5f, 3.6f) : k_Eye, outside ? Quaternion.LookRotation(new Vector3(4.4f, -1.15f, -5.2f)) : Quaternion.Euler(look));
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes(path, image.EncodeToJPG(92));
            }

            Debug.Log($"[Circuit] eye {k_Eye}, body {you.Parts[0].bounds}");
            var names = new[] { "day", "night", "rain" };
            for (var c = 0; c < 3; c++)
            {
                Set(c);
                var speeds = Speeds(line, c == 2 ? 0.55f : 1f);
                float lap = 0f, slowest = 99f;
                foreach (var v in speeds)
                    (lap, slowest) = (lap + 1f / v, Mathf.Min(slowest, v));
                Debug.Log($"[Circuit] {names[c]}: lap {lap:F0} s, slowest {slowest * 3.6f:F0} km/h, fastest {Mathf.Max(speeds) * 3.6f:F0} km/h");
                var pack = new[] { (16f, 1.6f), (34f, -1.2f), (-13f, -2.0f) };
                if (clips)
                {
                    float at = c == 0 ? 330f : c == 1 ? line.Length - 420f : 1250f;
                    Directory.CreateDirectory($"{folder}/{names[c]}");
                    for (var f = 0; f < 300; f++)
                    {
                        var time = f / 30f;
                        var gap = 15f - 5f * Mathf.Sin(time * 0.5f);
                        Draw(at, 0f, speeds, 20f + time, new[] { (gap, 1.4f * Mathf.Sin(time * 0.7f)), (gap + 21f, -0.8f), (-15f - 2f * Mathf.Sin(time), 0.8f) }, $"{folder}/{names[c]}/{f:0000}.jpg", new Vector3(3f, 0f, 0f));
                        at += speeds[(int)Mathf.Repeat(at, speeds.Length)] / 30f;
                    }
                    continue;
                }
                var spots = new[] { 60f, 700f, 1330f, 1790f, line.Length - 500f };
                for (var i = 0; i < spots.Length; i++)
                    Draw(spots[i], 0f, speeds, 20f + i, pack, $"{folder}/{names[c]}-{i}.jpg", new Vector3(3f, 0f, 0f));
                Draw(spots[1], 0f, speeds, 31f, pack, $"{folder}/{names[c]}-out.jpg", default, true);
            }
        }
    }
}
