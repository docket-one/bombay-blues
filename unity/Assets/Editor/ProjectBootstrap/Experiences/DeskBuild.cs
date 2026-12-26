using System;
using System.IO;
using System.Linq;
using BombayBlues.Experiences;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectBootstrap
{
    // One game alone as a Windows program, to try without a phone. Not stereo, no hands, and no measure of a phone's speed.
    //   Unity -batchmode -projectPath unity -buildTarget Win64 -executeMethod ProjectBootstrap.DeskBuild.Run -game gfc|drone|circuit|hunter
    internal static class DeskBuild
    {
        static bool s_Building;

        // Each game: how to build its scene, what to call it, and how wide a flat screen shows it.
        static (string assets, Action<string> make, string name, string folder, float view) Pick(string game) => game switch
        {
            "gfc" => (new FootballSetup().Folder, new FootballSetup().BuildScene, "GFC", "GFC-PC", 58f),
            "drone" => (new DroneRacerSetup().Folder, new DroneRacerSetup().BuildScene, "Drone Racer", "DroneRacer-PC", 80f),
            "circuit" => (CircuitSetup.Folder, CircuitStageSetup.Game, "Night Circuit", "NightCircuit-PC", 72f),
            "hunter" => (new HunterSetup().Folder, new HunterSetup().BuildScene, "Hunter Inbound", "HunterInbound-PC", 80f),
            _ => throw new ArgumentException($"-game must be gfc, drone, circuit or hunter, not {game}"),
        };

        // The game as it is on a PC, in a new scene.
        internal static UnityEngine.SceneManagement.Scene Scene(string game)
        {
            var (assets, make, _, _, view) = Pick(game);
            StereoBuilder.EnsureFolder(assets);
            if (game == "circuit")
                CircuitStageSetup.Circuits();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            make(assets);
            Desk(assets, view);
            return scene;
        }

        public static void Run()
        {
            var arguments = Environment.GetCommandLineArgs();
            var game = arguments[Array.IndexOf(arguments, "-game") + 1];
            var (assets, _, title, folder, _) = Pick(game);
            var (desk, to, pointer) = (assets + "/Desk.unity", $"Builds/{folder}/{title}.exe", assets + "/Desk pointer.mat");
            var name = PlayerSettings.productName;
            var (mode, wide, high) = (PlayerSettings.fullScreenMode, PlayerSettings.defaultScreenWidth, PlayerSettings.defaultScreenHeight);
            var code = 1;
            s_Building = true;
            try
            {
                EditorSceneManager.SaveScene(Scene(game), desk);
                AssetDatabase.SaveAssets();
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                PlayerSettings.productName = title;
                (PlayerSettings.fullScreenMode, PlayerSettings.defaultScreenWidth, PlayerSettings.defaultScreenHeight) = (FullScreenMode.FullScreenWindow, 1920, 1080);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = game == "circuit" ? CircuitStageSetup.Scenes.Prepend(desk).ToArray() : new[] { desk }, locationPathName = to, target = BuildTarget.StandaloneWindows64 });
                Debug.Log($"[Desk] {report.summary.result}: {to}, {report.summary.totalSize / 1e6:F0} MB, {report.summary.totalErrors} errors");
                code = report.summary.result == BuildResult.Succeeded ? 0 : 1;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Desk] {exception}");
            }
            finally
            {
                PlayerSettings.productName = name;
                (PlayerSettings.fullScreenMode, PlayerSettings.defaultScreenWidth, PlayerSettings.defaultScreenHeight) = (mode, wide, high);
                s_Building = false;
                AssetDatabase.DeleteAsset(desk);
                AssetDatabase.DeleteAsset(pointer);
            }
            EditorApplication.Exit(code);
        }

        // Finding hands in a camera's picture takes thousands of shaders, slow to build, and has no camera here.
        sealed class NoHands : UnityEditor.Build.IPreprocessShaders, UnityEditor.Build.IPreprocessComputeShaders
        {
            public int callbackOrder => 0;

            public void OnProcessShader(Shader shader, UnityEditor.Rendering.ShaderSnippetData snippet, System.Collections.Generic.IList<UnityEditor.Rendering.ShaderCompilerData> data)
            {
                if (s_Building && shader.name.StartsWith("Hidden/Sentis"))
                    data.Clear();
            }

            public void OnProcessComputeShader(ComputeShader shader, string kernel, System.Collections.Generic.IList<UnityEditor.Rendering.ShaderCompilerData> data)
            {
                if (s_Building && AssetDatabase.GetAssetPath(shader).StartsWith("Packages/com.unity.ai.inference"))
                    data.Clear();
            }
        }

        // The least of the app the game needs round it: a head, a pointer, a camera.
        static void Desk(string folder, float view)
        {
            var host = new GameObject("Desk");
            var core = host.AddComponent<CoreServices>();
            var head = new GameObject("Head");
            var fusion = head.AddComponent<HeadPoseFusion>();
            fusion.enabled = false;
            var demos = host.AddComponent<DemoManager>();
            demos.enabled = false;
            var gaze = head.AddComponent<GazePointer>();
            var camera = head.AddComponent<Camera>();
            head.tag = "MainCamera";
            head.AddComponent<AudioListener>();
            camera.fieldOfView = view;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 7000f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            host.AddComponent<UnityEngine.EventSystems.EventSystem>();
            var dot = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(dot.GetComponent<Collider>());
            dot.name = "Pointer";
            dot.transform.SetParent(head.transform, false);
            dot.transform.localPosition = new Vector3(0f, 0f, 1f);
            dot.transform.localScale = Vector3.one * 0.012f;
            var white = NatureKit.Material("Desk pointer", "Universal Render Pipeline/Unlit", folder);
            white.renderQueue = 4000;
            dot.GetComponent<MeshRenderer>().sharedMaterial = white;
            dot.GetComponent<MeshRenderer>().sortingOrder = 20;
            var desk = host.AddComponent<GameDesk>();
            FootballSetup.Fill(core, ("m_Fusion", fusion), ("m_Demos", demos), ("m_Gaze", gaze));
            FootballSetup.Fill(desk, ("m_Game", Object.FindAnyObjectByType<Demo>()), ("m_Core", core), ("m_Head", head.transform), ("m_Dot", dot.transform));
        }
    }
}
