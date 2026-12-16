using System.IO;
using BombayBlues.Input;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectBootstrap
{
    // The hand lessons' check, on the PC: poses the ghost hand (BBGhostHand) in each lesson's key shape,
    // placed and turned as HandLessons does, and renders it from the eyes and from the side to
    // reports/screens/lessons/, so a wrong curl or thumb shows before a phone build. Drawn opaque and lit,
    // so the shape reads. Invoke with: -executeMethod ProjectBootstrap.GhostHandShots.Render
    internal static class GhostHandShots
    {
        public static void Render()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BombayBlues/Art/Hands/RightHand.fbx");
            var root = new GameObject("Ghost Hand");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", new Color(0.95f, 0.85f, 0.75f));
            instance.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial = material;
            var ghost = root.AddComponent<BBGhostHand>();

            var forward = Vector3.forward;
            var right = Vector3.right;
            var place = new Vector3(-0.17f, -0.2f, 0.5f);
            var ready = Quaternion.LookRotation(new Vector3(0f, 0.35f, 1f), new Vector3(-0.45f, 1f, -0.3f));
            var palmToYou = Quaternion.LookRotation(Vector3.up, forward);
            var backToYou = Quaternion.LookRotation(Vector3.up, -forward);
            var shots = new (string name, BBGhostHand.Shape shape, Quaternion rotation)[]
            {
                ("1-relaxed", BBGhostHand.Shape.Relaxed, ready),
                ("2-pinch", BBGhostHand.Shape.Pinched, ready),
                ("3-grip", BBGhostHand.Shape.Grip, ready),
                ("4-fist", BBGhostHand.Shape.Fist, ready),
                ("5-back-to-you", BBGhostHand.Shape.Open, backToYou),
                ("6-palm-to-you", BBGhostHand.Shape.Open, palmToYou),
                ("7-thumbs-up", BBGhostHand.Shape.ThumbUp, Quaternion.LookRotation(forward, right)),
                ("8-swipe", BBGhostHand.Shape.Open, Quaternion.LookRotation(Vector3.up, right)),
            };

            var folder = Path.Combine(Directory.GetParent(Application.dataPath)!.Parent!.FullName, "reports", "screens", "lessons");
            Directory.CreateDirectory(folder);
            var camera = new GameObject("Shot Camera").AddComponent<Camera>();
            camera.fieldOfView = 40f;
            camera.nearClipPlane = 0.02f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.1f, 0.16f);
            var target = new RenderTexture(640, 480, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            camera.targetTexture = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            foreach (var (name, shape, rotation) in shots)
            {
                ghost.Place(place, rotation);
                ghost.Pose(shape);
                // From the eyes, as the user sees it, and from the right side.
                foreach (var (view, from) in new[] { ("eyes", Vector3.zero), ("side", place + new Vector3(0.45f, 0.05f, 0f)) })
                {
                    camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(place - from, Vector3.up));
                    camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                    image.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(folder, $"{name}-{view}.png"), image.EncodeToPNG());
                }
            }
            target.Release();
            Debug.Log($"[Lessons] Ghost hand shapes in {folder}");
            EditorSceneManager.CloseScene(scene, true);
            EditorApplication.Exit(0);
        }
    }
}
