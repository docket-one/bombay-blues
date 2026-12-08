using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace ProjectBootstrap
{
    // Bombay Blues' identity in the build (plan M1 1-4): the name, app id and version, no Unity splash
    // (Unity 6 Personal allows turning it off), and the app icon from Codex's design/brand layers,
    // rendered to PNG in Assets/BombayBlues/Art/Icon. Run before every build (StereoBuilder.BuildScenes).
    public static class BBBranding
    {
        public const string k_ProductName = "Bombay Blues";
        public const string k_AppId = "com.bombayblues.vr";
        const string k_Version = "0.1.0";
        const int k_VersionCode = 100;
        const string k_IconFolder = "Assets/BombayBlues/Art/Icon";
        // Bombay Night's zenith navy (tokens: color.environment.bombayNight).
        static readonly Color k_Navy = new(0.04f, 0.05f, 0.11f, 1f);

        public static void Ensure()
        {
            PlayerSettings.productName = k_ProductName;
            PlayerSettings.companyName = k_ProductName;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, k_AppId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, k_AppId);
            PlayerSettings.bundleVersion = k_Version;
            PlayerSettings.Android.bundleVersionCode = k_VersionCode;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = k_Navy;
            SetIcons();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Branding] {k_ProductName} {k_Version} ({k_AppId}), no Unity splash");
        }

        static void SetIcons()
        {
            var background = Load("icon-background.png");
            var foreground = Load("icon-foreground.png");
            var monochrome = Load("icon-monochrome.png");
            var legacy = Load("icon-legacy.png");
            if (background == null || foreground == null || legacy == null)
            {
                Debug.LogError($"[Branding] Missing icon layers in {k_IconFolder}");
                return;
            }

            var adaptive = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive);
            foreach (var icon in adaptive)
            {
                // Layers in order: background, foreground, and the themed (monochrome) one where it exists.
                var layers = icon.maxLayerCount >= 3 && monochrome != null
                    ? new[] { background, foreground, monochrome }
                    : new[] { background, foreground };
                icon.SetTextures(layers);
            }
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive, adaptive);
            // Unity 6.6 builds Android icons from the adaptive layers only (Round/Legacy are obsolete);
            // the flat icon is the default for every other platform (and the iOS export).
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { legacy }, IconKind.Application);
        }

        static Texture2D Load(string file)
        {
            var path = $"{k_IconFolder}/{file}";
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
                (importer.textureCompression != TextureImporterCompression.Uncompressed || importer.mipmapEnabled || !importer.alphaIsTransparency))
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
