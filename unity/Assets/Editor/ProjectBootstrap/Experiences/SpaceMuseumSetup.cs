using BombayBlues.Experiences;
using CardboardXR.Demos;
using UnityEngine;

namespace ProjectBootstrap
{
    sealed class SpaceMuseumSetup : DemoSetup
    {
        public override string Name => "SpaceMuseum";
        public override int Order => 45;
        public override DemoCatalog.Entry Entry => new()
        {
            Id = SpaceMuseum.Id, Title = "Space Museum",
            Description = "A seated night gallery: explore Apollo 11, Webb and Perseverance, then collect three research stamps.",
            Tagline = "Space missions",
            Icon = "sparkles", Category = "arcade",
            Art = WorldBuilder.Tile("space-museum-cover"),
            Tint = new Color(.32f,.69f,.93f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.Off }
        };
        public override void BuildScene(string folder) =>
            new GameObject("Space Museum").AddComponent<SpaceMuseum>();
    }
}
