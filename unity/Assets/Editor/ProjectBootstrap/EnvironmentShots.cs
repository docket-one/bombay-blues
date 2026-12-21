using System.IO;
using BombayBlues.World;
using BombayBlues.Shell;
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

        // Render the actual runtime Home layout over the existing lobby without saving the scene.
        public static void Launcher()
        {
            EditorSceneManager.OpenScene(DemoScenes.LobbyFolder + "/Lobby.unity");
            var rail = System.Array.ConvertAll(new[]{"Library","Store","Your room","Settings"},
                name=>new BBLauncher.Tile {Title=name});
            var previous = ShaderUtil.allowAsyncCompilation;
            var folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Builds","Spatial");
            Directory.CreateDirectory(folder);
            var root = new GameObject("Home preview");
            var camera = new GameObject("Preview Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform, false);
            var target = new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32) {antiAliasing=4};
            var image = new Texture2D(1600,900,TextureFormat.RGB24,false);
            var saved = RenderTexture.active;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                foreach (var lamps in Object.FindObjectsByType<BBLamps>(FindObjectsSortMode.None)) lamps.Apply();
                Shader.SetGlobalFloat("_BBEnvDim",BBEnvironment.k_LauncherDim);
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=Color.black;
                camera.fieldOfView=56;
                camera.nearClipPlane=.05f;
                camera.farClipPlane=100;
                camera.targetTexture=target;
                var panel = BBHomePanel.Build(null,false,rail,_=>{});
                BBPlace.Around(panel,Vector3.zero,0,-6,BBLauncher.k_Distance);
                var companion = root.AddComponent<BBCompanion>();
                companion.Initialize();
                var side = companion.Side(root.transform,camera.transform);
                BBPlace.Around(side,Vector3.zero,36,-6,BBLauncher.k_Distance);
                var dock = root.AddComponent<BBDock>();
                dock.Initialize(camera.transform,new (string,System.Action)[] {
                    ("home",()=>{}),("apps",()=>{}),("recenter",()=>{}),
                    ("brightness",()=>{}),("volume",()=>{}),("profile",()=>{}) });
                dock.PlaceAt(Vector3.zero,0);
                dock.Show(true);
                camera.transform.rotation=Quaternion.Euler(7,10,0);
                foreach (var text in Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None))
                    text.ForceMeshUpdate();
                Canvas.ForceUpdateCanvases();
                camera.Render();
                foreach (var (eye,x) in new[]{("home",0f),("left",-.032f),("right",.032f)})
                {
                    camera.transform.position=Vector3.right*x;
                    camera.Render();
                    RenderTexture.active=target;
                    image.ReadPixels(new Rect(0,0,1600,900),0,0);
                    image.Apply();
                    File.WriteAllBytes(Path.Combine(folder,eye+".png"),image.EncodeToPNG());
                }
                Object.DestroyImmediate(panel.gameObject);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation=previous;
                RenderTexture.active=saved;
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(target);
            }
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
