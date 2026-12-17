using UnityEngine;
using CardboardXR.Demos;
using BombayBlues.Experiences;
namespace ProjectBootstrap
{
    abstract class BayGamesSetup : DemoSetup
    {
        protected abstract bool Echo {get;}
        public override string Name=>Echo?"BayEcho":"OrbitKeeper";
        public override int Order=>Echo?27:28;
        public override DemoCatalog.Entry Entry=>new()
        {
            Id=Echo?"bay-echo":"orbit-keeper",Title=Echo?"Bay Echo":"Orbit Keeper",
            Description=Echo?"Watch the lights over Marine Drive and repeat their sequence.":"Keep the moving pearl inside your ring for thirty seconds.",
            Tagline=Echo?"Remember the lights":"Follow the pearl", Icon="arcade", Category="arcade",
            Art=WorldBuilder.Tile("arcade"),Tint=Echo?new Color(1,.66f,.28f):new Color(.25f,.85f,.8f),
            Requirements=new DemoRequirements{SixDof=Need.Off,Passthrough=Need.Off,Hands=Need.On}
        };
        public override void BuildScene(string folder)
        {
            var env=DemoAssets.Environment();
            WorldBuilder.Sky(env.transform,folder,WorldBuilder.Pano("marine-drive-dusk-rooftop"),-60f);
            WorldBuilder.Ambience(env.transform,0,.3f,0,.15f);
            var game=new GameObject(Name).AddComponent<BayGames>();
            game.echo=Echo;
            game.unlit=Shader.Find("Universal Render Pipeline/Unlit");
            if(game.unlit==null)throw new System.InvalidOperationException("Bay Games requires URP Unlit");
        }
    }
    sealed class BayEchoSetup:BayGamesSetup {protected override bool Echo=>true;}
    sealed class OrbitKeeperSetup:BayGamesSetup {protected override bool Echo=>false;}
}
