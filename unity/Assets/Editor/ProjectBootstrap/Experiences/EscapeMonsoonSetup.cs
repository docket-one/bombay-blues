using System;
using System.Collections.Generic;
using BombayBlues.Experiences;
using UnityEngine;
using Random = System.Random;

namespace ProjectBootstrap
{
    // Monsoon Ghats: a stone pavilion on the lip of a Sahyadri valley in full monsoon. Ahead and to both
    // sides, stepped basalt cliffs with waterfalls coming off them into the mist; behind, the wooded hill
    // the pavilion stands on; above, rafters and tiles with rain running off the eaves; below, wet paving
    // with ferns at its edge, a lamp, and a temple bell to ring.
    class EscapeMonsoonSetup : EscapeSetup, IPosedShots
    {
        public override string Name => "EscapeMonsoon";
        public override int Order => 30;
        protected override string Id => "escape-monsoon";
        protected override string Title => "Monsoon Ghats";
        protected override string Tagline => "Waterfalls in the Sahyadri rain";
        protected override string Where => "Western Ghats, Maharashtra";
        protected override string Art => "escape-monsoon";
        protected override string Hint => "Reach out and ring the bell.";
        protected override string[] Guide => new[] {"Follow a waterfall down until the mist takes it.","Ring the bell and listen until it is gone.","Watch the water run off the edge of the roof."};
        protected override (float rain, float surf, float wind) Sound => (0.85f, 0f, 0.2f);

        const float k_Eye = WorldBuilder.EyeHeight;
        const float k_Half = 1.75f;
        static readonly Vector3 k_Lamp = new(-0.95f, -k_Eye, 0.95f);
        // Yaw, width, how full: where water comes off the cliffs.
        static readonly (float yaw, float width, float full)[] k_Falls =
            { (4f, 17f, 1f), (-25f, 8f, 0.9f), (-52f, 11f, 0.95f), (36f, 9f, 0.95f), (46f, 4.5f, 0.8f), (72f, 8f, 0.9f), (-80f, 6f, 0.85f) };

