using BombayBlues.Experiences;
using CardboardXR.Demos;
using UnityEngine;

namespace ProjectBootstrap
{
    sealed class DioramaPuzzleSetup : DemoSetup
    {
        public override string Name => "DioramaPuzzle";
        public override int Order => 22;
        public override DemoCatalog.Entry Entry => new()
        {
            Id = "diorama-puzzle",
            Title = "Last Light",
            Description = "A seated, controller-free window puzzle, set against a Bombay rooftop.",
            Tagline = "Window puzzles",
            Icon = "arcade",
            Category = "arcade",
            Art = WorldBuilder.Tile("last-light-cover"),
            Tint = new Color(.74f, .49f, .25f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.Any },
        };

        public override void BuildScene(string folder)
        {
            var scene = DemoAssets.Environment();
            WorldBuilder.Sky(scene.transform, folder, WorldBuilder.Pano("marine-drive-dusk-rooftop"), -60f);
            var play = new GameObject("Last Light").AddComponent<DioramaPuzzle>();
            var mat = StereoBuilder.SaveAsset(new Material(DemoAssets.Unlit) { name = "Diorama unlit" }, folder + "/DioramaUnlit.mat");
            var serialized = new UnityEditor.SerializedObject(play);
            serialized.FindProperty("m_DioramaMaterial").objectReferenceValue = mat;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
