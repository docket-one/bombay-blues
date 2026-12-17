using BombayBlues.Experiences;
using CardboardXR.Demos;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    abstract class RooftopPracticeSetup : DemoSetup
    {
        protected abstract bool Hide { get; }
        public override DemoCatalog.Entry Entry => new()
        {
            Id = Hide ? "rooftop-hide" : "rooftop-tag",
            Title = Hide ? "Rooftop Hide & Seek" : "Rooftop Tag",
            Description = Hide ? "Find three hiding spots in a local 60-second practice round." :
                "Local practice: catch one runner three times in 60 seconds across nine roofs.",
            Tagline = Hide ? "Clue hunt" : "Chase the bot",
            Icon = "arcade",
            Category = "arcade",
            Art = WorldBuilder.Tile(Hide ? "rooftop-hide-cover" : "rooftop-tag-cover"),
            Tint = Hide ? new Color(.40f,.40f,.68f) : new Color(.21f,.64f,.56f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.Off },
        };
        public override void BuildScene(string folder)
        {
            var environment = DemoAssets.Environment();
            WorldBuilder.Sky(environment.transform, folder, WorldBuilder.Pano("marine-drive-night-rain"), -60f);
            var material = StereoBuilder.SaveAsset(new Material(DemoAssets.Unlit) { name = "Rooftop solid" }, folder + "/RooftopSolid.mat");
            var surface = new Material(DemoAssets.Unlit) { name = "Monsoon concrete" };
            surface.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BombayBlues/Art/Surfaces/monsoon-concrete.png"));
            var surfaceAsset = StereoBuilder.SaveAsset(surface, folder + "/MonsoonConcrete.mat");
            var game = new GameObject("Rooftop practice").AddComponent<RooftopTag>();
            var so = new SerializedObject(game);
            so.FindProperty("m_SolidMaterial").objectReferenceValue = material;
            so.FindProperty("m_HideAndSeek").boolValue = Hide;
            so.FindProperty("m_RoofMaterial").objectReferenceValue = surfaceAsset;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    sealed class RooftopTagSetup : RooftopPracticeSetup
    {
        protected override bool Hide => false;
        public override string Name => "RooftopTag";
        public override int Order => 23;
    }

    sealed class RooftopHideSetup : RooftopPracticeSetup
    {
        protected override bool Hide => true;
        public override string Name => "RooftopHide";
        public override int Order => 24;
    }
}
