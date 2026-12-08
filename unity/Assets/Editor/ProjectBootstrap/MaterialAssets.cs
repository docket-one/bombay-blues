using System.IO;
using System.Linq;
using BombayBlues.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace ProjectBootstrap
{
    // Makes what the BB kit needs, when it's missing: TextMesh Pro's essential resources (its shaders
    // and settings, imported from the ugui package, offline), SDF font assets from our fonts
    // (Instrument Sans and Fraunces, Art/Fonts), our icons imported as sprites (Art/Icons), the
    // rounded sprites, and the BBAssets that runtime UI finds them through. Runs before Core is built
    // (StereoBuilder.BuildScenes).
    public static class MaterialAssets
    {
        const string UiFolder = "Assets/_Project/UI";
        const string FontsFolder = "Assets/BombayBlues/Art/Fonts";
        const string IconsFolder = "Assets/BombayBlues/Art/Icons";
        const string ResourcesFolder = UiFolder + "/Resources";
        const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        const string k_Regular = "Instrument Sans Regular SDF";
        const string MobileSdfShader = "TextMeshPro/Mobile/Distance Field";

        public static void Ensure()
        {
            EnsureTmpResources();
            StereoBuilder.EnsureFolder(ResourcesFolder);
            var icons = IconSprites();
            var tiles = TileSprites();
            var path = $"{ResourcesFolder}/{BBAssets.k_ResourcePath}.asset";
            var assets = AssetDatabase.LoadAssetAtPath<BBAssets>(path);
            // Remade when the fonts, icons or shapes change.
            if (assets != null && assets.Regular != null && assets.Regular.name == k_Regular && assets.Medium != null
                && assets.SemiBold != null && assets.Display != null && assets.Round != null && assets.Squircle != null
                && assets.Icons != null && assets.Icons.Length == icons.Length && assets.Icons.All(i => i != null)
                && assets.Tiles != null && assets.Tiles.Length == tiles.Length && assets.Tiles.All(t => t != null))
                return;

            var regular = FontAsset("InstrumentSans-Regular.ttf", k_Regular);
            var medium = FontAsset("InstrumentSans-Medium.ttf", "Instrument Sans Medium SDF");
            var semiBold = FontAsset("InstrumentSans-SemiBold.ttf", "Instrument Sans SemiBold SDF");
            var display = FontAsset("Fraunces-SemiBold.ttf", "Fraunces SemiBold SDF");
            var round = RoundSprite();
            var squircle = SquircleSprite();
            if (assets == null)
            {
                assets = ScriptableObject.CreateInstance<BBAssets>();
                AssetDatabase.CreateAsset(assets, path);
            }
            assets.Set(regular, medium, semiBold, display, icons, tiles, round, squircle);
            EditorUtility.SetDirty(assets);
            AssetDatabase.SaveAssets();
            Debug.Log($"[MaterialAssets] Made the BB kit's fonts, {icons.Length} icons and shapes");
        }

        // Every tile in Art/Tiles, as sprites (WorldBuilder.Tile imports them).
        static Sprite[] TileSprites()
        {
            var sprites = new System.Collections.Generic.List<Sprite>();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { WorldBuilder.TilesFolder }))
            {
                var name = Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid));
                var sprite = WorldBuilder.Tile(name);
                if (sprite != null)
                    sprites.Add(sprite);
            }
            return sprites.OrderBy(s => s.name).ToArray();
        }

        // Every PNG in Art/Icons as a sprite: white on clear, mipmapped so small icons stay smooth at a
        // distance. Missing ones of BBIcons.Names are reported.
        static Sprite[] IconSprites()
        {
            var sprites = new System.Collections.Generic.List<Sprite>();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { IconsFolder }))
            {
                var texturePath = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(texturePath) is TextureImporter importer
                    && (importer.textureType != TextureImporterType.Sprite || !importer.mipmapEnabled
                        || importer.spriteImportMode != SpriteImportMode.Single))
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = true;
                    importer.filterMode = FilterMode.Trilinear;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(texturePath);
                if (sprite != null)
                    sprites.Add(sprite);
            }
            foreach (var name in BBIcons.Names)
                if (!sprites.Any(s => s.name == name))
                    Debug.LogError($"[MaterialAssets] Missing icon {IconsFolder}/{name}.png");
            return sprites.OrderBy(s => s.name).ToArray();
        }

        // TMP's shaders and settings come in a unitypackage inside the ugui package. It's unpacked here
        // rather than with AssetDatabase.ImportPackage, which in batch mode only queues the import, to
        // finish after this build has needed it.
        static void EnsureTmpResources()
        {
            if (File.Exists(TmpSettingsPath))
                return;
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TMP_Text).Assembly);
            var unityPackage = Path.Combine(package.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
            var count = UnpackUnityPackage(unityPackage, Path.GetDirectoryName(Application.dataPath));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"[MaterialAssets] Unpacked {count} of TextMesh Pro's essential resources from {unityPackage}");
        }

        // A .unitypackage is a gzipped tar of one folder per asset, holding "pathname" (where it goes),
        // "asset" (its contents, absent for a folder) and "asset.meta". Writes each under the project.
        // Returns how many assets it wrote.
        static int UnpackUnityPackage(string unityPackage, string projectRoot)
        {
            var entries = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, byte[]>>();
            using (var file = File.OpenRead(unityPackage))
            using (var gzip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionMode.Decompress))
            {
                var header = new byte[512];
                while (ReadFully(gzip, header))
                {
                    if (header.All(b => b == 0))
                        break;
                    var name = System.Text.Encoding.ASCII.GetString(header, 0, 100).TrimEnd('\0');
                    var prefix = System.Text.Encoding.ASCII.GetString(header, 345, 155).TrimEnd('\0');
                    if (prefix.Length > 0)
                        name = prefix + "/" + name;
                    var sizeText = System.Text.Encoding.ASCII.GetString(header, 124, 12).Trim('\0', ' ');
                    var size = sizeText.Length == 0 ? 0 : System.Convert.ToInt64(sizeText, 8);
                    var data = new byte[size];
                    ReadFully(gzip, data);
                    // Entries are padded to 512 bytes.
                    var padding = (512 - size % 512) % 512;
                    if (padding > 0)
                        ReadFully(gzip, new byte[padding]);
                    var parts = name.TrimStart('.', '/').Split('/');
                    if (parts.Length != 2 || header[156] == (byte)'5')
                        continue;
                    if (!entries.TryGetValue(parts[0], out var files))
                        entries[parts[0]] = files = new System.Collections.Generic.Dictionary<string, byte[]>();
                    files[parts[1]] = data;
                }
            }

            var written = 0;
            foreach (var files in entries.Values)
            {
                if (!files.TryGetValue("pathname", out var pathBytes))
                    continue;
                var relative = System.Text.Encoding.UTF8.GetString(pathBytes).Split('\n')[0].Trim();
                var target = Path.Combine(projectRoot, relative);
                if (files.TryGetValue("asset", out var asset))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.WriteAllBytes(target, asset);
                    written++;
                }
                else
                {
                    Directory.CreateDirectory(target);
                }
                if (files.TryGetValue("asset.meta", out var meta))
                    File.WriteAllBytes(target + ".meta", meta);
            }
            return written;
        }

        static bool ReadFully(Stream stream, byte[] buffer)
        {
            var read = 0;
            while (read < buffer.Length)
            {
                var n = stream.Read(buffer, read, buffer.Length - read);
                if (n == 0)
                    return false;
                read += n;
            }
            return true;
        }

        // A dynamic SDF font asset saved with its atlas and material, adding glyphs as they're used.
        static TMP_FontAsset FontAsset(string fileName, string assetName)
        {
            var path = $"{UiFolder}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null)
                return existing;
            var font = AssetDatabase.LoadAssetAtPath<Font>($"{FontsFolder}/{fileName}");
            if (font == null)
            {
                Debug.LogError($"[MaterialAssets] Missing {FontsFolder}/{fileName}");
                return null;
            }

            var fontAsset = TMP_FontAsset.CreateFontAsset(font, 64, 8, GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, enableMultiAtlasSupport: true);
            fontAsset.name = assetName;
            var shader = Shader.Find(MobileSdfShader);
            if (shader != null)
                fontAsset.material.shader = shader;
            AssetDatabase.CreateAsset(fontAsset, path);
            fontAsset.atlasTexture.name = $"{assetName} Atlas";
            fontAsset.material.name = $"{assetName} Material";
            AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            EditorUtility.SetDirty(fontAsset);
            return fontAsset;
        }

        static Sprite RoundSprite()
        {
            var path = $"{UiFolder}/BB Round.asset";
            var existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
            if (existing != null)
                return existing;
            var sprite = BBShapes.CreateRound();
            AssetDatabase.CreateAsset(sprite.texture, path);
            AssetDatabase.AddObjectToAsset(sprite, sprite.texture);
            return sprite;
        }

        static Sprite SquircleSprite()
        {
            var path = $"{UiFolder}/BB Squircle.asset";
            var existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
            if (existing != null)
                return existing;
            var sprite = BBShapes.Squircle;
            sprite.hideFlags = sprite.texture.hideFlags = HideFlags.None;
            AssetDatabase.CreateAsset(sprite.texture, path);
            AssetDatabase.AddObjectToAsset(sprite, sprite.texture);
            return sprite;
        }
    }
}
