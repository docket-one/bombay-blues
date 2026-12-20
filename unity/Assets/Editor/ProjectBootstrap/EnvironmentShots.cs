using System.IO;
using BombayBlues.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectBootstrap
{
    // design.md 3.2a's check, on the PC: builds Home and renders what the seat sees in six directions
    // (ahead, left, right, behind, up, down) to reports/screens/home/, for the build report, without a
    // phone build. Lit as on the phone: the scene's BBLamps handed to the shader, the launcher closed.
    // Invoke with: -executeMethod ProjectBootstrap.EnvironmentShots.Home
    internal static class EnvironmentShots
    {
        static readonly (string name, float yaw, float pitch)[] k_Directions =
        {
            ("1-ahead", 0f, 0f), ("2-left", -90f, 0f), ("3-right", 90f, 0f),
            ("4-behind", 180f, 0f), ("5-up", 0f, -75f), ("6-down", 0f, 60f),
        };

        // Inspect the exact bundled lobby without regenerating scene assets.
        public static void InstalledHome()
        {
            var scene = EditorSceneManager.OpenScene(DemoScenes.LobbyFolder + "/Lobby.unity");
            if (System.Environment.GetEnvironmentVariable("BB_REFRESH_INTERIOR") == "1")
            {
                var root = GameObject.Find("Environment").transform;
                HomeScene.FinishInterior(root, DemoScenes.LobbyFolder);
                EditorSceneManager.SaveScene(scene);
            }
            Render(System.Environment.GetEnvironmentVariable("BB_HOME_REVIEW") ??
                Path.Combine(Application.temporaryCachePath, "BBHome"));
            EditorApplication.Exit(0);
        }

        public static void Home()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            StereoBuilder.EnsureFolder(DemoScenes.LobbyFolder);
            HomeScene.Build(DemoScenes.LobbyFolder);
            Render(Path.Combine(Directory.GetParent(Application.dataPath)!.Parent!.FullName, "reports", "screens", "home"));
            EditorSceneManager.CloseScene(scene, true);
            EditorApplication.Exit(0);
        }

        internal static void Render(string folder)
        {
            // The first captured direction must not contain the blue async shader placeholder.
            var previous = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                Capture(folder);
            }
            finally { ShaderUtil.allowAsyncCompilation = previous; }
        }

        static void Capture(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (var lamps in Object.FindObjectsByType<BBLamps>(FindObjectsSortMode.None))
                lamps.Apply();
            Shader.SetGlobalFloat("_BBEnvDim", 0f);
            var camera = new GameObject("Shot Camera").AddComponent<Camera>();
            camera.fieldOfView = 80f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            camera.targetTexture = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            // Initialise the pipeline and its per-camera resources before reading pixels.
            camera.Render();
            foreach (var (name, yaw, pitch) in k_Directions)
            {
                camera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(pitch, yaw, 0f));
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(folder, $"{name}.png"), image.EncodeToPNG());
            }
            Object.DestroyImmediate(camera.gameObject);
            target.Release();
            Debug.Log($"[World] Six directions from the seat in {folder}");
        }
    }
}
