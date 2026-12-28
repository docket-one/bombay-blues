using System;
using System.Collections.Generic;
using BombayBlues.Experiences;
using UnityEngine;
using Random = System.Random;

namespace ProjectBootstrap
{
    // Himalaya Sunrise: a stone terrace beside a small chorten, above a sea of cloud as the sun clears the
    // range. All round, snow peaks with bare rock where it's steep; near, a dry-stone wall, prayer flags in
    // the wind, a butter lamp, drifting snow and a monastery bell to ring. Distances are a quarter of the
    // real ones: past a hundred metres two eyes can't tell, and the far clip plane is 1 km.
    class EscapeHimalayaSetup : EscapeSetup, IPosedShots
    {
        public override string Name => "EscapeHimalaya";
        public override int Order => 32;
        protected override string Id => "escape-himalaya";
        protected override string Title => "Himalaya Sunrise";
        protected override string Tagline => "Above the clouds at dawn";
        protected override string Where => "The high Himalaya";
        protected override string Art => "escape-himalaya";
        protected override string Hint => "Reach out and ring the bell.";
        protected override string[] Guide => new[] {"Look for a warm edge of light on the highest snow.","Ring the bell and listen until it is gone.","Watch the cloud move between the ridges."};
        protected override (float rain, float surf, float wind) Sound => (0f, 0f, 0.6f);

        const float k_Eye = WorldBuilder.EyeHeight;
        const float k_Cloud = -34f;
        static readonly Vector3 k_Lamp = new(-0.80f, -k_Eye + 0.42f, 1.10f);
        static readonly Vector3 k_Chorten = new(-3.4f, -k_Eye, 3.3f);

        protected override EscapeLife BuildPlace(Transform parent, string folder)
        {
            var light = new GameObject("Light").AddComponent<EscapeLight>();
            light.transform.SetParent(parent, false);
            light.Detail = NatureKit.Detail();
            light.SunDirection = NatureKit.Toward(38f, 11f);
            light.SunRadius = 1.1f;
            light.Sun = new Color(1.12f, 0.62f, 0.33f);
            light.Zenith = new Color(0.060f, 0.135f, 0.31f);
            light.Horizon = new Color(0.50f, 0.40f, 0.42f);
            light.Glow = new Color(0.95f, 0.46f, 0.17f);
            light.Bounce = new Color(0.17f, 0.17f, 0.24f);
            light.Haze = 0.00095f;
            light.HazeFall = 0.006f;
            light.Stars = 0f;
            light.Cloud = 0.30f;
            light.Fog = new Vector4(k_Cloud - 1f, 15f, 30f, 1f);
            light.FogColor = new Color(0.46f, 0.43f, 0.53f);
            light.FirePosition = k_Lamp + Vector3.up * 0.14f;
            light.FireReach = 2.4f;
            light.Fire = new Color(0.30f, 0.13f, 0.04f);
            light.Apply();
            NatureKit.Sky(parent, folder, new Color(0.95f, 0.62f, 0.48f), new Color(0.34f, 0.30f, 0.42f), Vector3.up);

            var ground = NatureKit.Material("Ground", "BombayBlues/Nature Ground", folder);
            ground.SetColor("_Steep", new Color(0.15f, 0.13f, 0.125f));
            ground.SetFloat("_SteepFrom", 0.50f);
            ground.SetFloat("_Relief", 1.0f);
            ground.SetFloat("_Scale", 0.16f);
            ground.SetFloat("_Shine", 0.8f);
            NatureKit.Place("Mountains", parent, NatureKit.Ground(300, 900f, 0.041f, Land, LandColor), ground, folder);
            var clouds = NatureKit.Material("Cloud sea", "BombayBlues/Nature Clouds", folder);
            NatureKit.Place("Cloud sea", parent, CloudMesh(), clouds, folder);

            var solid = new NatureKit.Shaper();
            Terrace(solid);
            Chorten(solid);
            var stone = NatureKit.Material("Solid", "BombayBlues/Nature Stone", folder);
            stone.SetColor("_Color", Color.white);
            stone.SetFloat("_Scale", 1.2f);
            stone.SetFloat("_Bump", 1f);
            stone.SetFloat("_Shine", 0.10f);
            NatureKit.Place("Terrace", parent, solid.Mesh(), stone, folder);

            var cloth = NatureKit.Material("Prayer flags", "BombayBlues/Nature Stone", folder);
            cloth.SetColor("_Color", Color.white);
            cloth.SetFloat("_Scale", 9f);
            cloth.SetFloat("_Bump", 0.15f);
            cloth.SetFloat("_Shine", 0f);
            cloth.SetFloat("_Cull", 0f);
            NatureKit.Place("Prayer flags", parent, Flags(), cloth, folder);

            var snow = NatureKit.Material("Drifting snow", "BombayBlues/Nature Rain", folder);
            snow.SetColor("_Color", new Color(0.55f, 0.46f, 0.42f));
            snow.SetFloat("_Speed", 0.45f);
            snow.SetVector("_Size", new Vector4(0.006f, 0.006f, 0f, 0f));
            snow.SetVector("_Box", new Vector4(11f, 6f, 0f, 0f));
            snow.SetVector("_Drift", new Vector4(0.9f, 0f, -0.35f, 0f));
            NatureKit.Place("Drifting snow", parent, NatureKit.Drops(520, 0f, 0f, 0), snow, folder);

            NatureKit.Place("Lamp flame", parent, EscapeMonsoonSetup.Flame(0.028f, 0.085f), NatureKit.Material("Lamp flame", "BombayBlues/Nature Fire", folder), folder)
                .transform.localPosition = k_Lamp + Vector3.up * 0.075f;
            return NatureKit.Bell(parent, folder, new Vector3(0.52f, 0.16f, 0.60f), 0.36f, 480f, raining: false);
        }

