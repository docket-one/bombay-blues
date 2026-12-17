using BombayBlues.Experiences;
using CardboardXR.Demos;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectBootstrap
{
    // Skyline Pop: a dusk rooftop over Marine Drive (Codex's panorama), the city and a breeze as sound,
    // and the game (SkylinePop), which makes its balloons as it plays.
    class SkylinePopSetup : DemoSetup
    {
        public override string Name => "SkylinePop";
        public override int Order => 20;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "skyline-pop",
            Title = "Skyline Pop",
            Description = "Balloons rise over Marine Drive at dusk. Play untimed practice or a 60-second score chase. Aim and press A, use the viewer button, or use optional hands.",
            Tagline = "Balloon arcade",
            Icon = "arcade",
            Category = "arcade",
            Art = WorldBuilder.Tile("skyline-pop"),
            Tint = new Color(0.95f, 0.42f, 0.36f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.Any },
        };

        public override void BuildScene(string folder)
        {
            var environment = DemoAssets.Environment();
            WorldBuilder.Sky(environment.transform, folder, WorldBuilder.Pano("marine-drive-dusk-rooftop"), -60f);
            WorldBuilder.Ambience(environment.transform, 0f, 0.5f, 0f, 0.2f);

            var confetti = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Confetti" };
            confetti.SetColor("_BaseColor", Color.white);
            MakeAlphaBlended(confetti);
            StereoBuilder.SaveAsset(confetti, $"{folder}/Confetti.mat");

            var game = new GameObject("Skyline Pop").AddComponent<SkylinePop>();
            var serialized = new SerializedObject(game);
            serialized.FindProperty("m_BalloonShader").objectReferenceValue = Shader.Find("BombayBlues/Balloon");
            serialized.FindProperty("m_StringMaterial").objectReferenceValue = confetti;
            serialized.FindProperty("m_ConfettiMaterial").objectReferenceValue = confetti;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            // The balloon shader is found at runtime through this reference, so the build keeps it.
        }

        static void MakeAlphaBlended(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }
    }
}
