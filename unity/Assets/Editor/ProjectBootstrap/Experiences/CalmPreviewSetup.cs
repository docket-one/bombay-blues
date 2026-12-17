using System.Collections.Generic;
using BombayBlues.Calm;
using CardboardXR.Demos;
using UnityEngine;

namespace ProjectBootstrap
{
    class CalmPreviewSetup : DemoSetup
    {
        public override string Name => "CalmPreview";
        public override int Order => 58;
        public override DemoCatalog.Entry Entry => new()
        {
            Id = "calm-preview", Title = "Calm Garden", Tagline = "A quiet moment, at your pace",
            Description = "Choose a rhythm and a length, or simply watch the light. Seated, offline, and easy to leave.",
            Icon = "escape", Category = "escape", Art = WorldBuilder.Tile("calm-cover"),
            Tint = new Color(0.5f, 0.76f, 0.69f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.Off },
        };

        public override void BuildScene(string folder)
        {
            var environment = DemoAssets.Environment();
            WorldBuilder.Sky(environment.transform, folder, WorldBuilder.Pano("escape-starlit-beach"), 0f);
            WorldBuilder.Ambience(environment.transform, 0f, 0.5f, 0f, 0.2f);
            var root = new GameObject("Calm Garden");
            var data = ScriptableObject.CreateInstance<CalmPackData>();
            data.patterns = new List<BreathPattern> { BreathPattern.Even, BreathPattern.Unwind };
            data.gardenStages = 7;
            StereoBuilder.SaveAsset(data, folder + "/CalmPackData.asset");
            var garden = new GameObject("Sea Glass Garden").AddComponent<GardenView>();
            garden.transform.SetParent(root.transform, false);
            var glass = WorldBuilder.Warm(folder, "Sea Glass", new Color(0.24f, 0.53f, 0.48f), gloss: 0.42f, roughness: 3f);
            var steps = new List<Transform>();
            for (int i = 0; i < data.gardenStages; i++)
            {
                var pebble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pebble.name = "Sea Glass " + (i + 1);
                pebble.transform.SetParent(garden.transform, false);
                pebble.transform.localPosition = new Vector3(0.30f + i * 0.12f, 0.48f + (i % 3) * 0.07f, 2.15f + i * 0.04f);
                pebble.transform.localScale = new Vector3(0.11f, 0.18f, 0.09f);
                pebble.GetComponent<Renderer>().sharedMaterial = glass;
                Object.DestroyImmediate(pebble.GetComponent<Collider>());
                steps.Add(pebble.transform);
            }
            garden.SetSteps(steps);
            var world = root.AddComponent<CalmWorld>();
            world.Configure(data, garden, "Calm Garden", "A quiet moment, at your pace");
            root.AddComponent<CalmDemo>().Configure(world);
        }
    }
}