        public (string name, float yaw, float pitch, Action pose)[] Poses()
        {
            void At(float time)
            {
                Shader.SetGlobalFloat("_EscapeTime", time);
                Shader.SetGlobalFloat("_NatRain", 1f);
            }
            return new (string, float, float, Action)[]
            {
                ("8-hero", -12f, 0f, () => At(20f)), ("9-sun", 38f, 4f, () => At(24f)), ("10-chorten", -48f, 4f, () => At(27f)),
                ("11-bell", 32f, 16f, () => At(30f)), ("12-clouds", -5f, 16f, () => At(33f)), ("13-behind", 165f, 0f, () => At(36f)),
            };
        }

        static float Land(float x, float z)
        {
            var r = Mathf.Sqrt(x * x + z * z);
            var ahead = NatureKit.Step(-0.95f, 0.35f, z / Mathf.Max(0.01f, r));
            // The terrace stands on a spur: it falls away in front, and climbs behind.
            var near = Mathf.Lerp(NatureKit.Step(4f, 90f, r) * 30f, -NatureKit.Step(3.4f, 46f, r) * 78f, ahead);
            // The range: worn crests, higher the further off.
            var ridge = NatureKit.Ridges(x * 0.0030f + 2.3f, z * 0.0030f + 5.1f, 5);
            var range = NatureKit.Step(110f, 480f, r) * ridge * 165f;
            // Three great summits stand clear of it.
            foreach (var (yaw, away, tall, wide) in new[] { (-13f, 560f, 250f, 330f), (-54f, 640f, 200f, 300f), (72f, 620f, 205f, 300f), (142f, 520f, 130f, 260f), (-120f, 560f, 160f, 280f) })
            {
                var c = NatureKit.Polar(yaw, away);
                var d = new Vector2(x - c.x, z - c.z).magnitude / wide;
                range += tall * Mathf.Pow(Mathf.Max(0f, 1f - d), 1.5f) * (0.70f + 0.75f * ridge);
            }
            // A gap in the range, where the sun comes up.
            var sunward = Mathf.DeltaAngle(Mathf.Atan2(x, z) * Mathf.Rad2Deg, 38f) / 17f;
            range *= 1f - 0.62f * Mathf.Exp(-sunward * sunward);
            var rough = (NatureKit.Fbm(x * 0.07f, z * 0.07f, 5) - 0.5f) * 9f * NatureKit.Step(6f, 50f, r)
                + (NatureKit.Fbm(x * 0.6f, z * 0.6f, 4) - 0.5f) * 0.5f * NatureKit.Step(2.6f, 5f, r);
            return near + range + rough - k_Eye - 0.10f;
        }

