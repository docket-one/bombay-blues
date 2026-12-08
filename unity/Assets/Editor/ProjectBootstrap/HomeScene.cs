using System.Collections.Generic;
using UnityEngine;

namespace ProjectBootstrap
{
    // Home: the monsoon penthouse over Marine Drive (Bible V3 BB-01, docs/design.md 3.3 and 4.2). You sit
    // in a warm, low-lit lounge; ahead and to the sides a floor-to-ceiling window curves round you, rain
    // running down it, and beyond it the Queen's Necklace at night (Codex's panorama). Behind you, a
    // warm wall. Built from a few simple shapes so the view carries the room and the phone keeps 60 Hz:
    //   the panorama sphere; a polished stone floor that reflects the city; a rug; a timber ceiling with
    //   an amber cove light round its edge; bronze mullions and an outside rail; the rain glass; two floor
    //   lamps; a low bronze table; rain and the city as sound.
    // About 14 draw calls and 6k triangles. Under passthrough ("Your room") the Environment hides.
    internal static class HomeScene
    {
        // Codex's view is turned so the skyline is ahead and the Necklace curves away to the right.
        internal const string Panorama = "marine-drive-night-rain";
        internal const float PanoramaYaw = 20f;

        const float k_GlassRadius = 3.4f;
        const float k_GlassFrom = -115f;
        const float k_GlassTo = 115f;
        const float k_Ceiling = 1.65f;

