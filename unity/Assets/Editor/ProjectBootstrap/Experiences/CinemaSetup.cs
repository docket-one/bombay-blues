using System.Collections.Generic;
using BombayBlues.Experiences;
using BombayBlues.Auditorium;
using CardboardXR.Demos;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    class CinemaSetup : DemoSetup
    {
        public override string Name => "Cinema";
        public override int Order => 10;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "cinema",
            Title = "Cinema",
            Description = "Your own videos on a 96-degree screen in a private theatre, in 2D or 3D.",
            Tagline = "Your videos, IMAX-size",
            Icon = "cinema",
            Category = "cinema",
            Art = WorldBuilder.Tile("cinema"),
            Tint = new Color(0.55f, 0.25f, 0.2f),
            // No hand model while a film plays would save heat, but the controls are by hand: hands on.
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.On },
        };

        public override void BuildScene(string folder)
        {
            var environment = DemoAssets.Environment();
            var root = environment.transform;
            var hall = SharedHall.Build(root);
            var saved = new HashSet<Object>();
            void Save(Object obj, string name)
            {
                if (obj && saved.Add(obj) && !AssetDatabase.Contains(obj))
                    AssetDatabase.CreateAsset(obj, $"{folder}/{name}.asset");
            }
            foreach (var part in root.GetComponentsInChildren<MeshFilter>())
            {
                Save(part.sharedMesh, part.name);
                var mat = part.GetComponent<MeshRenderer>().sharedMaterial;
                foreach (var slot in new[] { "_MainTex", "_BumpMap" })
                    if (mat.HasProperty(slot))
                        Save(mat.GetTexture(slot), part.name + slot);
                Save(mat, part.name + " Finish");
            }

            var cinema = new GameObject("Cinema").AddComponent<CinemaDemo>();
            var serialized = new SerializedObject(cinema);
            serialized.FindProperty("m_ScreenShader").objectReferenceValue = Shader.Find("BombayBlues/Screen");
            serialized.FindProperty("m_Strips").objectReferenceValue = root.Find("SharedHall/Hall_LiveLeds").GetComponent<Renderer>();
            serialized.FindProperty("m_Plinth").objectReferenceValue = root.Find("SharedHall/Hall_Plinth").GetComponent<Renderer>();
            serialized.FindProperty("m_Bezel").objectReferenceValue = root.Find("SharedHall/Hall_Bezel");
            serialized.FindProperty("m_Room").objectReferenceValue = environment;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
