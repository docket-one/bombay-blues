using System;
using System.Collections.Generic;
using System.IO;
using BombayBlues.Experiences;
using CardboardXR.Demos;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace ProjectBootstrap
{
    // The Dome's scene, built from DomeHall's numbers: the screen, the rim, steps, chairs, stage, crowd, beams
    // and rising lanterns. All made here, so nothing to license or download except the music.
    sealed class DomeSetup : DemoSetup, IPosedShots
    {
        public override string Name => "Dome";
        public override int Order => 31;
        public override DemoCatalog.Entry Entry => new()
        {
            Id = "the-dome", Title = "The Dome",
            Description = "The Dome: a seat in a great hall whose inside is one screen. Watch a show drawn live all round you, or fill the dome with your own videos.",
            Tagline = "A show all round you", Icon = "cinema", Category = "cinema",
            Art = WorldBuilder.Tile("dome-cover"), Tint = new Color(0.45f, 0.25f, 0.55f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.On },
        };

        const string k_Audio = "Assets/BombayBlues/Audio/";
        // What a surface is, for BombayBlues/Dome Hall (uv1.x).
        const float k_Plain = 0f, k_Person = 1f, k_StageLight = 2f, k_Phone = 3f;

        DomeShow m_Show;

        public override void BuildScene(string folder)
        {
            var root = new GameObject("The Dome");
            m_Show = root.AddComponent<DomeShow>();
            var hall = new GameObject("Hall").transform;
            hall.SetParent(root.transform, false);

            var screen = NatureKit.Material("Dome screen", "BombayBlues/Dome Screen", folder);
            screen.SetTexture("_Detail", NatureKit.Detail());
            NatureKit.Place("Screen", hall, Screen(), screen, folder);
            var lit = NatureKit.Material("Dome hall", "BombayBlues/Dome Hall", folder);
            NatureKit.Place("Shell", hall, Shell(), lit, folder);
            NatureKit.Place("Stage", hall, Stage(), lit, folder);
            var names = new[] { "Lower", "Middle", "Upper" };
            var crowds = Crowd();
            for (var level = 0; level < DomeHall.Levels.Length; level++)
            {
                NatureKit.Place(names[level] + " steps", hall, Steps(level), lit, folder);
                // In four slices, so those behind you cost nothing.
                for (var slice = 0; slice < 4; slice++)
                    if (crowds[level, slice].Points.Count > 0)
                        NatureKit.Place($"{names[level]} crowd {slice + 1}", hall, crowds[level, slice].Mesh(), lit, folder);
            }
            NatureKit.Place("People near you", hall, Neighbours(), lit, folder);
            var beams = NatureKit.Material("Dome beam", "BombayBlues/Dome Beam", folder);
            Everywhere(NatureKit.Place("Beams", hall, Beams(), beams, folder));
            Everywhere(NatureKit.Place("Lanterns", hall, Lanterns(), beams, folder));

            AudioSource Source(string name)
            {
                var source = new GameObject(name).AddComponent<AudioSource>();
                source.transform.SetParent(root.transform, false);
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                return source;
            }
            var music = Source("Sound");
            var crowd = Source("Crowd");
            var sound = music.gameObject.AddComponent<DomeSound>();
            Set(sound, ("m_Source", music), ("m_Crowd", crowd), ("m_Applause", AssetDatabase.LoadAssetAtPath<AudioClip>(k_Audio + "Dome/applause.wav")));
            var song = MusicLibrary.For("dome");
            Set(m_Show, ("m_Hall", hall), ("m_Sound", sound), ("m_Screen", screen), ("m_Music", song.clip));
            var fields = new SerializedObject(m_Show);
            fields.FindProperty("m_Credit").stringValue = song.credit;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Set(UnityEngine.Object target, params (string name, UnityEngine.Object value)[] values)
        {
            var fields = new SerializedObject(target);
            foreach (var (name, value) in values)
                fields.FindProperty(name).objectReferenceValue = value;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        // Its shader moves it far from where it was built.
        static void Everywhere(GameObject thing) => thing.GetComponent<MeshFilter>().sharedMesh.bounds = new Bounds(DomeHall.Centre, Vector3.one * 160f);

        public (string name, float yaw, float pitch, Action pose)[] Poses()
        {
            (string, float, float, Action) At(string name, int seat, int scene, float at, float up = -18f, float yaw = 0f, float window = 1f) =>
                (name, yaw, up, () => m_Show.Pose(seat, scene, at, window));
            var list = new List<(string, float, float, Action)>
            {
                At("10-small", 1, 0, 6f, window: 0f), At("11-opening", 1, 0, 13f, window: 0.5f), At("12-dawn", 1, 0, 34f), At("13-sun", 1, 0, 56f), At("14-dawn-side", 1, 0, 50f, -14f, 70f),
                At("15-rangoli", 1, 1, 30f), At("16-rangoli-up", 1, 1, 45f, -55f), At("17-lanterns", 1, 2, 40f), At("18-lanterns-up", 0, 2, 55f, -40f),
                At("19-stars", 1, 3, 12f), At("20-planet", 1, 3, 40f), At("21-planet-over", 1, 3, 66f, -32f),
                At("22-front", 0, 0, 50f), At("23-high", 2, 1, 40f, -4f), At("24-high-down", 2, 2, 40f, 16f), At("25-behind", 1, 2, 40f, -10f, 180f), At("26-row", 1, 0, 50f, 26f),
            };
            // A film: the picture this scene was given for it, or the app's own tile art.
            var still = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BombayBlues/Art/Tiles/drone-racer-cover.jpg");
            foreach (DomeVideo.Layout layout in Enum.GetValues(typeof(DomeVideo.Layout)))
                list.Add(($"{30 + (int)layout}-film-{layout.ToString().ToLowerInvariant()}", 0f, -18f, () => m_Show.PoseFilm(1, still, layout)));
            return list.ToArray();
        }

        // ---- The hall ----

        // The dome's inside from its rim to overhead, facing in.
        static Mesh Screen()
        {
            const int around = 96, up = 40;
            var shaper = new NatureKit.Shaper();
            for (var y = 0; y <= up; y++)
            {
                for (var x = 0; x <= around; x++)
                {
                    var yaw = x * 360f / around - 180f;
                    var at = DomeHall.OnScreen(yaw, Mathf.Lerp(DomeHall.Edge(yaw), 90f, y / (float)up));
                    shaper.Add(at, (DomeHall.Centre - at).normalized, Color.white);
                }
            }
            Join(shaper, around, up);
            return shaper.Mesh();
        }

        static void Join(NatureKit.Shaper shaper, int across, int up, int from = 0)
        {
            for (var y = 0; y < up; y++)
            {
                for (var x = 0; x < across; x++)
                {
                    int a = from + y * (across + 1) + x, b = a + across + 1;
                    shaper.Triangle(a, b, a + 1);
                    shaper.Triangle(a + 1, b, b + 1);
                }
            }
        }

        // The wall below the screen, its bright rim, and the floor.
        static Mesh Shell()
        {
            const int around = 96;
            var shaper = new NatureKit.Shaper();
            var wall = new Color(0.10f, 0.10f, 0.13f);
            for (var y = 0; y <= 4; y++)
            {
                for (var x = 0; x <= around; x++)
                {
                    var yaw = x * 360f / around - 180f;
                    var low = -8f;
                    var at = DomeHall.OnScreen(yaw, Mathf.Lerp(low, DomeHall.Edge(yaw), y / 4f));
                    shaper.Add(at, (DomeHall.Centre - at).normalized, wall);
                }
            }
            Join(shaper, around, 4);
            // Ribs up the wall with a small lamp on each, so the dark behind you is a building, not a void.
            for (var i = 0; i < 48; i++)
            {
                var yaw = i * 7.5f - 180f;
                var top = DomeHall.Edge(yaw);
                if (top < 4f)
                    continue;
                var side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
                var start = shaper.Points.Count;
                for (var y = 0; y <= 8; y++)
                {
                    var at = DomeHall.OnScreen(yaw, Mathf.Lerp(-8f, top, y / 8f));
                    var inward = (DomeHall.Centre - at).normalized;
                    shaper.Add(at - side * 0.22f, -side, wall * 0.8f);
                    shaper.Add(at - side * 0.16f + inward * 0.9f, inward - side * 0.4f, wall * 2.2f, default, new Vector2(k_Plain, 0.10f));
                    shaper.Add(at + side * 0.16f + inward * 0.9f, inward + side * 0.4f, wall * 2.2f, default, new Vector2(k_Plain, 0.10f));
                    shaper.Add(at + side * 0.22f, side, wall * 0.8f);
                }
                Join(shaper, 3, 8, start);
                var lamp = DomeHall.OnScreen(yaw, top - 3.2f);
                var into = (DomeHall.Centre - lamp).normalized;
                var lift = Vector3.Cross(into, side);
                start = shaper.Points.Count;
                foreach (var corner in new[] { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f) })
                    shaper.Add(lamp + into * 0.95f + side * (corner.x * 0.10f) + lift * (corner.y * 0.55f), into, new Color(1f, 0.72f, 0.42f), new Vector2(0f, 0f), new Vector2(k_StageLight, 0f));
                shaper.Triangle(start, start + 1, start + 2);
                shaper.Triangle(start, start + 2, start + 3);
            }
            // The rim: a narrow ledge that catches the light, so the screen has an edge.
            var first = shaper.Points.Count;
            for (var y = 0; y <= 1; y++)
            {
                for (var x = 0; x <= around; x++)
                {
                    var yaw = x * 360f / around - 180f;
                    var at = DomeHall.OnScreen(yaw, DomeHall.Edge(yaw));
                    shaper.Add(Vector3.Lerp(at, DomeHall.Centre + Vector3.up * (at.y - DomeHall.Centre.y), y * 0.022f), Vector3.up, new Color(0.35f, 0.35f, 0.40f), default, new Vector2(k_Plain, 0.35f));
                }
            }
            Join(shaper, around, 1, first);
            first = shaper.Points.Count;
            shaper.Add(new Vector3(0f, -0.6f, 0f), Vector3.up, wall * 0.7f);
            for (var x = 0; x <= 48; x++)
                shaper.Add(NatureKit.Polar(x * 7.5f, DomeHall.Radius * 0.99f) + Vector3.down * 0.6f, Vector3.up, wall * 0.7f);
            for (var x = 0; x < 48; x++)
                shaper.Triangle(first, first + 1 + x, first + 2 + x);
            return shaper.Mesh();
        }

        // A round stage in two steps, edged with light, with a few dark stacks on it for scale.
        static Mesh Stage()
        {
            var shaper = new NatureKit.Shaper();
            void Drum(Vector3 centre, float radius, float low, float high, Color color, float kind, int sides = 48)
            {
                var first = shaper.Points.Count;
                for (var x = 0; x <= sides; x++)
                {
                    var out1 = NatureKit.Polar(x * 360f / sides, 1f);
                    shaper.Add(centre + out1 * radius + Vector3.up * low, out1, color, default, new Vector2(kind, 0f));
                    shaper.Add(centre + out1 * radius + Vector3.up * high, out1, color, default, new Vector2(kind, 0f));
                }
                for (var x = 0; x < sides; x++)
                {
                    shaper.Triangle(first + x * 2, first + x * 2 + 1, first + x * 2 + 2);
                    shaper.Triangle(first + x * 2 + 2, first + x * 2 + 1, first + x * 2 + 3);
                }
            }
            void Top(Vector3 centre, float radius, float high, Color color, int sides = 48)
            {
                var first = shaper.Add(centre + Vector3.up * high, Vector3.up, color);
                for (var x = 0; x <= sides; x++)
                    shaper.Add(centre + NatureKit.Polar(x * 360f / sides, radius) + Vector3.up * high, Vector3.up, color);
                for (var x = 0; x < sides; x++)
                    shaper.Triangle(first, first + 1 + x, first + 2 + x);
            }
            var at = DomeHall.Stage;
            var deck = new Color(0.16f, 0.16f, 0.19f);
            var light = new Color(1f, 0.92f, 0.80f);
            Drum(at, 10f, -0.6f, 0.75f, deck, k_Plain);
            Drum(at, 10.03f, 0.75f, 0.87f, light, k_StageLight);
            Top(at, 10f, 0.86f, deck);
            Drum(at + Vector3.forward * 1.2f, 6f, 0.86f, 1.35f, deck, k_Plain);
            Drum(at + Vector3.forward * 1.2f, 6.03f, 1.35f, 1.44f, light, k_StageLight);
            Top(at + Vector3.forward * 1.2f, 6f, 1.43f, deck);
            for (var i = 0; i < 6; i++)
            {
                var x = (i - 2.5f) * 1.9f;
                var foot = at + new Vector3(x, 0f, 5f - Mathf.Abs(x) * 0.35f);
                Drum(foot, 0.45f, 1.43f, 2.6f + (i % 2) * 0.8f, deck * 0.8f, k_Plain, 8);
                Drum(foot, 0.47f, 2.6f + (i % 2) * 0.8f, 2.72f + (i % 2) * 0.8f, light, k_StageLight, 8);
            }
            return shaper.Mesh();
        }

        // The concrete under the seats, with a rail of chair backs along each row.
        static Mesh Steps(int index)
        {
            var level = DomeHall.Levels[index];
            var shaper = new NatureKit.Shaper();
            var tread = new Color(0.12f, 0.12f, 0.15f);
            var riser = new Color(0.08f, 0.08f, 0.10f);
            var chair = new Color(0.24f, 0.10f, 0.13f);
            const int around = 40;
            const float arc = DomeHall.HalfArc + 3f;
            void Strip(Func<float, Vector3> low, Func<float, Vector3> high, Func<float, Vector3> normal, Color color, float edge)
            {
                for (var x = 0; x < around; x++)
                {
                    float a = Mathf.Lerp(-arc, arc, x / (float)around), b = Mathf.Lerp(-arc, arc, (x + 1f) / around);
                    if (!DomeHall.Fits(low(a)) || !DomeHall.Fits(low(b)))
                        continue;
                    var first = shaper.Add(low(a), normal(a), color);
                    shaper.Add(high(a), normal(a), color, default, new Vector2(k_Plain, edge));
                    shaper.Add(low(b), normal(b), color);
                    shaper.Add(high(b), normal(b), color, default, new Vector2(k_Plain, edge));
                    shaper.Triangle(first, first + 1, first + 2);
                    shaper.Triangle(first + 2, first + 1, first + 3);
                }
            }
            Vector3 Point(float round, float distance, float height) => DomeHall.Stage + Quaternion.Euler(0f, 180f + round, 0f) * Vector3.forward * distance + Vector3.up * height;
            Vector3 Inward(float round) => Quaternion.Euler(0f, round, 0f) * Vector3.forward;
            // The front of the level, down to the floor.
            Strip(r => Point(r, level.Near - 0.6f, -0.6f), r => Point(r, level.Near - 0.6f, level.Low + 0.75f), Inward, riser, 0.10f);
            for (var row = 0; row < level.Rows; row++)
            {
                float near = level.Out(row) - 0.5f, far = near + DomeHall.RowGap, high = level.Height(row), next = high + DomeHall.RowGap * level.Rake;
                Strip(r => Point(r, near, high), r => Point(r, far, high), _ => Vector3.up, tread, 0f);
                Strip(r => Point(r, far, high), r => Point(r, far, next), Inward, riser, 0f);
                Strip(r => Point(r, near + 0.72f, high + 0.40f), r => Point(r, near + 0.80f, high + 0.88f), r => -Inward(r), chair, 0.10f);
            }
            return shaper.Mesh();
        }

        static readonly Color[] s_Clothes = { new(0.20f, 0.20f, 0.26f), new(0.34f, 0.16f, 0.14f), new(0.14f, 0.22f, 0.32f), new(0.36f, 0.30f, 0.20f), new(0.16f, 0.26f, 0.20f), new(0.30f, 0.20f, 0.34f) };

        // Anyone this near one of your three seats is made in the round instead (Neighbours).
        static bool Near(Vector3 at)
        {
            for (var i = 0; i < DomeHall.SeatNames.Length; i++)
                if (Vector3.Distance(DomeHall.Seat(i), at) < 3.1f)
                    return true;
            return false;
        }

        static bool Yours(Vector3 at)
        {
            for (var i = 0; i < DomeHall.SeatNames.Length; i++)
                if (Vector3.Distance(DomeHall.Seat(i), at) < 0.4f)
                    return true;
            return false;
        }

        // Everyone further off: a head and shoulders cut from a flat shape that faces the stage.
        static NatureKit.Shaper[,] Crowd()
        {
            var random = new Random(17);
            var slices = new NatureKit.Shaper[DomeHall.Levels.Length, 4];
            for (var l = 0; l < DomeHall.Levels.Length; l++)
                for (var s = 0; s < 4; s++)
                    slices[l, s] = new NatureKit.Shaper();
            foreach (var (level, _, at, round) in DomeHall.Seats())
            {
                var empty = random.NextDouble() < 0.1;
                float tall = 0.94f + (float)random.NextDouble() * 0.14f, wide = 0.9f + (float)random.NextDouble() * 0.2f, phase = (float)random.NextDouble();
                var cloth = s_Clothes[random.Next(s_Clothes.Length)] * (0.7f + (float)random.NextDouble() * 0.5f);
                var raised = random.NextDouble() < 0.05;
                if (empty || Near(at))
                    continue;
                var shaper = slices[level, Mathf.Clamp(Mathf.FloorToInt((round + DomeHall.HalfArc) / (DomeHall.HalfArc * 0.5f)), 0, 3)];
                var inward = Quaternion.Euler(0f, round, 0f) * Vector3.forward;
                var across = Vector3.Cross(Vector3.up, inward);
                int Corner(float x, float y, float edge, Color color) =>
                    shaper.Add(at + across * (x * wide) + Vector3.up * (y * tall), -inward * 0.4f + Vector3.up * 0.5f, color, new Vector2(Mathf.InverseLerp(0.4f, 1.3f, y), phase), new Vector2(k_Person, edge));
                // Shoulders.
                int a = Corner(-0.25f, 0.42f, 0f, cloth), b = Corner(-0.23f, 0.86f, 0.7f, cloth), c = Corner(-0.09f, 0.98f, 0.9f, cloth), d = Corner(0.09f, 0.98f, 0.9f, cloth), e = Corner(0.23f, 0.86f, 0.7f, cloth), f = Corner(0.25f, 0.42f, 0f, cloth);
                shaper.Triangle(a, b, c);
                shaper.Triangle(a, c, d);
                shaper.Triangle(a, d, f);
                shaper.Triangle(d, e, f);
                // Head.
                var hair = new Color(0.05f, 0.04f, 0.045f);
                int g = Corner(-0.05f, 0.96f, 0.2f, hair), h = Corner(-0.095f, 1.10f, 0.7f, hair), i = Corner(-0.05f, 1.22f, 1f, hair), j = Corner(0.05f, 1.22f, 1f, hair), k = Corner(0.095f, 1.10f, 0.7f, hair), m = Corner(0.05f, 0.96f, 0.2f, hair);
                shaper.Triangle(g, h, i);
                shaper.Triangle(g, i, j);
                shaper.Triangle(g, j, k);
                shaper.Triangle(g, k, m);
                if (!raised)
                    continue;
                // A phone held up.
                var phone = new Color(0.55f, 0.70f, 1f);
                var first = shaper.Points.Count;
                foreach (var (x, y) in new[] { (0.16f, 1.42f), (0.16f, 1.50f), (0.31f, 1.50f), (0.31f, 1.42f) })
                    shaper.Add(at + across * x + Vector3.up * y, -inward, phone, new Vector2(1f, phase), new Vector2(k_Phone, 0f));
                shaper.Triangle(first, first + 1, first + 2);
                shaper.Triangle(first, first + 2, first + 3);
            }
            return slices;
        }

        // The rows round your seats: real heads, shoulders and chair backs, since these are close enough to see
        // round. Your own seat is empty but for its arms.
        static Mesh Neighbours()
        {
            var random = new Random(5);
            var shaper = new NatureKit.Shaper();
            foreach (var (_, _, at, round) in DomeHall.Seats())
            {
                float tall = 0.95f + (float)random.NextDouble() * 0.1f, phase = (float)random.NextDouble(), lean = (float)random.NextDouble() * 0.06f - 0.03f;
                var cloth = s_Clothes[random.Next(s_Clothes.Length)] * (0.8f + (float)random.NextDouble() * 0.4f);
                var empty = random.NextDouble() < 0.08;
                if (!Near(at))
                    continue;
                var turn = Quaternion.Euler(0f, round, 0f);
                void Round(Vector3 centre, Vector3 size, Color color, float sway, int around = 12, int rows = 7)
                {
                    var first = shaper.Points.Count;
                    for (var y = 0; y <= rows; y++)
                    {
                        for (var x = 0; x <= around; x++)
                        {
                            var n = Quaternion.Euler(90f - y * 180f / rows, x * 360f / around, 0f) * Vector3.forward;
                            // Edges as seen from behind, where the screen lights them.
                            shaper.Add(at + turn * (centre + Vector3.Scale(n, size)), turn * n, color, new Vector2(sway, phase), new Vector2(k_Person, Mathf.Clamp01(1f + n.z * 1.2f) * Mathf.Clamp01(n.y * 0.7f + 0.45f) * 0.55f));
                        }
                    }
                    Join(shaper, around, rows, first);
                }
                // The chair: a back you can see the top of, and arms.
                var chair = new Color(0.24f, 0.10f, 0.13f);
                foreach (var side in new[] { -1f, 1f })
                    Round(new Vector3(side * 0.29f, 0.62f, 0.02f), new Vector3(0.035f, 0.03f, 0.22f), chair, 0f, 6, 3);
                if (Yours(at))
                    continue;
                Round(new Vector3(0f, 0.62f, -0.24f), new Vector3(0.24f, 0.30f, 0.05f), chair, 0f, 8, 5);
                if (empty)
                    continue;
                Round(new Vector3(lean, 0.66f * tall, -0.06f), new Vector3(0.22f, 0.30f, 0.13f), cloth, 0.3f);
                Round(new Vector3(lean, 1.00f * tall, -0.05f), new Vector3(0.055f, 0.09f, 0.055f), new Color(0.32f, 0.20f, 0.14f), 0.7f, 8, 4);
                Round(new Vector3(lean * 1.4f, 1.15f * tall, -0.03f), new Vector3(0.082f, 0.115f, 0.098f), new Color(0.05f, 0.04f, 0.045f), 1f);
            }
            return shaper.Mesh();
        }

        // ---- Light in the air ----

        static Mesh Beams()
        {
            var shaper = new NatureKit.Shaper();
            void Beam(Vector3 from, Vector3 way, Color color, float phase)
            {
                const int parts = 8;
                var first = shaper.Points.Count;
                for (var i = 0; i <= parts; i++)
                    foreach (var side in new[] { -1f, 1f })
                        shaper.Add(from, way.normalized, color, new Vector2(side, i / (float)parts), new Vector2(phase, 0f));
                for (var i = 0; i < parts; i++)
                {
                    var a = first + i * 2;
                    shaper.Triangle(a, a + 1, a + 2);
                    shaper.Triangle(a + 2, a + 1, a + 3);
                }
            }
            for (var i = 0; i < 12; i++)
            {
                var x = (i - 5.5f) / 5.5f;
                Beam(DomeHall.Stage + new Vector3(x * 9.4f, 0.9f, 2.5f - Mathf.Abs(x) * 3f), new Vector3(x * 0.9f, 1.15f, -0.55f), i % 3 == 0 ? new Color(1f, 0.75f, 0.5f) : new Color(0.75f, 0.80f, 1f), i * 0.083f);
            }
            for (var i = 0; i < 8; i++)
            {
                // From the rim, crossing over the seats.
                var side = i < 4 ? -1f : 1f;
                var from = DomeHall.OnScreen(side * (88f + (i % 4) * 9f), DomeHall.Edge(88f + (i % 4) * 9f) + 1f);
                Beam(Vector3.Lerp(from, DomeHall.Centre, 0.02f), new Vector3(-side, 0.18f + 0.1f * (i % 4), 0.25f), new Color(0.9f, 0.8f, 1f), 0.4f + i * 0.11f);
            }
            return shaper.Mesh();
        }

        // Where each lantern starts; the shader lifts it (they can't be seen until then).
        static Mesh Lanterns()
        {
            var random = new Random(3);
            var shaper = new NatureKit.Shaper();
            for (var i = 0; i < 90; i++)
            {
                var yaw = (float)random.NextDouble() * 200f - 100f;
                var out1 = 13f + (float)random.NextDouble() * 30f;
                var from = NatureKit.Polar(yaw, out1) + new Vector3(0f, -2f, 4f);
                var phase = (float)random.NextDouble();
                var color = Color.Lerp(new Color(1f, 0.36f, 0.08f), new Color(1f, 0.62f, 0.22f), (float)random.NextDouble());
                var first = shaper.Points.Count;
                foreach (var corner in new[] { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f) })
                    shaper.Add(from, from, color, corner, new Vector2(phase, 1f));
                shaper.Triangle(first, first + 1, first + 2);
                shaper.Triangle(first, first + 2, first + 3);
            }
            return shaper.Mesh();
        }
    }
}
