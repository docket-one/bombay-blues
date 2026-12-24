using System;
using System.Diagnostics;
using System.IO;
using BombayBlues.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectBootstrap
{
    // An Escape as the seat sees it, on the PC: rebuilds Escapes' scenes from code and renders six
    // directions, plus any moments the scene can pose (IPosedShots), as a left and right eye pair 64 mm
    // apart. Also times the render, for comparing versions on one PC only: it says nothing about a phone.
    //   Unity -batchmode -projectPath unity -executeMethod ProjectBootstrap.EscapeShots.Run
    //     -escape EscapeBeach,EscapeMonsoon -shots <folder>
    internal static class EscapeShots
    {
        const float k_HalfEyes = 0.032f;

        public static void Run()
        {
            var previous = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                foreach (var escape in Argument("-escape").Split(','))
                    Capture(escape, Path.Combine(Argument("-shots"), escape));
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogError($"[EscapeShots] {exception}");
                EditorApplication.Exit(1);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = previous;
            }
        }

        static string Argument(string name)
        {
            var arguments = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(arguments, name);
            if (at < 0 || at + 1 >= arguments.Length)
                throw new ArgumentException($"{name} is missing");
            return arguments[at + 1];
        }

        static void Capture(string escape, string folder)
        {
            DemoSetup setup = null;
            foreach (var type in TypeCache.GetTypesDerivedFrom<DemoSetup>())
            {
                if (type.IsAbstract)
                    continue;
                var candidate = (DemoSetup)Activator.CreateInstance(type);
                if (candidate.Name == escape)
                    setup = candidate;
            }
            if (setup == null)
                throw new ArgumentException($"No experience is called {escape}");
            Directory.CreateDirectory(folder);
            StereoBuilder.EnsureFolder(setup.Folder);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            setup.BuildScene(setup.Folder);
            EditorSceneManager.SaveScene(scene, setup.ScenePath);
            AssetDatabase.SaveAssets();
            foreach (var light in Object.FindObjectsByType<BombayBlues.Experiences.EscapeLight>(FindObjectsSortMode.None))
                light.Apply();
            foreach (var lamps in Object.FindObjectsByType<BBLamps>(FindObjectsSortMode.None))
                lamps.Apply();

            Shader.SetGlobalFloat("_BBEnvDim", 0f);
            var poses = (setup as IPosedShots)?.Poses();
            poses?[0].pose();
            UnityEngine.Debug.Log($"[EscapeShots] Built after {EditorApplication.timeSinceStartup:F0} s: {Cost()}");
            var camera = new GameObject("Shot Camera").AddComponent<Camera>();
            camera.fieldOfView = 80f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 1000f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            camera.targetTexture = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            camera.Render();

            foreach (var (name, yaw, pitch) in new[]
            {
                ("1-ahead", 0f, 0f), ("2-left", -90f, 0f), ("3-right", 90f, 0f),
                ("4-behind", 180f, 0f), ("5-up", 0f, -75f), ("6-down", 0f, 60f), ("7-shore", 0f, 28f),
            })
                Shoot(camera, target, image, Vector3.zero, Quaternion.Euler(pitch, yaw, 0f), Path.Combine(folder, $"{name}.png"));

            if (poses != null)
            {
                camera.fieldOfView = ((IPosedShots)setup).View;
                foreach (var (name, yaw, pitch, pose) in poses)
                {
                    pose();
                    var turn = Quaternion.Euler(pitch, yaw, 0f);
                    Shoot(camera, target, image, turn * (Vector3.left * k_HalfEyes), turn, Path.Combine(folder, $"{name}-L.png"));
                    Shoot(camera, target, image, turn * (Vector3.right * k_HalfEyes), turn, Path.Combine(folder, $"{name}-R.png"));
                }
            }

            camera.fieldOfView = 80f;
            camera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(20f, 0f, 0f));
            const int frames = 120;
            var watch = new Stopwatch();
            for (var i = 0; i < frames + 10; i++)
            {
                if (i == 10)
                    watch.Start();
                camera.Render();
                // Reading a pixel back makes the GPU finish the frame, so its work is in the time.
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                RenderTexture.active = null;
            }
            UnityEngine.Debug.Log($"[EscapeShots] {escape}: {watch.Elapsed.TotalMilliseconds / frames:F3} ms a view on this PC, {folder}");
            Reels(camera, folder, poses);
            Object.DestroyImmediate(camera.gameObject);
            target.Release();
            // What the phone draws round a shared app, for Tools/live_dome_preview.py.
            if (Object.FindFirstObjectByType<BombayBlues.Experiences.DomeShow>() is { } dome)
                File.WriteAllBytes(Path.Combine(folder, "hall.bin"), dome.Packed());
        }

        // What ScreenSnap saves as a Reel: its own view, layers and shape.
        static void Reels(Camera camera, string folder, (string name, float yaw, float pitch, Action pose)[] poses)
        {
            var tall = new RenderTexture(BombayBlues.Shell.ScreenSnap.ShortSide, BombayBlues.Shell.ScreenSnap.LongSide, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(tall.width, tall.height, TextureFormat.RGB24, false);
            camera.targetTexture = tall;
            camera.ResetAspect();
            camera.fieldOfView = BombayBlues.Shell.ScreenSnap.TallVerticalFov;
            camera.cullingMask = BombayBlues.Shell.ScreenSnap.SceneMask;
            if (poses == null || poses.Length == 0)
                Shoot(camera, tall, image, Vector3.zero, Quaternion.identity, Path.Combine(folder, "0-reel-R.png"));
            else
                foreach (var (name, yaw, pitch, pose) in poses)
                {
                    pose();
                    Shoot(camera, tall, image, Vector3.zero, Quaternion.Euler(pitch, yaw, 0f), Path.Combine(folder, $"{name}-reel-R.png"));
                }
            camera.targetTexture = null;
            tall.Release();
        }

        // What the scene asks of a phone, once per eye.
        static string Cost()
        {
            long triangles = 0;
            var parts = "";
            var draws = 0;
            foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                triangles += filter.sharedMesh.GetIndexCount(0) / 3;
                draws++;
                parts += $" {filter.name} {filter.sharedMesh.GetIndexCount(0) / 3};";
            }
            return $"{triangles} triangles, {draws} draw calls:{parts}";
        }

        static void Shoot(Camera camera, RenderTexture target, Texture2D image, Vector3 position, Quaternion rotation, string path)
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
    }

    // A scene that can be put into chosen moments for pictures: name, yaw, pitch, and what sets it.
    internal interface IPosedShots
    {
        (string name, float yaw, float pitch, Action pose)[] Poses();
        // Degrees up and down in the posed pictures.
        float View => 80f;
    }
}
