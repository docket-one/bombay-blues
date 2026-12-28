using System;
using System.Collections.Generic;
using BombayBlues.Experiences;
using BombayBlues.Input;
using CardboardXR.Demos;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace ProjectBootstrap
{
    // Starlit Beach: a Konkan cove at night, all of it real geometry. Ahead, a sea whose waves rise, break
    // and wash up to you, and a lighthouse on its headland; right, coconut palms over grassed dunes; behind,
    // dunes with fireflies; left, rocks and the moon on the water; above, stars and the Milky Way; below, a
    // mat, a wood fire and a rock with stones to skip.
    class EscapeBeachSetup : EscapeSetup, IPosedShots
    {
        public override string Name => "EscapeBeach";
        public override int Order => 31;
        protected override string Id => "escape-beach";
        protected override string Title => "Starlit Beach";
        protected override string Tagline => "Waves under the Milky Way";
        protected override string Where => "Konkan coast at night";
        protected override string Art => "escape-beach";
        protected override string Hint => "Point at the sea and pinch. Skip a stone.";
        protected override string[] Guide => new[] {"Sweep a hand over the sea and watch it glow.","Pick a stone off the rock and skip it across the bay.","Find a bright scatter of stars above the water."};
        // The surf is BeachSurf's, in time with the waves.
        protected override (float rain, float surf, float wind) Sound => (0f, 0f, 0.12f);

        static readonly Vector3 k_Moon = NatureKit.Toward(-62f, 26f);
        static readonly Vector3 k_Rock = new(0f, -0.62f, 0.56f);
        static readonly Vector3 k_Fire = new(1.45f, -BeachShore.Eye, 0.95f);
        const float k_LampYaw = 34f, k_LampAway = 150f, k_LampHeight = 19f;

        BeachWater m_Water;

        protected override EscapeLife BuildPlace(Transform parent, string folder)
        {
            var light = new GameObject("Light").AddComponent<EscapeLight>();
            light.transform.SetParent(parent, false);
            light.Detail = NatureKit.Detail();
            light.SunDirection = k_Moon;
            light.SunRadius = 1.25f;
            light.Sun = new Color(0.46f, 0.56f, 0.74f);
            light.Zenith = new Color(0.0028f, 0.0062f, 0.021f);
            light.Horizon = new Color(0.017f, 0.037f, 0.078f);
            light.Glow = new Color(0.055f, 0.075f, 0.110f);
            light.Bounce = new Color(0.016f, 0.018f, 0.024f);
            light.Haze = 0.0036f;
            light.HazeFall = 0.03f;
            light.Stars = 1f;
            light.Cloud = 0.22f;
            light.FirePosition = k_Fire + Vector3.up * 0.42f;
            light.FireReach = 7.5f;
            light.Fire = new Color(1.05f, 0.44f, 0.13f);
            light.Apply();
            NatureKit.Sky(parent, folder, new Color(0.17f, 0.21f, 0.30f), new Color(0.05f, 0.07f, 0.11f), new Vector3(0.62f, 0.42f, -0.66f));

            var ground = NatureKit.Material("Ground", "BombayBlues/Nature Ground", folder);
            ground.SetColor("_Steep", new Color(0.24f, 0.22f, 0.21f));
            ground.SetFloat("_SteepFrom", 0.62f);
            ground.SetFloat("_Relief", 1.1f);
            ground.SetFloat("_Scale", 0.9f);
            ground.SetFloat("_Shore", 1f);
            ground.SetVector("_Shade", new Vector4(k_Rock.x, k_Rock.z, 0.27f, 0.17f));
            ground.SetVector("_Mat", new Vector4(0f, -0.55f, 0.53f, 0.70f));
            NatureKit.Place("Ground", parent, NatureKit.Ground(176, 330f, 0.066f, Land, LandColor, GroundShore), ground, folder);

            var sea = NatureKit.Material("Sea", "BombayBlues/Beach Water", folder);
            sea.SetVector("_Lamp", (LampAt() - Vector3.zero).normalized);
            var water = NatureKit.Place("Sea", parent, SeaMesh(), sea, folder);

            var solid = new NatureKit.Shaper();
            var leaves = new NatureKit.Shaper();
            Headlands(solid);
            Palms(solid, leaves);
            Dunes(leaves);
            Lighthouse(solid);
            FireLogs(solid);
            NatureKit.Rock(solid, new Vector3(k_Rock.x, -BeachShore.Eye + 0.10f, k_Rock.z), new Vector3(0.47f, 1.15f, 0.34f), 11,
                new Color(0.46f, 0.44f, 0.43f), 48, 30, k_Rock.y + BeachShore.Eye - 0.10f);
            var stone = NatureKit.Material("Solid", "BombayBlues/Nature Stone", folder);
            stone.SetColor("_Color", Color.white);
            stone.SetFloat("_Scale", 0.9f);
            stone.SetFloat("_Bump", 1.2f);
            stone.SetFloat("_Shine", 0.12f);
            NatureKit.Place("Rocks and trunks", parent, solid.Mesh(), stone, folder);
            var leaf = NatureKit.Material("Leaves", "BombayBlues/Nature Leaf", folder);
            leaf.SetFloat("_Shine", 0.16f);
            NatureKit.Place("Leaves", parent, leaves.Mesh(), leaf, folder);

            var mat = NatureKit.Material("Mat", "BombayBlues/Nature Stone", folder);
            mat.SetTexture("_MainTex", NatureKit.Picture($"{folder}/Mat weave.png", 512, 768, WeavePixels(512, 768), linear: false));
            mat.SetColor("_Color", new Color(1f, 0.96f, 0.9f));
            mat.SetFloat("_Scale", 5f);
            mat.SetFloat("_Bump", 0.5f);
            mat.SetFloat("_Shine", 0f);
            NatureKit.Place("Mat", parent, MatMesh(1.1f, 1.44f), mat, folder).transform.localPosition = new Vector3(0f, -BeachShore.Eye + 0.03f, -0.55f);

            NatureKit.Place("Night lights", parent, LightsMesh(), NatureKit.Material("Night lights", "BombayBlues/Night Lights", folder), folder);
            var flame = NatureKit.Place("Fire", parent, FlameMesh(), NatureKit.Material("Fire", "BombayBlues/Nature Fire", folder), folder);
            flame.transform.localPosition = k_Fire + Vector3.up * 0.05f;

            var play = new GameObject("Beach").AddComponent<BeachPlay>();
            play.transform.SetParent(parent, false);
            m_Water = water.AddComponent<BeachWater>();
            Set(m_Water, "m_RippleStep", NatureKit.Material("Ripple step", "BombayBlues/Beach Ripples", folder));

            var sound = new GameObject("Surf");
            sound.transform.SetParent(play.transform, false);
            sound.AddComponent<AudioSource>().playOnAwake = false;
            var surf = sound.AddComponent<BeachSurf>();
            surf.FireYaw = BeachShore.Yaw(k_Fire);

            var stones = Stones(play.transform, folder);
            var serialized = new SerializedObject(play);
            serialized.FindProperty("m_Water").objectReferenceValue = m_Water;
            serialized.FindProperty("m_Surf").objectReferenceValue = surf;
            var list = serialized.FindProperty("m_Stones");
            list.arraySize = stones.Count;
            for (var i = 0; i < stones.Count; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = stones[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return play;
        }

        // Moments for EscapeShots: a wave rising, one washing up, a hand's wake and a stone's rings.
        public (string name, float yaw, float pitch, Action pose)[] Poses() => new (string, float, float, Action)[]
        {
            ("8-wave-rising", 0f, 22f, () => m_Water.Begin(BeachShore.Period * 0.72f, false)),
            ("9-wave-washing", -20f, 26f, () => m_Water.Begin(BeachShore.Period * 1.2f, false)),
            ("10-moon", -62f, 6f, () => m_Water.Begin(BeachShore.Period * 0.8f, false)),
            ("11-glow", -8f, 24f, () =>
            {
                m_Water.Begin(BeachShore.Period * 0.5f, false);
                for (var i = 0; i < 40; i++)
                {
                    var yaw = Mathf.Lerp(-34f, 14f, i / 39f) * Mathf.Deg2Rad;
                    var r = 3.6f + 0.6f * Mathf.Sin(i * 0.3f);
                    m_Water.Touch(new Vector3(Mathf.Sin(yaw) * r, -BeachShore.Eye, Mathf.Cos(yaw) * r), 0.16f, 0.03f, 0.55f);
                    if (i == 18)
                        m_Water.Touch(new Vector3(1.4f, -BeachShore.Eye, 4.2f), 0.3f, 0.35f, 1.2f);
                    m_Water.Advance(1f / 60f);
                }
            }),
            ("12-fire", 50f, 32f, () => m_Water.Begin(BeachShore.Period * 0.9f, false)),
            ("13-palms", 118f, -8f, () => m_Water.Begin(BeachShore.Period * 0.9f, false)),
        };

        static void Set(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- The ground and the sea ----

        // How far up the sand waves run at each yaw: none where the shore ends against the rocks.
        static float RunupAt(float yaw) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BeachShore.YawFrom + 4f, BeachShore.YawFrom + 34f, yaw)) *
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BeachShore.YawTo - 3f, BeachShore.YawTo - 32f, yaw));

        static Vector2 Shore(float x, float z) => new(BeachShore.Offshore(x, z), RunupAt(Mathf.Atan2(x, z) * Mathf.Rad2Deg));

        // For the land: what stands clear of the water is dry, whichever side of the cove it's on.
        static Vector2 GroundShore(float x, float z) => Land(x, z) > 0.3f - BeachShore.Eye ? new Vector2(-9f, 0f) : Shore(x, z);

        // Height from eye level: a shelving seabed, flat sand at the seat, dunes and then wooded hills
        // inland, the cove's two arms, and the lighthouse's headland.
        static float Land(float x, float z)
        {
            var offshore = BeachShore.Offshore(x, z);
            var yaw = Mathf.Atan2(x, z) * Mathf.Rad2Deg;
            var r = Mathf.Sqrt(x * x + z * z);
            var inland = -offshore;
            float y;
            if (offshore > 0f)
            {
                y = -Mathf.Min(0.02f + offshore * 0.13f, 5f);
                // Past the cove's arms the land comes back.
                var far = BeachShore.Far(yaw);
                var closed = 1f - NatureKit.Step(20f, 34f, far);
                y = Mathf.Lerp(y, Inland(x, z, r - far) + 0.5f * NatureKit.Step(0f, 3f, r - far), NatureKit.Step(-1.5f, 1.5f, r - far) * closed);
                var head = NatureKit.Polar(k_LampYaw, k_LampAway);
                var away = new Vector2((x - head.x) / 46f, (z - head.z) / 26f).magnitude;
                away += (NatureKit.Fbm(x * 0.05f, z * 0.05f) - 0.5f) * 0.5f;
                y = Mathf.Max(y, Mathf.Lerp(k_LampHeight * 0.42f, -5f, Mathf.SmoothStep(0f, 1f, away)));
            }
            else
            {
                y = Inland(x, z, inland);
            }
            return y - BeachShore.Eye;
        }

        // Dunes, then hills, by how far from the water; wind and feet have been over the sand.
        static float Inland(float x, float z, float inland) =>
            NatureKit.Step(3.8f, 15f, inland) * (0.5f + 2.7f * NatureKit.Fbm(x * 0.13f, z * 0.13f, 4))
            + NatureKit.Step(18f, 150f, inland) * 40f * NatureKit.Fbm(x * 0.011f + 3f, z * 0.011f, 5)
            + (0.10f * (NatureKit.Fbm(x * 0.8f, z * 0.8f, 3) - 0.5f) + 0.03f * (NatureKit.Fbm(x * 3.1f, z * 3.1f, 2) - 0.5f)) * NatureKit.Step(1.2f, 3f, inland);

        static Color LandColor(Vector3 p, Vector3 normal)
        {
            var sand = Color.Lerp(new Color(0.56f, 0.47f, 0.36f), new Color(0.66f, 0.57f, 0.45f), NatureKit.Fbm(p.x * 0.5f, p.z * 0.5f, 3));
            var green = Color.Lerp(new Color(0.09f, 0.13f, 0.05f), new Color(0.17f, 0.19f, 0.08f), NatureKit.Fbm(p.x * 0.3f, p.z * 0.3f, 3));
            var height = p.y + BeachShore.Eye;
            var grown = NatureKit.Step(0.75f, 1.9f, height + (NatureKit.Fbm(p.x * 0.45f, p.z * 0.45f, 3) - 0.5f) * 1.6f);
            var color = Color.Lerp(sand, green, grown);
            color.a = 1f;
            return color;
        }

        static Mesh SeaMesh()
        {
            const int columns = 170, rows = 76;
            var shaper = new NatureKit.Shaper();
            for (var c = 0; c <= columns; c++)
            {
                var yaw = Mathf.Lerp(BeachShore.YawFrom, BeachShore.YawTo, c / (float)columns);
                // From where the highest wave stops on the sand, to the horizon.
                var inner = BeachShore.Near(yaw);
                while (inner > 0.95f && BeachShore.Offshore(NatureKit.Polar(yaw, inner).x, NatureKit.Polar(yaw, inner).z) > -1f)
                    inner -= 0.05f;
                for (var row = 0; row < rows; row++)
                {
                    var t = row / (rows - 1f);
                    var r = inner + 11f * t + 900f * Mathf.Pow(t, 9f);
                    var p = NatureKit.Polar(yaw, r) + Vector3.up * (0.012f - BeachShore.Eye);
                    shaper.Add(p, Vector3.up, Color.white, Shore(p.x, p.z));
                }
            }
            NatureKit.Weave(shaper, 0, columns, rows);
            return shaper.Mesh();
        }

        static Vector3 LampAt() => NatureKit.Polar(k_LampYaw, k_LampAway) + Vector3.up * (k_LampHeight - BeachShore.Eye);

        static Vector3 On(float yaw, float r, float lift = 0f)
        {
            var p = NatureKit.Polar(yaw, r);
            return new Vector3(p.x, Land(p.x, p.z) + lift, p.z);
        }

        static void Headlands(NatureKit.Shaper solid)
        {
            var random = new Random(7);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            // Along both arms of the cove, biggest at the water; then a few alone on the sand.
            for (var i = 0; i < 34; i++)
            {
                var right = i < 22;
                var yaw = right ? Next(60f, 108f) : Next(-166f, -143f);
                var r = BeachShore.Far(yaw) + Next(-1.2f, 5f);
                var size = Next(0.5f, 1.7f) * (right ? 1f : 1.15f);
                var tone = Next(0.75f, 1.1f);
                NatureKit.Rock(solid, On(yaw, r, size * 0.1f), new Vector3(size, size * Next(0.55f, 0.95f), size * Next(0.7f, 1.1f)), 100 + i,
                    new Color(0.33f, 0.30f, 0.28f) * tone, 20, 13);
            }
            foreach (var (yaw, r, size) in new[] { (-172f, 4.6f, 0.34f), (152f, 5.4f, 0.46f), (158f, 5.9f, 0.26f), (-128f, 2.7f, 0.16f), (74f, 4.4f, 0.2f), (-38f, 4.9f, 0.42f), (-33f, 5.3f, 0.27f) })
                NatureKit.Rock(solid, On(yaw, r, size * 0.15f), new Vector3(size, size * 0.62f, size * 0.85f), 300 + (int)yaw, new Color(0.36f, 0.33f, 0.31f));
        }

        static void Palms(NatureKit.Shaper solid, NatureKit.Shaper leaves)
        {
            foreach (var (yaw, r, height, leanYaw, lean, seed) in new[]
            {
                (112f, 7.6f, 6.2f, -40f, 0.42f, 1), (126f, 10.5f, 7.6f, 20f, 0.22f, 2), (101f, 14f, 6.6f, -70f, 0.30f, 3),
                (139f, 8.8f, 5.2f, 80f, 0.36f, 4), (171f, 12f, 7f, 150f, 0.18f, 5), (-162f, 21f, 6.8f, 60f, 0.34f, 6), (88f, 24f, 7.4f, -20f, 0.25f, 7),
            })
                NatureKit.Palm(solid, leaves, On(yaw, r), height, NatureKit.Polar(leanYaw, lean), seed);
        }

        static void Dunes(NatureKit.Shaper leaves)
        {
            var random = new Random(31);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            var placed = 0;
            for (var tries = 0; placed < 1250 && tries < 20000; tries++)
            {
                var yaw = Next(64f, 212f);
                var r = Mathf.Lerp(5f, 30f, Mathf.Pow(Next(0f, 1f), 1.5f));
                var p = On(yaw, r);
                // It grows in drifts, not evenly.
                if (NatureKit.Fbm(p.x * 0.35f, p.z * 0.35f, 2) < Next(0.3f, 0.6f))
                    continue;
                if (p.y + BeachShore.Eye < 0.35f + Next(0f, 1f) || BeachShore.Offshore(p.x, p.z) > 0f && r < BeachShore.Far(yaw) + 2f)
                    continue;
                var dry = Next(0f, 1f);
                NatureKit.Grass(leaves, p, Next(0.35f, 0.85f) * (1f + r * 0.02f), new Color(0.09f, 0.11f, 0.05f),
                    Color.Lerp(new Color(0.22f, 0.30f, 0.12f), new Color(0.46f, 0.42f, 0.24f), dry * dry), 8, random);
                placed++;
            }
        }

        static void Lighthouse(NatureKit.Shaper solid)
        {
            var foot = NatureKit.Polar(k_LampYaw, k_LampAway) + Vector3.up * (k_LampHeight * 0.40f - BeachShore.Eye);
            var tall = k_LampHeight * 0.60f;
            var path = new List<Vector3>();
            for (var i = 0; i <= 20; i++)
                path.Add(foot + Vector3.up * (tall * i / 20f));
            // Banded red and white, a gallery, then the dark lantern room and its roof.
            NatureKit.Tube(solid, path, t => t < 0.80f ? Mathf.Lerp(2.0f, 1.25f, t / 0.8f) : t < 0.86f ? 1.75f : t < 0.96f ? 0.9f : 1.15f * (1f - t) / 0.04f,
                t => t >= 0.86f ? new Color(0.10f, 0.10f, 0.11f) : Mathf.FloorToInt(t * 6.25f) % 2 == 0 ? new Color(0.80f, 0.78f, 0.74f) : new Color(0.55f, 0.13f, 0.10f), 14);
        }

        static void FireLogs(NatureKit.Shaper solid)
        {
            for (var i = 0; i < 5; i++)
            {
                var yaw = i * 72f + 15f;
                var from = k_Fire + NatureKit.Polar(yaw, 0.30f) + Vector3.up * 0.035f;
                var to = k_Fire + NatureKit.Polar(yaw, 0.03f) + Vector3.up * 0.19f;
                NatureKit.Tube(solid, new[] { from, Vector3.Lerp(from, to, 0.5f) + Vector3.up * 0.01f, to }, t => 0.036f - 0.008f * t,
                    t => Color.Lerp(new Color(0.17f, 0.12f, 0.08f), new Color(0.03f, 0.025f, 0.02f), t * 1.4f), 8);
            }
            for (var i = 0; i < 11; i++)
                NatureKit.Rock(solid, k_Fire + NatureKit.Polar(i * 360f / 11f, 0.42f) + Vector3.up * 0.03f, new Vector3(0.085f, 0.065f, 0.075f), 400 + i, new Color(0.38f, 0.35f, 0.33f), 12, 8);
        }

        static Mesh FlameMesh()
        {
            var shaper = new NatureKit.Shaper();
            var a = shaper.Add(new Vector3(-0.36f, -0.05f, 0f), Vector3.up, Color.white, new Vector2(0f, 0f));
            shaper.Add(new Vector3(-0.36f, 0.66f, 0f), Vector3.up, Color.white, new Vector2(0f, 1f));
            shaper.Add(new Vector3(0.36f, 0.66f, 0f), Vector3.up, Color.white, new Vector2(1f, 1f));
            shaper.Add(new Vector3(0.36f, -0.05f, 0f), Vector3.up, Color.white, new Vector2(1f, 0f));
            shaper.Triangle(a, a + 1, a + 2);
            shaper.Triangle(a, a + 2, a + 3);
            return shaper.Mesh();
        }

        // ---- Things on the beach ----

        // Lying as cloth does on sand: never quite flat.
        static Mesh MatMesh(float width, float length)
        {
            const int columns = 14, rows = 19;
            var shaper = new NatureKit.Shaper();
            float Lift(float x, float z) => 0.022f * NatureKit.Fbm(x * 2.3f, z * 2.3f, 2);
            for (var c = 0; c <= columns; c++)
            {
                for (var r = 0; r < rows; r++)
                {
                    float u = c / (float)columns, v = r / (rows - 1f), x = (u - 0.5f) * width, z = (v - 0.5f) * length;
                    var normal = new Vector3(Lift(x - 0.04f, z) - Lift(x + 0.04f, z), 0.08f, Lift(x, z - 0.04f) - Lift(x, z + 0.04f)).normalized;
                    shaper.Add(new Vector3(x, Lift(x, z), z), normal, Color.white, new Vector2(u, v));
                }
            }
            NatureKit.Weave(shaper, 0, columns, rows);
            return shaper.Mesh();
        }

        static List<BBGrabbable> Stones(Transform parent, string folder)
        {
            var colors = new[] { new Color(0.44f, 0.45f, 0.49f), new Color(0.62f, 0.54f, 0.46f), new Color(0.26f, 0.29f, 0.34f), new Color(0.70f, 0.68f, 0.64f), new Color(0.47f, 0.33f, 0.28f) };
            var material = NatureKit.Material("Skipping stones", "BombayBlues/Nature Stone", folder);
            material.SetColor("_Color", Color.white);
            material.SetFloat("_Scale", 5f);
            material.SetFloat("_Bump", 0.22f);
            material.SetFloat("_Shine", 0.35f);
            var places = new[] { new Vector2(-0.19f, 0.03f), new Vector2(-0.07f, -0.06f), new Vector2(0.03f, 0.07f), new Vector2(0.12f, -0.04f), new Vector2(0.22f, 0.05f) };
            var stones = new List<BBGrabbable>();
            for (var i = 0; i < places.Length; i++)
            {
                var half = new Vector3(0.040f + 0.004f * (i % 3), 0.014f + 0.002f * (i % 2), 0.033f + 0.003f * (i % 2));
                // Worn smooth by the sea: an oval, only slightly uneven.
                var shaper = new NatureKit.Shaper();
                var seed = i * 7f;
                NatureKit.Ball(shaper, 24, 14, d => (Vector3.Scale(d, half) * (1f + 0.10f * (NatureKit.Fbm(d.x * 1.3f + seed, d.z * 1.3f + d.y, 2) - 0.5f)), colors[i], default));
                var stone = NatureKit.Place($"Skipping stone {i + 1}", parent, shaper.Mesh(), material, folder);
                stone.transform.localPosition = new Vector3(k_Rock.x + places[i].x, k_Rock.y + half.y + 0.006f, k_Rock.z + places[i].y);
                stone.transform.localRotation = Quaternion.Euler(0f, i * 67f, 0f);
                var collider = stone.AddComponent<SphereCollider>();
                collider.radius = 0.045f;
                // A trigger: hands find it, and the cursor's ray passes through to the water.
                collider.isTrigger = true;
                var grabbable = stone.AddComponent<BBGrabbable>();
                grabbable.Configure(snapToGrip: false, Vector3.zero, Vector3.zero, pinchRadius: 0.06f);
                stones.Add(grabbable);
            }
            return stones;
        }

        // ---- Lights ----

        static Mesh LightsMesh()
        {
            var random = new Random(1947);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var corners = new List<Vector2>();
            var lights = new List<Vector2>();
            var kinds = new List<Vector2>();
            var triangles = new List<int>();
            void Add(Vector3 centre, Color color, float size, float seed, int kind)
            {
                var first = vertices.Count;
                foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) })
                {
                    vertices.Add(centre);
                    colors.Add(color);
                    corners.Add(corner);
                    lights.Add(new Vector2(size, seed));
                    kinds.Add(new Vector2(kind, 0f));
                }
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            // Few bright stars and many faint ones, thicker along the Milky Way.
            var river = new Vector3(0.62f, 0.42f, -0.66f).normalized;
            for (var stars = 0; stars < 2600;)
            {
                var direction = NatureKit.Toward(Next(-180f, 180f), Mathf.Asin(Next(0.03f, 1f)) * Mathf.Rad2Deg);
                var inRiver = Mathf.Exp(-Mathf.Pow(Vector3.Dot(direction, river) / 0.2f, 2f));
                if (Next(0f, 1f) > 0.35f + 0.65f * inRiver || Vector3.Angle(direction, k_Moon) < 5f)
                    continue;
                var warm = Next(0f, 1f);
                var color = Color.Lerp(new Color(0.62f, 0.78f, 1f), new Color(1f, 0.84f, 0.66f), warm * warm);
                var bright = Mathf.Pow(Next(0f, 1f), 9f);
                // Dimmer near the horizon, through more air.
                Add(direction * 800f, color * (Mathf.Lerp(0.16f, 1.6f, bright) * Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(direction.y * 3f))), Mathf.Lerp(1.9f, 5.2f, bright), Next(0f, 1f), 0);
                stars++;
            }
            for (var i = 0; i < 38; i++)
                Add(On(Next(98f, 212f), Next(3.6f, 11f), Next(0.25f, 1.25f)), new Color(0.62f, 0.95f, 0.22f), Next(0.045f, 0.075f), Next(0f, 1f), 1);
            for (var i = 0; i < 22; i++)
                Add(k_Fire + new Vector3(Next(-0.08f, 0.08f), 0.3f, Next(-0.08f, 0.08f)), new Color(1.6f, 0.55f, 0.10f), Next(0.007f, 0.014f), Next(0f, 1f), 3);
            Add(LampAt(), new Color(1f, 0.72f, 0.36f) * 1.6f, 5.5f, 0f, 5);
            Add(LampAt(), new Color(0.13f, 0.10f, 0.06f), 5f, 0f, 4);
            Add(LampAt(), new Color(0.13f, 0.10f, 0.06f), 5f, 0.5f, 4);
            Add(Vector3.up * 300f, new Color(0.9f, 0.95f, 1f), 1.1f, 0.35f, 2);
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, lights);
            mesh.SetUVs(2, kinds);
            mesh.SetTriangles(triangles, 0);
            // The shader moves them: never cull it.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1800f);
            return mesh;
        }

        // A handwoven dhurrie: indigo, unbleached cotton and madder, in stepped diamonds between bands.
        static Color32[] WeavePixels(int width, int height)
        {
            var indigo = new Color(0.11f, 0.17f, 0.36f);
            var cotton = new Color(0.80f, 0.74f, 0.62f);
            var madder = new Color(0.56f, 0.17f, 0.12f);
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    int px = x / 4, py = y / 4, w = width / 4, h = height / 4;
                    var band = py % 48;
                    var step = Mathf.Abs(px % 32 - 16) / 2 * 2 + Mathf.Abs(band - 24) / 2 * 2;
                    var color = band < 3 || band >= 45 ? madder : band < 5 || band >= 43 ? cotton : band < 8 || band >= 40 ? indigo
                        : step < 4 ? cotton : step < 8 ? madder : step < 11 ? cotton : step < 13 ? indigo : (px + py) % 8 == 0 ? cotton : indigo;
                    if (px < 4 || px >= w - 4 || py < 4 || py >= h - 4)
                        color = cotton;
                    // Each thread passes over and under, and none is dyed quite alike.
                    var thread = 0.80f + 0.20f * Mathf.Abs(Mathf.Sin((x + (py % 2) * 2) * Mathf.PI / 4f)) * Mathf.Abs(Mathf.Sin(y * Mathf.PI / 4f + 0.4f));
                    pixels[y * width + x] = color * (thread * (0.9f + 0.2f * Mathf.PerlinNoise(px * 0.7f, py * 0.21f)));
                }
            }
            return pixels;
        }
    }
}