        protected override EscapeLife BuildPlace(Transform parent, string folder)
        {
            var light = new GameObject("Light").AddComponent<EscapeLight>();
            light.transform.SetParent(parent, false);
            light.Detail = NatureKit.Detail();
            light.SunDirection = NatureKit.Toward(30f, 52f);
            light.SunRadius = 0f;
            light.Sun = new Color(0.44f, 0.47f, 0.46f);
            light.Zenith = new Color(0.27f, 0.32f, 0.36f);
            light.Horizon = new Color(0.46f, 0.52f, 0.54f);
            light.Glow = new Color(0.10f, 0.10f, 0.08f);
            light.Bounce = new Color(0.08f, 0.10f, 0.08f);
            light.Haze = 0.0036f;
            light.HazeFall = 0.004f;
            light.Cloud = 1f;
            light.Fog = new Vector4(-44f, 26f, 26f, 1f);
            light.FogColor = new Color(0.47f, 0.53f, 0.55f);
            light.FirePosition = k_Lamp + Vector3.up * 0.75f;
            light.FireReach = 3.6f;
            light.Fire = new Color(0.85f, 0.38f, 0.11f);
            light.Apply();
            NatureKit.Sky(parent, folder, new Color(0.50f, 0.55f, 0.57f), new Color(0.22f, 0.26f, 0.29f), Vector3.up);

            var ground = NatureKit.Material("Ground", "BombayBlues/Nature Ground", folder);
            ground.SetColor("_Steep", new Color(0.115f, 0.105f, 0.095f));
            ground.SetFloat("_SteepFrom", 0.66f);
            ground.SetFloat("_Relief", 1.6f);
            ground.SetFloat("_Scale", 0.32f);
            ground.SetFloat("_Wet", 0.8f);
            NatureKit.Place("Ground", parent, NatureKit.Ground(184, 520f, 0.048f, Land, LandColor), ground, folder);
            NatureKit.Place("Waterfalls", parent, Falls(), NatureKit.Material("Waterfalls", "BombayBlues/Nature Fall", folder), folder);

            var solid = new NatureKit.Shaper();
            var leaves = new NatureKit.Shaper();
            Pavilion(solid);
            Plants(solid, leaves);
            var stone = NatureKit.Material("Solid", "BombayBlues/Nature Stone", folder);
            stone.SetColor("_Color", Color.white);
            stone.SetFloat("_Scale", 1.3f);
            stone.SetFloat("_Bump", 0.9f);
            stone.SetFloat("_Shine", 0.35f);
            NatureKit.Place("Pavilion", parent, solid.Mesh(), stone, folder);
            var leaf = NatureKit.Material("Leaves", "BombayBlues/Nature Leaf", folder);
            leaf.SetFloat("_Shine", 0.30f);
            leaf.SetFloat("_Wind", 1.3f);
            NatureKit.Place("Leaves", parent, leaves.Mesh(), leaf, folder);

            var rain = NatureKit.Material("Rain", "BombayBlues/Nature Rain", folder);
            rain.SetColor("_Color", new Color(0.62f, 0.68f, 0.72f));
            rain.SetFloat("_Shelter", k_Half + 0.45f);
            NatureKit.Place("Rain", parent, NatureKit.Drops(2600, k_Half + 0.52f, 1.02f, 240), rain, folder);

            NatureKit.Place("Lamp flame", parent, Flame(0.045f, 0.13f), NatureKit.Material("Lamp flame", "BombayBlues/Nature Fire", folder), folder)
                .transform.localPosition = k_Lamp + Vector3.up * 0.715f;
            return NatureKit.Bell(parent, folder, new Vector3(0.34f, 1.12f, 0.58f), 1.32f, 620f, raining: true);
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
                ("8-falls", 6f, 6f, () => At(20f)), ("9-left", -50f, 4f, () => At(24f)), ("10-right", 50f, 4f, () => At(27f)),
                ("11-bell", 30f, 14f, () => At(30f)), ("12-lamp", -42f, 34f, () => At(33f)), ("13-behind", 150f, 0f, () => At(36f)),
            };
        }

        // How much a direction looks over the valley: 1 ahead, 0 toward the hill behind.
        static float Valley(float x, float z) => NatureKit.Step(-0.85f, 0.45f, z / Mathf.Max(0.01f, Mathf.Sqrt(x * x + z * z)));

        static float CliffAt(float x, float z)
        {
            var yaw = Mathf.Atan2(x, z);
            // Headlands and side valleys, not a ring.
            return 128f + 150f * (NatureKit.Fbm(yaw * 2.3f, 4f, 3) - 0.5f) - 30f * Mathf.Pow(Mathf.Sin(yaw), 2f);
        }

        static float Land(float x, float z)
        {
            var r = Mathf.Sqrt(x * x + z * z);
            var valley = Valley(x, z);
            var rough = NatureKit.Step(3f, 34f, r);
            var e = r - CliffAt(x, z) + (NatureKit.Fbm(x * 0.028f, z * 0.028f, 2) - 0.5f) * 26f;
            // Down off the lip, along the valley floor, then up the far wall in the Ghats' level steps.
            var ahead = -NatureKit.Step(2.9f, 24f, r) * 26f - NatureKit.Step(20f, 70f, r) * 24f
                + NatureKit.Step(-34f, -4f, e) * 13f
                + (NatureKit.Step(-3f, 11f, e) * 40f + NatureKit.Step(20f, 33f, e) * 26f) * (0.55f + 0.9f * NatureKit.Fbm(x * 0.009f + 5f, z * 0.009f, 2))
                + NatureKit.Step(30f, 210f, e) * 120f * NatureKit.Ridges(x * 0.0052f, z * 0.0052f, 4);
            var behind = NatureKit.Step(3.4f, 60f, r) * 17f + NatureKit.Step(50f, 220f, r) * 30f * NatureKit.Fbm(x * 0.012f, z * 0.012f, 4);
            return Mathf.Lerp(behind, ahead, valley) + rough * 7f * (NatureKit.Fbm(x * 0.055f, z * 0.055f, 5) - 0.5f)
                + 0.20f * (NatureKit.Fbm(x * 0.9f, z * 0.9f, 3) - 0.5f) * NatureKit.Step(2.2f, 4f, r) - k_Eye - 0.16f;
        }

