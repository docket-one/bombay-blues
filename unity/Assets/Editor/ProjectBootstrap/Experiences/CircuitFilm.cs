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
            s_At = Shader.PropertyToID("_CarAt"), s_Sun = Shader.PropertyToID("_CarSun"), s_Brake = Shader.PropertyToID("_CarBrake"), s_Dash = Shader.PropertyToID("_CarDash"), s_Slide = Shader.PropertyToID("_CarSlide"), s_Glass = Shader.PropertyToID("_CircuitGlass");
        static readonly Vector3 k_Eye = new(0f, 0.86f, -1.62f);

        public static void Run()
        {
            var all = Environment.GetCommandLineArgs();
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                var folder = all[Array.IndexOf(all, "-film") + 1];
                Directory.CreateDirectory(folder);
                var clips = Array.IndexOf(all, "-clips");
                Film(folder, clips < 0 ? null : all[clips + 1].Split(','));
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Circuit] {exception}");
                EditorApplication.Exit(1);
            }
        }

        // Your visor: a piece of a ball that turns with your head and covers all you see, hands and wheel too. uv0 = how far
        // over it (as if it were 0.8 m away) from the point under your chin where the air first meets it, so everything the air
        // does to a drop is a straight line away from there: up in the middle, flatter towards the sides.
        static Mesh Glass()
        {
            var shaper = new NatureKit.Shaper();
            const int columns = 56, rows = 36;
            const float radius = 0.40f, seen = 0.80f;
            var first = Quaternion.Euler(56f, 0f, 0f);
            for (var c = 0; c <= columns; c++)
                for (var r = 0; r <= rows; r++)
                {
                    float turn = Mathf.Lerp(-1.75f, 1.75f, c / (float)columns), up = Mathf.Lerp(-0.95f, 1.25f, r / (float)rows);
                    var out1 = new Vector3(Mathf.Sin(turn) * Mathf.Cos(up), Mathf.Sin(up), Mathf.Cos(turn) * Mathf.Cos(up));
                    var from = Quaternion.Inverse(first) * out1;
                    var far = Mathf.Acos(Mathf.Clamp(from.z, -1f, 1f));
                    shaper.Add(out1 * radius, out1, new Color(1f, 1f, 1f, Mathf.InverseLerp(1.25f, 0.95f, up) * Mathf.InverseLerp(1.75f, 1.35f, Mathf.Abs(turn))), new Vector2(from.x, from.y).normalized * (far * seen));
                    if (c == 0 || r == 0)
                        continue;
                    int d = shaper.Points.Count - 1, b = d - 1, a = b - rows - 1, e = d - rows - 1;
                    shaper.Triangle(a, b, d);
                    shaper.Triangle(a, d, e);
                }
            return shaper.Mesh();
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

        static void Film(string folder, string[] clips)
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
            CircuitSetup.Keep = false;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            CircuitSetup.Place(line, world);
            Debug.Log($"[Circuit] built in {watch.Elapsed.TotalSeconds:F0} s");

            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
            sky.GetComponent<Renderer>().sharedMaterial = CircuitSetup.Dress("Sky", "Circuit Sky");
            sky.localScale = Vector3.one * 6000f;
            sky.position = k_Eye;

            var dashes = new[] { "dash-day", "dash-night", "dash-rain" };
            foreach (var dash in dashes)
                CircuitSetup.Picture(dash);
            var rear = new RenderTexture(512, 256, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 2 };
            var wheel = CircuitSetup.Picture("wheel");
            Material Paint(string name) => CircuitSetup.Dress(name, "Circuit Car", ("_Livery", CircuitSetup.Picture(name)), ("_Face", wheel), ("_Digits", CircuitSetup.Picture("digits", linear: true)), ("_Cockpit", CircuitSetup.Picture("cockpit")));
            var mine = Paint("car");
            var you = CircuitSetup.Build("You", world, mine, true);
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
            behind.transform.SetParent(you.Root, false);
            behind.transform.SetLocalPositionAndRotation(new Vector3(0f, 1.05f, -4.8f), Quaternion.Euler(0f, 180f, 0f));
            camera.targetTexture = target;
            glass.transform.SetParent(camera.transform, false);
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var block = new MaterialPropertyBlock();

            // ---- Everyone is driven: nothing below moves a car except its own tyres, springs, engine and hits ----
            var cars = new CircuitCar[4];
            var pilots = new CircuitPilot[4];
            var shown = new[] { you, rivals[0], rivals[1], rivals[2] };
            var head = new CircuitHead();
            // Where your eyes' frame has got to: it follows the car late and softly, so the car shakes and leans round you.
            float eyesHigh = 0f, eyesNose = 0f, eyesLean = 0f, blown = 0f;
            const float leaning = 2.4f;      // how much more the body leans on its springs than a real one's: seen, not driven

            void Follow(float seconds)
            {
                var car = cars[0];
                float E(float speed) => seconds <= 0f ? 1f : 1f - Mathf.Exp(-seconds * speed);
                eyesHigh = Mathf.Lerp(eyesHigh - (seconds <= 0f ? 0f : -car.Going.magnitude * seconds * line.Along(car.Round).y * Mathf.Sign(car.Forward)), car.Lift - CircuitCar.Rest, E(16f));
                eyesNose = Mathf.Lerp(eyesNose, car.RoadNose + (car.Nose - car.RoadNose) * 0.6f, E(8f));
                eyesLean = Mathf.Lerp(eyesLean, car.RoadLean * 0.8f + (car.Lean - car.RoadLean) * 0.6f, E(6f));
            }
            void Step(float seconds)
            {
                for (var i = 0; i < 4; i++)
                {
                    pilots[i].Mind(cars[i], cars, seconds);
                    pilots[i].Drive(cars[i]);
                }
                for (var i = 0; i < 4; i++)
                    cars[i].Move(seconds);
                for (var i = 0; i < 4; i++)
                    for (var j = i + 1; j < 4; j++)
                        CircuitCar.Meet(cars[i], cars[j]);
                head.Move(cars[0], seconds);
                Follow(seconds);
                blown += (cars[0].Speed / 90f * 0.95f - 0.035f) * seconds;
                for (var i = 0; i < 4; i++)
                    for (var w = 0; w < 4; w++)
                    {
                        ref var wheel = ref cars[i].Wheels[w];
                        var level = wheel.On == CircuitGround.Road ? Mathf.InverseLerp(1.15f, 3.2f, wheel.Sliding) * Mathf.InverseLerp(300f, 2600f, wheel.Load) * Mathf.InverseLerp(1f, 5f, cars[i].Speed) : 0f;
                        marks.Lay(i * 4 + w, Foot(cars[i], w), cars[i].Ahead, level);
                    }
            }
            static Vector3 Foot(CircuitCar car, int w)
            {
                var p = car.At + car.Ahead * (w < 2 ? CircuitCar.FrontAxle : CircuitCar.RearAxle) + car.Right * ((w % 2 == 0 ? -1f : 1f) * (w < 2 ? 0.80f : 0.76f));
                p.y = car.Wheels[w].Ground;
                return p;
            }
            static (Vector3, Quaternion) Frame(CircuitCar car, float high, float nose, float lean)
            {
                var q = Quaternion.Euler(0f, car.Yaw * Mathf.Rad2Deg, 0f) * Quaternion.Euler(-nose * Mathf.Rad2Deg, 0f, -lean * Mathf.Rad2Deg);
                return (new Vector3(car.At.x, high, car.At.z) + q * new Vector3(0f, 0f, CircuitCar.FrontAxle), q);
            }
            void Dress(int which, float time)
            {
                var (car, body) = (cars[which], shown[which]);
                float smoke = 0f, dust = 0f, rough = 0.0006f + 0.0010f * car.Revs;
                foreach (var wheel in car.Wheels)
                {
                    smoke = Mathf.Max(smoke, wheel.On == CircuitGround.Road ? Mathf.InverseLerp(1.5f, 4.5f, wheel.Sliding) * Mathf.InverseLerp(500f, 2500f, wheel.Load) : 0f);
                    dust = Mathf.Max(dust, wheel.On is CircuitGround.Grass or CircuitGround.Gravel ? Mathf.InverseLerp(4f, 25f, car.Speed) : 0f);
                    rough += wheel.On == CircuitGround.Road ? 0.0004f * Mathf.Clamp01(wheel.Sliding - 1f) : 0.0016f * Mathf.Clamp01(car.Speed / 20f);
                }
                block.Clear();
                block.SetVector(s_Slide, new Vector4(smoke, dust, Vector3.Dot(car.Going, car.Right) * 0.25f, car.Speed));
                block.SetVector(s_At, new Vector4(car.Round, car.Across, car.Speed / 2.26f, car.Revs));
                block.SetFloat(s_Sun, CircuitSetup.Shade(new Vector3(car.At.x, car.Lift + 0.6f, car.At.z)));
                block.SetFloat(s_Brake, car.Brake);
                block.SetVector(s_Dash, new Vector4(car.Speed * 3.6f, car.Gear, 0f, 0f));
                foreach (var part in body.Parts)
                    part.SetPropertyBlock(block);
                // The body rides on its springs and trembles with the engine; the wheels stay on the road.
                float Shake(float seed) => (Mathf.PerlinNoise(time * 23f, seed) - 0.5f) * 2f + (Mathf.PerlinNoise(time * 41f, seed + 9f) - 0.5f);
                var (p, q) = Frame(car, car.Lift - CircuitCar.Rest, car.RoadNose + (car.Nose - car.RoadNose) * leaning, car.RoadLean + (car.Lean - car.RoadLean) * leaning);
                body.Root.SetLocalPositionAndRotation(p + q * new Vector3(Shake(which + 1f) * 0.5f, Shake(which + 2f), 0f) * rough, q);
                for (var w = 0; w < 4; w++)
                {
                    var hub = body.Wheels[w].parent;
                    var place = Foot(car, w) + Vector3.up * 0.36f;
                    hub.localPosition = body.Root.InverseTransformPoint(world.TransformPoint(place));
                    var level = Quaternion.Inverse(body.Root.localRotation) * Quaternion.Euler(0f, car.Yaw * Mathf.Rad2Deg, 0f) * Quaternion.Euler(-car.RoadNose * Mathf.Rad2Deg, 0f, -car.RoadLean * Mathf.Rad2Deg);
                    hub.localRotation = level;
                    body.Wheels[w].localRotation = Quaternion.Euler(car.Wheels[w].Turned * Mathf.Rad2Deg, 0f, 0f);
                    if (w < 2)
                        hub.localRotation *= Quaternion.Euler(0f, car.Wheeled * Mathf.Rad2Deg, 0f);
                }
                body.Steering.localRotation = Quaternion.Euler(14f, 0f, 0f) * Quaternion.Euler(0f, 0f, -Mathf.Clamp(car.Wheeled * Mathf.Rad2Deg * 7.5f, -115f, 115f));
                body.Steering.localPosition = CircuitSetup.Wheel + new Vector3(Shake(which + 3f), Shake(which + 4f), 0f) * rough * 1.2f;
                body.Reach();
            }
            void Set(int condition)
            {
                Shader.SetGlobalFloat(s_Night, condition == 1 ? 1f : 0f);
                Shader.SetGlobalFloat(s_Wet, condition == 2 ? 1f : 0f);
                Shader.SetGlobalFloat("_BBEnvDim", 0f);
                mine.SetTexture("_Dash", CircuitSetup.Picture(dashes[condition]));
                mine.SetTexture("_Rear", rear);
            }
            void Draw(float time, string path, Vector3 look, bool outside = false)
            {
                var car = cars[0];
                var (p, q) = Frame(car, eyesHigh, eyesNose, eyesLean);
                var from = Matrix4x4.TRS(p, q, Vector3.one);
                var back = from.inverse;
                world.SetPositionAndRotation(back.GetColumn(3), back.rotation);
                Shader.SetGlobalMatrix(s_From, from);
                Shader.SetGlobalMatrix(s_To, back);
                Shader.SetGlobalVector(s_Velocity, car.Going);
                var way = line.Along(car.Round);
                Shader.SetGlobalVector(s_Way, new Vector4(way.x, way.y, way.z, car.Round));
                Shader.SetGlobalFloat(s_Time, time);
                Shader.SetGlobalFloat(s_Sun, CircuitSetup.Shade(p + Vector3.up));
                Shader.SetGlobalVector(s_Glass, new Vector4(blown, car.Speed / 90f, 0f, 0f));
                for (var i = 0; i < 4; i++)
                    Dress(i, time);
                marks.Show();
                glass.SetActive(!outside);
                glare.SetActive(!outside);
                behind.Render();
                if (outside)
                    camera.transform.SetPositionAndRotation(look, Quaternion.LookRotation(new Vector3(0f, 0.45f, -1.9f) - look));
                else
                    camera.transform.SetPositionAndRotation(k_Eye + head.Off, Quaternion.Euler(look) * Quaternion.Euler(0f, 0f, head.Tip * Mathf.Rad2Deg));
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes(path, image.EncodeToJPG(92));
            }
            // Puts four cars out: how far round, how far off the line, how fast (of what the place allows), how bold, hanging the tail out or not.
            void Grid(int condition, params (float round, float beside, float speed, float bold, bool shows)[] places)
            {
                Set(condition);
                head = new CircuitHead();
                for (var i = 0; i < 4; i++)
                {
                    var (round, beside, speed, bold, shows) = places[i];
                    pilots[i] = new CircuitPilot(line, condition == 2 ? 1f : 0f) { Beside = beside, Bold = bold, Shows = shows };
                    cars[i] = new CircuitCar(line) { Wet = condition == 2 ? 1f : 0f };
                    cars[i].Put(round, line.Line(round) + beside, Mathf.Min(pilots[i].Fast(round) * speed, 90f));
                    cars[i].Move(1f / 240f);
                    cars[i].Hit = 0f;
                }
                Follow(0f);
            }

            var names = new[] { "day", "night", "rain" };
            var chase = new Vector3(3.4f, 1.75f, -9.2f);
            var seat = new Vector3(3f, 0f, 0f);
            if (clips == null)
            {
                for (var c = 0; c < 3; c++)
                {
                    var spots = new[] { 60f, 1330f, 2290f, 2700f, line.Length - 380f };
                    for (var i = 0; i < spots.Length; i++)
                    {
                        Grid(c, (spots[i] - 160f, 0f, 0.8f, 1f, false), (spots[i] - 147f, 1.4f, 0.8f, 0.97f, false), (spots[i] - 120f, -0.8f, 0.8f, 1f, false), (spots[i] - 175f, 0.8f, 0.8f, 1f, false));
                        for (var n = 0; n < 60 * 9 && Mathf.Repeat(cars[0].Round - spots[i] + 2000f, line.Length) < 2000f; n++)
                            Step(1f / 60f);
                        Draw(20f + i, $"{folder}/{names[c]}-{i}.jpg", seat);
                        if (i == 3)
                            Draw(20f + i, $"{folder}/{names[c]}-out.jpg", chase, true);
                    }
                }
                return;
            }
            foreach (var clip in clips)
            {
                var (condition, outside, seconds) = clip switch { "drift" => (0, true, 8f), "crash" => (0, true, 8f), "night" => (1, false, 8f), "rain" => (2, false, 8f), _ => (0, false, 8f) };
                switch (clip)
                {
                    case "start": Grid(0, (6f, -2.6f, 0f, 1f, false), (14f, 2.6f, 0f, 1f, false), (22f, -2.6f, 0f, 1f, false), (-2f, 2.6f, 0f, 1f, false)); break;
                    case "hills": Grid(0, (2150f, 0f, 0.95f, 1f, false), (2166f, 0.9f, 0.95f, 1f, false), (2195f, -0.8f, 0.95f, 1f, false), (2132f, 0.7f, 0.95f, 1f, false)); break;
                    case "drift": Grid(0, (1540f, 0f, 0.6f, 1f, true), (1556f, 0.6f, 0.6f, 1f, true), (1585f, 0f, 0.6f, 1f, true), (1520f, 0.5f, 0.6f, 1f, true)); break;
                    // The one behind leaves its braking too late.
                    case "crash": Grid(0, (470f, 0.6f, 0.9f, 1f, false), (486f, -1.4f, 0.9f, 0.96f, false), (520f, 0.5f, 0.9f, 1f, false), (454f, 0.4f, 0.98f, 1.35f, false)); break;
                    case "night": Grid(1, (line.Length - 420f, 0f, 0.9f, 1f, false), (line.Length - 404f, 0.9f, 0.9f, 1f, false), (line.Length - 380f, -0.8f, 0.9f, 1f, false), (line.Length - 438f, 0.7f, 0.9f, 1f, false)); break;
                    default: Grid(2, (1560f, 0f, 0.9f, 1f, false), (1576f, 0.9f, 0.9f, 1f, false), (1600f, -0.8f, 0.9f, 1f, false), (1542f, 0.7f, 0.9f, 1f, false)); break;
                }
                Directory.CreateDirectory($"{folder}/{clip}");
                const int rate = 48000;
                var sound = new CircuitSound(rate);
                var heard = new float[(int)(seconds * rate) * 2];
                var part = new float[rate / 60 * 2];
                var others = new CircuitSound.Other[3];
                float hit = 0f, most = 0f, deepest = 0f, slid = 0f;
                for (var f = 0; f < (int)(seconds * 60f); f++)
                {
                    var time = f / 60f;
                    if (clip == "start" && time < 1f)
                        foreach (var pilot in pilots)
                            pilot.Held = true;
                    else
                        foreach (var pilot in pilots)
                            pilot.Held = false;
                    Step(1f / 60f);
                    for (var i = 0; i < 3; i++)
                    {
                        var gap = cars[i + 1].At - cars[0].At;
                        gap.y = 0f;
                        var far = Mathf.Max(1f, gap.magnitude);
                        others[i] = new CircuitSound.Other { Revs = cars[i + 1].Revs, Near = far, Side = Vector3.Dot(gap, cars[0].Right) / far, Closing = -Vector3.Dot(cars[i + 1].Going - cars[0].Going, gap) / far };
                    }
                    sound.Hear(cars[0], condition == 2 ? 1f : 0f, others);
                    (hit, most, slid) = (Mathf.Max(hit, cars[0].Hit), Mathf.Max(most, cars[0].Speed), Mathf.Max(slid, Mathf.Abs(cars[0].Slide)));
                    deepest = Mathf.Max(deepest, head.Off.magnitude);
                    cars[0].Hit = 0f;
                    Array.Clear(part, 0, part.Length);
                    sound.Fill(part, 2, 0.8f);
                    Array.Copy(part, 0, heard, f * part.Length, part.Length);
                    if (f % 2 == 0)
                        Draw(20f + time, $"{folder}/{clip}/{f / 2:0000}.jpg", outside ? chase : seat, outside);
                }
                using (var file = new BinaryWriter(File.Create($"{folder}/{clip}.wav")))
                {
                    void Text(string s) => file.Write(System.Text.Encoding.ASCII.GetBytes(s));
                    Text("RIFF"); file.Write(36 + heard.Length * 2); Text("WAVEfmt "); file.Write(16); file.Write((short)1); file.Write((short)2);
                    file.Write(rate); file.Write(rate * 4); file.Write((short)4); file.Write((short)16); Text("data"); file.Write(heard.Length * 2);
                    foreach (var s in heard)
                        file.Write((short)(Mathf.Clamp(s, -1f, 1f) * 32000f));
                }
                Debug.Log($"[Circuit] {clip}: ends at {cars[0].Round:F0} m, {cars[0].Speed * 3.6f:F0} km/h, fastest {most * 3.6f:F0}, hardest hit {hit:F1} m/s, slid {slid * Mathf.Rad2Deg:F0} degrees, head moved {deepest * 100f:F1} cm");
            }
            Debug.Log($"[Circuit] {marks.Laid} pieces of rubber laid");
        }
    }
}
