using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using CardboardXR.Demos;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectBootstrap
{
    // The founder's check, on the PC: opens every scene the app can open, renders what the seat sees in
    // six directions with EnvironmentShots' camera into reports/captures/<scene>/, and writes what each
    // scene costs to draw (triangles, draw calls, renderers, materials, editor render time) into
    // reports/captures/report.md. Editor numbers are not device numbers; the report says so first.
    // From the menu, or with the Editor closed:
    //   Unity -batchmode -quit -projectPath . -executeMethod ProjectBootstrap.CaptureReport.Run
    // unity/Tools/capture_report.cmd does that, then the phone part. This file never touches a phone.
    internal static class CaptureReport
    {
        // Beside reports/screens/, under the repository root: Application.dataPath is unity/Assets.
        const string ReportName = "report.md";
        // Renders timed per scene. Short: enough to average, short enough to walk eleven scenes.
        const int k_Frames = 30;
        // What EnvironmentShots' camera renders at, repeated here only to measure at the size it shoots.
        const int k_Width = 1600;
        const int k_Height = 900;

        [MenuItem("Bombay Blues/Capture Report")]
        public static void FromMenu()
        {
            // It opens scenes of its own, so first offer to save the open ones (as DemoScenes does).
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var clean = Capture();
            EditorUtility.RevealInFinder(Root);
            if (!clean)
                EditorUtility.DisplayDialog("Capture Report", "Some scenes failed. See report.md for which.", "OK");
        }

        // Batch mode's entry point: -executeMethod ProjectBootstrap.CaptureReport.Run. Exits with 1 if
        // any scene failed, so the .cmd can say so; the report is written either way.
        public static void Run()
        {
            var clean = Capture();
            EditorApplication.Exit(clean ? 0 : 1);
        }

        static string Root => Path.Combine(Directory.GetParent(Application.dataPath)!.Parent!.FullName, "reports", "captures");

        // Every scene, captured; false if any of them failed. One scene's failure never stops the rest.
        static bool Capture()
        {
            var root = Root;
            Directory.CreateDirectory(root);
            var scenes = Scenes();
            var rows = new List<Row>();
            var clean = true;
            foreach (var (name, path) in scenes)
            {
                if (!File.Exists(path))
                {
                    rows.Add(Row.Uncaptured(name, "scene file missing: run Bombay Blues/Rebuild Scenes, or check the catalog"));
                    clean = false;
                    continue;
                }
                try
                {
                    rows.Add(CaptureScene(name, path, root));
                }
                catch (Exception exception)
                {
                    // Log the whole thing, keep the run going, and put the reason in the report.
                    UnityEngine.Debug.LogError($"[Capture] {name} failed: {exception}");
                    rows.Add(Row.Uncaptured(name, $"{exception.GetType().Name}: {exception.Message}"));
                    clean = false;
                }
            }
            WriteReport(root, rows);
            UnityEngine.Debug.Log($"[Capture] {rows.Count} scenes captured into {root} (see {ReportName})");
            return clean;
        }

        // The same list the catalog and the build get: the catalog's lobby and demos. Falls back to the
        // demo setups the catalog is built from, and only if even those are unreachable, to the scenes
        // this repository has today.
        static List<(string name, string path)> Scenes()
        {
            var scenes = new List<(string name, string path)>();
            var catalog = AssetDatabase.LoadAssetAtPath<DemoCatalog>(DemoScenes.CatalogPath);
            if (catalog != null)
            {
                if (!string.IsNullOrEmpty(catalog.LobbyScenePath))
                    scenes.Add(("Lobby", catalog.LobbyScenePath));
                foreach (var demo in catalog.Demos)
                {
                    if (demo == null || string.IsNullOrEmpty(demo.ScenePath))
                        continue;
                    scenes.Add((Path.GetFileNameWithoutExtension(demo.ScenePath), demo.ScenePath));
                }
                return scenes;
            }

            UnityEngine.Debug.LogWarning($"[Capture] No catalog at {DemoScenes.CatalogPath}; asking the demo setups instead");
            foreach (var type in TypeCache.GetTypesDerivedFrom<DemoSetup>())
            {
                if (type.IsAbstract)
                    continue;
                var setup = (DemoSetup)Activator.CreateInstance(type);
                scenes.Add((setup.Name, setup.ScenePath));
            }
            if (scenes.Count > 0)
                return scenes;

            UnityEngine.Debug.LogWarning("[Capture] No demo setups either; using the scenes this repository has today");
            return new List<(string name, string path)>
            {
                ("Lobby", "Assets/_Project/Demos/Lobby/Lobby.unity"),
                ("Cinema", "Assets/_Project/Demos/Cinema/Cinema.unity"),
                ("SkylinePop", "Assets/_Project/Demos/SkylinePop/SkylinePop.unity"),
                ("LanternRange", "Assets/_Project/Demos/LanternRange/LanternRange.unity"),
                ("EscapeMonsoon", "Assets/_Project/Demos/EscapeMonsoon/EscapeMonsoon.unity"),
                ("EscapeBeach", "Assets/_Project/Demos/EscapeBeach/EscapeBeach.unity"),
                ("EscapeHimalaya", "Assets/_Project/Demos/EscapeHimalaya/EscapeHimalaya.unity"),
                ("HandLessons", "Assets/_Project/Demos/HandLessons/HandLessons.unity"),
            };
        }

        // One scene: its six pictures from EnvironmentShots' camera, then the numbers, taken with the
        // same camera at the same size so they belong to the pictures beside them.
        static Row CaptureScene(string name, string path, string root)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var folder = Path.Combine(root, name);
            Directory.CreateDirectory(folder);
            // A rerun must not leave yesterday's picture of a direction that now fails.
            foreach (var stale in Directory.GetFiles(folder, "*.png"))
                File.Delete(stale);
            EnvironmentShots.Render(folder);
            var (width, height) = Resolution(folder);
            var shots = Directory.GetFiles(folder, "*.png").Length;
            var metrics = Measure();
            EditorSceneManager.CloseScene(scene, true);
            return new Row(name, null, width, height, shots, metrics);
        }

        // What the scene costs, from the objects in it and one short measured run. Draw calls come from
        // the profiler's render counters: the FrameDebugger needs a window and does not run in batch mode.
        static Metrics Measure()
        {
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            var materials = new HashSet<Material>();
            long triangles = 0;
            foreach (var renderer in renderers)
            {
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material != null)
                        materials.Add(material);
                }
                Mesh mesh = null;
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    mesh = skinned.sharedMesh;
                }
                else
                {
                    var filter = renderer.GetComponent<MeshFilter>();
                    if (filter != null)
                        mesh = filter.sharedMesh;
                }
                if (mesh == null)
                    continue;
                // Each submesh's indices, per renderer: a mesh shared by two renderers is drawn twice.
                for (var i = 0; i < mesh.subMeshCount; i++)
                    triangles += mesh.GetIndexCount(i) / 3;
            }

            var camera = new GameObject("Measure Camera").AddComponent<Camera>();
            camera.fieldOfView = 80f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            var target = new RenderTexture(k_Width, k_Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            camera.targetTexture = target;
            var drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            var setPassCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            try
            {
                for (var i = 0; i < 3; i++)
                    camera.Render();  // warm up: shader variants, texture upload
                var watch = Stopwatch.StartNew();
                for (var i = 0; i < k_Frames; i++)
                    camera.Render();
                watch.Stop();
                return new Metrics
                {
                    Triangles = triangles,
                    DrawCalls = drawCalls.Valid ? (int)drawCalls.LastValue : -1,
                    SetPassCalls = setPassCalls.Valid ? (int)setPassCalls.LastValue : -1,
                    Renderers = renderers.Length,
                    Materials = materials.Count,
                    Milliseconds = watch.Elapsed.TotalMilliseconds / k_Frames,
                };
            }
            finally
            {
                drawCalls.Dispose();
                setPassCalls.Dispose();
                Object.DestroyImmediate(camera.gameObject);
                target.Release();
            }
        }

        // The size the pictures actually came out at, read from the first PNG's header (IHDR): the
        // report then stays true if EnvironmentShots renders at another size.
        static (int width, int height) Resolution(string folder)
        {
            var pictures = Directory.GetFiles(folder, "*.png");
            if (pictures.Length == 0)
                return (0, 0);
            Array.Sort(pictures, StringComparer.Ordinal);
            var header = new byte[24];
            using var stream = File.OpenRead(pictures[0]);
            if (stream.Read(header, 0, header.Length) < header.Length)
                return (0, 0);
            if (header[1] != (byte)'P' || header[2] != (byte)'N' || header[3] != (byte)'G')
                return (0, 0);
            int BigEndian(int at) => (header[at] << 24) | (header[at + 1] << 16) | (header[at + 2] << 8) | header[at + 3];
            return (BigEndian(16), BigEndian(20));
        }

        // One line of the report.
        sealed class Row
        {
            public Row(string name, string problem, int width, int height, int shots, Metrics metrics)
            {
                Name = name;
                Problem = problem;
                Width = width;
                Height = height;
                Shots = shots;
                Metrics = metrics;
            }

            public string Name { get; }
            public string Problem { get; }
            public int Width { get; }
            public int Height { get; }
            public int Shots { get; }
            public Metrics Metrics { get; }

            // Not captured, and why: the reason goes in the report's last column.
            public static Row Uncaptured(string name, string reason) =>
                new(name, reason, 0, 0, 0, default);
        }

        // What Measure found. DrawCalls and SetPassCalls are -1 when the profiler counter was missing.
        struct Metrics
        {
            public long Triangles;
            public int DrawCalls;
            public int SetPassCalls;
            public int Renderers;
            public int Materials;
            public double Milliseconds;
        }

        // report.md: how each number was taken, what it does not mean, then one row per scene.
        static void WriteReport(string root, List<Row> rows)
        {
            var text = new StringBuilder();
            text.AppendLine("# Scene captures");
            text.AppendLine();
            text.AppendLine("What every scene the app can open looks like from the seat, and what the editor spends");
            text.AppendLine("drawing it. Pictures and numbers, so a claim about how the app looks can be checked.");
            text.AppendLine();
            text.AppendLine($"Written by `unity/Assets/Editor/ProjectBootstrap/CaptureReport.cs` (`Bombay Blues/Capture Report`, or");
            text.AppendLine($"`unity/Tools/capture_report.cmd`) at {DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} local time, with Unity");
            text.AppendLine($"{Application.unityVersion} on {SystemInfo.operatingSystem}, {SystemInfo.graphicsDeviceName}.");
            text.AppendLine();
            text.AppendLine("Pictures: `reports/captures/<scene>/1-ahead.png` to `6-down.png`, six directions from the seat, by");
            text.AppendLine("`EnvironmentShots.Render`: the same camera as `reports/screens/home/`, 80 degree field of view, black");
            text.AppendLine("background, the scene's BBLamps applied as the phone applies them, `_BBEnvDim` 0.");
            text.AppendLine();
            text.AppendLine("## How each number was obtained");
            text.AppendLine();
            text.AppendLine("| number | how |");
            text.AppendLine("| --- | --- |");
            text.AppendLine("| resolution | read from the first picture's PNG header, so it is the size actually written |");
            text.AppendLine("| triangles | summed over every MeshFilter and SkinnedMeshRenderer in the open scene: each submesh's index count / 3, once per renderer. The whole scene, not only what one camera sees |");
            text.AppendLine("| draw calls | `ProfilerRecorder` on the Render category's \"Draw Calls Count\", last value after 30 renders of the capture camera at the capture size. -1 means the counter was not available on this machine |");
            text.AppendLine("| set-pass | the same recorder, \"SetPass Calls Count\" |");
            text.AppendLine("| renderers | `Object.FindObjectsByType<Renderer>` over the open scene's active objects |");
            text.AppendLine("| materials | distinct `sharedMaterial`s across those renderers |");
            text.AppendLine("| editor ms/frame | wall clock around 30 `Camera.Render()` calls at the capture size after 3 warm-up renders, divided by 30 |");
            text.AppendLine();
            text.AppendLine("## What these numbers do not mean");
            text.AppendLine();
            text.AppendLine("- **Editor frame time is not device frame time.** A desktop GPU in the editor: no phone, no thermal");
            text.AppendLine("  limit, no 60 Hz vsync, no stereo pair, no camera passthrough. Use it to compare scenes with each");
            text.AppendLine("  other and to catch a scene that got much heavier. It says nothing about frames per second on the");
            text.AppendLine("  reference phone; only the `[FramePace]` lines from a phone build (`device/framepace.txt`) do.");
            text.AppendLine("- Triangles and draw calls are the editor's view of the scene, not a GPU capture: nothing is culled");
            text.AppendLine("  for a head pose, and URP's batching, SRP Batcher state and the stereo pair differ on device.");
            text.AppendLine("- `Camera.Render()` returns when the CPU has submitted the frame, so part of the GPU work may not be");
            text.AppendLine("  in the measured time. Treat the milliseconds as a lower bound on this desktop.");
            text.AppendLine("- The editor renders one eye at one size; the phone renders two eyes at its own render scale.");
            text.AppendLine("- A row covers the scene's own objects. Core (the rig, hands, AR and the gaze panel) is not in the");
            text.AppendLine("  catalog, so it has no row: StereoBuilder generates it, and the lobby and demos load on top of it.");
            text.AppendLine("- The pictures are the editor's, not the phone's: no passthrough, no head pose, no lens distortion.");
            text.AppendLine();
            text.AppendLine("## Scenes");
            text.AppendLine();
            text.AppendLine("| scene | resolution | triangles | draw calls | set-pass | renderers | materials | editor ms/frame | pictures | result |");
            text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
            var captured = 0;
            foreach (var row in rows)
            {
                var ok = row.Problem == null;
                if (ok)
                    captured++;
                string Value(string value) => ok ? value : "-";
                var metrics = row.Metrics;
                var result = row.Problem ?? (row.Shots == 6 ? "captured" : $"captured, but only {row.Shots} of 6 pictures");
                var size = row.Width > 0 ? $"{row.Width}x{row.Height}" : "-";
                text.AppendLine($"| {row.Name} | {Value(size)} | " +
                                $"{Value(metrics.Triangles.ToString("N0", CultureInfo.InvariantCulture))} | " +
                                $"{Value(metrics.DrawCalls.ToString(CultureInfo.InvariantCulture))} | " +
                                $"{Value(metrics.SetPassCalls.ToString(CultureInfo.InvariantCulture))} | " +
                                $"{Value(metrics.Renderers.ToString(CultureInfo.InvariantCulture))} | " +
                                $"{Value(metrics.Materials.ToString(CultureInfo.InvariantCulture))} | " +
                                $"{Value(metrics.Milliseconds.ToString("F2", CultureInfo.InvariantCulture))} | " +
                                $"{Value(row.Shots + "/6")} | {result} |");
            }
            text.AppendLine();
            text.AppendLine($"{captured} of {rows.Count} scenes captured. A row that is not \"captured\" says why in its last");
            text.AppendLine("column; the editor log (`editor.log`, beside this file, when the .cmd ran it) has the stack.");
            text.AppendLine();
            text.AppendLine("The phone part, when `capture_report.cmd` found a device, is in `device/`: `logcat.txt`, the");
            text.AppendLine("`[FramePace]` lines on their own in `framepace.txt`, and `screen.png` from adb.");
            File.WriteAllText(Path.Combine(root, ReportName), text.ToString());
        }
    }
}