        static Color LandColor(Vector3 p, Vector3 normal)
        {
            var a = NatureKit.Fbm(p.x * 0.09f, p.z * 0.09f, 4);
            var b = NatureKit.Fbm(p.x * 0.5f + 9f, p.z * 0.5f, 3);
            var color = Color.Lerp(new Color(0.055f, 0.125f, 0.022f), new Color(0.17f, 0.26f, 0.050f), a * 0.65f + b * 0.35f);
            // Red laterite where water has cut the grass.
            color = Color.Lerp(color, new Color(0.30f, 0.15f, 0.07f), NatureKit.Step(0.63f, 0.74f, b) * 0.7f);
            color.a = 1f;
            return color;
        }

        static Mesh Falls()
        {
            var shaper = new NatureKit.Shaper();
            var seed = 0.13f;
            foreach (var (yaw, width, full) in k_Falls)
            {
                // Search along the direction for the cliff's lip and foot.
                float lip = 0f, foot = 0f, steepest = 0f;
                for (var r = 60f; r < 260f; r += 1f)
                {
                    var p = NatureKit.Polar(yaw, r);
                    var q = NatureKit.Polar(yaw, r + 6f);
                    var rise = Land(q.x, q.z) - Land(p.x, p.z);
                    if (rise > steepest)
                        (steepest, lip, foot) = (rise, r + 3f, r + 3f);
                }
                float Slope(float r) => Land(NatureKit.Polar(yaw, r + 1f).x, NatureKit.Polar(yaw, r + 1f).z) - Land(NatureKit.Polar(yaw, r).x, NatureKit.Polar(yaw, r).z);
                // On up to where the ground levels off, and down to where it does.
                for (var i = 0; i < 20 && Slope(lip) > 0.8f; i++)
                    lip += 1f;
                for (var i = 0; i < 20 && Slope(foot - 1f) > 0.8f; i++)
                    foot -= 1f;
                var top = NatureKit.Polar(yaw, lip);
                top.y = Land(top.x, top.z) + 0.6f;
                var bottom = NatureKit.Polar(yaw, foot);
                bottom.y = Mathf.Min(Land(bottom.x, bottom.z), top.y - 20f) - 2f;
                var height = top.y - bottom.y;
                var across = NatureKit.Polar(yaw + 90f, 1f);
                var first = shaper.Points.Count;
                const int columns = 4, rows = 18;
                for (var c = 0; c <= columns; c++)
                {
                    for (var row = 0; row < rows; row++)
                    {
                        var down = row / (rows - 1f);
                        // Out over the lip, then falling just clear of the rock.
                        var reach = Mathf.Sqrt(down) * 0.35f + 0.65f * NatureKit.Step(0f, 0.25f, down);
                        var p = Vector3.Lerp(top, new Vector3(bottom.x, top.y, bottom.z), reach) + Vector3.down * (height * down * down * 0.35f + height * down * 0.65f);
                        p += across * ((c / (float)columns - 0.5f) * width * (0.55f + 1.1f * down));
                        shaper.Add(p, Vector3.back, new Color(1.25f, 1.32f, 1.36f, full), new Vector2(c / (float)columns, height * down), new Vector2(height, seed));
                    }
                }
                NatureKit.Weave(shaper, first, columns, rows);
                // The mist at its foot, two soft banks.
                for (var i = 0; i < 2; i++)
                    Card(shaper, bottom - NatureKit.Polar(yaw, 5f + i * 7f) + Vector3.up * (height * (0.16f + 0.05f * i)), across, width * (2.6f + i), height * (0.34f + 0.1f * i), 0.62f, seed + i * 0.31f);
                seed += 0.177f;
            }
            // Cloud hanging along the valley's sides.
            foreach (var (yaw, r, y, wide, tall, thick) in new[]
                     { (-14f, 104f, 2f, 95f, 13f, 0.55f), (24f, 96f, 12f, 80f, 11f, 0.5f), (-62f, 84f, 6f, 70f, 12f, 0.55f), (62f, 80f, 0f, 76f, 12f, 0.55f), (0f, 60f, -27f, 90f, 13f, 0.7f) })
                Card(shaper, NatureKit.Polar(yaw, r) + Vector3.up * y, NatureKit.Polar(yaw + 90f, 1f), wide, tall, thick, seed += 0.21f);
            return shaper.Mesh();
        }

