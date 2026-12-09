using BombayBlues.Experiences;
using BombayBlues.Input;
using CardboardXR.Demos;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectBootstrap
{
    // Hand lessons (design.md 8, step 9): a calm starlit beach, an orb to point at, pinch and drag, a
    // ring to drop it in, and the ghost hand: XR Hands' right hand model (as your own hand is drawn),
    // posed by BBGhostHand. Opened from Quick settings → Gestures, not from a launcher tile.
    class HandLessonsSetup : DemoSetup
    {
        public override string Name => "HandLessons";
        public override int Order => 90;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = HandLessons.Id,
            Title = "Hand lessons",
            Description = "Every hand gesture, shown by a ghost hand and practised on a live target.",
            Tagline = "Learn the gestures",
            Icon = "hand",
            // Not in any launcher row: Quick settings opens it. The tile art is never shown.
            Category = "lessons",
            Art = WorldBuilder.Tile("settings"),
            Tint = new Color(0.95f, 0.66f, 0.24f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.On },
        };

        public override void BuildScene(string folder)
        {
            var environment = DemoAssets.Environment();
            WorldBuilder.Sky(environment.transform, folder, WorldBuilder.Pano("escape-starlit-beach"), 0f);
            WorldBuilder.Ambience(environment.transform, 0f, 0f, 0.5f, 0.1f);

            var spark = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Spark" };
            spark.SetColor("_BaseColor", Color.white);
            DemoAssets.MakeAdditive(spark);
            StereoBuilder.SaveAsset(spark, $"{folder}/Spark.mat");

            var lessons = new GameObject("Hand Lessons").AddComponent<HandLessons>();

            var glow = new Material(Shader.Find("BombayBlues/Balloon")) { name = "Orb" };
            glow.SetColor("_Color", new Color(0.95f, 0.66f, 0.24f));
            glow.SetFloat("_Glow", 1f);
            StereoBuilder.SaveAsset(glow, $"{folder}/Orb.mat");
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "Orb";
            orb.transform.SetParent(lessons.transform, false);
            orb.transform.localScale = Vector3.one * 0.16f;
            var orbRenderer = orb.GetComponent<MeshRenderer>();
            orbRenderer.sharedMaterial = glow;
            orbRenderer.shadowCastingMode = ShadowCastingMode.Off;

            // The drop ring faces you: its mesh faces up, turned to face back along the view.
            var ring = new GameObject("Ring");
            ring.transform.SetParent(lessons.transform, false);
            var ringMaterial = new Material(Shader.Find("BombayBlues/Balloon")) { name = "Ring" };
            ringMaterial.SetColor("_Color", new Color(0.97f, 0.95f, 0.93f));
            ringMaterial.SetFloat("_Glow", 0.6f);
            StereoBuilder.SaveAsset(ringMaterial, $"{folder}/Ring.mat");
            var ringShape = WorldBuilder.Shape("Ring Shape", ring.transform, WorldBuilder.Ring(0.11f, 0.13f, 0f, 48), ringMaterial, folder);
            ringShape.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ghost = Ghost(lessons.transform, folder);

            var serialized = new SerializedObject(lessons);
            serialized.FindProperty("m_Ghost").objectReferenceValue = ghost;
            serialized.FindProperty("m_Orb").objectReferenceValue = orb.transform;
            serialized.FindProperty("m_Ring").objectReferenceValue = ring.transform;
            serialized.FindProperty("m_SparkMaterial").objectReferenceValue = spark;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // The ghost: XR Hands' right hand model in the hand's own look (BombayBlues/Hand), fainter.
        internal static BBGhostHand Ghost(Transform parent, string folder)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/BombayBlues/Art/Hands/BBHand.shader");
            var material = new Material(shader) { name = "Ghost Hand" };
            StereoBuilder.SaveAsset(material, $"{folder}/Ghost Hand.mat");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BombayBlues/Art/Hands/RightHand.fbx");
            var root = new GameObject("Ghost Hand");
            root.transform.SetParent(parent, false);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            var renderer = instance.GetComponentInChildren<SkinnedMeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.updateWhenOffscreen = true;
            var ghost = root.AddComponent<BBGhostHand>();
            var serialized = new SerializedObject(ghost);
            serialized.FindProperty("m_Renderer").objectReferenceValue = renderer;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return ghost;
        }
    }
}
