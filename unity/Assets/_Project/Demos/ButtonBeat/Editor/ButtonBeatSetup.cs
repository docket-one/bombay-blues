using CardboardXR.ButtonBeat;
using CardboardXR.Demos;
using UnityEngine;

namespace ProjectBootstrap
{
    sealed class ButtonBeatSetup : DemoSetup
    {
        public override string Name => "ButtonBeat";
        public override int Order => 65;
        public override DemoCatalog.Entry Entry => new()
        {
            Id = "button-beat", Title = "Button Beat", Tagline = "Find your rhythm",
            Description = "Play a stationary, solo rhythm set with a controller or look and tap. Two short sets, a two-minute daily chart, and optional sound.",
            Icon = "arcade", Category = "arcade", Art = WorldBuilder.Tile("button-beat-cover"),
            Tint = new Color(.91f,.64f,.23f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.Off }
        };
        public override void BuildScene(string folder) => new GameObject("Button Beat").AddComponent<ButtonBeatGame>();
    }
}