        static void Card(NatureKit.Shaper shaper, Vector3 centre, Vector3 across, float wide, float tall, float thick, float seed)
        {
            var first = shaper.Points.Count;
            foreach (var corner in new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) })
                shaper.Add(centre + across * ((corner.x - 0.5f) * wide) + Vector3.up * ((corner.y - 0.5f) * tall), Vector3.back, new Color(1.05f, 1.1f, 1.12f, thick), corner, new Vector2(0f, seed));
            shaper.Triangle(first, first + 1, first + 2);
            shaper.Triangle(first, first + 2, first + 3);
        }

        static void Pavilion(NatureKit.Shaper solid)
        {
            var random = new Random(3);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            var basalt = new Color(0.30f, 0.29f, 0.28f);
            // Paving: slabs that have settled a little, over a dark bed.
            NatureKit.Box(solid, new Vector3(0f, -k_Eye - 0.17f, 0f), new Vector3(4.3f, 0.26f, 4.3f), Quaternion.identity, basalt * 0.45f);
            for (var i = 0; i < 6; i++)
            {
                for (var j = 0; j < 6; j++)
                    NatureKit.Box(solid, new Vector3((i - 2.5f) * 0.71f, -k_Eye - 0.04f + Next(-0.008f, 0.008f), (j - 2.5f) * 0.71f), new Vector3(0.69f, 0.08f, 0.69f),
                        Quaternion.Euler(Next(-0.5f, 0.5f), 0f, Next(-0.5f, 0.5f)), basalt * Next(0.82f, 1.25f));
            }
            // Four carved pillars: a square base, a turned shaft with rings, a bracket.
            foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) })
            {
                var foot = new Vector3(corner.x * k_Half, -k_Eye, corner.y * k_Half);
                NatureKit.Box(solid, foot + Vector3.up * 0.17f, new Vector3(0.34f, 0.34f, 0.34f), Quaternion.identity, basalt * 1.05f);
                NatureKit.Lathe(solid, foot + Vector3.up * 0.34f, new[]
                {
                    new Vector2(0.155f, 0f), new Vector2(0.165f, 0.03f), new Vector2(0.140f, 0.07f), new Vector2(0.115f, 0.11f), new Vector2(0.110f, 0.70f), new Vector2(0.130f, 0.73f),
                    new Vector2(0.130f, 0.77f), new Vector2(0.105f, 0.80f), new Vector2(0.100f, 1.42f), new Vector2(0.125f, 1.46f), new Vector2(0.150f, 1.54f), new Vector2(0.125f, 1.60f), new Vector2(0.110f, 1.64f), new Vector2(0.110f, 1.86f),
                }, 16, i => basalt * (i % 3 == 0 ? 0.92f : 1.08f));
                NatureKit.Box(solid, foot + Vector3.up * 2.24f, new Vector3(0.62f, 0.10f, 0.22f), Quaternion.identity, basalt);
                NatureKit.Box(solid, foot + Vector3.up * 2.24f, new Vector3(0.22f, 0.10f, 0.62f), Quaternion.identity, basalt);
            }
            // A teak ring beam and rafters, and clay tiles over them.
            var teak = new Color(0.27f, 0.155f, 0.085f);
            for (var side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                NatureKit.Box(solid, turn * new Vector3(0f, 1.02f, k_Half), new Vector3(k_Half * 2f + 0.5f, 0.17f, 0.15f), turn, teak);
                NatureKit.Box(solid, turn * new Vector3(0f, 1.02f, 0.58f), new Vector3(k_Half * 2f, 0.12f, 0.10f), turn, teak * 0.9f);
                for (var i = -4; i <= 4; i++)
                {
                    var along = i * 0.5f;
                    var from = new Vector3(along, 1.09f, k_Half + 0.52f);
                    var to = new Vector3(along * 0.08f, 2.32f, 0.08f);
                    // Rafters stop where they meet the hip.
                    NatureKit.Tube(solid, new[] { turn * from, turn * Vector3.Lerp(from, to, 0.5f), turn * to }, _ => 0.032f, _ => teak * 0.85f, 6);
                }
                const int courses = 9, tiles = 18;
                for (var course = 0; course < courses; course++)
                {
                    float low = course / (float)courses, high = (course + 1.35f) / courses;
                    var count = Mathf.Max(2, Mathf.RoundToInt(tiles * (1f - low)));
                    for (var t = 0; t < count; t++)
                    {
                        var wide = (k_Half + 0.58f) * 2f * (1f - low);
                        var x0 = (t / (float)count - 0.5f) * wide;
                        var x1 = ((t + 1f) / count - 0.5f) * wide;
                        var clay = new Color(0.42f, 0.17f, 0.095f) * Next(0.70f, 1.15f);
                        // Each is a shallow trough, so the underside shows its curve from the seat.
                        var first = solid.Points.Count;
                        foreach (var under in new[] { true, false })
                        for (var c = 0; c <= 2; c++)
                        {
                            var x = Mathf.Lerp(x0, x1, c / 2f);
                            var hump = c == 1 ? 0.045f : 0f;
                            foreach (var at in new[] { low, Mathf.Min(1f, high) })
                                solid.Add(turn * new Vector3(x * (at == low ? 1f : (1f - at) / Mathf.Max(0.01f, 1f - low)), 1.13f + 1.27f * at + hump + (at == low ? 0.02f : 0f), (k_Half + 0.58f) * (1f - at)),
                                    turn * new Vector3((c - 1) * 0.6f, under ? -0.75f : 0.75f, under ? -0.35f : 0.55f).normalized, under ? clay * new Color(0.42f, 0.42f, 0.42f, 0.05f) : clay);
                        }
                        for (var c = 0; c < 2; c++)
                        {
                            var a = first + c * 2;
                            // Both faces: the outside, and the ceiling.
                            solid.Triangle(a, a + 1, a + 2);
                            solid.Triangle(a + 2, a + 1, a + 3);
                            solid.Triangle(a + 6, a + 8, a + 7);
                            solid.Triangle(a + 8, a + 9, a + 7);
                        }
                    }
                }
            }
            // A low parapet on three sides, open to the valley.
            foreach (var turn in new[] { 90f, 180f, 270f })
                NatureKit.Box(solid, Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, -k_Eye + 0.19f, k_Half + 0.05f), new Vector3(k_Half * 2f - 0.3f, 0.38f, 0.26f), Quaternion.Euler(0f, turn, 0f), basalt * 0.95f);
            // The standing brass lamp.
            var brass = new Color(0.66f, 0.45f, 0.16f);
            NatureKit.Lathe(solid, k_Lamp, new[]
            {
                new Vector2(0.13f, 0f), new Vector2(0.13f, 0.015f), new Vector2(0.09f, 0.03f), new Vector2(0.03f, 0.06f), new Vector2(0.018f, 0.12f), new Vector2(0.030f, 0.20f), new Vector2(0.018f, 0.28f),
                new Vector2(0.018f, 0.44f), new Vector2(0.030f, 0.50f), new Vector2(0.018f, 0.56f), new Vector2(0.020f, 0.65f), new Vector2(0.085f, 0.69f), new Vector2(0.095f, 0.72f), new Vector2(0.080f, 0.715f), new Vector2(0.001f, 0.70f),
            }, 20, _ => brass);
        }

        static void Plants(NatureKit.Shaper solid, NatureKit.Shaper leaves)
        {
            var random = new Random(12);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            Vector3 On(float yaw, float r)
            {
                var p = NatureKit.Polar(yaw, r);
                return new Vector3(p.x, Land(p.x, p.z), p.z);
            }
            // Ferns and grass round the paving; areca palms; then forest on every slope that will hold it.
            foreach (var (yaw, r, height, seed) in new[] { (-58f, 3.7f, 0.5f, 1), (63f, 3.8f, 0.45f, 2), (118f, 4.2f, 0.7f, 3), (-125f, 4.0f, 0.6f, 4), (172f, 4.6f, 0.8f, 5) })
                NatureKit.Palm(solid, leaves, On(yaw, r), height, Vector3.zero, seed);
            foreach (var (yaw, r, height, seed) in new[] { (100f, 8.5f, 6.5f, 11), (-108f, 9.5f, 7.2f, 12), (140f, 11f, 7.5f, 13), (-150f, 12f, 6.8f, 14), (166f, 17f, 8f, 15), (-172f, 21f, 7.4f, 16) })
                NatureKit.Palm(solid, leaves, On(yaw, r), height, NatureKit.Polar(yaw + 60f, 0.10f), seed);
            for (var i = 0; i < 640; i++)
            {
                var p = On(Next(-180f, 180f), Mathf.Lerp(3.1f, 15f, Mathf.Pow(Next(0f, 1f), 1.6f)));
                NatureKit.Grass(leaves, p + Vector3.down * 0.03f, Next(0.25f, 0.6f), new Color(0.06f, 0.13f, 0.03f), Color.Lerp(new Color(0.16f, 0.30f, 0.06f), new Color(0.32f, 0.42f, 0.11f), Next(0f, 1f)), 7, random);
            }
            for (int placed = 0, tries = 0; placed < 116 && tries < 9000; tries++)
            {
                var yaw = Next(-180f, 180f);
                var r = Mathf.Lerp(34f, 230f, Mathf.Pow(Next(0f, 1f), 1.4f));
                var p = On(yaw, r);
                var e = 2f + r * 0.02f;
                var slope = Mathf.Abs(On(yaw, r + e).y - On(yaw, r - e).y) / (2f * e);
                if (slope > 0.8f || p.y < -50f || NatureKit.Fbm(p.x * 0.03f, p.z * 0.03f, 3) < 0.40f)
                    continue;
                // None standing in front of the falls, or over the view from the seat.
                if (Mathf.Abs(yaw) < 95f && (r < 45f || Array.Exists(k_Falls, f => Mathf.Abs(f.yaw - yaw) < 5f)))
                    continue;
                NatureKit.Tree(leaves, p, Next(3.2f, 6.5f), Color.Lerp(new Color(0.07f, 0.16f, 0.035f), new Color(0.17f, 0.28f, 0.06f), Next(0f, 1f)), random, r < 60f ? 12 : 8, r < 60f ? 8 : 5);
                placed++;
            }
        }

        internal static Mesh Flame(float half, float tall)
        {
            var shaper = new NatureKit.Shaper();
            var first = shaper.Points.Count;
            // Twice as wide as the flame itself, for its glow.
            foreach (var corner in new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) })
                shaper.Add(new Vector3((corner.x * 2f - 1f) * half * 1.6f, corner.y * tall, 0f), Vector3.up, Color.white, corner);
            shaper.Triangle(first, first + 1, first + 2);
            shaper.Triangle(first, first + 2, first + 3);
            return shaper.Mesh();
        }
    }
}
