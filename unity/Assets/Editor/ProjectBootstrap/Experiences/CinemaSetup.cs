using System.Collections.Generic;
using BombayBlues.Experiences;
using CardboardXR.Demos;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Cinema: a private theatre (the Cinema tile's room): dark fabric walls in a ring, a carpeted floor,
    // a ceiling of tiny lights, a row of leather recliners ahead and one either side of you. The screen is
    // made by CinemaDemo, which sizes it to the film; the screen's colour lights the room through the
    // first lamp.
    class CinemaSetup : DemoSetup
    {
        public override string Name => "Cinema";
        public override int Order => 10;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "cinema",
            Title = "Cinema",
            Description = "Your own videos on a curved IMAX-size screen in a private theatre, in 2D or 3D.",
            Tagline = "Your videos, IMAX-size",
            Icon = "cinema",
            Category = "cinema",
            Art = WorldBuilder.Tile("cinema"),
            Tint = new Color(0.55f, 0.25f, 0.2f),
            // No hand model while a film plays would save heat, but the controls are by hand: hands on.
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.On },
        };

        public override void BuildScene(string folder)
        {
            var environment = DemoAssets.Environment();
            var root = environment.transform;
            var floorY = -WorldBuilder.EyeHeight + 0.25f;
            var carpet = WorldBuilder.Warm(folder, "Carpet", new Color(0.16f, 0.07f, 0.06f));
            var fabric = WorldBuilder.Warm(folder, "Wall Fabric", new Color(0.12f, 0.08f, 0.07f));
            var ceiling = WorldBuilder.Warm(folder, "Ceiling", new Color(0.05f, 0.04f, 0.04f));
            var leather = WorldBuilder.Warm(folder, "Leather", new Color(0.36f, 0.16f, 0.09f));
            var stepLight = WorldBuilder.Warm(folder, "Step Light", Color.black, emission: new Color(0.9f, 0.5f, 0.22f));
            var stars = WorldBuilder.Warm(folder, "Ceiling Stars", Color.black, emission: new Color(1f, 0.86f, 0.7f));

            WorldBuilder.Shape("Floor", root, WorldBuilder.Ring(0f, 9.5f, floorY, 64), carpet, folder);
            WorldBuilder.Shape("Walls", root, WorldBuilder.Band(9.5f, floorY, 6f, 0f, 360f, 64), fabric, folder);
            WorldBuilder.Shape("Ceiling", root, WorldBuilder.Ring(0f, 9.5f, 6f, 64, faceUp: false), ceiling, folder);
            // Step lights along the floor's edge, and the ceiling's tiny lights, scattered (seeded, so every
            // build matches).
            var random = new System.Random(11);
            var points = new List<(Vector3, Vector3, float)>();
            for (var i = 0; i < 160; i++)
            {
                var angle = (float)random.NextDouble() * 360f;
                var radius = Mathf.Sqrt((float)random.NextDouble()) * 9f;
                points.Add((WorldBuilder.At(angle, radius, 5.98f), Vector3.one * 0.025f, 0f));
            }
            WorldBuilder.Shape("Star Ceiling", root, WorldBuilder.Boxes(points), stars, folder);
            var steps = new List<(Vector3, Vector3, float)>();
            for (var yaw = -150f; yaw <= 150f; yaw += 10f)
                steps.Add((WorldBuilder.At(yaw, 9.3f, floorY + 0.05f), new Vector3(0.3f, 0.02f, 0.02f), yaw));
            WorldBuilder.Shape("Step Lights", root, WorldBuilder.Boxes(steps), stepLight, folder);

            // Recliners: one either side of you, and a row ahead and below, so the screen reads big.
            var seats = new List<(Vector3, Vector3, float)>();
            void Recliner(Vector3 at, float yaw)
            {
                var forward = Quaternion.Euler(0f, yaw, 0f);
                seats.Add((at + forward * new Vector3(0f, 0.22f, 0f), new Vector3(0.7f, 0.22f, 0.75f), yaw));
                seats.Add((at + forward * new Vector3(0f, 0.62f, -0.36f), new Vector3(0.7f, 0.8f, 0.16f), yaw));
                seats.Add((at + forward * new Vector3(-0.4f, 0.42f, 0f), new Vector3(0.12f, 0.42f, 0.8f), yaw));
                seats.Add((at + forward * new Vector3(0.4f, 0.42f, 0f), new Vector3(0.12f, 0.42f, 0.8f), yaw));
            }
            Recliner(new Vector3(-0.95f, floorY, -0.1f), 0f);
            Recliner(new Vector3(0.95f, floorY, -0.1f), 0f);
            for (var x = -2.7f; x <= 2.71f; x += 0.95f)
                Recliner(new Vector3(x, floorY - 0.45f, 1.5f), 0f);
            WorldBuilder.Shape("Recliners", root, WorldBuilder.Boxes(seats), leather, folder);

            var lamps = WorldBuilder.Lamps(root,
                ("Screen Light", new Vector3(0f, 1f, 6.5f), new Color(0.5f, 0.32f, 0.2f), 11f, 0f),
                ("Back Glow", new Vector3(0f, 1.5f, -6f), new Color(0.25f, 0.12f, 0.06f), 7f, 0f));

            var cinema = new GameObject("Cinema").AddComponent<CinemaDemo>();
            var serialized = new SerializedObject(cinema);
            serialized.FindProperty("m_ScreenShader").objectReferenceValue = Shader.Find("BombayBlues/Screen");
            serialized.FindProperty("m_Lamps").objectReferenceValue = lamps;
            serialized.FindProperty("m_Room").objectReferenceValue = environment;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
