using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using CardboardXR.Demos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectBootstrap
{
    // Builds the experience catalog, Home (HomeScene) and each experience's scene from code on every
    // build, as Core is: code is the only source of how they look and what the launcher lists, so a
    // fix always reaches the next build. The experiences come from their DemoSetup subclasses, so
    // nothing here names one. Logs [DemoScenes].
    public static class DemoScenes
    {
        internal const string DemosFolder = "Assets/_Project/Demos";
        internal const string CatalogPath = DemosFolder + "/DemoCatalog.asset";
        internal const string LobbyFolder = DemosFolder + "/Lobby";
        const string LobbyScene = LobbyFolder + "/Lobby.unity";

        // A folder name, which is also a C# name and a log tag; and a short id for logs.
        static readonly Regex k_NamePattern = new("^[A-Z][A-Za-z0-9]*$");
        static readonly Regex k_IdPattern = new("^[a-z][a-z0-9-]*$");

        // Rebuilds the scenes and catalog without a build: from the menu, or with Unity closed:
        //   Unity -batchmode -quit -projectPath . -executeMethod ProjectBootstrap.DemoScenes.MakeMissing
        // It opens scenes of its own, so in the Editor it first offers to save the open ones.
        [MenuItem("Bombay Blues/Rebuild Scenes")]
        public static void MakeMissing()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (!EnsureAll() && Application.isBatchMode)
                EditorApplication.Exit(1);
        }

        // Rebuilds everything. False if a setup is wrong, which it logs as an error. Call it before
        // opening another scene, since it opens and saves its own.
        public static bool EnsureAll()
        {
            StereoBuilder.EnsureFolder(DemosFolder);
            var setups = FindSetups();
            if (setups == null)
                return false;
            // A scene builder may be an internal prototype. Only explicitly reviewed IDs
            // enter the build, launcher, onboarding, direct-entry list and device tour.
            setups.RemoveAll(setup => !IncludedInPlayer(setup.Entry.Id));
            var catalog = EnsureCatalog(setups);
            // Saved now: the scenes below are opened in Single mode, which unloads assets loaded before.
            AssetDatabase.SaveAssetIfDirty(catalog);
            BuildLobby();
            foreach (var setup in setups)
                BuildScene(setup);
            AssetDatabase.SaveAssets();
            return true;
        }

        static bool IncludedInPlayer(string id) => id is
            "cinema" or "escape-monsoon" or "escape-beach" or "escape-himalaya"
            or "calm-preview" or "hand-lessons" or "hunter-inbound";

        // Every demo's setup, in Order, or null if any is wrong.
        static List<DemoSetup> FindSetups()
        {
            var setups = new List<DemoSetup>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<DemoSetup>())
            {
                if (!type.IsAbstract)
                    setups.Add((DemoSetup)Activator.CreateInstance(type));
            }
            setups.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Name, b.Name));

            var ok = true;
            var names = new HashSet<string>();
            var ids = new HashSet<string>();
            foreach (var setup in setups)
            {
                var type = setup.GetType().Name;
                var entry = setup.Entry;
                if (setup.Name == null || !k_NamePattern.IsMatch(setup.Name))
                    ok = Problem($"{type}.Name \"{setup.Name}\" should be a folder name like \"Portal\": a capital letter, then letters and digits");
                else if (setup.Name == "Lobby" || !names.Add(setup.Name))
                    ok = Problem($"{type}.Name \"{setup.Name}\" is taken: another demo, or the lobby, has that folder");
                if (entry == null)
                {
                    ok = Problem($"{type}.Entry is null");
                    continue;
                }
                if (entry.Id == null || !k_IdPattern.IsMatch(entry.Id))
                    ok = Problem($"{type}: the Id \"{entry.Id}\" should be short and lowercase, like \"portal\"");
                else if (!ids.Add(entry.Id))
                    ok = Problem($"{type}: another demo already has the Id \"{entry.Id}\"");
                if (string.IsNullOrWhiteSpace(entry.Title))
                    ok = Problem($"{type}: the entry needs a Title, for the app library");
            }
            return ok ? setups : null;
        }

        static bool Problem(string message)
        {
            Debug.LogError($"[DemoScenes] {message}");
            return false;
        }

        static DemoCatalog EnsureCatalog(List<DemoSetup> setups)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<DemoCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<DemoCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            // Home's requirements follow the code, not the asset (3DoF since 8 Dec).
            var serializedCatalog = new SerializedObject(catalog);
            var home = serializedCatalog.FindProperty("m_LobbyRequirements");
            var homeNeeds = DemoCatalog.HomeRequirements;
            home.FindPropertyRelative("SixDof").enumValueIndex = (int)homeNeeds.SixDof;
            home.FindPropertyRelative("Passthrough").enumValueIndex = (int)homeNeeds.Passthrough;
            home.FindPropertyRelative("Hands").enumValueIndex = (int)homeNeeds.Hands;
            serializedCatalog.ApplyModifiedPropertiesWithoutUndo();

            // Every entry comes from its setup, in Order.
            var demos = serializedCatalog.FindProperty("m_Demos");
            demos.arraySize = setups.Count;
            for (var i = 0; i < setups.Count; i++)
                WriteEntry(demos.GetArrayElementAtIndex(i), setups[i]);
            serializedCatalog.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        static void WriteEntry(SerializedProperty entry, DemoSetup setup)
        {
            var source = setup.Entry;
            entry.FindPropertyRelative("Id").stringValue = source.Id;
            entry.FindPropertyRelative("Title").stringValue = source.Title;
            entry.FindPropertyRelative("Description").stringValue = source.Description ?? "";
            entry.FindPropertyRelative("Tagline").stringValue = source.Tagline ?? "";
            entry.FindPropertyRelative("Icon").stringValue = string.IsNullOrWhiteSpace(source.Icon) ? "apps" : source.Icon;
            entry.FindPropertyRelative("Category").stringValue = source.Category ?? "";
            entry.FindPropertyRelative("Art").objectReferenceValue = source.Art;
            entry.FindPropertyRelative("Tint").colorValue = source.Tint;
            entry.FindPropertyRelative("ScenePath").stringValue = setup.ScenePath;
            var needs = entry.FindPropertyRelative("Requirements");
            var requirements = source.Requirements;
            needs.FindPropertyRelative("SixDof").enumValueIndex = (int)requirements.SixDof;
            needs.FindPropertyRelative("Passthrough").enumValueIndex = (int)requirements.Passthrough;
            needs.FindPropertyRelative("Hands").enumValueIndex = (int)requirements.Hands;
            needs.FindPropertyRelative("ScanSurfaces").boolValue = requirements.ScanSurfaces;
        }

        internal static void BuildScene(DemoSetup setup)
        {
            StereoBuilder.EnsureFolder(setup.Folder);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            setup.BuildScene(setup.Folder);
            if (Object.FindAnyObjectByType<Demo>() == null)
                Debug.LogWarning($"[DemoScenes] {setup.ScenePath} has no Demo component, so DemoManager won't call it on entering or leaving");
            EditorSceneManager.SaveScene(scene, setup.ScenePath);
            Debug.Log($"[DemoScenes] Built {setup.ScenePath}");
        }

        // Home: the monsoon penthouse (HomeScene).
        static void BuildLobby()
        {
            StereoBuilder.EnsureFolder(LobbyFolder);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            HomeScene.Build(LobbyFolder);
            EditorSceneManager.SaveScene(scene, LobbyScene);
            Debug.Log($"[DemoScenes] Built {LobbyScene}");
        }
    }
}
