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
            s_At = Shader.PropertyToID("_CarAt"), s_Sun = Shader.PropertyToID("_CarSun"), s_Brake = Shader.PropertyToID("_CarBrake"), s_Slide = Shader.PropertyToID("_CarSlide"), s_Glass = Shader.PropertyToID("_CircuitGlass");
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

        // The clear screen round the driver, up to just over eye height: metres round it and up it in uv0.
        static Mesh Glass()
        {
            var shaper = new NatureKit.Shaper();
            const int columns = 48, rows = 6;
            const float radius = 0.78f;
            for (var c = 0; c <= columns; c++)
                for (var r = 0; r <= rows; r++)
                {
                    var turn = Mathf.Lerp(-1.45f, 1.45f, c / (float)columns);
                    var up = r / (float)rows;
                    var high = 0.66f + up * 0.72f;
                    var round = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
                    var out1 = radius - up * up * 0.20f;
                    shaper.Add(new Vector3(k_Eye.x, 0f, k_Eye.z) + round * out1 + Vector3.up * high, (round + Vector3.up * 0.35f * up).normalized, Color.white, new Vector2(turn * radius, up * 0.76f));
                    if (c == 0 || r == 0)
                        continue;
                    int d = shaper.Points.Count - 1, b = d - 1, a = b - rows - 1, e = d - rows - 1;
                    shaper.Triangle(a, b, d);
                    shaper.Triangle(a, d, e);
                }
            return shaper.Mesh();
        }

        // How far the tail hangs out at every metre, in degrees: nose into the corner. Zero on the straights.
        static float[] Slides(CircuitLine line, float most)
        {
            var n = (int)line.Length;
            var raw = new float[n];
            for (var i = 0; i < n; i++)
                raw[i] = most * Mathf.Clamp(line.Bend(i + 6f) / 0.016f, -1f, 1f) * Mathf.InverseLerp(0.004f, 0.009f, Mathf.Abs(line.Bend(i + 6f)));
            var smooth = new float[n];
            for (var i = 0; i < n; i++)
                for (var k = -14; k <= 14; k++)
                    smooth[i] += raw[(i + k + n) % n] * (15f - Mathf.Abs(k)) / 225f;
            return smooth;
        }

        // kind: 0 rain round you, 1 water off a car's wheels, 6 smoke and dust off them.
        static Mesh Rain(int drops, float kind = 0f)
        {
            var random = new System.Random(4);
            var shaper = new NatureKit.Shaper();
            for (var i = 0; i < drops; i++)
            {
                float Next() => (float)random.NextDouble();
                var place = new Vector3(Next(), Next(), Next());
                var seed = new Vector2(Next(), kind);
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
            void Water(string name, Transform under, int drops, float kind = 0f)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(under, false);
                go.GetComponent<MeshFilter>().sharedMesh = Rain(drops, kind);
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
            Water("Smoke", you.Root, 90, 6f);
            var sun = new NatureKit.Shaper();
            CircuitSetup.Glow(sun, Vector3.zero, 1f, 7f);
            var glare = new GameObject("Glare", typeof(MeshFilter), typeof(MeshRenderer));
            var wide = sun.Mesh();
            wide.bounds = new Bounds(Vector3.zero, Vector3.one * 60f);
            glare.GetComponent<MeshFilter>().sharedMesh = wide;
            glare.GetComponent<MeshRenderer>().sharedMaterial = rainMaterial;
            var glass = new GameObject("Glass", typeof(MeshFilter), typeof(MeshRenderer));
            glass.GetComponent<MeshFilter>().sharedMesh = Glass();
            glass.GetComponent<MeshRenderer>().sharedMaterial = CircuitSetup.Dress("Glass", "Circuit Glass");
            var marks = new GameObject("Marks", typeof(CircuitMarks)).GetComponent<CircuitMarks>();
            marks.transform.SetParent(world, false);
            marks.GetComponent<MeshRenderer>().sharedMaterial = rainMaterial;
            marks.Begin();
            for (var i = 0; i < 3; i++)
            {
                rivals[i] = CircuitSetup.Build("Rival " + i, world, Paint("rival-" + i), false);
                Water("Spray", rivals[i].Root, 110, 1f);
                Water("Smoke", rivals[i].Root, 90, 6f);
                Lights(rivals[i].Root, true);
            }

            // The smoke listens to its car too.
            you.Parts = you.Root.GetComponentsInChildren<Renderer>();
            foreach (var rival in rivals)
                rival.Parts = rival.Root.GetComponentsInChildren<Renderer>();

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

            var slides = new float[(int)line.Length];
            float Slide(float at) => slides[(int)Mathf.Repeat(at, slides.Length)];
            (Vector3, Quaternion) Pose(float at, float across)
            {
                var a = line.Point(at - 1.8f, line.Line(at - 1.8f) + across);
                var b = line.Point(at + 1.8f, line.Line(at + 1.8f) + across);
                return ((a + b) / 2f, Quaternion.LookRotation(b - a));
            }
            void Dress(CircuitSetup.Car car, int which, float at, float across, float speed, float brake)
            {
                block.Clear();
                float slide = Slide(at), hang = Mathf.InverseLerp(5f, 14f, Mathf.Abs(slide)), off = Mathf.InverseLerp(6.2f, 7.4f, Mathf.Abs(line.Line(at) + across));
                block.SetVector(s_Slide, new Vector4(Mathf.Max(hang, brake * Mathf.InverseLerp(60f, 85f, speed) * 0.25f), off * Mathf.InverseLerp(8f, 30f, speed), -Mathf.Sin(slide * Mathf.Deg2Rad) * speed * 0.25f, speed));
                block.SetVector(s_At, new Vector4(at, line.Line(at) + across, speed / 2.26f, brake > 0f ? 0.35f : 0.35f + 0.65f * Mathf.Repeat(speed / 14f, 1f)));
                block.SetFloat(s_Sun, CircuitSetup.Shade(line.Point(at, line.Line(at) + across, 0.6f)));
                block.SetFloat(s_Brake, brake);
                foreach (var part in car.Parts)
                    part.SetPropertyBlock(block);
                foreach (var hub in car.Wheels)
                    hub.localRotation = Quaternion.Euler(at / 0.36f * Mathf.Rad2Deg % 360f, 0f, 0f);
                var turn = Mathf.Atan(3.6f * line.Bend(at + 2f)) * Mathf.Rad2Deg - slide * 0.85f;
                foreach (var fin in car.Fins)
                    fin.localRotation = Quaternion.Euler(0f, turn, 0f);
                // Rubber where the back tyres slide.
                var (spot, heading) = Pose(at, across);
                heading *= Quaternion.Euler(0f, slide, 0f);
                for (var side = 0; side < 2; side++)
                    marks.Lay(which * 2 + side, spot + heading * new Vector3(side == 0 ? -0.76f : 0.76f, 0f, -3.6f), heading * Vector3.forward, Mathf.Max(hang, brake * Mathf.InverseLerp(70f, 90f, speed) * 0.5f));
                car.Steering.localRotation = Quaternion.Euler(14f, 0f, 0f) * Quaternion.Euler(0f, 0f, -Mathf.Clamp(turn * (Mathf.Abs(slide) > 3f ? 4.5f : 9f), -82f, 82f));
            }
            void Set(int condition)
            {
                Shader.SetGlobalFloat(s_Night, condition == 1 ? 1f : 0f);
                Shader.SetGlobalFloat(s_Wet, condition == 2 ? 1f : 0f);
                Shader.SetGlobalFloat("_BBEnvDim", 0f);
                mine.SetTexture("_Dash", CircuitSetup.Picture(dashes[condition]));
                mine.SetTexture("_Rear", rear);
            }
            var blown = 0f;
            void Draw(float at, float across, float[] speeds, float time, (float ahead, float across)[] others, string path, Vector3 look, bool outside = false, bool show = true)
            {
                float V(float s) => speeds[(int)Mathf.Repeat(s, speeds.Length)];
                var (p, q) = Pose(at, across);
                var going = q * Vector3.forward * V(at);
                Shader.SetGlobalVector(s_Velocity, going);
                q *= Quaternion.Euler(0f, Slide(at), 0f);
                var car = Matrix4x4.TRS(p, q, Vector3.one);
                var back = car.inverse;
                world.SetPositionAndRotation(back.GetColumn(3), back.rotation);
                Shader.SetGlobalMatrix(s_From, car);
                Shader.SetGlobalMatrix(s_To, back);
                var way = line.Along(at);
                Shader.SetGlobalVector(s_Way, new Vector4(way.x, way.y, way.z, at));
                Shader.SetGlobalFloat(s_Time, time);
                float Braking(float s) => V(s + 2f) < V(s) - 0.35f ? 1f : 0f;
                Shader.SetGlobalFloat(s_Sun, CircuitSetup.Shade(p + Vector3.up));
                blown += (V(at) / 90f * 0.75f + 0.05f) / 30f;
                Shader.SetGlobalVector(s_Glass, new Vector4(blown, V(at) / 90f, 0f, 0f));
                Dress(you, 0, at, across, V(at), Braking(at));
                // The engine through the seat, more over the kerbs and when the tyres slide. Your eyes get a fifth of it.
                var rough = 0.0007f + 0.0011f * V(at) / 90f + 0.0040f * Mathf.InverseLerp(5.4f, 6.4f, Mathf.Abs(line.Line(at) + across)) + 0.0018f * Mathf.InverseLerp(5f, 14f, Mathf.Abs(Slide(at)));
                float Shake(float seed) => (Mathf.PerlinNoise(time * 23f, seed) - 0.5f) * 2f + (Mathf.PerlinNoise(time * 41f, seed + 9f) - 0.5f);
                var jolt = new Vector3(Shake(1f) * 0.5f, Shake(2f), 0f) * rough;
                you.Root.localPosition = jolt;
                you.Steering.localPosition = new Vector3(0f, 0.575f, -1.13f) + new Vector3(Shake(3f), Shake(4f), 0f) * rough * 0.8f;
                for (var i = 0; i < 3; i++)
                {
                    var s = at + others[i].ahead;
                    var (rp, rq) = Pose(s, others[i].across);
                    rivals[i].Root.SetLocalPositionAndRotation(rp, rq * Quaternion.Euler(0f, Slide(s), 0f));
                    Dress(rivals[i], i + 1, s, others[i].across, V(s), Braking(s));
                }
                marks.Show();
                if (!show)
                    return;
                glass.SetActive(!outside);
                glare.SetActive(!outside);
                behind.Render();
                camera.transform.SetPositionAndRotation(outside ? look : k_Eye + jolt * 0.2f, outside ? Quaternion.LookRotation(new Vector3(0f, 0.45f, -1.9f) - look) : Quaternion.Euler(look));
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
                // Everyone hangs the tail out here, so the effects can be judged. How far is a setting of the real driving.
                slides = c == 2 ? Slides(line, 13f) : Slides(line, 21f);
                (float, float)[] Pack(float time) => new[] { (13f - 3f * Mathf.Sin(time * 0.5f), 1.0f * Mathf.Sin(time * 0.7f)), (33f, -0.8f), (-13f - 2f * Mathf.Sin(time), 0.8f) };
                // Laps already driven have left their rubber.
                foreach (var wander in new[] { -0.9f, 0.7f })
                    for (var s = 0f; s < line.Length; s += 0.9f)
                        if (Mathf.Abs(Slide(s)) > 4f)
                            for (var side = 0; side < 2; side++)
                            {
                                var (spot, heading) = Pose(s, wander);
                                heading *= Quaternion.Euler(0f, Slide(s), 0f);
                                marks.Lay(20 + side, spot + heading * new Vector3(side == 0 ? -0.76f : 0.76f, 0f, -3.6f), heading * Vector3.forward, 0.55f * Mathf.InverseLerp(4f, 14f, Mathf.Abs(Slide(s))));
                            }
                var chase = new Vector3(3.4f, 1.55f, -9.2f);
                if (clips)
                {
                    foreach (var outside in c == 0 ? new[] { false, true } : new[] { false })
                    {
                        var at = c == 0 ? outside ? 1590f : 610f : c == 1 ? line.Length - 420f : 1560f;
                        var into = $"{folder}/{(outside ? "drift" : names[c])}";
                        Directory.CreateDirectory(into);
                        for (var f = 0; f < 240; f++)
                        {
                            var time = f / 30f;
                            Draw(at, 0f, speeds, 20f + time, Pack(time), $"{into}/{f:0000}.jpg", outside ? chase : new Vector3(3f, 0f, 0f), outside);
                            at += speeds[(int)Mathf.Repeat(at, speeds.Length)] / 30f;
                        }
                    }
                    continue;
                }
                var spots = new[] { 60f, 700f, 1330f, 1790f, line.Length - 500f };
                for (var i = 0; i < spots.Length; i++)
                    Draw(spots[i], 0f, speeds, 20f + i, Pack(i), $"{folder}/{names[c]}-{i}.jpg", new Vector3(3f, 0f, 0f));
                Draw(spots[3], 0f, speeds, 31f, Pack(1f), $"{folder}/{names[c]}-out.jpg", chase, true);
            }
            Debug.Log($"[Circuit] {marks.Laid} pieces of rubber laid");
        }
    }
}