        static Color LandColor(Vector3 p, Vector3 normal)
        {
            // Snow, thinner near the terrace where the wind and feet have been.
            var snow = new Color(0.80f, 0.83f, 0.90f);
            var r = new Vector2(p.x, p.z).magnitude;
            var bare = NatureKit.Step(0.50f, 0.62f, NatureKit.Fbm(p.x * 0.45f, p.z * 0.45f, 4)) * NatureKit.Step(60f, 6f, r);
            var color = Color.Lerp(snow, new Color(0.24f, 0.20f, 0.17f), bare * 0.85f);
            color.a = 1f;
            return color;
        }

        static Mesh CloudMesh()
        {
            const int columns = 160, rows = 74;
            var shaper = new NatureKit.Shaper();
            for (var c = 0; c <= columns; c++)
            {
                for (var row = 0; row < rows; row++)
                    shaper.Add(NatureKit.Polar(-180f + 360f * c / columns, 26f + 860f * Mathf.Pow(row / (rows - 1f), 2.3f)) + Vector3.up * k_Cloud, Vector3.up, Color.white);
            }
            NatureKit.Weave(shaper, 0, columns, rows);
            var mesh = shaper.Mesh();
            var bounds = mesh.bounds;
            bounds.Expand(new Vector3(0f, 30f, 0f));
            mesh.bounds = bounds;
            return mesh;
        }

