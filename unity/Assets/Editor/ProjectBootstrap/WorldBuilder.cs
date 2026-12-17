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
        // CC0 furniture, plants and objects from Poly Haven (THIRD_PARTY_NOTICES): each in its own folder
        // as <id>/<id>.fbx with 8-bit colour textures <name>_diff.jpg (or .png with alpha for cut-outs).
        internal const string PropsFolder = ArtFolder + "/Props";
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
                && (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single || !importer.mipmapEnabled))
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
            Shadowed(go);
            return go;
        }

        static void Quiet(GameObject go)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer == null)
                return;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        // Whether it takes part in the main light's shadows. The room shell, the furniture and the props
        // cast and receive; the sky sphere, the screens and the UI quads stay Quiet, since a 60 m sphere
        // or a full-screen quad in the shadow map is cost with nothing to show for it.
        static void Shadowed(GameObject go)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer == null)
                return;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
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

        // How a prop's surfaces take the light: a little reflection for leather, more for brass and glass.
        internal struct Finish
        {
            public float Gloss;
            public float Roughness;
            public Color Tint;
            public Color Emission;
            // Material names (or parts of them) that glow instead: a lamp's globe, a candle's flame.
            public string[] Glowing;
            // Parts left out (meshes whose materials all match): the glass over a frame's artwork.
            public string[] Hide;
            // Leaves sway (BombayBlues/Warm _Sway).
            public float Sway;
            // A texture of ours in place of one of the prop's, by material name: a frame's artwork.
            public (string material, Texture texture)? Replace;

            public static Finish Matte => new() { Roughness = 6f, Tint = Color.white };
        }

        static readonly Dictionary<string, Material> s_PropMaterials = new();
        static int s_PropTriangles;

        // The props placed since the scene began, for its budget line (design.md 3.2a).
        internal static void BeginScene()
        {
            s_PropMaterials.Clear();
            s_PropTriangles = 0;
        }

        internal static int PropTriangles => s_PropTriangles;

        // A prop from Art/Props placed at a position, turned to face `facing` degrees (0: its front away
        // from the seat, 180: toward it), scaled, with BombayBlues/Warm materials made from its own colour
        // textures and lit by the room's lamps. Meshes over maxTriangles (the whole prop) are reduced
        // once with UnityMeshSimplifier (MIT) and kept beside the model (Art/Props/<id>/Reduced), so the
        // room fits design.md 3.2a's budget. Logs its size and triangles. localBounds: its extent in its
        // own frame (before turning), for placing things on it.
        internal static GameObject Prop(string id, Transform parent, string folder, Vector3 position, float facing,
            out Bounds localBounds, float scale = 1f, Finish? finish = null, int maxTriangles = 8000)
        {
            var look = finish ?? Finish.Matte;
            var modelPath = $"{PropsFolder}/{id}/{id}.fbx";
            localBounds = default;
            var model = ImportProp(modelPath);
            if (model == null)
            {
                Debug.LogError($"[WorldBuilder] Missing prop {modelPath}");
                return null;
            }
            // Placed through a holder of ours: the model's own root keeps the turn and scale its file
            // gives it (Z-up and centimetre files carry them there).
            var instance = new GameObject(id);
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
            instance.transform.localScale = Vector3.one * scale;
            Object.Instantiate(model, instance.transform, false).name = model.name;

            var source = 0;
            foreach (var filter in instance.GetComponentsInChildren<MeshFilter>())
                source += Triangles(filter.sharedMesh);
            var triangles = 0;
            var mapping = new List<string>();
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>())
            {
                var originals = renderer.sharedMaterials;
                if (look.Hide != null && System.Array.TrueForAll(originals, m => m != null && Matches(m.name, look.Hide)))
                {
                    Object.DestroyImmediate(renderer.gameObject);
                    continue;
                }
                var filter = renderer.GetComponent<MeshFilter>();
                // Some FBX curve helpers import with zero vertices. Preserve the
                // transform and any children but never ship an empty draw.
                if (filter.sharedMesh != null && (filter.sharedMesh.vertexCount == 0 ||
                    filter.sharedMesh.subMeshCount == 0 || Triangles(filter.sharedMesh) == 0))
                {
                    Debug.Log($"[World] Skipping empty FBX helper {filter.sharedMesh.name}");
                    Object.DestroyImmediate(renderer);
                    Object.DestroyImmediate(filter);
                    continue;
                }
                if (source > maxTriangles)
                    filter.sharedMesh = Reduced(id, filter.sharedMesh, maxTriangles / (float)source);
                triangles += Triangles(filter.sharedMesh);
                var materials = new Material[originals.Length];
                for (var i = 0; i < originals.Length; i++)
                    materials[i] = PropMaterial(id, originals[i] != null ? originals[i].name : id, folder, look, mapping);
                renderer.sharedMaterials = materials;
                Quiet(renderer.gameObject);
                Shadowed(renderer.gameObject);
            }
            s_PropTriangles += triangles;

            var bounds = new Bounds(position, Vector3.zero);
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                bounds.Encapsulate(parent.InverseTransformPoint(renderer.bounds.min));
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                bounds.Encapsulate(parent.InverseTransformPoint(renderer.bounds.max));
            localBounds = new Bounds(bounds.center - position, bounds.size);
            instance.transform.localRotation = Quaternion.Euler(0f, facing, 0f);
            Debug.Log($"[World] {id}: {bounds.size.x:F2} x {bounds.size.y:F2} x {bounds.size.z:F2} m, " +
                      $"{triangles:N0} triangles{(source > triangles ? $" (from {source:N0})" : "")}; {string.Join(", ", mapping)}");
            return instance;
        }

        internal static GameObject Prop(string id, Transform parent, string folder, Vector3 position, float facing,
            float scale = 1f, Finish? finish = null, int maxTriangles = 8000) =>
            Prop(id, parent, folder, position, facing, out _, scale, finish, maxTriangles);

        // The model, imported as a prop: no animation, cameras or lights, the file's own units.
        static GameObject ImportProp(string modelPath)
        {
            if (AssetImporter.GetAtPath(modelPath) is not ModelImporter importer)
                return null;
            if (importer.importAnimation || importer.importCameras || importer.isReadable || !Mathf.Approximately(importer.globalScale, 1f))
            {
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.animationType = ModelImporterAnimationType.None;
                // The editor reads it to reduce it anyway; the app keeps no CPU copy.
                importer.isReadable = false;
                importer.globalScale = 1f;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        }

        static int Triangles(Mesh mesh)
        {
            var count = 0;
            if (mesh != null)
                for (var s = 0; s < mesh.subMeshCount; s++)
                    count += (int)mesh.GetIndexCount(s) / 3;
            return count;
        }

        // One of a prop's meshes reduced to `quality` of its triangles, made once and kept as an asset.
        static Mesh Reduced(string id, Mesh mesh, float quality)
        {
            var percent = Mathf.Clamp(Mathf.CeilToInt(quality * 100f), 1, 100);
            var folder = $"{PropsFolder}/{id}/Reduced";
            var path = $"{folder}/{SafeName(mesh.name)} {percent}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
                return Triangles(existing) == 0 ? mesh : existing;
            var simplifier = new UnityMeshSimplifier.MeshSimplifier
            {
                SimplificationOptions = new UnityMeshSimplifier.SimplificationOptions
                {
                    // Outlines and UV fold-overs are kept so leaves and labels keep their shape; seams
                    // may merge, or modelled leaves (thousands of triangles each) couldn't be reduced.
                    PreserveBorderEdges = false,
                    PreserveUVSeamEdges = false,
                    PreserveUVFoldoverEdges = true,
                    PreserveSurfaceCurvature = false,
                    EnableSmartLink = true,
                    VertexLinkDistance = double.Epsilon,
                    MaxIterationCount = 100,
                    Agressiveness = 7.0,
                },
            };
            simplifier.Initialize(mesh);
            simplifier.SimplifyMesh(percent / 100f);
            var reduced = simplifier.ToMesh();
            if (Triangles(reduced) == 0)
            {
                Object.DestroyImmediate(reduced);
                return mesh;
            }
            reduced.name = $"{mesh.name} {percent}";
            reduced.RecalculateBounds();
            StereoBuilder.EnsureFolder(folder);
            AssetDatabase.CreateAsset(reduced, path);
            return reduced;
        }

        static bool Matches(string materialName, string[] parts)
        {
            var name = materialName.ToLowerInvariant();
            return System.Array.Exists(parts, p => name.Contains(p));
        }

        static Material PropMaterial(string id, string materialName, string folder, Finish look, List<string> mapping)
        {
            var key = $"{id}/{materialName}";
            if (s_PropMaterials.TryGetValue(key, out var cached))
                return cached;
            var texture = look.Replace is { } replace && materialName.Contains(replace.material)
                ? replace.texture
                : PropTexture(id, materialName);
            var glows = look.Glowing != null && Matches(materialName, look.Glowing);
            var material = new Material(Shader.Find("BombayBlues/Warm")) { name = $"{id} {materialName}" };
            material.SetColor("_Color", look.Tint == default ? Color.white : look.Tint);
            material.SetTexture("_MainTex", texture);
            material.SetFloat("_MeshUV", 1f);
            // Lamps per vertex: props are dense meshes, and the phone's GPU is the limit (BombayBlues/Warm).
            material.SetFloat("_VertexLit", 1f);
            material.SetFloat("_Gloss", glows ? 0f : look.Gloss);
            material.SetFloat("_Roughness", look.Roughness);
            material.SetColor("_Emission", glows ? (look.Emission == default ? new Color(1f, 0.72f, 0.4f) : look.Emission) : Color.black);
            // A part's own texture with alpha cuts out (leaves, labels, a flame); the prop's main texture
            // is drawn solid, as its alpha is glass to see through, which an opaque shader can't.
            var path = texture != null ? AssetDatabase.GetAssetPath(texture) : "";
            var cutout = path.EndsWith(".png") && System.IO.Path.GetFileNameWithoutExtension(path) != $"{id}_diff";
            if (cutout)
            {
                material.SetFloat("_Cutoff", 0.45f);
                material.SetFloat("_Cull", 0f);
                material.SetFloat("_Sway", look.Sway);
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            StereoBuilder.EnsureFolder($"{folder}/Props");
            StereoBuilder.SaveAsset(material, $"{folder}/Props/{id} {SafeName(materialName)}.mat");
            s_PropMaterials[key] = material;
            mapping.Add($"{materialName} -> {(texture != null ? System.IO.Path.GetFileName(path) : "none")}{(cutout ? " (cut-out)" : "")}{(glows ? " (glows)" : "")}");
            return material;
        }

        static string SafeName(string name)
        {
            foreach (var c in System.IO.Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name;
        }

        // The prop's colour texture for one of its materials: the one sharing most name parts with it
        // (wine_bottles_01_clearwater -> wine_bottles_01_label_clearwater_crystals_01), fewest extra.
        static Texture2D PropTexture(string id, string materialName)
        {
            var folder = $"{PropsFolder}/{id}";
            var wanted = new HashSet<string>(materialName.ToLowerInvariant().Replace(".001", "").Split('_', ' ', '.'));
            string best = null;
            var bestScore = int.MinValue;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var name = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (!name.EndsWith("_diff"))
                    continue;
                var parts = name.Substring(0, name.Length - "_diff".Length).Split('_');
                var shared = 0;
                foreach (var part in parts)
                    if (wanted.Contains(part))
                        shared++;
                var score = shared * 10 - (parts.Length - shared);
                if (score > bestScore)
                {
                    best = path;
                    bestScore = score;
                }
            }
            if (best == null)
                return null;
            if (AssetImporter.GetAtPath(best) is TextureImporter importer && importer.maxTextureSize != 1024)
            {
                importer.maxTextureSize = 1024;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 2;
                importer.alphaIsTransparency = best.EndsWith(".png");
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(best);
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
