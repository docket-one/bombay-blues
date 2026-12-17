using CardboardXR.Clubhouse;
using CardboardXR.Demos;
using UnityEngine;
namespace ProjectBootstrap
{
    sealed class ClubhouseSetup : DemoSetup
    {
        public override string Name=>"Clubhouse";
        public override int Order=>70;
        public override DemoCatalog.Entry Entry=>new()
        {
            Id="clubhouse",Title="Clubhouse",Description="An offline solo lounge: Bombay quiz and daily memory tables, with personal bests on this device.",
            Tagline="Quiz and memory", Icon="arcade",Category="arcade",Art=WorldBuilder.Tile("clubhouse-cover"),
            Tint=new Color(.20f,.62f,.53f),
            Requirements=new DemoRequirements{SixDof=Need.Off,Passthrough=Need.Off,Hands=Need.Off}
        };
        public override void BuildScene(string folder)=>new GameObject("Clubhouse").AddComponent<ClubhouseGame>();
    }
}