        static void Terrace(NatureKit.Shaper solid)
        {
            var random = new Random(8);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            var slate = new Color(0.30f, 0.28f, 0.28f);
            // Slate paving, broken and refitted, on packed earth.
            NatureKit.Box(solid, new Vector3(0f, -k_Eye - 0.14f, 0f), new Vector3(4.6f, 0.2f, 4.6f), Quaternion.identity, new Color(0.17f, 0.14f, 0.12f));
            for (var i = 0; i < 7; i++)
            {
                for (var j = 0; j < 5; j++)
                {
                    var x = (i - 3f) * 0.64f + (j % 2) * 0.30f - 0.15f;
                    NatureKit.Box(solid, new Vector3(x, -k_Eye - 0.035f + Next(-0.008f, 0.008f), (j - 2f) * 0.88f), new Vector3(0.61f, 0.07f, 0.85f),
                        Quaternion.Euler(Next(-0.6f, 0.6f), Next(-1.2f, 1.2f), Next(-0.6f, 0.6f)), slate * Next(0.75f, 1.25f));
                }
            }
            // A dry-stone wall behind and to the right, stones fitted in courses; open ahead.
            for (var course = 0; course < 4; course++)
            {
                for (var at = -128f; at < 100f;)
                {
                    // From straight right, round behind, to back-left.
                    var width = Next(8f, 14f);
                    var yaw = 180f + at + width / 2f + (course % 2) * 4f;
                    at += width;
                    if (Mathf.Abs(Mathf.DeltaAngle(yaw, 180f)) < 12f && course > 1)
                        continue;
                    var size = width * Mathf.Deg2Rad * 2.75f;
                    NatureKit.Rock(solid, NatureKit.Polar(yaw, 2.75f + Next(-0.04f, 0.04f)) + Vector3.up * (-k_Eye + 0.08f + course * 0.155f),
                        new Vector3(size * 0.74f, 0.128f, 0.21f + Next(0f, 0.04f)), 500 + course * 40 + (int)(at + 200f), new Color(0.36f, 0.33f, 0.31f) * Next(0.75f, 1.2f), 10, 7);
                }
            }
            // The bell hangs from one carved post's arm, clear of the view ahead.
            var wood = new Color(0.30f, 0.12f, 0.075f);
            var gilt = new Color(0.55f, 0.38f, 0.13f);
            var post = new Vector3(1.02f, 0f, 0.46f);
            var arm = Quaternion.LookRotation(new Vector3(0.52f, 0f, 0.60f) - post);
            NatureKit.Box(solid, post + Vector3.up * ((0.34f - k_Eye) / 2f), new Vector3(0.075f, k_Eye + 0.34f, 0.075f), arm, wood);
            NatureKit.Box(solid, post + Vector3.up * (0.12f - k_Eye), new Vector3(0.17f, 0.24f, 0.17f), arm, wood * 0.85f);
            NatureKit.Box(solid, post + Vector3.up * 0.36f, new Vector3(0.12f, 0.04f, 0.12f), arm, gilt);
            NatureKit.Box(solid, post + Vector3.up * 0.20f + arm * new Vector3(0f, 0f, 0.24f), new Vector3(0.05f, 0.07f, 0.66f), arm, wood * 1.15f);
            NatureKit.Box(solid, post + Vector3.up * 0.20f + arm * new Vector3(0f, 0f, 0.58f), new Vector3(0.062f, 0.085f, 0.03f), arm, gilt);
            NatureKit.Tube(solid, new[] { post + Vector3.down * 0.06f, post + arm * new Vector3(0f, 0.08f, 0.13f), post + arm * new Vector3(0f, 0.17f, 0.30f) }, _ => 0.02f, _ => wood, 6);
            // The butter lamp on its stone.
            NatureKit.Rock(solid, new Vector3(k_Lamp.x, -k_Eye + 0.16f, k_Lamp.z), new Vector3(0.24f, 0.42f, 0.20f), 77, slate, 26, 18, 0.255f);
            NatureKit.Lathe(solid, k_Lamp, new[]
            {
                new Vector2(0.045f, 0f), new Vector2(0.045f, 0.008f), new Vector2(0.015f, 0.022f), new Vector2(0.015f, 0.035f), new Vector2(0.050f, 0.060f), new Vector2(0.056f, 0.082f), new Vector2(0.048f, 0.078f), new Vector2(0.001f, 0.070f),
            }, 18, _ => new Color(0.70f, 0.50f, 0.20f));
        }

        // A whitewashed shrine: stepped base, dome, gilded spire.
        static void Chorten(NatureKit.Shaper solid)
        {
            var white = new Color(0.74f, 0.70f, 0.64f);
            var gold = new Color(0.80f, 0.52f, 0.14f);
            var at = k_Chorten;
            NatureKit.Box(solid, at + Vector3.up * 0.10f, new Vector3(1.75f, 0.9f, 1.75f), Quaternion.Euler(0f, 20f, 0f), new Color(0.36f, 0.33f, 0.31f));
            for (var i = 0; i < 4; i++)
                NatureKit.Box(solid, at + Vector3.up * (0.62f + i * 0.13f), new Vector3(1.45f - i * 0.17f, 0.13f, 1.45f - i * 0.17f), Quaternion.Euler(0f, 20f, 0f), white * (i % 2 == 0 ? 1f : 0.93f));
            NatureKit.Box(solid, at + Vector3.up * 0.585f, new Vector3(1.53f, 0.05f, 1.53f), Quaternion.Euler(0f, 20f, 0f), new Color(0.45f, 0.13f, 0.08f));
            var outline = new List<Vector2>();
            for (var i = 0; i <= 14; i++)
            {
                var t = i / 14f;
                outline.Add(new Vector2(0.40f + 0.13f * Mathf.Sin(t * 2.2f) - 0.30f * Mathf.Pow(t, 5f), t * 0.72f));
            }
            NatureKit.Lathe(solid, at + Vector3.up * 1.07f, outline, 28, _ => white);
            NatureKit.Box(solid, at + Vector3.up * 1.88f, new Vector3(0.30f, 0.20f, 0.30f), Quaternion.Euler(0f, 20f, 0f), gold);
            var rings = new List<Vector2>();
            for (var i = 0; i < 13; i++)
            {
                rings.Add(new Vector2(0.135f - i * 0.0085f, i * 0.058f));
                rings.Add(new Vector2(0.110f - i * 0.0080f, i * 0.058f + 0.035f));
            }
            NatureKit.Lathe(solid, at + Vector3.up * 1.98f, rings, 18, i => gold * (i % 2 == 0 ? 1.1f : 0.75f));
            NatureKit.Lathe(solid, at + Vector3.up * 2.72f, new[] { new Vector2(0.16f, 0f), new Vector2(0.15f, 0.03f), new Vector2(0.03f, 0.06f), new Vector2(0.045f, 0.12f), new Vector2(0.001f, 0.20f) }, 18, _ => gold);
        }

