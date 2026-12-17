using BombayBlues.Experiences;
using CardboardXR.Demos;
using UnityEngine;
using UnityEditor;

namespace ProjectBootstrap
{
    sealed class DroneSoloSetup : DemoSetup
    {
        public override string Name => "DroneSolo";
        public override int Order => 29;
        public override DemoCatalog.Entry Entry => new()
        {
            Id = "drone-racer-solo", Title = "Drone Racer", Description = "Virtual miniature drone time trials from a fixed harbour hangar seat. Gamepad racing, no-pad exhibition and local ghost replay.",
            Tagline = "3 timed circuits", Icon = "arcade", Category = "arcade",
            Art = WorldBuilder.Tile("drone-racer-cover"), Tint = new Color(.86f,.58f,.27f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.Off }
        };
        public override void BuildScene(string folder)
        {
            var race = new GameObject("Harbour Freight").AddComponent<DroneSolo>();
            var config = new SerializedObject(race);
            config.FindProperty("m_HangarShader").objectReferenceValue = Shader.Find("Universal Render Pipeline/Lit");
            config.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
