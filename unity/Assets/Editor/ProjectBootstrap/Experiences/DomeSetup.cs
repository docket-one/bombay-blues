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
    // The Dome's scene, built from DomeHall's numbers: the screen, the rim, steps, seats, stage, beams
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
        const float k_Plain = 0f, k_StageLight = 2f, k_Lamp = 3f;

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
            var seats = Seats();
            for (var level = 0; level < DomeHall.Levels.Length; level++)
            {
                NatureKit.Place(names[level] + " steps", hall, Steps(level), lit, folder);
                // In four slices, so those behind you cost nothing.
                for (var slice = 0; slice < 4; slice++)
                    if (seats[level, slice].Points.Count > 0)
                        NatureKit.Place($"{names[level]} seats {slice + 1}", hall, seats[level, slice].Mesh(), lit, folder);
            }
            var beams = NatureKit.Material("Dome beam", "BombayBlues/Dome Beam", folder);
            Everywhere(NatureKit.Place("Beams", hall, Beams(), beams, folder));
            Everywhere(NatureKit.Place("Lanterns", hall, Lanterns(), beams, folder));
            Everywhere(NatureKit.Place("Lasers", hall, Lasers(), beams, folder));
            Everywhere(NatureKit.Place("Sparks", hall, Sparks(), beams, folder));

            AudioSource Source(string name)
            {
                var source = new GameObject(name).AddComponent<AudioSource>();
                source.transform.SetParent(root.transform, false);
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                return source;
            }
            var music = Source("Sound");
            var sound = music.gameObject.AddComponent<DomeSound>();
            Set(sound, ("m_Source", music));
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
                At("10-small", 1, 0, 6f, window: 0f), At("11-opening", 1, 0, 13f, window: 0.5f), At("9-whale", 1, 0, 44f, -34f, 12f), At("8-seat", 1, 0, 56f, 38f), At("12-dawn", 1, 0, 34f), At("13-sun", 1, 0, 56f), At("14-dawn-side", 1, 0, 50f, -14f, 70f),
                At("15-rangoli", 1, 1, 30f), At("16-rangoli-up", 1, 1, 45f, -55f), At("17-lanterns", 1, 2, 40f), At("18-lanterns-up", 0, 2, 55f, -40f),
                At("19-stars", 1, 3, 12f), At("20-planet", 1, 3, 40f), At("21-planet-over", 1, 3, 66f, -32f),
                At("22-front", 0, 0, 50f), At("23-high", 2, 1, 40f, -4f), At("24-high-down", 2, 2, 40f, 16f), At("25-behind", 1, 2, 40f, -10f, 180f), At("26-row", 1, 0, 50f, 26f, 60f), At("27-finale", 1, 3, 74f), At("28-fireworks", 1, 2, 46f, -26f, 10f),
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
                    shaper.Add(at - side * 0.16f + inward * 0.9f, inward - side * 0.4f, wall * 2.2f, default, new Vector2(k_Plain, 0.35f));
                    shaper.Add(at + side * 0.16f + inward * 0.9f, inward + side * 0.4f, wall * 2.2f, default, new Vector2(k_Plain, 0.35f));
                    shaper.Add(at + side * 0.22f, side, wall * 0.8f);
                }
                Join(shaper, 3, 8, start);
                var lamp = DomeHall.OnScreen(yaw, top - 3.2f);
                var into = (DomeHall.Centre - lamp).normalized;
                var lift = Vector3.Cross(into, side);
                start = shaper.Points.Count;
                foreach (var corner in new[] { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f) })
                    shaper.Add(lamp + into * 0.95f + side * (corner.x * 0.10f) + lift * (corner.y * 0.55f), into, new Color(1f, 0.62f, 0.30f), default, new Vector2(k_Lamp, 0f));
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
                    shaper.Add(Vector3.Lerp(at, DomeHall.Centre + Vector3.up * (at.y - DomeHall.Centre.y), y * 0.022f), Vector3.up, new Color(0.35f, 0.35f, 0.40f), default, new Vector2(k_Plain, 0.8f));
                }
            }
            Join(shaper, around, 1, first);
            // A line of light just under the screen, and two round the wall behind you, in the screen's colours.
            foreach (var (drop, wide, bright) in new[] { (0.55f, 0.16f, 1.3f), (4.6f, 0.10f, 0.8f), (9.2f, 0.10f, 0.6f) })
            {
                first = shaper.Points.Count;
                for (var y = 0; y <= 1; y++)
                    for (var x = 0; x <= around; x++)
                    {
                        var yaw = x * 360f / around - 180f;
                        var at = DomeHall.OnScreen(yaw, Mathf.Max(DomeHall.Edge(yaw) - drop - y * wide, -7f));
                        shaper.Add(Vector3.Lerp(at, DomeHall.Centre, 0.024f), (DomeHall.Centre - at).normalized, Color.white * (bright * (drop < 1f || DomeHall.Edge(yaw) > 4f ? 1f : 0f)), default, new Vector2(k_StageLight, 0f));
                    }
                Join(shaper, around, 1, first);
            }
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
            void Drum(Vector3 centre, float radius, float low, float high, Color color, float kind, int sides = 64)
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
            void Top(Vector3 centre, float radius, float high, Color color, int sides = 64)
            {
                var first = shaper.Add(centre + Vector3.up * high, Vector3.up, color, default, new Vector2(k_Plain, 1f));
                for (var x = 0; x <= sides; x++)
                    shaper.Add(centre + NatureKit.Polar(x * 360f / sides, radius) + Vector3.up * high, Vector3.up, color, default, new Vector2(k_Plain, 1f));
                for (var x = 0; x < sides; x++)
                    shaper.Triangle(first, first + 1 + x, first + 2 + x);
            }
            var at = DomeHall.Stage;
            var deck = new Color(0.045f, 0.045f, 0.055f);
            var light = new Color(1f, 0.92f, 0.80f);
            Drum(at, 10f, -0.6f, 0.75f, deck, k_Plain);
            Drum(at, 10.03f, 0.75f, 0.87f, light, k_StageLight);
            Top(at, 10f, 0.86f, deck);
            Drum(at + Vector3.forward * 1.2f, 6f, 0.86f, 1.35f, deck, k_Plain);
            Drum(at + Vector3.forward * 1.2f, 6.03f, 1.35f, 1.44f, light, k_StageLight);
            Top(at + Vector3.forward * 1.2f, 6f, 1.43f, deck);
            // Rings of light set into the deck, just proud of it.
            void Inlay(Vector3 centre, float radius, float wide, float high)
            {
                var first = shaper.Points.Count;
                for (var x = 0; x <= 64; x++)
                    foreach (var edge in new[] { radius, radius + wide })
                        shaper.Add(centre + NatureKit.Polar(x * 5.625f, edge) + Vector3.up * high, Vector3.up, light * 0.8f, default, new Vector2(k_StageLight, 0f));
                for (var x = 0; x < 64; x++)
                {
                    shaper.Triangle(first + x * 2, first + x * 2 + 1, first + x * 2 + 2);
                    shaper.Triangle(first + x * 2 + 2, first + x * 2 + 1, first + x * 2 + 3);
                }
            }
            Inlay(at, 8.4f, 0.10f, 0.875f);
            Inlay(at + Vector3.forward * 1.2f, 4.2f, 0.09f, 1.445f);
            Inlay(at + Vector3.forward * 1.2f, 2.2f, 0.07f, 1.445f);
            for (var i = 0; i < 6; i++)
            {
                var x = (i - 2.5f) * 1.9f;
                var foot = at + new Vector3(x, 0f, 5f - Mathf.Abs(x) * 0.35f);
                Drum(foot, 0.45f, 1.43f, 2.6f + (i % 2) * 0.8f, deck * 0.8f, k_Plain, 8);
                Drum(foot, 0.47f, 2.6f + (i % 2) * 0.8f, 2.72f + (i % 2) * 0.8f, light, k_StageLight, 8);
            }
            return shaper.Mesh();
        }

        // The steps under the seats, with their lights.
        static Mesh Steps(int index)
        {
            var level = DomeHall.Levels[index];
            var shaper = new NatureKit.Shaper();
            var tread = new Color(0.12f, 0.12f, 0.15f);
            var riser = new Color(0.08f, 0.08f, 0.10f);
            var lamp = new Color(1f, 0.62f, 0.28f);
            const int around = 40;
            const float arc = DomeHall.HalfArc + 3f;
            void Strip(Func<float, Vector3> low, Func<float, Vector3> high, Func<float, Vector3> normal, Color color, float polish, float kind = k_Plain)
            {
                for (var x = 0; x < around; x++)
                {
                    float a = Mathf.Lerp(-arc, arc, x / (float)around), b = Mathf.Lerp(-arc, arc, (x + 1f) / around);
                    if (!DomeHall.Fits(low(a)) || !DomeHall.Fits(low(b)))
                        continue;
                    var what = new Vector2(kind, polish);
                    var first = shaper.Add(low(a), normal(a), color, default, what);
                    shaper.Add(high(a), normal(a), color, default, what);
                    shaper.Add(low(b), normal(b), color, default, what);
                    shaper.Add(high(b), normal(b), color, default, what);
                    shaper.Triangle(first, first + 1, first + 2);
                    shaper.Triangle(first + 2, first + 1, first + 3);
                }
            }
            Vector3 Point(float round, float distance, float height) => DomeHall.Stage + Quaternion.Euler(0f, 180f + round, 0f) * Vector3.forward * distance + Vector3.up * height;
            Vector3 Inward(float round) => Quaternion.Euler(0f, round, 0f) * Vector3.forward;
            // The front of the level, down to the floor.
            Strip(r => Point(r, level.Near - 0.6f, -0.6f), r => Point(r, level.Near - 0.6f, level.Low + 0.75f), Inward, riser * 1.6f, 0.45f);
            // A ribbon of light along it, in the screen's colours.
            Strip(r => Point(r, level.Near - 0.61f, level.Low + 0.42f), r => Point(r, level.Near - 0.61f, level.Low + 0.52f), Inward, Color.white * 0.9f, 0f, k_StageLight);
            for (var row = 0; row < level.Rows; row++)
            {
                float near = level.Out(row) - 0.5f, far = near + DomeHall.RowGap, high = level.Height(row), next = high + DomeHall.RowGap * level.Rake;
                Strip(r => Point(r, near, high), r => Point(r, far, high), _ => Vector3.up, tread, 0.12f);
                Strip(r => Point(r, far, high), r => Point(r, far, next), Inward, riser, 0f);
                // A thin line of warm light under the nose of each step.
                Strip(r => Point(r, near + 0.002f, high - 0.055f), r => Point(r, near + 0.002f, high - 0.030f), Inward, lamp * 0.22f, 0f, k_Lamp);
                // And a small lamp at each side of every aisle.
                foreach (var aisle in new[] { -50f, -22f, 22f, 50f })
                    foreach (var side in new[] { -1f, 1f })
                    {
                        var round = aisle + side * 0.66f / level.Out(row) * Mathf.Rad2Deg;
                        var at = Point(round, near + 0.12f, high + 0.13f);
                        if (!DomeHall.Fits(at))
                            continue;
                        var across = Vector3.Cross(Vector3.up, Inward(round));
                        var first = shaper.Points.Count;
                        foreach (var (x, y) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
                            shaper.Add(at + across * (x * 0.055f) + Vector3.up * (y * 0.022f), Inward(round), lamp, default, new Vector2(k_Lamp, 0f));
                        shaper.Triangle(first, first + 1, first + 2);
                        shaper.Triangle(first, first + 2, first + 3);
                    }
            }
            return shaper.Mesh();
        }

        // Sculpted by design/models/theatre_seat.py; its shadows are baked into it.
        [Serializable]
        sealed class SeatPart { public string kind; public float[] v, n, shade; public int[] t; }

        [Serializable]
        sealed class SeatModel { public SeatPart[] near, far; }

        static (Color color, float polish) Finish(string kind) => kind switch
        {
            "cloth" => (new Color(0.52f, 0.075f, 0.105f), 0.10f),
            "shell" => (new Color(0.075f, 0.065f, 0.075f), 0.42f),
            "arms" => (new Color(0.21f, 0.12f, 0.075f), 0.35f),
            _ => (new Color(1f, 0.72f, 0.36f), 0.60f),
        };

        // A seat in every place: the full model round the three you can sit in, a thinner one past that, and
        // a few plain faces where a seat is only a few pixels tall.
        static NatureKit.Shaper[,] Seats()
        {
            var model = JsonUtility.FromJson<SeatModel>(System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "../../design/models/theatre-seat.json")));
            var slices = new NatureKit.Shaper[DomeHall.Levels.Length, 4];
            for (var l = 0; l < DomeHall.Levels.Length; l++)
                for (var s = 0; s < 4; s++)
                    slices[l, s] = new NatureKit.Shaper();
            var before = (level: -1, row: -1, round: 0f);
            foreach (var (level, row, at, round) in DomeHall.Seats())
            {
                var shaper = slices[level, Mathf.Clamp(Mathf.FloorToInt((round + DomeHall.HalfArc) / (DomeHall.HalfArc * 0.5f)), 0, 3)];
                var turn = Quaternion.Euler(0f, round, 0f);
                var away = float.MaxValue;
                for (var i = 0; i < DomeHall.SeatNames.Length; i++)
                    away = Mathf.Min(away, Vector3.Distance(DomeHall.Seat(i), at));
                // Neighbours share an armrest, so each seat brings its left one, and the last before an aisle both.
                var step = DomeHall.SeatGap / DomeHall.Levels[level].Out(row) * Mathf.Rad2Deg;
                var alone = before.level != level || before.row != row || round - before.round > step * 1.5f;
                before = (level, row, round);
                if (away < 4f)
                {
                    foreach (var part in away < 1.7f ? model.near : model.far)
                    {
                        var (color, polish) = Finish(part.kind);
                        var first = shaper.Points.Count;
                        for (var i = 0; i < part.shade.Length; i++)
                            shaper.Add(at + turn * new Vector3(part.v[i * 3], part.v[i * 3 + 1], part.v[i * 3 + 2]), turn * new Vector3(part.n[i * 3], part.n[i * 3 + 1], part.n[i * 3 + 2]),
                                color * part.shade[i], default, new Vector2(k_Plain, polish * Mathf.Clamp01(part.shade[i] * 1.4f - 0.3f)));
                        for (var i = 0; i < part.t.Length; i += 3)
                        {
                            // The model has both armrests; the second of a shared pair is left out.
                            if (part.kind == "arms" && !alone && part.v[part.t[i] * 3] < 0f)
                                continue;
                            shaper.Triangle(first + part.t[i], first + part.t[i + 1], first + part.t[i + 2]);
                        }
                    }
                    continue;
                }
                void Face(Color color, float polish, params (float x, float y, float z, float shade)[] corners)
                {
                    var a = new Vector3(corners[0].x, corners[0].y, corners[0].z);
                    var n = Vector3.Cross(new Vector3(corners[1].x, corners[1].y, corners[1].z) - a, new Vector3(corners[2].x, corners[2].y, corners[2].z) - a).normalized;
                    var first = shaper.Points.Count;
                    foreach (var (x, y, z, shade) in corners)
                        shaper.Add(at + turn * new Vector3(x, y, z), turn * n, color * shade, default, new Vector2(k_Plain, polish));
                    for (var i = 2; i < corners.Length; i++)
                        shaper.Triangle(first, first + i - 1, first + i);
                }
                var cloth = Finish("cloth").color;
                var shell = Finish("shell").color;
                // Front of the back, narrowing to a rounded head; its top; the shell behind; the cushion and its front.
                Face(cloth, 0f, (-0.24f, 0.42f, -0.10f, 0.35f), (-0.25f, 0.92f, -0.20f, 0.95f), (-0.17f, 1.05f, -0.23f, 1f), (0.17f, 1.05f, -0.23f, 1f), (0.25f, 0.92f, -0.20f, 0.95f), (0.24f, 0.42f, -0.10f, 0.35f));
                Face(cloth, 0f, (-0.17f, 1.05f, -0.23f, 1f), (-0.17f, 1.02f, -0.32f, 0.8f), (0.17f, 1.02f, -0.32f, 0.8f), (0.17f, 1.05f, -0.23f, 1f));
                Face(shell, 0.2f, (0.24f, 0.34f, -0.20f, 0.5f), (0.25f, 0.92f, -0.30f, 1f), (0.17f, 1.02f, -0.32f, 1.2f), (-0.17f, 1.02f, -0.32f, 1.2f), (-0.25f, 0.92f, -0.30f, 1f), (-0.24f, 0.34f, -0.20f, 0.5f));
                Face(cloth, 0f, (-0.24f, 0.46f, -0.12f, 0.35f), (0.24f, 0.46f, -0.12f, 0.35f), (0.24f, 0.46f, 0.30f, 0.95f), (-0.24f, 0.46f, 0.30f, 0.95f));
            }
            return slices;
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

        // Four fans of thin lines: two from the stage, two from high at the sides. The shader opens and rolls them.
        static Mesh Lasers()
        {
            var shaper = new NatureKit.Shaper();
            var from = new[]
            {
                (DomeHall.Stage + new Vector3(-7.5f, 1f, 3f), new Vector3(-0.35f, 0.75f, 0.5f), new Color(0.15f, 1f, 0.55f)),
                (DomeHall.Stage + new Vector3(7.5f, 1f, 3f), new Vector3(0.35f, 0.75f, 0.5f), new Color(0.15f, 1f, 0.55f)),
                (Vector3.Lerp(DomeHall.OnScreen(-84f, DomeHall.Edge(-84f)), DomeHall.Centre, 0.03f), new Vector3(0.8f, 0.55f, 0.45f), new Color(0.25f, 0.45f, 1f)),
                (Vector3.Lerp(DomeHall.OnScreen(84f, DomeHall.Edge(84f)), DomeHall.Centre, 0.03f), new Vector3(-0.8f, 0.55f, 0.45f), new Color(0.25f, 0.45f, 1f)),
            };
            const int lines = 14, parts = 4;
            for (var fan = 0; fan < from.Length; fan++)
            {
                for (var line = 0; line < lines; line++)
                {
                    var first = shaper.Points.Count;
                    for (var i = 0; i <= parts; i++)
                        foreach (var side in new[] { -1f, 1f })
                            shaper.Add(from[fan].Item1, from[fan].Item2.normalized, from[fan].Item3, new Vector2(side, i / (float)parts), new Vector2(fan + (line + 0.5f) / lines, 2f));
                    for (var i = 0; i < parts; i++)
                    {
                        var a = first + i * 2;
                        shaper.Triangle(a, a + 1, a + 2);
                        shaper.Triangle(a + 2, a + 1, a + 3);
                    }
                }
            }
            return shaper.Mesh();
        }

        // What drifts in the air round each seat, and what flies out of the screen in a burst.
        static Mesh Sparks()
        {
            var random = new Random(8);
            float Next() => (float)random.NextDouble();
            var shaper = new NatureKit.Shaper();
            void Spark(Vector3 start, float kind)
            {
                var phase = Next();
                var first = shaper.Points.Count;
                foreach (var corner in new[] { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f) })
                    shaper.Add(start, start, Color.white, corner, new Vector2(phase, kind));
                shaper.Triangle(first, first + 1, first + 2);
                shaper.Triangle(first, first + 2, first + 3);
            }
            for (var seat = 0; seat < DomeHall.SeatNames.Length; seat++)
                for (var i = 0; i < 150; i++)
                    Spark(DomeHall.Seat(seat) + NatureKit.Polar(Next() * 260f - 130f, 2f + 16f * Mathf.Sqrt(Next())), 3f);
            for (var i = 0; i < 420; i++)
                Spark(new Vector3(Next() * 2f - 1f, Next() * 2f - 1f, Next()), 4f);
            return shaper.Mesh();
        }
    }
}
