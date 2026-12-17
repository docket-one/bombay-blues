using BombayBlues.Experiences;
using CardboardXR.Demos;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Escape's places (Bible V3): each a Codex panorama, its sound, and a title card; the monsoon also has
    // rain falling round you. Listed on the launcher's Escape page, in Order.
    abstract class EscapeSetup : DemoSetup
    {
        protected abstract string Id { get; }
        protected abstract string Title { get; }
        protected abstract string Tagline { get; }
        protected abstract string Where { get; }
        protected abstract string Panorama { get; }
        protected abstract string Art { get; }
        protected abstract string[] Guide { get; }
        protected abstract int RestingPlace { get; }
        protected virtual float Yaw => 0f;
        protected virtual float Exposure => 1f;
        protected virtual (float rain, float surf, float wind) Sound => (0f, 0f, 0f);
        protected virtual bool Raining => false;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = Id,
            Title = Title,
            Description = $"{Title}: {Where}. {Tagline}.",
            Tagline = Tagline,
            Icon = "escape",
            Category = "escape",
            Art = WorldBuilder.Tile(Art),
            Tint = new Color(0.2f, 0.4f, 0.35f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.Off },
        };

        public override void BuildScene(string folder)
        {
            var environment = DemoAssets.Environment();
            WorldBuilder.Sky(environment.transform, folder, WorldBuilder.Pano(Panorama), Yaw, Exposure);
            BuildRestingEdge(environment.transform,folder,RestingPlace);
            var (rain, surf, wind) = Sound;
            var ambience = WorldBuilder.Ambience(environment.transform, rain, 0f, surf, wind);
            ParticleSystem particles = null;
            if (Raining)
                particles = Rain(environment.transform, folder);

            var demo = new GameObject("Escape").AddComponent<EscapeDemo>();
            var serialized = new SerializedObject(demo);
            serialized.FindProperty("m_Place").stringValue = Title;
            serialized.FindProperty("m_Where").stringValue = Where;
            serialized.FindProperty("m_Ambience").objectReferenceValue = ambience;
            serialized.FindProperty("m_Rain").objectReferenceValue = particles;
            var cues=serialized.FindProperty("m_Guide");
            cues.arraySize=Guide.Length;
            for(int i=0;i<Guide.Length;i++)cues.GetArrayElementAtIndex(i).stringValue=Guide[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildRestingEdge(Transform parent,string folder,int place)
        {
            float eye = WorldBuilder.EyeHeight;
            Color stone=place==0?new Color(.21f,.34f,.29f):place==1?new Color(.22f,.25f,.30f):new Color(.32f,.32f,.37f);
            Color edge=place==0?new Color(.40f,.50f,.40f):place==1?new Color(.40f,.43f,.48f):new Color(.55f,.50f,.50f);
            var foundation=WorldBuilder.Warm(folder,"Rest edge stone",stone,gloss:.21f,roughness:5f);
            var rim=WorldBuilder.Warm(folder,"Rest edge band",edge,gloss:.30f,roughness:4f);
            WorldBuilder.Shape("Arrival ledge",parent,WorldBuilder.Boxes(new[]
            {
                (new Vector3(0,-eye-.10f,-.20f),new Vector3(2.62f,.19f,2.08f),0f),
                (new Vector3(0,-eye-.17f,-1.36f),new Vector3(2.69f,.26f,.41f),0f),
            }),foundation,folder);
            WorldBuilder.Shape("Rear resting step",parent,WorldBuilder.Boxes(new[]
            {
                (new Vector3(0,-eye+.04f,-1.43f), new Vector3(2.34f,.09f,.54f),0f),
                (new Vector3(-.90f,-eye+.06f,-.84f),new Vector3(.064f,.058f,.78f),0f),
                (new Vector3(.90f,-eye+.06f,-.84f),new Vector3(.064f,.058f,.78f),0f),
            }),rim,folder);
        }


        // Rain round you: thin streaks falling from 6 m up over a 12 m square, stretched by their speed,
        // drawn additively so they catch the light faintly. About 1,100 a second at its heaviest.
        static ParticleSystem Rain(Transform parent, string folder)
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 6f, 0f);
            var system = go.AddComponent<ParticleSystem>();
            var main = system.main;
            main.loop = true;
            main.startLifetime = 1.1f;
            main.startSpeed = 0f;
            main.startSize = 0.012f;
            main.maxParticles = 1600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.55f, 0.6f, 0.7f, 1f);
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.6f, -0.3f);
            velocity.y = new ParticleSystem.MinMaxCurve(-10f, -8f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var emission = system.emission;
            emission.rateOverTime = 270f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(12f, 0.1f, 12f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1f;
            renderer.velocityScale = 0.05f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Rain" };
            material.SetColor("_BaseColor", new Color(0.32f, 0.34f, 0.38f, 1f));
            StereoBuilder.SaveAsset(material, $"{folder}/Rain.mat");
            DemoAssets.MakeAdditive(material);
            renderer.sharedMaterial = material;
            return system;
        }
    }

    class EscapeMonsoonSetup : EscapeSetup
    {
        public override string Name => "EscapeMonsoon";
        public override int Order => 30;
        protected override string Id => "escape-monsoon";
        protected override string Title => "Monsoon Ghats";
        protected override string Tagline => "Waterfalls in the Sahyadri rain";
        protected override string Where => "Western Ghats, Maharashtra";
        protected override string Panorama => "escape-monsoon-ghats";
        protected override string Art => "escape-monsoon";
        protected override int RestingPlace => 0;
        protected override string[] Guide => new[] {"Follow a pale ribbon of water toward the valley.","Find a ridge whose edge softens into mist.","Let your eyes rest on one patch of green."};
        protected override float Yaw => -55f;
        protected override (float rain, float surf, float wind) Sound => (0.85f, 0f, 0.25f);
        protected override bool Raining => true;
    }

    class EscapeBeachSetup : EscapeSetup
    {
        public override string Name => "EscapeBeach";
        public override int Order => 31;
        protected override string Id => "escape-beach";
        protected override string Title => "Starlit Beach";
        protected override string Tagline => "Waves under the Milky Way";
        protected override string Where => "Konkan coast at night";
        protected override string Panorama => "escape-starlit-beach";
        protected override string Art => "escape-beach";
        protected override int RestingPlace => 1;
        protected override string[] Guide => new[] {"Follow the pale edge where foam meets the dark shore.","Find a bright scatter of stars above the water.","Rest a moment on a quiet stretch of the horizon."};
        protected override float Yaw => 10f;
        protected override (float rain, float surf, float wind) Sound => (0f, 0.85f, 0.12f);
    }

    class EscapeHimalayaSetup : EscapeSetup
    {
        public override string Name => "EscapeHimalaya";
        public override int Order => 32;
        protected override string Id => "escape-himalaya";
        protected override string Title => "Himalaya Sunrise";
        protected override string Tagline => "Above the clouds at dawn";
        protected override string Where => "The high Himalaya";
        protected override string Panorama => "escape-himalaya-sunrise";
        protected override string Art => "escape-himalaya";
        protected override int RestingPlace => 2;
        protected override string[] Guide => new[] {"Look for a warm edge of sky above the darker peaks.","Trace a soft line where cloud meets a ridge.","Compare a nearby silhouette with a distant one."};
        protected override float Yaw => 20f;
        protected override (float rain, float surf, float wind) Sound => (0f, 0f, 0.6f);
    }
}
