using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using Unity.Collections;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectBootstrap
{
    // Inspect the last generated scenes without saving, rebuilding or changing imports.
    public sealed class AssetReview
    {
        readonly HashSet<Mesh> meshes = new();
        readonly HashSet<Material> materials = new();
        readonly HashSet<Texture2D> textures = new();
        readonly HashSet<string> props = new();
        int errors, warnings, renderers;
        long triangles;

        [MenuItem("Bombay Blues/Review Home and Cinema assets")]
        public static void Run()
        {
            int failures = 0;
            foreach (string name in new[] { "Lobby", "Cinema" })
            {
                var review = new AssetReview();
                review.Inspect($"{DemoScenes.DemosFolder}/{name}/{name}.unity");
                failures += review.errors;
            }
            if (failures > 0 && Application.isBatchMode)
                throw new InvalidOperationException($"[AssetReview] {failures} blocking asset problems");
        }

        void Error(string message) { errors++; Debug.LogError("[AssetReview] " + message); }
        void Warn(string message) { warnings++; Debug.LogWarning("[AssetReview] " + message); }
        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        void Inspect(string path)
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path)) { Error("Missing " + path); return; }
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                foreach (var root in scene.GetRootGameObjects())
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    renderers++;
                    var slots = renderer.sharedMaterials;
                    foreach (var material in slots) InspectMaterial(material, renderer.name);
                    if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                    {
                        var mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh :
                            renderer.GetComponent<MeshFilter>()?.sharedMesh;
                        if (!mesh) { Error(renderer.name + " has no mesh"); continue; }
                        if (slots.Length < mesh.subMeshCount) Error(renderer.name + " missing material slots");
                        for (int i = 0; i < mesh.subMeshCount; i++)
                            if (mesh.GetTopology(i) == MeshTopology.Triangles) triangles += mesh.GetIndexCount(i) / 3;
                        if (meshes.Add(mesh)) InspectMesh(mesh);
                    }
                }
                if (meshes.Count == 0) Error("No static geometry in " + path);
                var notices = Path.Combine(Application.dataPath, "../THIRD_PARTY_NOTICES.md");
                string manifest = File.Exists(notices) ? File.ReadAllText(notices) : "";
                foreach (var asset in AssetDatabase.GetDependencies(path))
                {
                    if (!asset.StartsWith(WorldBuilder.PropsFolder + "/", StringComparison.Ordinal)) continue;
                    string id = asset.Substring(WorldBuilder.PropsFolder.Length + 1).Split('/')[0];
                    if (!props.Add(id)) continue;
                    if (!Regex.IsMatch(manifest, @"\b" + Regex.Escape(id) + @"\b"))
                        Error(id + " absent from THIRD_PARTY_NOTICES.md");
                    string model = $"{WorldBuilder.PropsFolder}/{id}/{id}.fbx";
                    if (!AssetDatabase.LoadAssetAtPath<GameObject>(model)) Error("Missing source model " + model);
                }
                Debug.Log($"[AssetReview] {path} renderers={renderers} triangles={triangles} uniqueMeshes={meshes.Count} " +
                    $"materials={materials.Count} textures={textures.Count} propIds={props.Count} warnings={warnings} errors={errors}");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        void InspectMesh(Mesh mesh)
        {
            var box = mesh.bounds;
            if (mesh.vertexCount == 0 || mesh.subMeshCount == 0 || !Finite(box.center) || !Finite(box.size) ||
                box.size.sqrMagnitude == 0 || box.size.x < 0 || box.size.y < 0 || box.size.z < 0)
                Error(mesh.name + " empty mesh or invalid bounds");
            if (!mesh.HasVertexAttribute(VertexAttribute.TexCoord0)) Warn(mesh.name + " has no UV0");
            // The editor can inspect importer data without retaining a CPU copy on the phone.
            using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var points = new NativeArray<Vector3>(mesh.vertexCount, Allocator.Temp);
            data[0].GetVertices(points);
            box.Expand(.002f);
            foreach (var point in points)
                if (!Finite(point) || !box.Contains(point)) { Error(mesh.name + " invalid or out-of-bounds vertex"); break; }
            if (!mesh.HasVertexAttribute(VertexAttribute.TexCoord0)) return;
            using var coords = new NativeArray<Vector2>(mesh.vertexCount, Allocator.Temp);
            data[0].GetUVs(0, coords);
            foreach (var uv in coords)
                if (!float.IsFinite(uv.x) || !float.IsFinite(uv.y)) { Error(mesh.name + " invalid UV0"); break; }
        }

        void InspectMaterial(Material material, string owner)
        {
            if (!material) { Error(owner + " missing material"); return; }
            if (!materials.Add(material)) return;
            if (!material.shader || material.shader.name == "Hidden/InternalErrorShader")
            { Error(material.name + " missing shader"); return; }
            var slots = new SerializedObject(material).FindProperty("m_SavedProperties.m_TexEnvs");
            for (int i = 0; slots != null && i < slots.arraySize; i++)
            {
                var slot = slots.GetArrayElementAtIndex(i);
                var texture = slot.FindPropertyRelative("second.m_Texture");
                if (texture.objectReferenceValue == null && texture.objectReferenceEntityIdValue != default)
                    Error(material.name + " broken reference " + slot.FindPropertyRelative("first").stringValue);
            }
            foreach (string property in material.GetTexturePropertyNames())
            {
                if (!(material.GetTexture(property) is Texture2D tex) || !textures.Add(tex)) continue;
                string path = AssetDatabase.GetAssetPath(tex);
                if (string.IsNullOrEmpty(path) || !AssetDatabase.LoadAssetAtPath<Texture2D>(path))
                { Error(material.name + " unresolved " + property); continue; }
                if (AssetImporter.GetAtPath(path) is TextureImporter importer)
                {
                    var android = importer.GetPlatformTextureSettings("Android");
                    var format = android.overridden && android.format != TextureImporterFormat.Automatic
                        ? android.format : importer.GetAutomaticFormat("Android");
                    Debug.Log($"[AssetReview] {path} {tex.width}x{tex.height} Android={format} mipmaps={importer.mipmapEnabled}");
                    if (!format.ToString().StartsWith("ASTC") && !format.ToString().StartsWith("ETC"))
                        Warn(path + " review Android compression");
                    if (!importer.mipmapEnabled && Mathf.Max(tex.width, tex.height) > 256)
                        Warn(path + " review world texture mipmaps");
                }
                else if (path.EndsWith(".asset"))
                    Debug.Log($"[AssetReview] {path} generated {tex.width}x{tex.height} format={tex.format} mipLevels={tex.mipmapCount}");
                else Warn(path + " no standalone texture importer");
            }
        }
    }
}
