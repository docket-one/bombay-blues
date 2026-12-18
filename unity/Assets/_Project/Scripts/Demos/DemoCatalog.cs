using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Demos
{
    // The experiences the app offers, in launcher order (Home is the lobby scene). Rebuilt from code on
    // every build (ProjectBootstrap.DemoScenes). The "demo" launch option picks one by its index here.
    // Android loads scenes from verified content packs. Mirror shares the cinema scene.
    [CreateAssetMenu(menuName = "CardboardXR/Demo Catalog")]
    public class DemoCatalog : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [Tooltip("Short and stable, for logs.")]
            public string Id;
            public string Title;
            [TextArea] public string Description;
            [Tooltip("One line, shown in the app library while the app is looked at.")]
            public string Tagline;
            [Tooltip("An icon from our family (BBIcons), for lists and toasts.")]
            public string Icon = "apps";
            [Tooltip("Which launcher tile lists it: cinema, arcade, escape or memories.")]
            public string Category;
            [Tooltip("Its tile artwork (BombayBlues/Art/Tiles).")]
            public Sprite Art;
            [Tooltip("The app library icon's tile color.")]
            public Color Tint = new(0.29f, 0.36f, 0.54f);
            [Tooltip("The scene's path, such as Assets/_Project/Demos/Video/Video.unity.")]
            public string ScenePath;
            public DemoRequirements Requirements;

            // What the demo's log lines start with, for the session log to keep them: its scene's
            // name in brackets, such as [Video].
            public string LogTag => LogTagFor(ScenePath);

            public static string LogTagFor(string scenePath) =>
                string.IsNullOrEmpty(scenePath) ? null : $"[{System.IO.Path.GetFileNameWithoutExtension(scenePath)}]";
        }

        [Tooltip("The lobby scene's path.")]
        [SerializeField] string m_LobbyScenePath = "Assets/_Project/Demos/Lobby/Lobby.unity";
        [Tooltip("What Home (the lobby scene) switches on: 3DoF (founder, 8 Dec: Home needs no position, and the AR " +
                 "session took the hands' camera and CPU), hands for the hand cursor, and no passthrough.")]
        [SerializeField] DemoRequirements m_LobbyRequirements = HomeRequirements;
        [SerializeField] List<Entry> m_Demos = new();

        public static DemoRequirements HomeRequirements => new() { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.On };

        public string LobbyScenePath => m_LobbyScenePath;
        public DemoRequirements LobbyRequirements => m_LobbyRequirements;
        public IReadOnlyList<Entry> Demos => m_Demos;

        public void AddMirror()
        {
            if (IndexOf("mirror") >= 0 || IndexOf("cinema") < 0) return;
            var hall = m_Demos[IndexOf("cinema")];
            m_Demos.Add(new Entry { Id = "mirror", Category = "mirror", Title = "Mirror",
                Tagline = "My Phone", Description = "View one compatible Android app privately in the theatre.",
                ScenePath = hall.ScenePath, Requirements = hall.Requirements, Art = hall.Art });
        }

        public bool TryGet(int index, out Entry entry)
        {
            entry = index >= 0 && index < m_Demos.Count ? m_Demos[index] : null;
            return entry != null;
        }

        public int IndexOf(string id) => m_Demos.FindIndex(entry => entry.Id == id);
    }
}