        internal static void Build(string folder)
        {
            var environment = DemoAssets.Environment();
            var root = environment.transform;
            var floorY = -WorldBuilder.EyeHeight;
            var pano = WorldBuilder.Pano(Panorama);
            WorldBuilder.Sky(root, folder, pano, PanoramaYaw);

            var stone = WorldBuilder.Warm(folder, "Stone Floor", new Color(0.16f, 0.13f, 0.11f), gloss: 0.55f, roughness: 2.5f,
                reflection: pano, reflectionYaw: PanoramaYaw);
            var rug = WorldBuilder.Warm(folder, "Rug", new Color(0.42f, 0.26f, 0.18f));
            var timber = WorldBuilder.Warm(folder, "Timber", new Color(0.22f, 0.15f, 0.10f));
            var plaster = WorldBuilder.Warm(folder, "Plaster", new Color(0.46f, 0.36f, 0.27f));
            var bronze = WorldBuilder.Warm(folder, "Bronze", new Color(0.30f, 0.21f, 0.13f), gloss: 0.35f, roughness: 3f,
                reflection: pano, reflectionYaw: PanoramaYaw);
            var cove = WorldBuilder.Warm(folder, "Cove Light", Color.black, emission: new Color(1.0f, 0.62f, 0.28f));
            var shade = WorldBuilder.Warm(folder, "Lamp Shade", new Color(0.3f, 0.2f, 0.1f), emission: new Color(1.0f, 0.74f, 0.42f));

            var rain = new Material(Shader.Find("BombayBlues/RainGlass")) { name = "Rain Glass" };
            var glassLength = Mathf.Deg2Rad * (k_GlassTo - k_GlassFrom) * k_GlassRadius;
            rain.SetFloat("_Width", glassLength);
            rain.SetFloat("_Height", k_Ceiling - floorY);
            StereoBuilder.SaveAsset(rain, $"{folder}/Rain Glass.mat");

            // The floor and rug; the floor reaches past the glass to the terrace edge.
            WorldBuilder.Shape("Floor", root, WorldBuilder.Ring(0f, 4.2f, floorY, 64), stone, folder);
            WorldBuilder.Shape("Rug", root, WorldBuilder.Ring(0f, 1.5f, floorY + 0.006f, 48), rug, folder);
            // Ceiling, its edge trimmed in a glowing cove where it meets the glass.
            WorldBuilder.Shape("Ceiling", root, WorldBuilder.Ring(0f, 4.2f, k_Ceiling, 48, faceUp: false), timber, folder);
            WorldBuilder.Shape("Cove", root, WorldBuilder.Band(k_GlassRadius - 0.25f, k_Ceiling - 0.08f, k_Ceiling, k_GlassFrom, k_GlassTo, 48),
                cove, folder);
            // The wall behind, where the glass stops.
            WorldBuilder.Shape("Back Wall", root, WorldBuilder.Band(k_GlassRadius, floorY, k_Ceiling, k_GlassTo, 360f + k_GlassFrom, 24),
                plaster, folder);

            // Mullions every 23 degrees, a sill along the glass's foot and a transom at door height.
            var bars = new List<(Vector3, Vector3, float)>();
            for (var yaw = k_GlassFrom; yaw <= k_GlassTo + 0.1f; yaw += 23f)
                bars.Add((WorldBuilder.At(yaw, k_GlassRadius + 0.02f, (floorY + k_Ceiling) / 2f), new Vector3(0.07f, k_Ceiling - floorY, 0.1f), yaw));
            const float segment = 5f;
            for (var yaw = k_GlassFrom; yaw < k_GlassTo; yaw += segment)
            {
                var mid = yaw + segment / 2f;
                var chord = 2f * k_GlassRadius * Mathf.Sin(segment / 2f * Mathf.Deg2Rad) + 0.01f;
                bars.Add((WorldBuilder.At(mid, k_GlassRadius, floorY + 0.06f), new Vector3(chord, 0.12f, 0.16f), mid));
                bars.Add((WorldBuilder.At(mid, k_GlassRadius, k_Ceiling - 0.55f), new Vector3(chord, 0.04f, 0.06f), mid));
                // The terrace rail outside, a metre above the floor.
                bars.Add((WorldBuilder.At(mid, k_GlassRadius + 0.7f, floorY + 1.0f), new Vector3(chord * 1.2f, 0.035f, 0.05f), mid));
            }
            for (var yaw = k_GlassFrom; yaw <= k_GlassTo + 0.1f; yaw += 11.5f)
                bars.Add((WorldBuilder.At(yaw, k_GlassRadius + 0.7f, floorY + 0.5f), new Vector3(0.03f, 1.0f, 0.03f), yaw));
            WorldBuilder.Shape("Mullions And Rail", root, WorldBuilder.Boxes(bars), bronze, folder);

            WorldBuilder.Shape("Rain Glass", root,
                WorldBuilder.Band(k_GlassRadius - 0.01f, floorY, k_Ceiling, k_GlassFrom, k_GlassTo, 64), rain, folder);

            // Two floor lamps either side, a low table ahead under the launcher's eye line.
            foreach (var (name, yaw) in new[] { ("Lamp Left", -62f), ("Lamp Right", 62f) })
            {
                var lamp = new GameObject(name).transform;
                lamp.SetParent(root, false);
                lamp.localPosition = WorldBuilder.At(yaw, 2.5f, floorY);
                var pole = WorldBuilder.Shape($"{name} Pole", lamp, WorldBuilder.Cylinder(0.018f, 1.45f, 12), bronze, folder);
                pole.transform.localPosition = new Vector3(0f, 0.725f, 0f);
                var foot = WorldBuilder.Shape($"{name} Foot", lamp, WorldBuilder.Cylinder(0.16f, 0.03f), bronze, folder);
                foot.transform.localPosition = new Vector3(0f, 0.015f, 0f);
                var top = WorldBuilder.Shape($"{name} Shade", lamp, WorldBuilder.Cylinder(0.21f, 0.28f), shade, folder);
                top.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            }
            var table = WorldBuilder.Shape("Table", root, WorldBuilder.Cylinder(0.55f, 0.04f, 40), bronze, folder);
            table.transform.localPosition = WorldBuilder.At(0f, 1.7f, floorY + 0.38f);
            var tableBase = WorldBuilder.Shape("Table Base", root, WorldBuilder.Cylinder(0.22f, 0.36f, 24), timber, folder);
            tableBase.transform.localPosition = WorldBuilder.At(0f, 1.7f, floorY + 0.18f);

            WorldBuilder.Lamps(root,
                ("Left Lamp", WorldBuilder.At(-62f, 2.5f, floorY + 1.5f), new Color(1.5f, 0.95f, 0.5f), 3.2f, 0.03f),
                ("Right Lamp", WorldBuilder.At(62f, 2.5f, floorY + 1.5f), new Color(1.5f, 0.95f, 0.5f), 3.2f, 0.03f),
                ("Cove", new Vector3(0f, k_Ceiling - 0.1f, 1.2f), new Color(0.6f, 0.38f, 0.2f), 4.5f, 0f),
                ("Behind", WorldBuilder.At(180f, 2.4f, 0.6f), new Color(0.9f, 0.55f, 0.3f), 3.5f, 0f));

            WorldBuilder.Ambience(root, 0.75f, 0.55f);
        }
    }
}
