using BombayBlues.Experiences;
using BombayBlues.Input;
using CardboardXR.Demos;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectBootstrap
{
    // Lantern Range (design.md 6, "First prop game"): the Skyline Pop rooftop at dusk, sky lanterns over
    // the bay, and a blaster on a stand within reach. The blaster is ours, made from simple shapes in the
    // Warm look (a Bombay Night body, a brass muzzle, an amber light strip that glows while it waits on
    // its stand); its origin is the handle, where the hand's grip pose holds it.
    class LanternRangeSetup : DemoSetup
    {
        public override string Name => "LanternRange";
        public override int Order => 25;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "lantern-range",
            Title = "Lantern Range",
            Description = "Sky lanterns drift up over Marine Drive at dusk. Pick up the blaster, aim with your hand and squeeze to light them up: 60 seconds, combos up to x5.",
            Tagline = "Light up the lanterns",
            Icon = "arcade",
            Category = "arcade",
            // Shortcut: the Arcade category's art until Codex paints this game's own tile.
            Art = WorldBuilder.Tile("arcade"),
            Tint = new Color(0.95f, 0.66f, 0.24f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.On },
        };

        public override void BuildScene(string folder)
        {
            var environment = DemoAssets.Environment();
            WorldBuilder.Sky(environment.transform, folder, WorldBuilder.Pano("marine-drive-dusk-rooftop"), -60f);
            WorldBuilder.Ambience(environment.transform, 0f, 0.5f, 0f, 0.2f);
            // A warm key light over the stand, so the blaster reads as an object in the dusk.
            WorldBuilder.Lamps(environment.transform,
                ("Key", new Vector3(0.5f, 2.3f, 0.9f), new Color(1f, 0.8f, 0.6f), 3.5f, 0f),
                ("Bay", new Vector3(0f, 0.5f, 6f), new Color(0.5f, 0.55f, 0.8f), 8f, 0f));

            var spark = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Spark" };
            spark.SetColor("_BaseColor", Color.white);
            Additive(spark);
            StereoBuilder.SaveAsset(spark, $"{folder}/Spark.mat");
            var bolt = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Bolt" };
            bolt.SetColor("_BaseColor", Color.white);
            Additive(bolt);
            StereoBuilder.SaveAsset(bolt, $"{folder}/Bolt.mat");

            var game = new GameObject("Lantern Range").AddComponent<LanternRange>();
            var (blaster, muzzle, glow) = Blaster(game.transform, folder);
            var stand = Stand(game.transform, folder);
            var serialized = new SerializedObject(game);
            serialized.FindProperty("m_LanternShader").objectReferenceValue = Shader.Find("BombayBlues/Balloon");
            serialized.FindProperty("m_SparkMaterial").objectReferenceValue = spark;
            serialized.FindProperty("m_BoltMaterial").objectReferenceValue = bolt;
            serialized.FindProperty("m_Blaster").objectReferenceValue = blaster;
            serialized.FindProperty("m_Muzzle").objectReferenceValue = muzzle;
            serialized.FindProperty("m_BlasterGlow").objectReferenceValue = glow;
            serialized.FindProperty("m_Stand").objectReferenceValue = stand;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // The blaster, about 24 cm long: origin at the handle, barrel along +Z, top along +Y.
        static (BBGrabbable blaster, Transform muzzle, Renderer glow) Blaster(Transform parent, string folder)
        {
            var root = new GameObject("Blaster");
            root.transform.SetParent(parent, false);
            var body = WorldBuilder.Warm(folder, "Blaster Body", new Color(0.13f, 0.16f, 0.24f), gloss: 0.35f, roughness: 3f);
            var brass = WorldBuilder.Warm(folder, "Blaster Brass", new Color(0.78f, 0.6f, 0.34f), gloss: 0.6f, roughness: 2f);
            var grip = WorldBuilder.Warm(folder, "Blaster Grip", new Color(0.24f, 0.17f, 0.13f), roughness: 6f);
            var glowMaterial = new Material(Shader.Find("BombayBlues/Balloon")) { name = "Blaster Glow" };
            glowMaterial.SetColor("_Color", new Color(1f, 0.7f, 0.32f));
            glowMaterial.SetFloat("_Glow", 1f);
            StereoBuilder.SaveAsset(glowMaterial, $"{folder}/Blaster Glow.mat");

            WorldBuilder.Shape("Blaster Frame", root.transform, WorldBuilder.Boxes(new[]
            {
                (new Vector3(0f, 0.055f, 0.06f), new Vector3(0.046f, 0.05f, 0.19f), 0f),
                (new Vector3(0f, 0.03f, -0.035f), new Vector3(0.04f, 0.03f, 0.05f), 0f),
            }), body, folder);
            var handle = WorldBuilder.Shape("Blaster Handle", root.transform, WorldBuilder.Boxes(new[]
            {
                (new Vector3(0f, 0f, 0f), new Vector3(0.034f, 0.095f, 0.042f), 0f),
            }), grip, folder);
            handle.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            var barrel = WorldBuilder.Shape("Blaster Barrel", root.transform, WorldBuilder.Cylinder(0.016f, 0.07f, 16), brass, folder);
            barrel.transform.localPosition = new Vector3(0f, 0.058f, 0.185f);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var strip = WorldBuilder.Shape("Blaster Light", root.transform, WorldBuilder.Boxes(new[]
            {
                (new Vector3(0f, 0.081f, 0.07f), new Vector3(0.02f, 0.006f, 0.13f), 0f),
            }), glowMaterial, folder);

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = new Vector3(0f, 0.058f, 0.225f);

            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.04f, 0.08f);
            collider.size = new Vector3(0.07f, 0.13f, 0.27f);
            var rigidbody = root.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            rigidbody.useGravity = true;
            rigidbody.mass = 0.6f;
            rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            var grabbable = root.AddComponent<BBGrabbable>();
            grabbable.Configure(snapToGrip: true, Vector3.zero, Vector3.zero, pinchRadius: 0f);
            return (grabbable, muzzle, strip.GetComponent<Renderer>());
        }

        // The stand: a brass-ringed dark pedestal on a slim pole down to the roof.
        static Transform Stand(Transform parent, string folder)
        {
            var root = new GameObject("Blaster Stand");
            root.transform.SetParent(parent, false);
            var dark = WorldBuilder.Warm(folder, "Stand", new Color(0.1f, 0.11f, 0.15f), gloss: 0.2f, roughness: 4f);
            var brass = WorldBuilder.Warm(folder, "Stand Brass", new Color(0.78f, 0.6f, 0.34f), gloss: 0.6f, roughness: 2f);
            var top = WorldBuilder.Shape("Stand Top", root.transform, WorldBuilder.Cylinder(0.09f, 0.025f, 32), dark, folder);
            top.transform.localPosition = Vector3.zero;
            var rim = WorldBuilder.Shape("Stand Rim", root.transform, WorldBuilder.Cylinder(0.094f, 0.008f, 32), brass, folder);
            rim.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            var pole = WorldBuilder.Shape("Stand Pole", root.transform, WorldBuilder.Cylinder(0.018f, 1.2f, 16), dark, folder);
            pole.transform.localPosition = new Vector3(0f, -0.61f, 0f);
            return root.transform;
        }

        static void Additive(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }
    }
}
