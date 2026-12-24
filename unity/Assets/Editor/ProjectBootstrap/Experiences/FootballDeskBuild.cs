using System;
using System.IO;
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
    // GFC alone as a Windows program, to try without a phone. Not stereo, no hands, and no measure of a phone's speed.
    //   Unity -batchmode -projectPath unity -buildTarget Win64 -executeMethod ProjectBootstrap.FootballDeskBuild.Run
    internal static class FootballDeskBuild
    {
        static bool s_Building;

        const string k_Scene = "Assets/_Project/Demos/Football/Desk.unity", k_To = "Builds/GFC-PC/GFC.exe";

        public static void Run()
        {
            var name = PlayerSettings.productName;
            var (mode, wide, high) = (PlayerSettings.fullScreenMode, PlayerSettings.defaultScreenWidth, PlayerSettings.defaultScreenHeight);
            var code = 1;
            s_Building = true;
            try
            {
                var setup = new FootballSetup();
                StereoBuilder.EnsureFolder(setup.Folder);
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                setup.BuildScene(setup.Folder);
                Desk();
                EditorSceneManager.SaveScene(scene, k_Scene);
                AssetDatabase.SaveAssets();
                Directory.CreateDirectory(Path.GetDirectoryName(k_To));
                PlayerSettings.productName = "GFC";
                (PlayerSettings.fullScreenMode, PlayerSettings.defaultScreenWidth, PlayerSettings.defaultScreenHeight) = (FullScreenMode.FullScreenWindow, 1920, 1080);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { k_Scene }, locationPathName = k_To, target = BuildTarget.StandaloneWindows64 });
                Debug.Log($"[FootballDesk] {report.summary.result}: {k_To}, {report.summary.totalSize / 1e6:F0} MB, {report.summary.totalErrors} errors");
                code = report.summary.result == BuildResult.Succeeded ? 0 : 1;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[FootballDesk] {exception}");
            }
            finally
            {
                PlayerSettings.productName = name;
                (PlayerSettings.fullScreenMode, PlayerSettings.defaultScreenWidth, PlayerSettings.defaultScreenHeight) = (mode, wide, high);
                s_Building = false;
                AssetDatabase.DeleteAsset(k_Scene);
                AssetDatabase.DeleteAsset("Assets/_Project/Demos/Football/Desk pointer.mat");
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
        static void Desk()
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
            camera.fieldOfView = 58f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 1000f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            host.AddComponent<UnityEngine.EventSystems.EventSystem>();
            var dot = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(dot.GetComponent<Collider>());
            dot.name = "Pointer";
            dot.transform.SetParent(head.transform, false);
            dot.transform.localPosition = new Vector3(0f, 0f, 1f);
            dot.transform.localScale = Vector3.one * 0.012f;
            var white = NatureKit.Material("Desk pointer", "Universal Render Pipeline/Unlit", "Assets/_Project/Demos/Football");
            white.renderQueue = 4000;
            dot.GetComponent<MeshRenderer>().sharedMaterial = white;
            dot.GetComponent<MeshRenderer>().sortingOrder = 20;
            var desk = host.AddComponent<FootballDesk>();
            FootballSetup.Fill(core, ("m_Fusion", fusion), ("m_Demos", demos), ("m_Gaze", gaze));
            FootballSetup.Fill(desk, ("m_Game", Object.FindAnyObjectByType<FootballGame>()), ("m_Core", core), ("m_Head", head.transform), ("m_Dot", dot.transform));
        }
    }
}
