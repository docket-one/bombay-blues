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
        static Material s_Solid, s_Rust, s_Hull, s_Living, s_Cabin, s_Glass, s_Kelp, s_Fan, s_Turf, s_Staghorn, s_Depth;
        static RenderTexture s_Shadow;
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
            s_Solid = Of("BombayBlues/Abyss", ("_Grain", 0.33f), ("_Life", 1f));
            s_Rust = Of("BombayBlues/Abyss", ("_Rust", 0.85f), ("_Grain", 0.35f), ("_Cull", 0f));
            s_Hull = Of("BombayBlues/Abyss", ("_Rust", 0.85f), ("_Grain", 0.35f), ("_Plates", 1f), ("_Cull", 0f));
            s_Glass = Of("BombayBlues/Abyss Glass");
            s_Depth = Of("Hidden/BombayBlues/Abyss Lamp Depth");
            Material Cards(Texture2D shape, float through)
            {
                var material = Of("BombayBlues/Abyss Cards", ("_Through", through));
                material.SetTexture("_Shape", shape);
                return material;
            }
            (s_Kelp, s_Fan, s_Turf, s_Staghorn) = (Cards(AbyssGrowth.Fronds(), 1.15f), Cards(AbyssGrowth.FanNet(), 0.7f), Cards(AbyssGrowth.Turf(), 0.6f), Cards(AbyssGrowth.Staghorn(), 0.12f));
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

        // The scene as the lamp sees it, for its shadows.
        static void Shadows(float cone)
        {
            s_Shadow ??= new RenderTexture(1024, 1024, 24, RenderTextureFormat.RFloat) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            Vector4 at = Shader.GetGlobalVector("_AbyssLampAt"), to = Shader.GetGlobalVector("_AbyssLampTo");
            var view = Matrix4x4.TRS(at, Quaternion.LookRotation(to), new Vector3(1f, 1f, -1f)).inverse;
            var lens = Matrix4x4.Perspective(cone * 2f + 4f, 1f, 0.3f, 90f);
            var draw = new UnityEngine.Rendering.CommandBuffer();
            draw.SetRenderTarget(s_Shadow);
            draw.ClearRenderTarget(true, true, new Color(1000f, 0f, 0f, 0f));
            draw.SetViewProjectionMatrices(view, lens);
            foreach (var renderer in s_Place.GetComponentsInChildren<MeshRenderer>())
                if (renderer.sharedMaterial.shader.name == "BombayBlues/Abyss" && renderer.name != "Snow")
                    draw.DrawRenderer(renderer, s_Depth);
            Graphics.ExecuteCommandBuffer(draw);
            Shader.SetGlobalTexture("_AbyssLampDepth", s_Shadow);
            Shader.SetGlobalMatrix("_AbyssLampFrom", lens * view);
            Shader.SetGlobalFloat("_AbyssShadow", 1f);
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
            Say("AIR", -25f, 0.575f, -0.449f, 0.13f, ink);
            Say($"{Mathf.RoundToInt(-at.y)}<size=55%> m</size>", 25f, 0.585f, -0.425f, 0.30f, ink);
            Say("DEPTH", 25f, 0.575f, -0.449f, 0.13f, ink);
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
            var snow = new Shaper();
            AbyssGrowth.Snow(snow, at, facing, 420, 1.6f, 16f, new Color(0.75f, 0.82f, 0.85f, 1f), new Random(2));
            Put("Snow", s_Place.transform, snow.Mesh(), s_Living);
            Shader.SetGlobalFloat("_AbyssShadow", 0f);
            if (lamp > 0f)
                Shadows(cone);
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
            var way = new Vector3(-0.10f, 0.35f, 1f).normalized;
            var (points, normals) = (mesh.vertices, mesh.normals);
            var colors = new Color[points.Length];
            for (var i = 0; i < points.Length; i++)
            {
                var along = Vector3.Dot(skin.transform.TransformPoint(points[i]) - new Vector3(0.352f, -0.325f, 0.372f), way);
                colors[i] = along > -0.052f ? new Color(0.035f, 0.040f, 0.046f, 0.20f) : along > -0.064f ? new Color(0.02f, 0.02f, 0.02f, 0.3f) : along > -0.078f ? new Color(0.55f, 0.52f, 0.44f, 0.2f) : new Color(0.62f, 0.17f, 0.02f, 0.2f);
                points[i] += skin.transform.InverseTransformVector(skin.transform.TransformDirection(normals[i]).normalized * (0.002f + 0.009f * Step(-0.050f, -0.066f, along)));
            }
            mesh.vertices = points;
            mesh.colors = colors;
            mesh.uv = mesh.uv2 = new Vector2[mesh.vertexCount];
            var glove = Put("Glove", null, mesh, s_Cabin);
            glove.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            glove.transform.localScale = skin.transform.lossyScale;
            glove.transform.SetParent(s_Craft.transform, false);
            UnityEngine.Object.DestroyImmediate(root);
        }

        static void Bottom(float deep, Func<float, float, float> height, Func<Vector3, Vector3, Color> color, Func<float, float, float> life = null, float reach = 110f)
        {
            var ground = Put("Bottom", s_Place.transform, Ground(130, reach, 0.045f, height, color, (x, z) => new Vector2(0f, -(life?.Invoke(x, z) ?? 0f))), s_Solid);
            ground.transform.position = new Vector3(0f, deep, 0f);
        }

        static readonly Color[] s_Fans = { new(0.75f, 0.06f, 0.13f, 1f), new(0.62f, 0.12f, 0.48f, 1f), new(0.85f, 0.36f, 0.04f, 1f), new(0.72f, 0.50f, 0.08f, 1f) };
        static readonly Color[] s_Corals = { new(0.66f, 0.33f, 0.07f, 1f), new(0.70f, 0.19f, 0.20f, 1f), new(0.30f, 0.34f, 0.07f, 1f), new(0.50f, 0.17f, 0.42f, 1f), new(0.84f, 0.52f, 0.14f, 1f) };

        // What stands on a place: fans to the current, corals, sponges, weed.
        static void Garden(Shaper living, Shaper fans, Shaper turf, Shaper horns, Vector3 at, float size, Random random)
        {
            var coral = s_Corals[random.Next(s_Corals.Length)];
            switch (random.Next(9))
            {
                case 0: case 1: AbyssGrowth.Stand(fans, at + Vector3.down * 0.08f, size * 1.25f, size * 1.2f, AbyssKit.Next(random, -48f, 48f), AbyssKit.Next(random, -0.2f, 0.1f), s_Fans[random.Next(s_Fans.Length)], 0.05f); break;
                case 2: case 3: AbyssGrowth.Tuft(horns, at + Vector3.down * 0.05f, size * 0.95f, size * 0.62f, coral, 3, 0f, random); break;
                case 4: AbyssGrowth.Dome(living, at, size * 0.42f, coral, random.Next(99)); break;
                case 5: AbyssGrowth.Table(living, at, size * 0.85f, coral, random); break;
                case 6: AbyssKit.Sponge(living, at, size * 0.55f, random.Next(2) == 0 ? new Color(0.72f, 0.42f, 0.05f) : new Color(0.44f, 0.17f, 0.50f), random); break;
                default: AbyssGrowth.Tuft(turf, at, size * 0.8f, size * 0.55f, new Color(0.22f, 0.21f, 0.05f), 3, 0.06f, random); break;
            }
        }

        static void Reef()
        {
            var random = new Random(7);
            const float deep = -27f;
            static float Bank(float x, float z) => Mathf.Abs(x + 1.5f + 2.2f * Mathf.Sin(z * 0.11f));
            static float Height(float x, float z) => (Fbm(x * 0.045f + 4f, z * 0.045f) - 0.5f) * 7f + Mathf.Min(13f, Mathf.Pow(Mathf.Max(0f, Bank(x, z) - 4.5f), 1.12f) * 0.46f) + (Ridges(x * 0.11f, z * 0.11f, 4) - 0.4f) * 2.4f * Step(3f, 7f, Bank(x, z)) + (Fbm(x * 0.4f, z * 0.4f + 9f, 3) - 0.5f) * 0.5f - z * 0.05f;
            static float Life(float x, float z) => Step(2.4f, 5.2f, Bank(x, z) + (Fbm(x * 0.35f, z * 0.35f) - 0.5f) * 5f);
            Bottom(deep, Height, (p, n) => Color.Lerp(new Color(0.44f, 0.39f, 0.27f), new Color(0.17f, 0.155f, 0.11f), Life(p.x, p.z)), Life);
            Vector3 On(float x, float z, float up = 0f) => new(x, deep + Height(x, z) + up, z);
            Shaper rocks = new(), living = new(), fans = new(), turf = new(), horns = new(), kelp = new(), fish = new();
            for (var i = 0; i < 50; i++)
            {
                var close = i < 28;
                var z = close ? AbyssKit.Next(random, 6f, 17f) : AbyssKit.Next(random, 17f, 46f);
                var side = i % 2 == 0 ? -1f : 1f;
                var x = side * AbyssKit.Next(random, 3.2f, close ? 4f + z * 0.55f : 20f) - 1.5f;
                var size = AbyssKit.Next(random, 0.8f, 1.7f) * (close ? 0.85f : 1.5f);
                AbyssGrowth.Boulder(rocks, On(x, z, size * 0.25f), new Vector3(size * 1.35f, size, size * 1.15f), i, 1f, close ? 22 : 15, close ? 13 : 9);
                for (var k = 0; k < (close ? 6 : 3); k++)
                {
                    var way = Polar(AbyssKit.Next(random, 0f, 360f), size * AbyssKit.Next(random, 0.1f, 0.85f));
                    Garden(living, fans, turf, horns, On(x, z, size * (1.02f - 0.35f * way.magnitude / size)) + way, AbyssKit.Next(random, 0.7f, 1.5f) * (close ? 1f : 1.4f), random);
                }
            }
            for (var i = 0; i < 95; i++)
            {
                var z = AbyssKit.Next(random, 5f, 22f);
                var x = (i % 2 == 0 ? 1f : -1f) * AbyssKit.Next(random, 2.8f, 4f + z * 0.6f) - 1.5f;
                Garden(living, fans, turf, horns, On(x, z), AbyssKit.Next(random, 0.8f, 1.9f), random);
            }
            for (var i = 0; i < 1600; i++)
            {
                var z = AbyssKit.Next(random, 5f, 40f);
                var x = AbyssKit.Next(random, -1f, 1f) * (10f + z * 0.7f);
                if (Life(x, z) < 0.35f)
                    continue;
                var size = AbyssKit.Next(random, 0.45f, 1.05f) * (1f + z * 0.02f);
                AbyssGrowth.Tuft(i % 3 == 0 ? horns : turf, On(x, z, -0.05f), size, size * 0.6f, i % 3 == 0 ? s_Corals[i % 5] * 0.9f : Color.Lerp(new Color(0.17f, 0.14f, 0.035f), new Color(0.40f, 0.15f, 0.07f), (float)random.NextDouble()), 2, 0.05f, random);
            }
            // The forest: stands of it on both banks, the way between them open.
            foreach (var (cx, cz, many) in new[] { (-8.5f, 13f, 6), (-12f, 21f, 8), (-6.5f, 27f, 6), (10.5f, 17f, 6), (13f, 26f, 8), (6.5f, 33f, 6), (-10f, 38f, 7), (3f, 44f, 6), (17f, 38f, 7) })
                for (var i = 0; i < many; i++)
                {
                    float x = cx + AbyssKit.Next(random, -2.8f, 2.8f), z = cz + AbyssKit.Next(random, -2.8f, 2.8f);
                    var foot = On(x, z, -0.2f);
                    AbyssGrowth.KelpColumn(kelp, foot, (-1.0f - foot.y) * AbyssKit.Next(random, 0.90f, 1f), AbyssKit.Next(random, 1.6f, 3.0f), random);
                }
            var eye = On(0f, 0f, 4.3f);
            AbyssKit.School(fish, eye + new Vector3(4.2f, 2.9f, 13.5f), new Vector3(5.2f, 1.7f, 3.2f), new Vector3(-1f, 0.06f, -0.2f), 120, 0.52f, new Color(0.14f, 0.19f, 0.22f), new Color(1.0f, 0.95f, 0.78f), random);
            AbyssKit.School(fish, eye + new Vector3(2.7f, -1.7f, 7.6f), new Vector3(1.7f, 0.6f, 1.3f), new Vector3(-0.9f, 0f, 0.5f), 22, 0.24f, new Color(1f, 0.33f, 0.02f), new Color(1f, 0.60f, 0.10f), random);
            AbyssGrowth.Fry(fish, eye + new Vector3(-7f, 4.5f, 22f), new Vector3(7f, 2.6f, 5f), new Vector3(1f, 0.1f, 0.1f), 520, 0.22f, new Color(0.55f, 0.66f, 0.68f), random);
            AbyssGrowth.Turtle(fish, eye + new Vector3(-2.45f, 0.75f, 5.0f), Quaternion.Euler(-10f, 62f, -16f), 1.05f);
            AbyssGrowth.Manta(fish, eye + new Vector3(1.0f, 8.6f, 17f), Quaternion.Euler(-14f, 215f, 14f), 2.6f);
            Put("Rocks", s_Place.transform, rocks.Mesh(), s_Solid);
            Put("Living", s_Place.transform, living.Mesh(), s_Living);
            Put("Fish", s_Place.transform, fish.Mesh(), s_Living);
            Put("Kelp", s_Place.transform, kelp.Mesh(), s_Kelp);
            Put("Fans", s_Place.transform, fans.Mesh(), s_Fan);
            Put("Turf", s_Place.transform, turf.Mesh(), s_Turf);
            Put("Staghorn", s_Place.transform, horns.Mesh(), s_Staghorn);
            Sit(eye, Quaternion.Euler(0f, 3f, 0f), 6f, 46f, new Vector4(0.050f, 0.027f, 0.024f, 0.0003f), 12f, 0.92f, 0.34f, 0.35f, false, (Vector3.zero, 0f, Color.black));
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
            Put("Hull", ship, hull.Mesh(), s_Hull);
            Put("Steel", ship, steel.Mesh(), s_Rust);
            Shaper living = new(), fans = new(), turf = new(), horns = new(), weed = new();
            for (var i = 0; i < 24; i++)
            {
                var close = i < 7;
                float x = close ? AbyssKit.Next(random, -7f, 7f) : AbyssKit.Next(random, -24f, 16f), z = close ? AbyssKit.Next(random, 9f, 17f) : AbyssKit.Next(random, 12f, 30f), size = AbyssKit.Next(random, 0.4f, 1.2f);
                var at = new Vector3(x, deep + Height(x, z), z);
                AbyssGrowth.Boulder(rocks, at, new Vector3(size * 1.4f, size * 0.8f, size), i + 50, 0.7f, 18, 11);
                for (var k = 0; k < 3; k++)
                    Garden(living, fans, turf, horns, at + Polar(k * 120f, size * 0.4f) + Vector3.up * size * 0.7f, AbyssKit.Next(random, 0.5f, 1.1f), random);
            }
            // Weed and fans have taken her rails and her side.
            for (var i = 0; i < 260; i++)
            {
                var z = AbyssKit.Next(random, -40f, 44f);
                var at = new Vector3(AbyssKit.Next(random, -6.6f, 6.6f) * Mathf.Clamp01((47f - z) / 16f), 10.4f + 2.6f * Step(26f, 46f, z), z);
                if (i % 2 == 0)
                    at.x = -6.9f * Mathf.Pow(Mathf.Clamp01((47f - z) / 20f), 0.62f);
                AbyssGrowth.Tuft(i % 11 == 0 ? fans : weed, ship.TransformPoint(at), AbyssKit.Next(random, 0.7f, 1.6f), AbyssKit.Next(random, 0.5f, 1.3f) * (i % 2 == 0 && i % 11 != 0 ? -1.4f : 1f), i % 11 == 0 ? s_Fans[i % 3] * 0.5f + new Color(0f, 0f, 0f, 0.5f) : new Color(0.20f, 0.18f, 0.07f), 2, 0.05f, random);
            }
            Put("Living", s_Place.transform, living.Mesh(), s_Living);
            Put("Fans", s_Place.transform, fans.Mesh(), s_Fan);
            Put("Turf", s_Place.transform, turf.Mesh(), s_Turf);
            Put("Weed", s_Place.transform, weed.Mesh(), s_Turf);
            Put("Staghorn", s_Place.transform, horns.Mesh(), s_Staghorn);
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
            AbyssKit.School(fish, new Vector3(1.5f, deep + 8.5f, 17f), new Vector3(4f, 1.6f, 3f), new Vector3(1f, 0f, -0.3f), 60, 0.34f, new Color(0.03f, 0.033f, 0.036f), new Color(0.10f, 0.095f, 0.08f), random);
            Put("Fish", s_Place.transform, fish.Mesh(), s_Living);
            Sit(new Vector3(-1f, deep + 6.5f, 0f), Quaternion.Euler(0f, 6f, 0f), 46f, 33f, new Vector4(0.032f, 0.022f, 0.020f, 0.00016f), 31f, 0.55f, 0.22f, 0.8f, false, (Vector3.zero, 0f, Color.black));
        }

        static void Long()
        {
            var random = new Random(5);
            const float deep = -912f;
            static float Height(float x, float z)
            {
                var wall = Mathf.Max(0f, Mathf.Abs(x - 6f * Mathf.Sin(z * 0.04f)) - 34f);
                return Mathf.Min(70f, wall * 2.1f) * (0.75f + 0.5f * Ridges(x * 0.03f, z * 0.03f)) + (Fbm(x * 0.12f, z * 0.12f) - 0.5f) * 6f;
            }
            Bottom(deep, Height, (p, n) => new Color(0.13f, 0.125f, 0.12f) * (0.6f + 0.8f * Fbm(p.y * 0.5f, p.x * 0.05f + p.z * 0.05f)) + new Color(0f, 0f, 0f, 1f));
            var at = new Vector3(0f, deep + 15f, 0f);
            // Head first: the sleeve and body cross in front of you; the thread runs back into a spiral wider than a stadium stand.
            var way = new List<Vector3> { new(5.6f, 3.3f, 9.4f), new(3.2f, 4.1f, 8.8f), new(0.4f, 4.3f, 8.9f), new(-2.4f, 3.5f, 9.6f), new(-5.2f, 2.0f, 11f), new(-8.4f, 0.4f, 14f), new(-13f, -1.4f, 20f) };
            for (var i = 0; i <= 150; i++)
            {
                var t = i / 150f;
                var turn = Mathf.PI * 0.5f + 0.60f + t * Mathf.PI * 2f * 5.4f;
                var reach = Mathf.Lerp(27f, 2.2f, Mathf.Pow(t, 0.80f)) * (1f + 0.055f * Mathf.Sin(turn * 1.7f) + 0.035f * Mathf.Sin(turn * 3.3f + 1f));
                float x = Mathf.Cos(turn + Mathf.PI * 0.5f) * reach, y = Mathf.Sin(turn + Mathf.PI * 0.5f) * reach;
                way.Add(new Vector3(x + 1f, 6.5f + y * 0.52f + Mathf.Sin(turn * 2.1f) * 0.035f * reach, 42f + y * 0.85f));
            }
            var path = AbyssKit.Curve(2600, way.ToArray()).Select(p => p + at).ToList();
            Shaper glass = new(), body = new();
            AbyssKit.LongOne(glass, body, path, 7.4f, 5.2f, at, 1f, random);
            Put("Long One", s_Place.transform, body.Mesh(), s_Living);
            Put("Its bells", s_Place.transform, glass.Mesh(), s_Glass);
            // Small lights drifting: they go out as it comes near.
            var specks = new Shaper();
            for (var i = 0; i < 70; i++)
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
            Sit(at, Quaternion.identity, 0f, 27f, new Vector4(0.040f, 0.022f, 0.016f, 0.012f), 47f, 0.24f, 0.10f, 1f, true, (at + new Vector3(1f, 8f, 46f), 26f, new Color(0.10f, 0.30f, 0.95f)));
        }
    }
}
