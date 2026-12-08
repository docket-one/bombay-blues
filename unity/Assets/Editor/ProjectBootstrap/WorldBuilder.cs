using System.Collections.Generic;
using BombayBlues.World;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // What Bombay Blues' scenes are built from (Home, Escape, the games, Cinema): our artwork imported
    // the right way, the panorama sky, BombayBlues/Warm materials, and simple architectural meshes
    // (bands, discs, bars) made in code and saved beside the scene. Every scene is rebuilt from code on
    // each build (DemoScenes), so what's here is the only source of how they look.
    internal static class WorldBuilder
    {
        internal const string ArtFolder = "Assets/BombayBlues/Art";
        internal const string PanoFolder = ArtFolder + "/Pano";
        internal const string TilesFolder = ArtFolder + "/Tiles";
        // Eye height above the floor: between seated and standing, as Home is used either way in 3DoF.
        internal const float EyeHeight = 1.35f;

        // A panorama from Art/Pano, imported for a sphere: 4096 wide, mipmapped, wrapping round.
        internal static Texture2D Pano(string name)
        {
            var path = $"{PanoFolder}/{name}.jpg";
            if (AssetImporter.GetAtPath(path) is TextureImporter importer
                && (importer.maxTextureSize != 4096 || importer.wrapModeU != TextureWrapMode.Repeat || !importer.mipmapEnabled))
            {
                importer.textureType = TextureImporterType.Default;
                importer.maxTextureSize = 4096;
                importer.mipmapEnabled = true;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 2;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
                Debug.LogError($"[WorldBuilder] Missing panorama {path} (design/art/export_art.py)");
            return texture;
        }

        // A tile's artwork from Art/Tiles, as a mipmapped sprite.
        internal static Sprite Tile(string name)
        {
            var path = $"{TilesFolder}/{name}.jpg";
            if (AssetImporter.GetAtPath(path) is TextureImporter importer
                && (importer.textureType != TextureImporterType.Sprite || !importer.mipmapEnabled))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                Debug.LogError($"[WorldBuilder] Missing tile art {path} (design/art/export_art.py)");
            return sprite;
        }

        // The panorama sphere, 60 m across: far beyond the room, well inside the far clip.
        internal static GameObject Sky(Transform parent, string folder, Texture2D panorama, float yaw, float exposure = 1f)
        {
            var material = new Material(Shader.Find("BombayBlues/Panorama")) { name = "Sky" };
            material.SetTexture("_MainTex", panorama);
            material.SetFloat("_Yaw", yaw);
            material.SetFloat("_Exposure", exposure);
            StereoBuilder.SaveAsset(material, $"{folder}/Sky.mat");
            var sky = StereoBuilder.CreatePrimitive(PrimitiveType.Sphere, "Sky", parent, material);
            sky.transform.localScale = Vector3.one * 60f;
            Quiet(sky);
            return sky;
        }

        internal static Material Warm(string folder, string name, Color color, Color? emission = null, float gloss = 0f,
            float roughness = 4f, Texture2D reflection = null, float reflectionYaw = 0f)
        {
            var material = new Material(Shader.Find("BombayBlues/Warm")) { name = name };
            material.SetColor("_Color", color);
            material.SetColor("_Emission", emission ?? Color.black);
            material.SetFloat("_Gloss", gloss);
            material.SetFloat("_Roughness", roughness);
            if (reflection != null)
                material.SetTexture("_Reflection", reflection);
            material.SetFloat("_ReflectionYaw", reflectionYaw);
            return StereoBuilder.SaveAsset(material, $"{folder}/{name}.mat");
        }

        // A mesh renderer for a mesh made here, the mesh saved in the folder.
        internal static GameObject Shape(string name, Transform parent, Mesh mesh, Material material, string folder)
        {
            mesh.name = name;
            StereoBuilder.SaveAsset(mesh, $"{folder}/{name}.asset");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            Quiet(go);
            return go;
        }

        static void Quiet(GameObject go)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        // A band round the y axis, radius r, from y0 to y1 between two yaws (degrees, 0 ahead, + right),
        // facing in. UV: u in metres along it, v 0..1 up it.
        internal static Mesh Band(float radius, float y0, float y1, float yawFrom, float yawTo, int segments, bool faceIn = true)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var length = Mathf.Deg2Rad * (yawTo - yawFrom) * radius;
            for (var i = 0; i <= segments; i++)
            {
                var t = i / (float)segments;
                var yaw = Mathf.Deg2Rad * Mathf.Lerp(yawFrom, yawTo, t);
                var direction = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
                var normal = faceIn ? -direction : direction;
                vertices.Add(direction * radius + Vector3.up * y0);
                vertices.Add(direction * radius + Vector3.up * y1);
                normals.Add(normal);
                normals.Add(normal);
                uvs.Add(new Vector2(t * length, 0f));
                uvs.Add(new Vector2(t * length, 1f));
                if (i == segments)
                    continue;
                var a = i * 2;
                if (faceIn)
                    triangles.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 });
                else
                    triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // A flat ring (or disc, inner 0) at height y, facing up or down.
        internal static Mesh Ring(float inner, float outer, float y, int segments, bool faceUp = true)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var normal = faceUp ? Vector3.up : Vector3.down;
            for (var i = 0; i <= segments; i++)
            {
                var angle = i / (float)segments * Mathf.PI * 2f;
                var direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                vertices.Add(direction * inner + Vector3.up * y);
                vertices.Add(direction * outer + Vector3.up * y);
                normals.Add(normal);
                normals.Add(normal);
                uvs.Add(new Vector2(direction.x * inner, direction.z * inner));
                uvs.Add(new Vector2(direction.x * outer, direction.z * outer));
                if (i == segments)
                    continue;
                var a = i * 2;
                if (faceUp)
                    triangles.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 });
                else
                    triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // Boxes (centre, size, yaw) merged into one mesh: one draw call for all the mullions or rails.
        internal static Mesh Boxes(IEnumerable<(Vector3 centre, Vector3 size, float yaw)> boxes)
        {
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var combine = new List<CombineInstance>();
            foreach (var (centre, size, yaw) in boxes)
                combine.Add(new CombineInstance
                {
                    mesh = cube,
                    transform = Matrix4x4.TRS(centre, Quaternion.Euler(0f, yaw, 0f), size),
                });
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(combine.ToArray(), true, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        // A vertical cylinder (a lamp's pole or shade, a table), with caps.
        internal static Mesh Cylinder(float radius, float height, int segments = 24)
        {
            var side = Band(radius, -height / 2f, height / 2f, 0f, 360f, segments, faceIn: false);
            var top = Ring(0f, radius, height / 2f, segments, true);
            var bottom = Ring(0f, radius, -height / 2f, segments, false);
            var mesh = new Mesh();
            mesh.CombineMeshes(new[]
            {
                new CombineInstance { mesh = side, transform = Matrix4x4.identity },
                new CombineInstance { mesh = top, transform = Matrix4x4.identity },
                new CombineInstance { mesh = bottom, transform = Matrix4x4.identity },
            }, true, true);
            mesh.RecalculateBounds();
            Object.DestroyImmediate(side);
            Object.DestroyImmediate(top);
            Object.DestroyImmediate(bottom);
            return mesh;
        }

        internal static Vector3 At(float yaw, float radius, float y) =>
            new(Mathf.Sin(yaw * Mathf.Deg2Rad) * radius, y, Mathf.Cos(yaw * Mathf.Deg2Rad) * radius);

        // The room's lamps, for BombayBlues/Warm.
        internal static BBLamps Lamps(Transform parent, params (string name, Vector3 position, Color color, float range, float flicker)[] lamps)
        {
            var root = new GameObject("Lamps");
            root.transform.SetParent(parent, false);
            var list = new List<BBLamps.Lamp>();
            foreach (var (name, position, color, range, flicker) in lamps)
            {
                var point = new GameObject(name).transform;
                point.SetParent(root.transform, false);
                point.localPosition = position;
                list.Add(new BBLamps.Lamp { Point = point, Color = color, Range = range, Flicker = flicker });
            }
            var component = root.AddComponent<BBLamps>();
            component.Set(list.ToArray());
            return component;
        }

        // The scene's sound (BBAmbience): rain, the city, surf and wind, made as it plays.
        internal static BBAmbience Ambience(Transform parent, float rain, float city, float surf = 0f, float wind = 0f)
        {
            var go = new GameObject("Ambience");
            go.transform.SetParent(parent, false);
            go.AddComponent<AudioSource>();
            var sound = go.AddComponent<BBAmbience>();
            var serialized = new SerializedObject(sound);
            serialized.FindProperty("m_Rain").floatValue = rain;
            serialized.FindProperty("m_City").floatValue = city;
            serialized.FindProperty("m_Surf").floatValue = surf;
            serialized.FindProperty("m_Wind").floatValue = wind;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return sound;
        }
    }
}
