using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BombayBlues.Input;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Random = System.Random;
using static ProjectBootstrap.NatureKit;

namespace ProjectBootstrap
{
    // Pictures of Abyss to judge its look by, all from the pilot's seat. Nothing here plays yet.
    //   Unity -batchmode -projectPath unity -executeMethod ProjectBootstrap.AbyssFilm.Run -film <folder> [-show reef,wreck,long]
    internal static class AbyssFilm
    {
        static Camera s_Camera;
        static RenderTexture s_Target;
        static Texture2D s_Image;
        static Material s_Solid, s_Rust, s_Living, s_Cabin;
        static GameObject s_Place, s_Craft;

        public static void Run()
        {
            var all = Environment.GetCommandLineArgs();
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                var folder = all[Array.IndexOf(all, "-film") + 1];
                Directory.CreateDirectory(folder);
                var show = Array.IndexOf(all, "-show");
                Film(folder, show < 0 ? new[] { "reef", "wreck", "long" } : all[show + 1].Split(','));
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Abyss] {exception}");
                EditorApplication.Exit(1);
            }
        }

        static Material Of(string shader, params (string name, float value)[] set)
        {
            var material = new Material(Shader.Find(shader));
            foreach (var (name, value) in set)
                material.SetFloat(name, value);
            return material;
        }

        static GameObject Put(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        static void Film(string folder, string[] shows)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Shader.SetGlobalTexture("_AbyssDetail", Detail());
            Shader.SetGlobalFloat("_BBEnvDim", 0f);
            s_Solid = Of("BombayBlues/Abyss", ("_Grain", 0.33f));
            s_Rust = Of("BombayBlues/Abyss", ("_Rust", 0.85f), ("_Grain", 0.35f), ("_Cull", 0f));
            s_Living = Of("BombayBlues/Abyss", ("_Grain", 0.9f), ("_Cull", 0f));
            s_Cabin = Of("BombayBlues/Abyss Cabin");
            s_Camera = new GameObject("Eye").AddComponent<Camera>();
            (s_Camera.nearClipPlane, s_Camera.farClipPlane, s_Camera.fieldOfView) = (0.05f, 400f, 78f);
            (s_Camera.clearFlags, s_Camera.backgroundColor) = (CameraClearFlags.SolidColor, Color.black);
            s_Camera.targetTexture = s_Target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            s_Image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            foreach (var show in shows)
            {
                if (s_Place != null)
                    UnityEngine.Object.DestroyImmediate(s_Place);
                s_Place = new GameObject(show);
                switch (show)
                {
                    case "reef": Reef(); break;
                    case "wreck": Wreck(); break;
                    default: Long(); break;
                }
                var triangles = s_Place.GetComponentsInChildren<MeshFilter>().Concat(s_Craft.GetComponentsInChildren<MeshFilter>()).Sum(f => f.sharedMesh == null ? 0L : (long)f.sharedMesh.GetIndexCount(0) / 3);
                Debug.Log($"[Abyss] {show}: {triangles:N0} triangles, {s_Camera.transform.position.y:F0} m");
                Shoot(Path.Combine(folder, show));
                s_Camera.transform.rotation *= Quaternion.Euler(0f, 38f, 0f);
                Shoot(Path.Combine(folder, show + "-right"));
            }
        }

        static void Shoot(string path)
        {
            s_Camera.Render();
            RenderTexture.active = s_Target;
            s_Image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(path + ".jpg", s_Image.EncodeToJPG(92));
        }

        // You in Jugnu, here, facing this way.
        static void Sit(Vector3 at, Quaternion facing, float lamp, float cone, Vector4 water, float time, float air, float cabinLamp, float dash, bool seen, (Vector3 at, float strength, Color color) glow)
        {
            if (s_Craft != null)
                UnityEngine.Object.DestroyImmediate(s_Craft);
            s_Craft = new GameObject("Jugnu");
            s_Craft.transform.SetPositionAndRotation(at, facing);
            var shaper = new Shaper();
            AbyssKit.Cabin(shaper, air, Mathf.Clamp01(-at.y / 1200f), seen);
            Put("Cabin", s_Craft.transform, shaper.Mesh(), s_Cabin);
            Glove();
            var font = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>("Assets/BombayBlues/Art/Fonts/InstrumentSans-SemiBold.ttf"));
            void Say(string text, float yaw, float reach, float y, float size, Color color)
            {
                var label = new GameObject(text).AddComponent<TextMeshPro>();
                label.transform.SetParent(s_Craft.transform, false);
                var place = Polar(yaw, reach) + Vector3.up * y;
                label.transform.localPosition = place * 0.985f;
                label.transform.localRotation = Quaternion.LookRotation(place);
                label.font = font;
                (label.text, label.fontSize, label.color, label.alignment) = (text, size, color, TextAlignmentOptions.Center);
                label.rectTransform.sizeDelta = new Vector2(0.3f, 0.1f);
            }
            var ink = new Color(0.55f, 1f, 0.9f) * Mathf.Lerp(0.55f, 1f, dash);
            ink.a = 1f;
            var warn = new Color(1f, 0.55f, 0.25f);
            Say($"{Mathf.RoundToInt(air * 20f)}<size=55%> min</size>", -25f, 0.585f, -0.425f, 0.30f, air < 0.3f ? warn : ink);
            Say("AIR", -25f, 0.585f, -0.462f, 0.13f, ink);
            Say($"{Mathf.RoundToInt(-at.y)}<size=55%> m</size>", 25f, 0.585f, -0.425f, 0.30f, ink);
            Say("DEPTH", 25f, 0.585f, -0.462f, 0.13f, ink);
            Say("JUGNU", 0f, 0.70f, -0.350f, 0.16f, new Color(0.75f, 0.55f, 0.28f));

            s_Camera.transform.SetPositionAndRotation(at, facing * Quaternion.Euler(10f, 0f, 0f));
            var from = facing * new Vector3(0f, -0.85f, 1.6f) + at;
            Shader.SetGlobalVector("_AbyssLampAt", new Vector4(from.x, from.y, from.z, lamp));
            var to = facing * new Vector3(0f, 0.02f, 1f).normalized;
            Shader.SetGlobalVector("_AbyssLampTo", new Vector4(to.x, to.y, to.z, Mathf.Cos(cone * Mathf.Deg2Rad)));
            Shader.SetGlobalVector("_AbyssWater", water);
            Shader.SetGlobalVector("_AbyssGlow", new Vector4(glow.at.x, glow.at.y, glow.at.z, glow.strength));
            Shader.SetGlobalColor("_AbyssGlowColor", glow.color);
            Shader.SetGlobalFloat("_AbyssTime", time);
            Shader.SetGlobalMatrix("_AbyssCabin", s_Craft.transform.worldToLocalMatrix);
            Shader.SetGlobalVector("_AbyssLevels", new Vector4(cabinLamp, dash, 0f, 0f));
            var sea = new Shaper();
            Ball(sea, 32, 16, d => (d * 300f, Color.white, default));
            Put("Sea", s_Place.transform, sea.Mesh(), Of("BombayBlues/Abyss Sea")).transform.position = at;
        }

        // A gloved hand closed on the stick.
        static void Glove()
        {
            var root = new GameObject("Glove");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BombayBlues/Art/Hands/RightHand.fbx"), root.transform);
            var ghost = root.AddComponent<BBGhostHand>();
            ghost.Place(new Vector3(0.352f, -0.325f, 0.372f), Quaternion.LookRotation(new Vector3(-0.10f, 0.35f, 1f), new Vector3(0.95f, 0.35f, 0f)));
            ghost.Pose(BBGhostHand.Shape.Fist);
            var skin = instance.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            mesh.colors = mesh.vertices.Select(_ => new Color(0.10f, 0.085f, 0.07f, 0.22f)).ToArray();
            mesh.uv = mesh.uv2 = new Vector2[mesh.vertexCount];
            var glove = Put("Glove", null, mesh, s_Cabin);
            glove.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            glove.transform.localScale = skin.transform.lossyScale;
            glove.transform.SetParent(s_Craft.transform, false);
            UnityEngine.Object.DestroyImmediate(root);
        }

        static void Bottom(float deep, Func<float, float, float> height, Func<Vector3, Vector3, Color> color, float reach = 110f)
        {
            var ground = Put("Bottom", s_Place.transform, Ground(150, reach, 0.045f, height, color, (_, _) => Vector2.zero), s_Solid);
            ground.transform.position = new Vector3(0f, deep, 0f);
        }

        static void Reef()
        {
            var random = new Random(7);
            const float deep = -27f;
            static float Height(float x, float z) => (Fbm(x * 0.045f + 4f, z * 0.045f) - 0.5f) * 9f + Mathf.Min(13f, Mathf.Pow(Mathf.Max(0f, Mathf.Abs(x + 2f) - 7f), 1.15f) * 0.42f) + (Fbm(x * 0.4f, z * 0.4f + 9f, 3) - 0.5f) * 0.7f - z * 0.05f;
            Bottom(deep, Height, (p, n) => Color.Lerp(new Color(0.30f, 0.27f, 0.19f), new Color(0.10f, 0.13f, 0.07f), Mathf.Clamp01(Step(0.93f, 0.72f, n.y) + Step(0.52f, 0.62f, Fbm(p.x * 0.12f, p.z * 0.12f)))));
            Vector3 On(float x, float z, float up = 0f) => new(x, deep + Height(x, z) + up, z);
            var rocks = new Shaper();
            var living = new Shaper();
            var kelp = new Shaper();
            for (var i = 0; i < 46; i++)
            {
                var z = i < 16 ? AbyssKit.Next(random, 5f, 15f) : AbyssKit.Next(random, 15f, 50f);
                var x = (random.Next(2) == 0 ? -1f : 1f) * AbyssKit.Next(random, 2.4f, i < 16 ? 10f : 24f);
                var size = AbyssKit.Next(random, 0.7f, 2.6f) * (Mathf.Abs(x) > 8f ? 1.5f : 0.7f);
                Rock(rocks, On(x, z, size * 0.2f), new Vector3(size * 1.3f, size, size * 1.2f), i, new Color(0.15f, 0.15f, 0.12f), 20, 12);
                for (var k = 0; k < 3; k++)
                {
                    var at = On(x, z, size * 0.8f) + new Vector3(AbyssKit.Next(random, -1f, 1f), 0f, AbyssKit.Next(random, -1f, 1f)) * size * 0.7f;
                    if (z is > 13f and < 24f && k == 0)
                        AbyssKit.Fan(living, at, AbyssKit.Next(random, 0.9f, 1.8f), AbyssKit.Next(random, -50f, 50f), random.Next(2) == 0 ? new Color(0.62f, 0.10f, 0.20f) : new Color(0.70f, 0.30f, 0.05f), random);
                    else if (z < 15f && k == 1)
                        AbyssKit.Sponge(living, at, AbyssKit.Next(random, 0.5f, 1.1f), random.Next(2) == 0 ? new Color(0.62f, 0.42f, 0.06f) : new Color(0.36f, 0.16f, 0.46f), random);
                }
            }
            // A garden of fans and sponges on both banks, close enough to colour.
            for (var i = 0; i < 26; i++)
            {
                var z = AbyssKit.Next(random, 6f, 15f);
                var x = (i % 2 == 0 ? 1f : -1f) * AbyssKit.Next(random, 2.2f, 2.5f + z * 0.6f);
                if (i % 5 < 3)
                    AbyssKit.Fan(living, On(x, z, -0.05f), AbyssKit.Next(random, 1.2f, 2.6f), AbyssKit.Next(random, -40f, 40f), (i % 4) switch { 0 => new Color(0.80f, 0.07f, 0.16f), 1 => new Color(0.85f, 0.34f, 0.03f), 2 => new Color(0.55f, 0.12f, 0.50f), _ => new Color(0.85f, 0.60f, 0.08f) }, random);
                else
                    AbyssKit.Sponge(living, On(x, z), AbyssKit.Next(random, 0.7f, 1.4f), i % 2 == 0 ? new Color(0.85f, 0.52f, 0.05f) : new Color(0.52f, 0.20f, 0.62f), random);
            }
            for (var i = 0; i < 24; i++)
            {
                var z = AbyssKit.Next(random, 9f, 48f);
                var x = (i % 3 == 0 ? 1f : -1f) * AbyssKit.Next(random, 5f, 22f);
                AbyssKit.Kelp(kelp, On(x, z), AbyssKit.Next(random, 13f, 24f), random);
            }
            var fish = new Shaper();
            AbyssKit.School(fish, new Vector3(3.5f, -18.6f, 13f), new Vector3(5f, 2.0f, 4f), new Vector3(-1f, 0.1f, -0.25f), 150, 0.50f, new Color(0.10f, 0.16f, 0.22f), new Color(0.95f, 0.90f, 0.72f), random);
            AbyssKit.School(fish, new Vector3(-2.2f, -23.0f, 8.5f), new Vector3(2.4f, 0.9f, 2f), new Vector3(1f, 0f, 0.4f), 26, 0.30f, new Color(0.85f, 0.36f, 0.03f), new Color(0.95f, 0.62f, 0.12f), random);
            Put("Rocks", s_Place.transform, rocks.Mesh(), s_Solid);
            Put("Living", s_Place.transform, living.Mesh(), s_Living);
            Put("Kelp", s_Place.transform, kelp.Mesh(), s_Living);
            Put("Fish", s_Place.transform, fish.Mesh(), s_Living);
            Sit(On(0f, 0f, 4.3f), Quaternion.Euler(0f, 4f, 0f), 0f, 30f, new Vector4(0.062f, 0.030f, 0.026f, 0.02f), 12f, 0.92f, 0.10f, 0.35f, false, (Vector3.zero, 0f, Color.black));
        }

        static void Wreck()
        {
            var random = new Random(11);
            const float deep = -84f;
            static float Height(float x, float z) => (Fbm(x * 0.05f + 7f, z * 0.05f) - 0.5f) * 5f + x * 0.10f + (Fbm(x * 0.5f, z * 0.5f, 3) - 0.5f) * 0.4f;
            Bottom(deep, Height, (p, n) => Color.Lerp(new Color(0.22f, 0.20f, 0.16f), new Color(0.12f, 0.11f, 0.09f), Fbm(p.x * 0.2f, p.z * 0.2f)));
            Shaper hull = new(), steel = new(), rocks = new(), small = new();
            AbyssKit.Freighter(hull, steel);
            var ship = new GameObject("Freighter").transform;
            ship.SetParent(s_Place.transform, false);
            // Down by the bow, over on her side, the bow toward you.
            ship.SetPositionAndRotation(new Vector3(5f, deep - 2.0f, 37f), Quaternion.Euler(0f, 286f, 0f) * Quaternion.Euler(2f, 0f, 21f));
            Put("Hull", ship, hull.Mesh(), s_Rust);
            Put("Steel", ship, steel.Mesh(), s_Rust);
            for (var i = 0; i < 26; i++)
            {
                float x = AbyssKit.Next(random, -22f, 12f), z = AbyssKit.Next(random, 6f, 40f), size = AbyssKit.Next(random, 0.3f, 1.3f);
                Rock(rocks, new Vector3(x, deep + Height(x, z), z), new Vector3(size * 1.4f, size * 0.8f, size), i, new Color(0.14f, 0.12f, 0.10f), 16, 10);
            }
            // Plates and drums fallen from her.
            for (var i = 0; i < 16; i++)
            {
                float x = AbyssKit.Next(random, -9f, 7f), z = AbyssKit.Next(random, 7f, 24f);
                var at = new Vector3(x, deep + Height(x, z) + 0.15f, z);
                var turn = Quaternion.Euler(AbyssKit.Next(random, -25f, 25f), AbyssKit.Next(random, 0f, 360f), AbyssKit.Next(random, -25f, 25f));
                if (i % 3 == 0)
                    Tube(small, new[] { at - turn * Vector3.right * 0.45f, at, at + turn * Vector3.right * 0.45f }, _ => 0.29f, _ => new Color(0.30f, 0.12f, 0.05f), 14);
                else
                    Box(small, at, new Vector3(AbyssKit.Next(random, 0.8f, 2.6f), 0.06f, AbyssKit.Next(random, 0.6f, 1.6f)), turn, new Color(0.16f, 0.13f, 0.10f));
            }
            Put("Rocks", s_Place.transform, rocks.Mesh(), s_Solid);
            Put("Fallen", s_Place.transform, small.Mesh(), s_Rust);
            var fish = new Shaper();
            AbyssKit.School(fish, new Vector3(1.5f, deep + 8.5f, 17f), new Vector3(4f, 1.6f, 3f), new Vector3(1f, 0f, -0.3f), 60, 0.34f, new Color(0.16f, 0.17f, 0.18f), new Color(0.55f, 0.55f, 0.52f), random);
            Put("Fish", s_Place.transform, fish.Mesh(), s_Living);
            Sit(new Vector3(-1f, deep + 6.5f, 0f), Quaternion.Euler(0f, 6f, 0f), 13f, 34f, new Vector4(0.040f, 0.024f, 0.021f, 0.0011f), 31f, 0.55f, 0.22f, 0.8f, false, (Vector3.zero, 0f, Color.black));
        }

        static void Long()
        {
            var random = new Random(5);
            const float deep = -912f;
            static float Height(float x, float z)
            {
                var wall = Mathf.Max(0f, Mathf.Abs(x - 6f * Mathf.Sin(z * 0.04f)) - 13f);
                return Mathf.Min(70f, wall * 2.1f) * (0.75f + 0.5f * Ridges(x * 0.03f, z * 0.03f)) + (Fbm(x * 0.12f, z * 0.12f) - 0.5f) * 6f;
            }
            Bottom(deep, Height, (p, n) => new Color(0.13f, 0.125f, 0.12f) * (0.6f + 0.8f * Fbm(p.y * 0.5f, p.x * 0.05f + p.z * 0.05f)) + new Color(0f, 0f, 0f, 1f));
            var rope = AbyssKit.Curve(380, new Vector3(-11f, 0.2f, 12.5f), new Vector3(-6f, 3.2f, 10.5f), new Vector3(0f, 4.3f, 10.5f), new Vector3(6.5f, 3.0f, 13f), new Vector3(11f, -0.6f, 19f), new Vector3(7f, -3.2f, 26f), new Vector3(-4f, -1.6f, 29f), new Vector3(-13f, 4f, 33f), new Vector3(-6f, 10f, 42f), new Vector3(8f, 11f, 50f), new Vector3(18f, 5f, 60f));
            var at = new Vector3(0f, deep + 13f, 0f);
            var body = new Shaper();
            AbyssKit.LongOne(body, rope.Select(p => p + at).ToList(), 1f, random);
            Put("Long One", s_Place.transform, body.Mesh(), s_Living);
            // Small lights drifting: they go out as it comes near.
            var specks = new Shaper();
            for (var i = 0; i < 130; i++)
            {
                var place = at + Toward(AbyssKit.Next(random, -65f, 65f), AbyssKit.Next(random, -22f, 34f)) * AbyssKit.Next(random, 5f, 30f);
                var color = Color.Lerp(new Color(0.2f, 0.75f, 1f), new Color(0.35f, 1f, 0.6f), (float)random.NextDouble());
                var size = AbyssKit.Next(random, 0.010f, 0.022f);
                var first = specks.Points.Count;
                Ball(specks, 5, 4, d => (place + d * size, color, default));
                for (var p = first; p < specks.Points.Count; p++)
                    specks.Uv1[p] = new Vector2(1.1f, 1f);
            }
            Put("Small lights", s_Place.transform, specks.Mesh(), s_Living);
            Sit(at, Quaternion.identity, 0f, 27f, new Vector4(0.050f, 0.028f, 0.024f, 0.012f), 47f, 0.24f, 0.10f, 1f, true, (at + new Vector3(1f, 3f, 14f), 2.2f, new Color(0.30f, 0.62f, 1f)));
        }
    }
}