        // Five colours in order, sky to earth, on sagging lines from the spire: each its own cloth.
        static Mesh Flags()
        {
            var shaper = new NatureKit.Shaper();
            var colors = new[] { new Color(0.10f, 0.22f, 0.58f), new Color(0.82f, 0.80f, 0.76f), new Color(0.66f, 0.09f, 0.07f), new Color(0.10f, 0.38f, 0.16f), new Color(0.84f, 0.58f, 0.09f) };
            var top = k_Chorten + Vector3.up * 2.75f;
            foreach (var end in new[] { new Vector3(6.4f, 2.1f, 7.2f), new Vector3(-3.6f, 0.5f, -3.6f), new Vector3(-9.5f, -0.6f, 6.2f), new Vector3(-8.2f, 0.4f, -0.6f) })
            {
                var length = Vector3.Distance(top, end);
                Vector3 Line(float t) => Vector3.Lerp(top, end, t) + Vector3.down * (4f * t * (1f - t) * length * 0.05f);
                var count = Mathf.FloorToInt(length / 0.30f);
                var along = (end - top).normalized;
                var side = Vector3.Cross(Vector3.up, along).normalized;
                for (var i = 0; i < count; i++)
                {
                    var color = colors[i % 5];
                    const int rows = 5;
                    var first = shaper.Points.Count;
                    for (var c = 0; c <= 3; c++)
                    {
                        var hung = Line((i + 0.06f + 0.88f * c / 3f) / count);
                        for (var r = 0; r < rows; r++)
                        {
                            var down = r / (rows - 1f);
                            var p = hung + Vector3.down * (down * 0.27f) + side * (down * down * 0.09f);
                            shaper.Add(p, side, color * (0.92f + 0.08f * (c % 2)), new Vector2(c / 3f, down), new Vector2(0.045f * down, 0f));
                        }
                    }
                    NatureKit.Weave(shaper, first, 3, rows);
                }
                // The line itself, and a pole where it ends within sight.
                var path = new List<Vector3>();
                for (var i = 0; i <= 16; i++)
                    path.Add(Line(i / 16f));
                NatureKit.Tube(shaper, path, _ => 0.005f, _ => new Color(0.20f, 0.17f, 0.14f), 5);
                var foot = new Vector3(end.x, Mathf.Min(Land(end.x, end.z), end.y - 0.5f), end.z);
                NatureKit.Tube(shaper, new[] { foot, Vector3.Lerp(foot, end, 0.5f), end + Vector3.up * 0.15f }, _ => 0.028f, _ => new Color(0.26f, 0.18f, 0.12f), 8);
            }
            return shaper.Mesh();
        }
    }
}
