using System;
using System.IO;
using System.Linq;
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

        static void Film(string folder, string[] clips)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var line = CircuitLine.RoyalPark();
            CircuitSetup.Keep = false;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var stage = CircuitStageSetup.Build(line, null);
            Debug.Log($"[Circuit] built in {watch.Elapsed.TotalSeconds:F0} s");
            long Triangles(MeshFilter[] filters) => filters.Sum(f => f.sharedMesh == null ? 0L : (long)f.sharedMesh.GetIndexCount(0) / 3);
            Debug.Log($"[Circuit] {Triangles(stage.GetComponentsInChildren<MeshFilter>()):N0} triangles in all; " + string.Join(", ", stage.GetComponentsInChildren<CircuitBody>().Select(b => $"{b.name} {Triangles(b.GetComponentsInChildren<MeshFilter>()):N0} in {b.GetComponentsInChildren<MeshFilter>().Length} draws")));

            var camera = new GameObject("Eye").AddComponent<Camera>();
            (camera.nearClipPlane, camera.farClipPlane, camera.fieldOfView) = (0.05f, 7000f, 72f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            camera.targetTexture = target;
            stage.Begin(line, camera.transform);
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var (cars, pilots) = (stage.Cars, stage.Pilots);
            void Step(float seconds) => stage.Step(seconds);
            void Grid(int condition, params (float round, float beside, float speed, float bold, bool shows)[] places) => stage.Grid(condition, places);
            void Draw(float time, string path, Vector3 look, bool outside = false)
            {
                stage.Show(time, Matrix4x4.identity, outside);
                stage.Behind.Render();
                if (outside)
                    camera.transform.SetPositionAndRotation(look, Quaternion.LookRotation(new Vector3(0f, 0.45f, -1.9f) - look));
                else
                    camera.transform.SetPositionAndRotation(CircuitStage.Seat + stage.Head.Off, Quaternion.Euler(look) * Quaternion.Euler(0f, 0f, stage.Head.Tip * Mathf.Rad2Deg));
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes(path, image.EncodeToJPG(92));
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
                var (condition, outside, seconds) = clip switch { "drift" => (0, true, 8f), "crash" => (0, true, 8f), "gravel" or "grass" => (0, true, 5f), "night" => (1, false, 8f), "rain" => (2, false, 8f), _ => (0, false, 8f) };
                switch (clip)
                {
                    case "start": Grid(0, (6f, -2.6f, 0f, 1f, false), (14f, 2.6f, 0f, 1f, false), (22f, -2.6f, 0f, 1f, false), (-2f, 2.6f, 0f, 1f, false)); break;
                    case "hills": Grid(0, (2150f, 0f, 0.95f, 1f, false), (2166f, 0.9f, 0.95f, 1f, false), (2195f, -0.8f, 0.95f, 1f, false), (2132f, 0.7f, 0.95f, 1f, false)); break;
                    case "drift": Grid(0, (1540f, 0f, 0.6f, 1f, true), (1556f, 0.6f, 0.6f, 1f, true), (1585f, 0f, 0.6f, 1f, true), (1520f, 0.5f, 0.6f, 1f, true)); break;
                    // The one behind leaves its braking too late.
                    case "crash": Grid(0, (470f, 0.6f, 0.9f, 1f, false), (486f, -1.4f, 0.9f, 0.96f, false), (520f, 0.5f, 0.9f, 1f, false), (454f, 0.4f, 0.98f, 1.35f, false)); break;
                    // Off the road at speed, on the outside of the corner with most gravel, or where there is only grass.
                    case "gravel":
                    case "grass":
                        float spot = 0f, side = 1f;
                        for (var at = 0f; at < line.Length; at += 10f)
                            foreach (var s in new[] { -1, 1 })
                                if (clip == "gravel" ? line.Wall(at, s) > line.Wall(spot, (int)side) : at > 400f && at < 560f)
                                    (spot, side) = (at, s);
                        var off = side * (clip == "gravel" ? 21f : 9.5f) - line.Line(spot - 40f);
                        Grid(0, (spot - 40f, off, 1.3f, 1f, false), (spot + 90f, 0f, 0.9f, 1f, false), (spot + 120f, 0.5f, 0.9f, 1f, false), (spot - 75f, 0f, 0.9f, 1f, false));
                        break;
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
                    deepest = Mathf.Max(deepest, stage.Head.Off.magnitude);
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
            watch.Restart();
            for (var i = 0; i < 600; i++)
                Step(1f / 60f);
            Debug.Log($"[Circuit] four cars think, drive and raise dust in {watch.Elapsed.TotalMilliseconds / 600:F2} ms a frame here");
            Debug.Log($"[Circuit] {stage.Marks.Laid} pieces of rubber laid");
        }
    }
}
