using System;
using System.Collections.Generic;
using BombayBlues.Experiences;
using CardboardXR.Demos;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace ProjectBootstrap
{
    // Drone Racer's scene: draws DroneCourse's city, its reflection in the wet street, gates, traffic, craft
    // and the drone's own frame round the pilot. All made here, so nothing to license or download.
    sealed class DroneRacerSetup : DemoSetup, IPosedShots
    {
        public override string Name => "DroneRacer";
        public override int Order => 29;
        public override DemoCatalog.Entry Entry => new()
        {
            Id = "drone-racer-solo", Title = "Drone Racer",
            Description = "Drone Racer: race from the pilot's eye through a monsoon city at night, over the sunny roofs of an old town on kite day, or for stunt points through a derelict works and down inside its cooling tower. Three laps, stunts that pay in boost, three rivals and your own ghost.",
            Tagline = "Race from the pilot's eye", Icon = "arcade", Category = "arcade",
            Art = WorldBuilder.Tile("drone-racer-cover"), Tint = new Color(0.86f, 0.35f, 0.55f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.On },
        };

        // What a surface is, for BombayBlues/Race City (uv1.x).
        const float k_Plain = 0f, k_Front = 1f, k_Light = 2f, k_Gate = 3f, k_Screen = 4f, k_Running = 5f, k_Shop = 6f, k_Cloth = 7f, k_Old = 8f, k_Rust = 9f, k_Leaves = 10f;
        static readonly Color[] s_Neon = { new(1f, 0.16f, 0.52f), new(0.10f, 0.80f, 0.95f), new(1f, 0.56f, 0.12f), new(0.56f, 0.28f, 1f), new(0.20f, 0.95f, 0.55f) };

        DroneRacer m_Racer;

        public override void BuildScene(string folder)
        {
            var night = new DroneCourse(DroneCourse.Stage.MidnightMonsoon);
            var day = new DroneCourse(DroneCourse.Stage.KiteDay);
            var root = new GameObject("Drone Racer");
            m_Racer = root.AddComponent<DroneRacer>();
            var world = new GameObject("City").transform;
            world.SetParent(root.transform, false);

            var city = Lit("Race city", folder);
            var glow = NatureKit.Material("Race glow", "BombayBlues/Race Glow", folder);
            var train = NatureKit.Place("Metro", world, Metro(), city, folder);
            var works = new DroneCourse(DroneCourse.Stage.OldWorks);
            var sunlit = new List<Mesh>();
            var sunlitWorks = new List<Mesh>();
            var rings = new List<GameObject>();
            GameObject Stage(DroneCourse course)
            {
                var name = course.Place == DroneCourse.Stage.OldWorks ? "Old Works" : course.Place == DroneCourse.Stage.KiteDay ? "Kite Day" : "Midnight Monsoon";
                var stage = new GameObject(name).transform;
                stage.SetParent(world, false);
                var solid = new NatureKit.Shaper();
                var halo = new NatureKit.Shaper();
                if (course.Place != DroneCourse.Stage.MidnightMonsoon)
                {
                    var shaded = course.Stunts ? sunlitWorks : sunlit;
                    // In 110 m squares, so the ones behind you cost nothing.
                    var parts = new SortedDictionary<(int, int), NatureKit.Shaper>();
                    (course.Stunts ? (Action<DroneCourse, Func<Vector3, NatureKit.Shaper>>)Works : Town)(course, p =>
                    {
                        var key = (Mathf.FloorToInt((p.x + 30f) / 110f), Mathf.FloorToInt((p.z - 20f) / 110f));
                        return parts.TryGetValue(key, out var part) ? part : parts[key] = new NatureKit.Shaper();
                    });
                    foreach (var ((x, z), part) in parts)
                    {
                        shaded.Add(part.Mesh());
                        NatureKit.Place($"{name} town {x} {z}", stage, shaded[^1], city, folder);
                    }
                    if (course.Stunts)
                        NatureKit.Place(name + " hills", stage, Hills(), city, folder);
                    else
                    {
                        var cloth = new NatureKit.Shaper();
                        Cloth(course, cloth);
                        NatureKit.Place(name + " cloth", stage, cloth.Mesh(), city, folder);
                    }
                }
                else
                {
                    City(course, solid, halo);
                    Traffic(course, halo);
                    var mesh = solid.Mesh();
                    NatureKit.Place(name + " city", stage, mesh, city, folder);
                    // The same city upside down, seen through the wet street: its true reflection.
                    var mirrored = new GameObject("Reflection");
                    mirrored.transform.SetParent(stage, false);
                    mirrored.transform.localScale = new Vector3(1f, -1f, 1f);
                    mirrored.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var reflection = mirrored.AddComponent<MeshRenderer>();
                    reflection.sharedMaterial = city;
                    reflection.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    reflection.receiveShadows = false;
                    train.transform.SetParent(stage, false);
                }
                var street = NatureKit.Material(name + " ground", "BombayBlues/Race Ground", folder);
                street.SetTexture("_Detail", NatureKit.Detail());
                street.SetFloat("_Shore", course.Shore);
                street.SetFloat("_Wild", course.Stunts ? 1f : 0f);
                NatureKit.Place(name + " ground", stage, Street(), street, folder);
                var gates = new NatureKit.Shaper();
                // Apart from the place itself, so freestyle can hide them.
                var gateGlow = new NatureKit.Shaper();
                Gates(course, gates, gateGlow);
                var ring = new GameObject("Rings").transform;
                ring.SetParent(stage, false);
                rings.Add(ring.gameObject);
                NatureKit.Place(name + " gates", ring, gates.Mesh(), city, folder);
                NatureKit.Place(name + " gate glow", ring, gateGlow.Mesh(), glow, folder);
                if (halo.Points.Count > 0)
                    NatureKit.Place(name + " glow", stage, halo.Mesh(), glow, folder);
                return stage.gameObject;
            }
            var stages = new[] { Stage(night), Stage(day), Stage(works) };

            var rivals = new Transform[3];
            for (var i = 0; i < 3; i++)
                rivals[i] = Craft($"Rival {i + 1}", world, s_Neon[i == 0 ? 0 : i == 1 ? 4 : 2], city, glow, folder);
            var ghost = Craft("Your best", world, new Color(0.35f, 0.75f, 1f), city, glow, folder);

            var frame = new GameObject("Your drone").transform;
            frame.SetParent(root.transform, false);
            NatureKit.Place("Your frame", frame, Frame(), city, folder);
            var blades = Blades();
            var props = new Transform[2];
            for (var i = 0; i < 2; i++)
            {
                props[i] = NatureKit.Place($"Propeller {i + 1}", frame, i == 0 ? blades : UnityEngine.Object.Instantiate(blades), city, folder).transform;
                props[i].localPosition = new Vector3(i == 0 ? -0.56f : 0.56f, -0.235f, 0.74f);
            }

            var sky = NatureKit.Material("Race sky", "BombayBlues/Race Sky", folder);
            sky.SetTexture("_Detail", NatureKit.Detail());
            var dome = new NatureKit.Shaper();
            NatureKit.Ball(dome, 24, 16, d => (d * 400f, Color.white, default));
            NatureKit.Place("Sky", root.transform, dome.Mesh(), sky, folder);
            var rain = NatureKit.Place("Rain", root.transform, NatureKit.Drops(2400, 0f, 0f, 0), NatureKit.Material("Race rain", "BombayBlues/Race Rain", folder), folder);
            var vignette = NatureKit.Place("Vignette", root.transform, Ring(), NatureKit.Material("Vignette", "BombayBlues/Race Vignette", folder), folder);
            var sound = Sound(root.transform);

            var serialized = new SerializedObject(m_Racer);
            void Set(string name, UnityEngine.Object value) => serialized.FindProperty(name).objectReferenceValue = value;
            void SetAll(string name, UnityEngine.Object[] values)
            {
                var list = serialized.FindProperty(name);
                list.arraySize = values.Length;
                for (var i = 0; i < values.Length; i++)
                    list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            Set("m_World", world);
            SetAll("m_Stages", stages);
            SetAll("m_Rings", rings.ToArray());
            SetAll("m_Sunlit", sunlit.ToArray());
            SetAll("m_SunlitWorks", sunlitWorks.ToArray());
            Set("m_Shadow", NatureKit.Material("Race shadow", "BombayBlues/Race Shadow", folder));
            Set("m_Rain", rain.GetComponent<MeshRenderer>());
            var arrow = NatureKit.Place("Guide arrow", root.transform, Arrow(), city, folder).transform;
            arrow.localPosition = new Vector3(0f, 0.36f, 1.6f);
            Set("m_Arrow", arrow);
            Set("m_Frame", frame);
            Set("m_Ghost", ghost);
            Set("m_Train", train.transform);
            Set("m_Vignette", vignette.GetComponent<MeshRenderer>());
            Set("m_Sound", sound);
            SetAll("m_Props", props);
            SetAll("m_Rivals", rivals);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public (string name, float yaw, float pitch, Action pose)[] Poses()
        {
            var stage = DroneCourse.Stage.MidnightMonsoon;
            var course = new DroneCourse(stage);
            (string, float, float, Action) At(string name, float at, float pitch = 0f, float yaw = 0f)
            {
                var here = stage;
                return (name, yaw, pitch, () =>
                {
                    m_Racer.Choose(here);
                    m_Racer.PoseAt(at, 20f + at * 0.03f);
                });
            }
            var list = new System.Collections.Generic.List<(string, float, float, Action)>
            {
                At("8-boulevard", 34f), At("9-metro", 112f), At("10-climb", course.At(4) - 12f), At("11-crown", course.At(6) - 6f, 6f), At("12-dive", course.At(7) + 8f, 24f),
                At("13-tunnel", course.At(10) + 24f), At("14-sea", course.At(12) - 10f), At("15-bridge", course.At(13) - 34f), At("16-hole", course.At(17) - 42f), At("17-home", course.At(20) - 4f),
            };
            stage = DroneCourse.Stage.KiteDay;
            course = new DroneCourse(stage);
            list.AddRange(new[]
            {
                At("18-roofs", 30f), At("19-roofs-down", 96f, 25f), At("20-lane", course.At(3) + 4f), At("21-market", course.At(4) + 8f), At("22-climb", course.At(5) + 22f), At("23-block", course.At(7) - 30f), At("24-dive", course.At(8) + 6f),
                At("25-front", course.At(10) + 6f), At("26-crane", course.At(13) - 32f), At("27-over", course.At(14) + 20f, 12f), At("28-hairpin", course.At(17) - 14f), At("29-alley", course.At(18) - 4f), At("30-side", course.At(1), 0f, 90f), At("31-sun", course.At(9), -20f, 0f),
            });
            stage = DroneCourse.Stage.OldWorks;
            course = new DroneCourse(stage);
            list.AddRange(new[]
            {
                At("32-hall-out", 2f), At("33-hall", course.At(1) - 14f), At("34-hall-exit", course.At(2) - 26f), At("35-silos", course.At(4) - 34f), At("36-tower", course.At(6) - 44f), At("37-lip", course.At(7) - 22f, 14f), At("38-inside", course.At(7) + 22f, 22f), At("39-legs", course.At(9) - 24f),
                At("40-yard", course.At(11) - 30f), At("41-pipes", course.At(12) + 6f), At("42-chimneys", course.At(13) - 24f), At("43-block", course.At(15) - 40f), At("44-home", course.At(17) + 10f), At("45-side", course.At(16), 0f, 90f),
            });
            return list.ToArray();
        }

        const string k_Audio = "Assets/BombayBlues/Audio/DroneRacer/";

        // Songs and places stay compressed in memory; short effects are unpacked, so they answer at once.
        static AudioClip Clip(string file, bool big)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(k_Audio + file) ?? throw new Exception($"{k_Audio}{file} is missing");
            var want = importer.defaultSampleSettings;
            var type = big ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            if (want.loadType != type || !Mathf.Approximately(want.quality, 0.5f))
            {
                want.loadType = type;
                want.compressionFormat = AudioCompressionFormat.Vorbis;
                want.quality = 0.5f;
                importer.defaultSampleSettings = want;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(k_Audio + file);
        }

        static DroneSound Sound(Transform root)
        {
            AudioSource Source(string name, Transform parent, bool loop)
            {
                var source = new GameObject(name).AddComponent<AudioSource>();
                source.transform.SetParent(parent, false);
                source.playOnAwake = false;
                source.loop = loop;
                source.spatialBlend = 0f;
                return source;
            }
            var motors = Source("Sound", root, true);
            var song = Source("Song", motors.transform, true);
            var place = Source("Place", motors.transform, true);
            var effects = Source("Effects", motors.transform, false);
            var sound = motors.gameObject.AddComponent<DroneSound>();
            var fields = new SerializedObject(sound);
            void All(string name, params AudioClip[] clips)
            {
                var list = fields.FindProperty(name);
                list.arraySize = clips.Length;
                for (var i = 0; i < clips.Length; i++)
                    list.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            }
            // In the order of DroneSound.Cue.
            All("m_Cues", Array.ConvertAll(new[] { "gate", "stunt-gate", "missed", "trick", "stunt", "near", "scrape", "crash", "back", "boost", "count", "go", "lap", "finish", "edge" }, n => Clip(n + ".wav", false)));
            // The game plays without a song rather than failing if one is missing.
            AudioClip Song(string file)
            {
                if (System.IO.File.Exists(k_Audio + file))
                    return Clip(file, true);
                Debug.LogWarning($"Drone Racer: {file} is missing, so that stage has no song");
                return null;
            }
            All("m_Songs", Song("song-carbon-fiber.ogg"), Song("song-lets-just-go.ogg"), Song("song-kinetic.ogg"));
            All("m_Places", Clip("place-monsoon.ogg", true), Clip("place-kites.ogg", true), Clip("place-works.ogg", true));
            fields.FindProperty("m_RivalMotors").objectReferenceValue = Clip("rival.wav", false);
            fields.FindProperty("m_Song").objectReferenceValue = song;
            fields.FindProperty("m_Place").objectReferenceValue = place;
            fields.FindProperty("m_Effects").objectReferenceValue = effects;
            fields.FindProperty("m_Muffle").objectReferenceValue = song.gameObject.AddComponent<AudioLowPassFilter>();
            fields.ApplyModifiedPropertiesWithoutUndo();
            return sound;
        }

        static Material Lit(string name, string folder)
        {
            var material = NatureKit.Material(name, "BombayBlues/Race City", folder);
            material.SetTexture("_Detail", NatureKit.Detail());
            return material;
        }

        // ---- The city ----

        // A block with flat faces and metres across each, so windows and lights keep their size.
        static void Block(NatureKit.Shaper shaper, Vector3 centre, Vector3 half, Quaternion turn, Color color, float kind, float seed = 0f, bool caps = true)
        {
            foreach (var normal in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back, Vector3.up, Vector3.down })
            {
                var flat = Mathf.Abs(normal.y) > 0.5f;
                if (flat && !caps)
                    continue;
                // A tower's windows are on its sides only.
                var side = flat && kind == k_Front ? k_Plain : kind;
                var tint = flat && kind == k_Front ? color * 0.6f : color;
                Face(shaper, centre + turn * Vector3.Scale(normal, half), turn * normal,
                    turn * (flat ? Vector3.right * half.x : Vector3.Cross(Vector3.up, normal) * (Mathf.Abs(normal.x) > 0.5f ? half.z : half.x)),
                    turn * (flat ? Vector3.forward * half.z : Vector3.up * half.y), tint, side, seed, false);
            }
        }

        // A flat panel. across and up are half its size. unit: uv 0..1 rather than metres.
        static void Face(NatureKit.Shaper shaper, Vector3 centre, Vector3 normal, Vector3 across, Vector3 up, Color color, float kind, float seed, bool unit)
        {
            var first = shaper.Points.Count;
            foreach (var corner in new[] { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f) })
                shaper.Add(centre + across * corner.x + up * corner.y, normal, color,
                    unit ? (corner + Vector2.one) / 2f : new Vector2((corner.x + 1f) * across.magnitude, (corner.y + 1f) * up.magnitude), new Vector2(kind, seed));
            // Unity's fronts are clockwise: check which way round this one goes.
            if (Vector3.Dot(Vector3.Cross(up, across), normal) > 0f)
            {
                shaper.Triangle(first, first + 1, first + 2);
                shaper.Triangle(first, first + 2, first + 3);
            }
            else
            {
                shaper.Triangle(first, first + 2, first + 1);
                shaper.Triangle(first, first + 3, first + 2);
            }
        }

        static void Halo(NatureKit.Shaper halo, Vector3 at, Color color, float size, float kind = 0f, Vector3 drive = default)
        {
            var first = halo.Points.Count;
            foreach (var corner in new[] { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f) })
                halo.Add(at, drive, color, corner, new Vector2(size, kind));
            halo.Triangle(first, first + 1, first + 2);
            halo.Triangle(first, first + 2, first + 3);
        }

        static void City(DroneCourse course, NatureKit.Shaper solid, NatureKit.Shaper halo)
        {
            var random = new Random(8);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            var line = new List<Vector3>();
            for (var at = 0f; at < course.Length; at += 8f)
                line.Add(course.Point(at));
            (Vector3 where, float far) Near(Vector3 p)
            {
                var best = (where: Vector3.zero, far: float.MaxValue);
                foreach (var q in line)
                {
                    var far = new Vector2(q.x - p.x, q.z - p.z).magnitude;
                    if (far < best.far)
                        best = (q, far);
                }
                return best;
            }

            int bay = 0, deck = 0, decks = 0;
            foreach (var wall in course.Walls)
                decks += wall.Kind == DroneCourse.Kind.Concrete && wall.Half.x == 9f ? 1 : 0;
            foreach (var wall in course.Walls)
            {
                var turn = Quaternion.Euler(0f, wall.Yaw, 0f);
                var top = wall.Centre.y + wall.Half.y;
                var neon = s_Neon[(int)(wall.Seed * 997f) % s_Neon.Length];
                switch (wall.Kind)
                {
                    case DroneCourse.Kind.Tower:
                    {
                        var (toward, far) = Near(wall.Centre);
                        Block(solid, wall.Centre, wall.Half, turn, Color.Lerp(new Color(0.30f, 0.28f, 0.33f), new Color(0.42f, 0.34f, 0.30f), wall.Seed), k_Front, wall.Seed);
                        if (far > 130f)
                            break;
                        // Rooftop: a parapet line of light, plant, a mast with a warning lamp.
                        var crown = new Vector3(wall.Centre.x, top, wall.Centre.z);
                        if (wall.Half.y * 2f > 16f)
                            Block(solid, crown + Vector3.up * 0.2f, new Vector3(wall.Half.x + 0.25f, 0.22f, wall.Half.z + 0.25f), turn, neon * 1.1f, wall.Seed > 0.5f ? k_Light : k_Running, 0f, caps: false);
                        for (var i = 0; i < 2; i++)
                            Block(solid, crown + turn * new Vector3(Next(-0.5f, 0.5f) * wall.Half.x, 1.1f, Next(-0.5f, 0.5f) * wall.Half.z), new Vector3(Next(1f, 2.4f), Next(0.7f, 1.4f), Next(1f, 2f)), turn, new Color(0.25f, 0.25f, 0.27f), k_Plain);
                        if (top > 55f)
                        {
                            Block(solid, crown + Vector3.up * 6f, new Vector3(0.12f, 6f, 0.12f), turn, new Color(0.3f, 0.3f, 0.3f), k_Plain);
                            Halo(halo, crown + Vector3.up * 12.2f, new Color(1f, 0.08f, 0.05f), 2.6f);
                        }
                        // Edges of light up two corners of some.
                        if (wall.Seed > 0.38f && top > 26f)
                            foreach (var c in new[] { new Vector2(1f, 1f), new Vector2(-1f, -1f) })
                                Block(solid, wall.Centre + turn * new Vector3(c.x * wall.Half.x, 0f, c.y * wall.Half.z), new Vector3(0.16f, wall.Half.y, 0.16f), turn, neon, k_Light, 0f, caps: false);
                        // Shopfronts and a canopy at the street.
                        Block(solid, new Vector3(wall.Centre.x, 2.6f, wall.Centre.z), new Vector3(wall.Half.x + 0.1f, 1.5f, wall.Half.z + 0.1f), turn, neon, k_Shop, wall.Seed, caps: false);
                        Block(solid, new Vector3(wall.Centre.x, 4.5f, wall.Centre.z), new Vector3(wall.Half.x + 1.3f, 0.16f, wall.Half.z + 1.3f), turn, new Color(0.35f, 0.32f, 0.34f), k_Plain);
                        // A great screen facing the race.
                        if (far < 48f && top > 22f)
                        {
                            var way = Quaternion.Inverse(turn) * (toward - wall.Centre);
                            var normal = Mathf.Abs(way.x) > Mathf.Abs(way.z) ? new Vector3(Mathf.Sign(way.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(way.z));
                            var room = Mathf.Abs(normal.x) > 0.5f ? wall.Half.z : wall.Half.x;
                            var wide = room * Next(0.42f, 0.8f);
                            var high = Mathf.Min(wide * Next(0.7f, 1.7f), top * 0.32f);
                            var at = new Vector3(wall.Centre.x, Mathf.Clamp(toward.y + Next(1f, 9f), high + 6f, top - high - 1f), wall.Centre.z) + turn * (Vector3.Scale(normal, wall.Half) + normal * 0.6f);
                            var across = turn * Vector3.Cross(Vector3.up, normal) * wide;
                            Block(solid, at - turn * normal * 0.32f, new Vector3(Mathf.Abs(normal.x) > 0.5f ? 0.25f : wide + 0.3f, high + 0.3f, Mathf.Abs(normal.x) > 0.5f ? wide + 0.3f : 0.25f), turn, new Color(0.12f, 0.12f, 0.14f), k_Plain);
                            Face(solid, at, turn * normal, across, Vector3.up * high, Color.white, k_Screen, Next(0f, 1f), true);
                            Halo(halo, at + turn * normal * 1.5f, neon * 0.22f, high * 2.3f);
                        }
                        break;
                    }
                    case DroneCourse.Kind.Concrete:
                        Block(solid, wall.Centre, wall.Half, turn, new Color(0.52f, 0.50f, 0.50f), k_Plain);
                        if (wall.Half.x == 9f)
                        {
                            // The bridge stands on piers and runs between two stone islands.
                            var end = deck == 0 || deck == decks - 1;
                            if (end || deck % 3 == 0)
                            {
                                var wide = end ? 11.5f : 2.6f;
                                NatureKit.Lathe(solid, new Vector3(wall.Centre.x, 0f, wall.Centre.z), new[]
                                {
                                    new Vector2(wide + 0.8f, -0.5f), new Vector2(wide + 0.8f, 1.1f), new Vector2(wide, 1.5f), new Vector2(wide, 4.9f), new Vector2(wide + 0.3f, 5.1f), new Vector2(wide + 0.3f, 5.5f), new Vector2(0.01f, 5.5f),
                                }, end ? 32 : 12, _ => new Color(0.46f, 0.44f, 0.45f));
                            }
                            if (end)
                                for (var a = 0; a < 16; a++)
                                {
                                    var p = new Vector3(wall.Centre.x, 0f, wall.Centre.z) + Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward * 11.9f;
                                    Block(solid, p + Vector3.up * 3.6f, new Vector3(0.14f, 0.7f, 0.14f), Quaternion.Euler(0f, a * 22.5f, 0f), s_Neon[2], k_Light);
                                    Halo(halo, p + Vector3.up * 3.6f, s_Neon[2] * 0.4f, 2.4f);
                                }
                            deck++;
                        }
                        if (wall.Half.y < 2f)
                            // Lines of light along both edges of a deck.
                            foreach (var side in new[] { -1f, 1f })
                                Block(solid, wall.Centre + turn * (wall.Half.x > 100f ? new Vector3(0f, -0.2f, side * (wall.Half.z + 0.08f)) : new Vector3(side * (wall.Half.x + 0.08f), 0.2f, 0f)),
                                    wall.Half.x > 100f ? new Vector3(wall.Half.x, 0.16f, 0.06f) : new Vector3(0.06f, 0.14f, wall.Half.z), turn, wall.Half.x > 100f ? s_Neon[1] : s_Neon[2], k_Light);
                        break;
                    case DroneCourse.Kind.Tunnel:
                        Block(solid, wall.Centre, wall.Half, turn, new Color(0.40f, 0.38f, 0.42f), k_Plain);
                        // One ring of light a bay: up both sides and over.
                        var ring = s_Neon[bay++ / 3 % 2 == 0 ? 1 : 0];
                        if (wall.Half.x < 2f)
                        {
                            var inward = Vector3.Dot(turn * Vector3.right, Near(wall.Centre).where - wall.Centre) > 0f ? 1f : -1f;
                            Block(solid, wall.Centre + turn * new Vector3(inward * (wall.Half.x + 0.06f), 0f, 0f), new Vector3(0.06f, wall.Half.y, 0.22f), turn, ring, k_Light, 0f, caps: false);
                            Halo(halo, wall.Centre + turn * new Vector3(inward * (wall.Half.x + 0.5f), -1f, 0f), ring * 0.35f, 5f);
                        }
                        else
                            Block(solid, wall.Centre + Vector3.down * (wall.Half.y + 0.06f), new Vector3(wall.Half.x, 0.06f, 0.22f), turn, ring, k_Light);
                        break;
                    case DroneCourse.Kind.Frame:
                        Block(solid, wall.Centre, wall.Half, turn, new Color(0.60f, 0.58f, 0.60f), k_Plain);
                        if (wall.Half.y < 20f)
                            break;
                        // Cables down to the deck, each a line of light.
                        for (var i = 1; i <= 7; i++)
                        {
                            foreach (var way in new[] { -1f, 1f })
                            {
                                var from = new Vector3(wall.Centre.x, top - i * 4.2f, wall.Centre.z);
                                var to = new Vector3(wall.Centre.x, 6f, wall.Centre.z) + turn * new Vector3(0f, 0f, way * i * 10.5f);
                                NatureKit.Tube(solid, new[] { from, to }, _ => 0.09f, _ => new Color(0.75f, 0.68f, 0.60f) * 0.7f, 4);
                            }
                        }
                        Halo(halo, new Vector3(wall.Centre.x, top + 1f, wall.Centre.z), new Color(1f, 0.08f, 0.05f), 4f);
                        break;
                }
            }

            // Street lamps along the blocks the race passes.
            for (var gx = -8; gx <= 8; gx++)
            {
                for (var gz = -3; gz <= 10; gz++)
                {
                    foreach (var side in new[] { -1f, 1f })
                    {
                        var p = new Vector3(gx * 37f + side * 7f, 0f, gz * 37f + 16f + side * 6f);
                        if (p.z < course.Shore + 6f || Near(p).far > 95f || course.Clear(p + Vector3.up * 5f, 1.4f, out _) < 0f || Roofed(course, p))
                            continue;
                        Block(solid, p + Vector3.up * 3.6f, new Vector3(0.09f, 3.6f, 0.09f), Quaternion.identity, new Color(0.3f, 0.3f, 0.32f), k_Plain, 0f, caps: false);
                        Block(solid, p + new Vector3(-side * 0.9f, 7.2f, 0f), new Vector3(0.9f, 0.09f, 0.16f), Quaternion.identity, new Color(1f, 0.74f, 0.42f), k_Light);
                        Halo(halo, p + new Vector3(-side * 1.2f, 7.0f, 0f), new Color(1f, 0.58f, 0.24f) * 0.8f, 3.2f);
                    }
                }
            }
        }

        // ---- The old town, by day ----

        static readonly Color[] s_Plaster = { new(0.60f, 0.53f, 0.42f), new(0.58f, 0.36f, 0.16f), new(0.52f, 0.25f, 0.17f), new(0.26f, 0.42f, 0.44f), new(0.58f, 0.34f, 0.32f), new(0.58f, 0.58f, 0.55f), new(0.56f, 0.45f, 0.20f) };
        static readonly Color[] s_Cloths = { new(0.85f, 0.16f, 0.10f), new(0.95f, 0.55f, 0.06f), new(0.90f, 0.86f, 0.80f), new(0.06f, 0.42f, 0.62f), new(0.70f, 0.10f, 0.38f), new(0.12f, 0.52f, 0.26f), new(0.96f, 0.76f, 0.12f) };

        static void Town(DroneCourse course, Func<Vector3, NatureKit.Shaper> part)
        {
            var random = new Random(77);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            foreach (var wall in course.Walls)
            {
                var solid = part(wall.Centre);
                var turn = Quaternion.Euler(0f, wall.Yaw, 0f);
                var top = wall.Centre.y + wall.Half.y;
                switch (wall.Kind)
                {
                    case DroneCourse.Kind.Tower:
                    {
                        var plaster = s_Plaster[(int)(wall.Seed * 991f) % s_Plaster.Length];
                        Block(solid, wall.Centre, wall.Half, turn, plaster, k_Front, wall.Seed, caps: false);
                        var roof = wall.Seed > 0.62f ? new Color(0.46f, 0.20f, 0.12f) : new Color(0.44f, 0.40f, 0.35f);
                        var far = course.Far(wall.Centre);
                        if (far > 70f)
                        {
                            Face(solid, new Vector3(wall.Centre.x, top, wall.Centre.z), Vector3.up, Vector3.right * wall.Half.x, Vector3.forward * wall.Half.z, roof, k_Plain, 0f, false);
                            break;
                        }
                        // The roof is sunk behind a parapet; what the drone hits is the parapet's height all over.
                        Face(solid, new Vector3(wall.Centre.x, top - 0.8f, wall.Centre.z), Vector3.up, Vector3.right * wall.Half.x, Vector3.forward * wall.Half.z, roof, k_Plain, 0f, false);
                        foreach (var side in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                        {
                            var along = Mathf.Abs(side.x) > 0.5f ? new Vector3(0f, 0f, wall.Half.z) : new Vector3(wall.Half.x, 0f, 0f);
                            var edge = new Vector3(wall.Centre.x, top, wall.Centre.z) + Vector3.Scale(side, wall.Half);
                            Face(solid, edge - side * 0.28f + Vector3.down * 0.4f, -side, along, Vector3.up * 0.4f, plaster, k_Plain, 0f, false);
                            Face(solid, edge - side * 0.11f, Vector3.up, along, side * 0.17f, Color.Lerp(plaster, Color.white, 0.25f), k_Plain, 0f, false);
                        }
                        if (far > 20f)
                            break;
                        // Pots of green, and a string course under the roof.
                        Block(solid, new Vector3(wall.Centre.x, top - 1.15f, wall.Centre.z), new Vector3(wall.Half.x + 0.12f, 0.12f, wall.Half.z + 0.12f), turn, Color.Lerp(plaster, Color.white, 0.35f), k_Plain);
                        for (var i = 0; i < 2; i++)
                        {
                            var pot = new Vector3(wall.Centre.x + Next(-0.85f, 0.85f) * wall.Half.x, top - 0.8f, wall.Centre.z + (Next(0f, 1f) > 0.5f ? 0.86f : -0.86f) * wall.Half.z);
                            NatureKit.Lathe(solid, pot, new[] { new Vector2(0.16f, 0f), new Vector2(0.24f, 0.42f), new Vector2(0.01f, 0.40f) }, 6, _ => new Color(0.50f, 0.20f, 0.10f));
                            var green = Color.Lerp(new Color(0.10f, 0.28f, 0.06f), new Color(0.24f, 0.36f, 0.08f), Next(0f, 1f));
                            for (var leaf = 0; leaf < 6; leaf++)
                            {
                                var bend = Quaternion.Euler(Next(-62f, -20f), Next(0f, 360f), 0f);
                                foreach (var face in new[] { 1f, -1f })
                                    Face(solid, pot + Vector3.up * 0.42f + bend * Vector3.forward * 0.34f, bend * Vector3.up * face, bend * Vector3.right * 0.10f, bend * Vector3.forward * 0.36f, green, k_Plain, 0f, false);
                            }
                        }
                        break;
                    }
                    case DroneCourse.Kind.Hut:
                    {
                        var paint = s_Plaster[(int)(wall.Seed * 77f) % s_Plaster.Length];
                        Block(solid, wall.Centre, wall.Half, turn, paint, k_Plain);
                        Block(solid, new Vector3(wall.Centre.x, top + 0.07f, wall.Centre.z), new Vector3(wall.Half.x + 0.2f, 0.07f, wall.Half.z + 0.2f), turn, new Color(0.55f, 0.52f, 0.47f), k_Plain);
                        foreach (var side in new[] { -1f, 1f })
                            Face(solid, wall.Centre + turn * new Vector3(side * (wall.Half.x + 0.02f), -0.3f, 0f), turn * Vector3.right * side, turn * Vector3.forward * 0.5f, Vector3.up * 1.05f, new Color(0.06f, 0.24f, 0.30f), k_Plain, 0f, false);
                        break;
                    }
                    case DroneCourse.Kind.Tank:
                    {
                        // A black rooftop water tank, ribbed, on a stand.
                        var foot = new Vector3(wall.Centre.x, wall.Centre.y - wall.Half.y, wall.Centre.z);
                        var shade = wall.Seed > 0.6f ? new Color(0.50f, 0.50f, 0.48f) : wall.Seed > 0.3f ? new Color(0.05f, 0.05f, 0.06f) : new Color(0.06f, 0.20f, 0.36f);
                        Block(solid, foot + Vector3.up * 0.3f, new Vector3(0.85f, 0.3f, 0.85f), turn, new Color(0.42f, 0.36f, 0.30f), k_Plain);
                        if (course.Far(wall.Centre) > 13f)
                        {
                            NatureKit.Lathe(solid, foot + Vector3.up * 0.6f, new[] { new Vector2(0.90f, 0f), new Vector2(0.92f, 1.55f), new Vector2(0.38f, 2.1f), new Vector2(0.01f, 2.24f) }, 8, _ => shade);
                            break;
                        }
                        NatureKit.Lathe(solid, foot + Vector3.up * 0.6f, new[]
                        {
                            new Vector2(0.88f, 0f), new Vector2(0.92f, 0.3f), new Vector2(0.86f, 0.42f), new Vector2(0.92f, 0.55f), new Vector2(0.92f, 0.9f), new Vector2(0.86f, 1.02f), new Vector2(0.92f, 1.15f), new Vector2(0.90f, 1.6f), new Vector2(0.40f, 2.05f), new Vector2(0.36f, 2.22f), new Vector2(0.01f, 2.24f),
                        }, 12, _ => shade);
                        break;
                    }
                    case DroneCourse.Kind.Concrete:
                        Block(solid, wall.Centre, wall.Half, turn, new Color(0.50f, 0.48f, 0.45f), k_Plain);
                        // Orange netting rails round the open floors.
                        if (wall.Half.x > 5f)
                            foreach (var side in new[] { -1f, 1f })
                                Block(solid, wall.Centre + turn * new Vector3(side * (wall.Half.x - 0.1f), 0.95f, 0f), new Vector3(0.04f, 0.5f, wall.Half.z), turn, new Color(0.85f, 0.26f, 0.05f), k_Plain);
                        break;
                    case DroneCourse.Kind.Plank:
                        Block(solid, wall.Centre, wall.Half, turn, new Color(0.40f, 0.24f, 0.13f), k_Plain);
                        foreach (var side in new[] { -1f, 1f })
                        {
                            Block(solid, wall.Centre + turn * new Vector3(0f, 1.15f, side * wall.Half.z), new Vector3(wall.Half.x, 0.05f, 0.05f), turn, new Color(0.30f, 0.17f, 0.09f), k_Plain);
                            for (var x = -4; x <= 4; x++)
                                Block(solid, wall.Centre + turn * new Vector3(x / 4f * wall.Half.x, 0.65f, side * wall.Half.z), new Vector3(0.05f, 0.5f, 0.05f), turn, new Color(0.30f, 0.17f, 0.09f), k_Plain, 0f, caps: false);
                        }
                        break;
                    case DroneCourse.Kind.Crane:
                    {
                        // Lattice: four rails with braces between.
                        var yellow = new Color(0.80f, 0.48f, 0.05f);
                        var up = wall.Half.y > wall.Half.x;
                        var length = up ? wall.Half.y : wall.Half.x;
                        var frame = turn * (up ? Quaternion.identity : Quaternion.Euler(0f, 0f, 90f));
                        const float w = 0.95f;
                        foreach (var x in new[] { -w, w })
                            foreach (var z in new[] { -w, w })
                                Block(solid, wall.Centre + frame * new Vector3(x, 0f, z), new Vector3(0.12f, length, 0.12f), frame, yellow, k_Plain, 0f, caps: false);
                        var bays = Mathf.RoundToInt(length * 2f / 3.4f);
                        for (var bay = 0; bay < bays; bay++)
                        {
                            var y0 = -length + bay * 2f * length / bays;
                            var y1 = y0 + 2f * length / bays;
                            var sign = bay % 2 == 0 ? 1f : -1f;
                            foreach (var (from, to) in new[] { (new Vector3(-w * sign, y0, w), new Vector3(w * sign, y1, w)), (new Vector3(w * sign, y0, -w), new Vector3(-w * sign, y1, -w)), (new Vector3(w, y0, w * sign), new Vector3(w, y1, -w * sign)), (new Vector3(-w, y0, -w * sign), new Vector3(-w, y1, w * sign)) })
                                NatureKit.Tube(solid, new[] { wall.Centre + frame * from, wall.Centre + frame * to }, _ => 0.06f, _ => yellow, 3);
                        }
                        if (!up)
                            Block(solid, wall.Centre + turn * new Vector3(wall.Half.x - 1.5f, -1.6f, 0f), new Vector3(1.6f, 1.4f, 1.2f), turn, new Color(0.40f, 0.40f, 0.40f), k_Plain);
                        break;
                    }
                }
            }
        }

        // ---- The Old Works ----

        static void Works(DroneCourse course, Func<Vector3, NatureKit.Shaper> part)
        {
            var random = new Random(31);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            var concrete = new Color(0.40f, 0.37f, 0.33f);
            var rust = new Color(0.34f, 0.17f, 0.10f);

            // NatureKit's shapes carry no surface kind: give what was just added one.
            void Kind(NatureKit.Shaper solid, int from, float kind)
            {
                for (var i = from; i < solid.Points.Count; i++)
                    solid.Uv1[i] = new Vector2(kind, 0.5f);
            }

            foreach (var wall in course.Walls)
            {
                var solid = part(wall.Centre);
                var turn = Quaternion.Euler(0f, wall.Yaw, 0f);
                var top = wall.Centre.y + wall.Half.y;
                switch (wall.Kind)
                {
                    case DroneCourse.Kind.Old:
                        Block(solid, wall.Centre, wall.Half, turn, concrete * (0.85f + 0.3f * wall.Seed), k_Old,
                            // 1 asks for rows of broken windows: whole buildings only, not piers and slabs.
                            wall.Half.y > 2.4f && Mathf.Min(wall.Half.x, wall.Half.z) > 1.8f ? 1f : 0.5f);
                        // Bent bars out of broken slabs.
                        if (wall.Half.y < 0.5f && wall.Half.x > 5f)
                            for (var i = 0; i < 5; i++)
                            {
                                var from = solid.Points.Count;
                                var p = wall.Centre + turn * new Vector3(Next(-0.9f, 0.9f) * wall.Half.x, 0f, wall.Half.z);
                                NatureKit.Tube(solid, new[] { p, p + turn * new Vector3(Next(-0.2f, 0.2f), Next(-0.5f, 0.1f), Next(0.5f, 1.1f)), p + turn * new Vector3(Next(-0.5f, 0.5f), Next(-1.5f, -0.4f), Next(0.9f, 1.6f)) }, _ => 0.035f, _ => rust, 3);
                                Kind(solid, from, k_Rust);
                            }
                        break;
                    case DroneCourse.Kind.Steel:
                        Block(solid, wall.Centre, wall.Half, turn, rust, k_Rust);
                        // Roof trusses: a lower rail and zigzags. Decoration only as thick as the beam it hangs from.
                        if (wall.Half.x > 15f && wall.Half.y < 0.5f)
                            for (var x = -14f; x < 14f; x += 4f)
                            {
                                var from = solid.Points.Count;
                                NatureKit.Tube(solid, new[] { wall.Centre + new Vector3(x, 0.4f, 0f), wall.Centre + new Vector3(x + 2f, 3.6f, 0f), wall.Centre + new Vector3(x + 4f, 0.4f, 0f) }, _ => 0.12f, _ => rust, 4);
                                Kind(solid, from, k_Rust);
                            }
                        else if (wall.Half.x > 15f && wall.Half.y < 1f)
                            // Pipes along a bridge.
                            foreach (var z in new[] { -0.8f, 0.1f, 0.9f })
                            {
                                var from = solid.Points.Count;
                                NatureKit.Tube(solid, new[] { wall.Centre + turn * new Vector3(-wall.Half.x, 1.25f, z), wall.Centre + turn * new Vector3(wall.Half.x, 1.25f, z) }, _ => 0.36f, _ => z > 0.5f ? new Color(0.45f, 0.42f, 0.30f) : rust, 8);
                                Kind(solid, from, k_Rust);
                            }
                        break;
                    case DroneCourse.Kind.Round:
                    {
                        var from = solid.Points.Count;
                        var r = wall.Half.x * 1.08f;
                        var tall = wall.Half.y * 2f;
                        var foot = new Vector3(wall.Centre.x, 0f, wall.Centre.z);
                        var chimney = wall.Half.x < 3f && tall > 50f;
                        var tint = chimney ? new Color(0.40f, 0.22f, 0.16f) : wall.Seed > 0.7f ? rust * 1.3f : concrete * 1.05f;
                        NatureKit.Lathe(solid, foot, chimney
                            ? new[] { new Vector2(r * 1.05f, 0f), new Vector2(r, tall * 0.35f), new Vector2(r * 0.9f, tall * 0.94f), new Vector2(r * 1.08f, tall * 0.95f), new Vector2(r * 1.08f, tall), new Vector2(r * 0.7f, tall), new Vector2(r * 0.6f, tall - 3f) }
                            : new[] { new Vector2(r, 0f), new Vector2(r, tall * 0.5f), new Vector2(r * 1.02f, tall * 0.505f), new Vector2(r * 1.02f, tall * 0.53f), new Vector2(r, tall * 0.535f), new Vector2(r, tall), new Vector2(r * 0.1f, tall + r * 0.18f) }, chimney ? 16 : 24, i => chimney && i >= 3 ? new Color(0.55f, 0.52f, 0.48f) : tint);
                        Kind(solid, from, k_Old);
                        if (tall > 30f)
                            for (var y = 2f; y < tall - 1f; y += 2.2f)
                                Block(solid, foot + turn * new Vector3(0f, y, -r - 0.18f), new Vector3(0.35f, 0.05f, 0.12f), turn, rust, k_Rust);
                        break;
                    }
                    case DroneCourse.Kind.Leg:
                    {
                        // Crossed legs from the foot up to the shell.
                        var from = solid.Points.Count;
                        var foot = wall.Centre + Vector3.down * wall.Half.y;
                        foreach (var side in new[] { -1f, 1f })
                            NatureKit.Tube(solid, new[] { foot + turn * new Vector3(side * 2.4f, 0f, 0.6f), foot + turn * new Vector3(-side * 2.4f, 14.4f, -0.6f) }, _ => 0.5f, _ => concrete, 6);
                        Kind(solid, from, k_Old);
                        break;
                    }
                    case DroneCourse.Kind.Wagon:
                    {
                        var tint = wall.Seed > 0.6f ? new Color(0.30f, 0.13f, 0.08f) : wall.Seed > 0.3f ? new Color(0.16f, 0.22f, 0.20f) : new Color(0.36f, 0.26f, 0.14f);
                        Block(solid, wall.Centre + Vector3.up * 0.55f, new Vector3(wall.Half.x, wall.Half.y - 0.55f, wall.Half.z), turn, tint, k_Rust);
                        for (var z = -5; z <= 5; z++)
                            foreach (var side in new[] { -1f, 1f })
                                Block(solid, wall.Centre + turn * new Vector3(side * (wall.Half.x + 0.05f), 0.55f, z / 5f * (wall.Half.z - 0.2f)), new Vector3(0.07f, wall.Half.y - 0.6f, 0.09f), turn, tint * 1.25f, k_Rust);
                        Face(solid, new Vector3(wall.Centre.x, top + 0.02f, wall.Centre.z), Vector3.up, turn * Vector3.right * (wall.Half.x - 0.15f), turn * Vector3.forward * (wall.Half.z - 0.15f), new Color(0.03f, 0.03f, 0.03f), k_Plain, 0f, false);
                        foreach (var z in new[] { -4.4f, 4.4f })
                            Block(solid, wall.Centre + turn * new Vector3(0f, -wall.Half.y + 0.55f, z), new Vector3(1.25f, 0.5f, 1.1f), turn, new Color(0.08f, 0.08f, 0.09f), k_Rust);
                        break;
                    }
                }
            }

            // The cooling tower's skin, outside and in, smooth where the blocks behind it are stepped.
            {
                var solid = part(DroneCourse.Cooling);
                var from = solid.Points.Count;
                var shape = DroneCourse.CoolingShape;
                var outline = new List<Vector2>();
                foreach (var p in shape)
                    outline.Add(p + new Vector2(0.7f, 0f));
                outline.Add(shape[^1] + new Vector2(1.2f, 0.1f));
                outline.Add(shape[^1] + new Vector2(1.2f, 0.9f));
                outline.Add(shape[^1] + new Vector2(-0.9f, 0.9f));
                for (var i = shape.Length - 1; i >= 0; i--)
                    outline.Add(shape[i] + new Vector2(-0.7f, 0f));
                outline.Add(shape[0] + new Vector2(0.7f, 0f));
                NatureKit.Lathe(solid, DroneCourse.Cooling, outline, 64, i => new Color(0.47f, 0.44f, 0.40f));
                Kind(solid, from, k_Old);
                // The basin wall round its foot.
                from = solid.Points.Count;
                NatureKit.Lathe(solid, DroneCourse.Cooling, new[] { new Vector2(41f, 0f), new Vector2(41f, 1.1f), new Vector2(40.4f, 1.1f), new Vector2(40.4f, 0f) }, 48, _ => concrete);
                Kind(solid, from, k_Old);
            }

            // Autumn trees: some have come up through the slabs.
            var made = 0;
            for (var i = 0; i < 1400 && made < 330; i++)
            {
                var p = new Vector3(Next(-260f, 320f), 0f, Next(-270f, 330f));
                var size = Next(2.2f, 4.6f);
                if (course.Clear(p + Vector3.up * size, size * 1.1f, out _) < 0f && course.Clear(p + Vector3.up * (size + 0.2f), 0.1f, out _) < size * 0.8f)
                    continue;
                if (course.Far(p) < size + 6f || (p - DroneCourse.Cooling).magnitude < 44f)
                    continue;
                made++;
                var solid = part(p);
                var leaf = Color.Lerp(new Color(0.40f, 0.20f, 0.04f), new Color(0.22f, 0.24f, 0.05f), Next(0f, 1f)) * Next(0.75f, 1.15f);
                var from = solid.Points.Count;
                NatureKit.Tube(solid, new[] { p, p + Vector3.up * size * 1.4f }, _ => size * 0.07f, _ => new Color(0.14f, 0.10f, 0.07f), 5);
                var seed = Next(0f, 99f);
                var near = course.Far(p) < 45f;
                for (var clump = 0; clump < (near ? 6 : 3); clump++)
                {
                    var middle = p + new Vector3(Next(-0.55f, 0.55f) * size, size * Next(1.4f, 2.2f), Next(-0.55f, 0.55f) * size);
                    var wide = size * Next(0.38f, 0.66f);
                    NatureKit.Ball(solid, near ? 7 : 5, near ? 5 : 4, d => (middle + Vector3.Scale(d, new Vector3(1f, 0.78f, 1f)) * (wide * (0.55f + 0.9f * Mathf.PerlinNoise(d.x * 2.3f + seed, d.y * 2.3f + d.z * 1.7f + seed))), leaf * (0.62f + 0.38f * Mathf.Clamp01(d.y + 0.6f)), default));
                }
                Kind(solid, from, k_Leaves);
            }
        }

        // Wooded hills all round.
        static Mesh Hills()
        {
            var shaper = new NatureKit.Shaper();
            const int around = 96, rows = 9;
            for (var a = 0; a <= around; a++)
            {
                var angle = a % around * Mathf.PI * 2f / around;
                for (var row = 0; row <= rows; row++)
                {
                    var far = 330f + row * 48f;
                    var p = new Vector3(Mathf.Sin(angle) * far + 30f, 0f, Mathf.Cos(angle) * far + 30f);
                    var rise = Mathf.Sin(row / (float)rows * Mathf.PI * 0.62f);
                    p.y = rise * (34f + 74f * Mathf.PerlinNoise(p.x * 0.0052f + 7f, p.z * 0.0052f + 3f)) + (row == 0 ? -4f : 7f * Mathf.PerlinNoise(p.x * 0.05f, p.z * 0.05f));
                    var wood = Mathf.PerlinNoise(p.x * 0.017f + 40f, p.z * 0.017f);
                    var normal = new Vector3(-Mathf.Sin(angle) * 0.35f, 1f, -Mathf.Cos(angle) * 0.35f).normalized;
                    shaper.Add(p, normal, Color.Lerp(new Color(0.17f, 0.19f, 0.06f), new Color(0.32f, 0.18f, 0.05f), Mathf.SmoothStep(0.3f, 0.7f, wood)));
                }
            }
            NatureKit.Weave(shaper, 0, around, rows + 1);
            return shaper.Mesh();
        }

        // Washing and bunting along the course, awnings in the market lane, and the kites. None of it is solid.
        static void Cloth(DroneCourse course, NatureKit.Shaper cloth)
        {
            var random = new Random(12);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float seed, float loose)
            {
                // a and b hang from the line; c and d move.
                var normal = Vector3.Cross(b - a, d - a).normalized;
                foreach (var side in new[] { 1f, -1f })
                {
                    var first = cloth.Points.Count;
                    foreach (var (p, sway) in new[] { (a, 0.05f), (b, 0.05f), (c, loose), (d, loose) })
                        cloth.Add(p, normal * side, color, new Vector2(sway, 0f), new Vector2(k_Cloth, seed));
                    if (side > 0f)
                    {
                        cloth.Triangle(first, first + 1, first + 2);
                        cloth.Triangle(first, first + 2, first + 3);
                    }
                    else
                    {
                        cloth.Triangle(first, first + 2, first + 1);
                        cloth.Triangle(first, first + 3, first + 2);
                    }
                }
            }
            Color Dye() => s_Cloths[random.Next(s_Cloths.Length)];

            // Bunting across the way, high enough to pass under.
            for (var at = 22f; at < course.Length; at += 31f)
            {
                var p = course.Point(at);
                if (p.y > 29f || p.z < course.Shore + 30f)
                    continue;
                var across = Quaternion.Euler(0f, course.Facing(at) + Next(-20f, 20f), 0f) * Vector3.right;
                const int flags = 16;
                for (var i = 0; i < flags; i++)
                {
                    var x = (i + 0.5f) / flags * 2f - 1f;
                    var hang = p + across * (x * 13f) + Vector3.up * (6.6f + 2.4f * x * x);
                    Sheet(hang - across * 0.42f, hang + across * 0.42f, hang + across * 0.06f + Vector3.down * 1.0f, hang - across * 0.06f + Vector3.down * 1.0f, s_Cloths[i % s_Cloths.Length], Next(0f, 1f), 0.8f);
                }
                NatureKit.Tube(cloth, new[] { p - across * 13f + Vector3.up * 9f, p - across * 6.5f + Vector3.up * 7.2f, p + Vector3.up * 6.6f, p + across * 6.5f + Vector3.up * 7.2f, p + across * 13f + Vector3.up * 9f }, _ => 0.02f, _ => new Color(0.2f, 0.18f, 0.16f), 3);
            }
            // Washing on the roofs beside it.
            foreach (var wall in course.Walls)
            {
                if (wall.Kind != DroneCourse.Kind.Tower || wall.Half.x < 4f || wall.Half.z < 4f || Next(0f, 1f) > 0.5f || course.Far(wall.Centre) > 45f)
                    continue;
                var roof = wall.Centre.y + wall.Half.y - 0.8f;
                var z = wall.Centre.z + Next(-0.6f, 0.6f) * wall.Half.z;
                for (var x = -wall.Half.x + 1f; x < wall.Half.x - 1.4f; x += 1.5f)
                {
                    if (Next(0f, 1f) < 0.22f)
                        continue;
                    var from = new Vector3(wall.Centre.x + x, roof + 1.75f, z);
                    var wide = Vector3.right * Next(0.8f, 1.35f);
                    var drop = Vector3.down * Next(0.8f, 1.4f);
                    Sheet(from, from + wide, from + wide + drop, from + drop, Dye(), Next(0f, 1f), 0.9f);
                }
                foreach (var end in new[] { -wall.Half.x + 0.7f, wall.Half.x - 0.7f })
                    NatureKit.Tube(cloth, new[] { new Vector3(wall.Centre.x + end, roof, z), new Vector3(wall.Centre.x + end, roof + 1.9f, z) }, _ => 0.04f, _ => new Color(0.3f, 0.2f, 0.12f), 4);
            }
            // Awnings down the market lane.
            for (var at = course.At(3) - 24f; at < course.At(5) + 10f; at += 4.6f)
            {
                var p = course.Point(at);
                var turn = Quaternion.Euler(0f, course.Facing(at), 0f);
                foreach (var side in new[] { -1f, 1f })
                {
                    var wall = new Vector3(p.x, 3.5f, p.z) + turn * new Vector3(side * 5.7f, 0f, 0f);
                    var out3 = turn * new Vector3(-side * 2.1f, -0.75f, 0f);
                    var half = turn * Vector3.forward * 2f;
                    if (course.Clear(wall - Vector3.up, 1.6f, out _) >= 0f)
                        continue;
                    Sheet(wall - half, wall + half, wall + half + out3, wall - half + out3, Dye(), Next(0f, 1f), 0.25f);
                }
            }
            // Kites, with tails, over everything.
            for (var i = 0; i < 90; i++)
            {
                var p = new Vector3(Next(-230f, 270f), Next(38f, 105f), Next(-150f, 260f));
                var seed = Next(0f, 1f);
                var turn = Quaternion.Euler(Next(-35f, -10f), Next(0f, 360f), Next(-25f, 25f));
                var size = Next(1.1f, 2.4f);
                Color one = Dye(), two = Dye();
                foreach (var side in new[] { 1f, -1f })
                {
                    foreach (var half in new[] { -1f, 1f })
                    {
                        var first = cloth.Points.Count;
                        foreach (var q in new[] { new Vector3(0f, 1f, 0f), new Vector3(half * 0.8f, 0.25f, 0f), new Vector3(0f, -1.1f, 0f) })
                            cloth.Add(p + turn * (q * size), turn * Vector3.back * side, half < 0f ? one : two, new Vector2(4f, 0f), new Vector2(k_Cloth, seed));
                        if (half * side < 0f)
                            cloth.Triangle(first, first + 2, first + 1);
                        else
                            cloth.Triangle(first, first + 1, first + 2);
                    }
                }
                for (var t = 0; t < 5; t++)
                {
                    var q = p + turn * (Vector3.down * size * (1.35f + t * 0.42f));
                    Sheet(q - Vector3.right * 0.28f, q + Vector3.right * 0.28f, q + Vector3.right * 0.12f + Vector3.down * 0.3f, q - Vector3.right * 0.12f + Vector3.down * 0.3f, t % 2 == 0 ? one : two, seed, 4f);
                }
            }
        }

        static bool Roofed(DroneCourse course, Vector3 p)
        {
            for (var y = 6f; y < 30f; y += 1.5f)
                if (course.Clear(p + Vector3.up * y, 1f, out _) < 0f)
                    return true;
            return false;
        }

        static Mesh Street()
        {
            // Finer near the middle only so the distance fade is smooth.
            var shaper = new NatureKit.Shaper();
            const int cells = 24;
            for (var x = 0; x <= cells; x++)
                for (var z = 0; z <= cells; z++)
                    shaper.Add(new Vector3((x / (float)cells - 0.5f) * 1900f, 0f, (z / (float)cells - 0.5f) * 1900f), Vector3.up, Color.white);
            NatureKit.Weave(shaper, 0, cells, cells + 1);
            return shaper.Mesh();
        }

        static void Gates(DroneCourse course, NatureKit.Shaper solid, NatureKit.Shaper halo)
        {
            for (var i = 0; i < course.Gates.Count; i++)
            {
                var gate = course.Gates[i];
                var turn = Quaternion.LookRotation(gate.Forward);
                const int around = 32;
                var first = solid.Points.Count;
                // A square-edged band, bright inside and dim outside, so its thickness reads in each eye.
                for (var a = 0; a <= around; a++)
                {
                    var angle = a % around * Mathf.PI * 2f / around;
                    var out3 = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    foreach (var (r, z, bright) in new[] { (4.6f, -0.45f, 1f), (4.6f, 0.45f, 1f), (5.05f, 0.45f, 0.35f), (5.05f, -0.45f, 0.35f), (4.6f, -0.45f, 1f) })
                        solid.Add(gate.Centre + turn * (out3 * r + Vector3.forward * z), turn * -out3, new Color(gate.Stunt ? 0f : 1f, 1f, 1f, bright), new Vector2(a / (float)around, 0f), new Vector2(k_Gate, i));
                }
                NatureKit.Weave(solid, first, around, 5);
                // Arrow fins pointing the way through.
                for (var a = 0; a < 4; a++)
                {
                    var spin = turn * Quaternion.Euler(0f, 0f, a * 90f + 45f);
                    var at = solid.Points.Count;
                    foreach (var p in new[] { new Vector3(5.1f, -0.7f, -0.5f), new Vector3(6.5f, 0f, -0.5f), new Vector3(5.1f, 0.7f, -0.5f), new Vector3(5.1f, 0f, 1.4f) })
                        solid.Add(gate.Centre + spin * p, spin * Vector3.back, new Color(gate.Stunt ? 0f : 1f, 1f, 1f, 0.8f), new Vector2(0.01f, 0f), new Vector2(k_Gate, i));
                    foreach (var (p, q, r) in new[] { (0, 1, 2), (0, 2, 1), (0, 3, 1), (1, 3, 2), (0, 1, 3), (1, 2, 3) })
                        solid.Triangle(at + p, at + q, at + r);
                }
                for (var a = 0; a < 8; a++)
                    Halo(halo, gate.Centre + turn * (Quaternion.Euler(0f, 0f, a * 45f) * Vector3.up * 4.8f), new Color(1f, 0.52f, 0.12f) * 0.5f, 2.6f, 10f + i);
            }
        }

        static void Traffic(DroneCourse course, NatureKit.Shaper halo)
        {
            var random = new Random(15);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            void Cars(Vector3 from, Vector3 to, int count)
            {
                var way = (to - from).normalized;
                var side = Vector3.Cross(Vector3.up, way);
                for (var i = 0; i < count; i++)
                {
                    var start = Next(0f, 1f);
                    foreach (var lamp in new[] { -0.75f, 0.75f })
                    {
                        // Red going away on the left, white coming on the right.
                        Halo(halo, from - side * 3f + side * lamp + Vector3.up * 0.8f, new Color(1f, 0.10f, 0.06f, start), 0.85f, 1f, to - from);
                        Halo(halo, to + side * 3f + side * lamp + Vector3.up * 0.8f, new Color(0.9f, 0.88f, 0.75f, Mathf.Repeat(start + 0.37f, 1f)), 1.0f, 1f, from - to);
                    }
                }
            }
            for (var k = -6; k <= 7; k++)
                Cars(new Vector3(k * 37f, 0f, course.Shore + 8f), new Vector3(k * 37f, 0f, 400f), k == 0 ? 16 : 9);
            for (var k = -3; k <= 9; k++)
                Cars(new Vector3(-320f, 0f, k * 37f + 4.5f), new Vector3(320f, 0f, k * 37f + 4.5f), 8);
            // Ships' lamps out at sea, and the far shore.
            for (var i = 0; i < 46; i++)
                Halo(halo, new Vector3(Next(-600f, 600f), Next(2f, 14f), Next(-760f, -420f)), Color.Lerp(new Color(1f, 0.7f, 0.4f), new Color(0.5f, 0.8f, 1f), Next(0f, 1f)) * 0.9f, Next(3f, 6f));
        }

        static Mesh Metro()
        {
            var shaper = new NatureKit.Shaper();
            for (var car = 0; car < 5; car++)
            {
                var x = car * 21f;
                Block(shaper, new Vector3(x, 19.9f, 148f), new Vector3(10f, 1.7f, 1.5f), Quaternion.identity, new Color(0.55f, 0.56f, 0.60f), k_Plain);
                foreach (var side in new[] { -1f, 1f })
                    Face(shaper, new Vector3(x, 20.3f, 148f + side * 1.53f), Vector3.forward * side, Vector3.right * 9.3f, Vector3.up * 0.55f, new Color(1f, 0.90f, 0.66f), k_Light, 0f, false);
            }
            return shaper.Mesh();
        }

        // ---- The craft ----

        static Transform Craft(string name, Transform world, Color led, Material city, Material glow, string folder)
        {
            var shaper = new NatureKit.Shaper();
            var carbon = new Color(0.16f, 0.16f, 0.18f);
            Block(shaper, Vector3.zero, new Vector3(0.11f, 0.07f, 0.24f), Quaternion.identity, carbon * 1.4f, k_Plain);
            Block(shaper, new Vector3(0f, 0.10f, -0.03f), new Vector3(0.08f, 0.04f, 0.17f), Quaternion.identity, led * 0.5f, k_Plain);
            Block(shaper, new Vector3(0f, 0.04f, 0.26f), new Vector3(0.05f, 0.05f, 0.04f), Quaternion.Euler(-25f, 0f, 0f), carbon, k_Plain);
            foreach (var x in new[] { -1f, 1f })
            {
                foreach (var z in new[] { -1f, 1f })
                {
                    var tip = new Vector3(x * 0.44f, 0.02f, z * 0.40f);
                    var turn = Quaternion.LookRotation(tip.normalized);
                    Block(shaper, tip / 2f, new Vector3(0.035f, 0.02f, tip.magnitude / 2f), turn, carbon, k_Plain);
                    Block(shaper, tip / 2f + Vector3.down * 0.03f, new Vector3(0.018f, 0.008f, tip.magnitude / 2f), turn, led * 1.2f, k_Light);
                    NatureKit.Lathe(shaper, tip, new[] { new Vector2(0.05f, 0f), new Vector2(0.05f, 0.07f), new Vector2(0.02f, 0.09f), new Vector2(0.001f, 0.09f) }, 10, _ => carbon * 2f);
                    // The propeller as the eye sees it at speed: a thin bright rim.
                    NatureKit.Lathe(shaper, tip + Vector3.up * 0.085f, new[] { new Vector2(0.25f, 0f), new Vector2(0.262f, 0.006f), new Vector2(0.25f, 0.012f) }, 18, _ => Color.Lerp(led, Color.white, 0.3f) * 0.8f);
                }
            }
            var craft = NatureKit.Place(name, world, shaper.Mesh(), city, folder);
            // Bigger than life, so a rival reads at racing distance on a phone.
            craft.transform.localScale = Vector3.one * 1.7f;
            var trail = new NatureKit.Shaper();
            for (var i = 0; i < 30; i++)
                Halo(trail, new Vector3(0f, 0f, -0.3f - i * 0.2f), led * Mathf.Pow(1f - i / 30f, 2f) * 0.34f, 0.5f * (1f - i / 38f));
            foreach (var x in new[] { -1f, 1f })
                Halo(trail, new Vector3(x * 0.44f, 0f, -0.40f), led * 0.9f, 0.5f);
            NatureKit.Place(name + " glow", craft.transform, trail.Mesh(), glow, folder);
            return craft.transform;
        }

        // What a pilot sees of their own drone: two arms, motors, a bumper, a line of light.
        static Mesh Frame()
        {
            var shaper = new NatureKit.Shaper();
            var carbon = new Color(0.34f, 0.34f, 0.38f);
            foreach (var x in new[] { -1f, 1f })
            {
                var from = new Vector3(x * 0.10f, -0.34f, 0.30f);
                var to = new Vector3(x * 0.56f, -0.29f, 0.74f);
                var turn = Quaternion.LookRotation(to - from);
                var half = (to - from).magnitude / 2f;
                Block(shaper, (from + to) / 2f, new Vector3(0.026f, 0.012f, half), turn, carbon, k_Plain);
                Block(shaper, (from + to) / 2f + Vector3.up * 0.0135f, new Vector3(0.005f, 0.0015f, half * 0.9f), turn, s_Neon[1], k_Running);
                NatureKit.Lathe(shaper, to + Vector3.down * 0.012f, new[]
                {
                    new Vector2(0.030f, 0f), new Vector2(0.036f, 0.006f), new Vector2(0.036f, 0.016f), new Vector2(0.033f, 0.018f), new Vector2(0.033f, 0.040f), new Vector2(0.026f, 0.046f), new Vector2(0.008f, 0.048f), new Vector2(0.008f, 0.066f), new Vector2(0.001f, 0.068f),
                }, 20, i => i is 3 or 4 ? new Color(1f, 0.42f, 0.20f) : carbon * 1.6f);
                // The guard round the propeller.
                var ring = new List<Vector3>();
                for (var a = 0; a <= 32; a++)
                    ring.Add(to + new Vector3(Mathf.Cos(a * Mathf.PI / 16f) * 0.275f, 0.03f, Mathf.Sin(a * Mathf.PI / 16f) * 0.275f));
                NatureKit.Tube(shaper, ring, _ => 0.007f, _ => carbon * 1.3f, 6);
            }
            Block(shaper, new Vector3(0f, -0.35f, 0.36f), new Vector3(0.11f, 0.014f, 0.16f), Quaternion.identity, carbon, k_Plain);
            // The battery, its strap, and two cooling fins.
            Block(shaper, new Vector3(0f, -0.328f, 0.33f), new Vector3(0.05f, 0.012f, 0.09f), Quaternion.identity, new Color(0.20f, 0.20f, 0.23f), k_Plain);
            Block(shaper, new Vector3(0f, -0.3275f, 0.34f), new Vector3(0.052f, 0.0135f, 0.011f), Quaternion.identity, new Color(1f, 0.42f, 0.20f), k_Plain);
            foreach (var x in new[] { -0.085f, 0.085f })
                Block(shaper, new Vector3(x, -0.332f, 0.42f), new Vector3(0.004f, 0.010f, 0.07f), Quaternion.identity, s_Neon[1] * 0.6f, k_Light);
            return shaper.Mesh();
        }

        // A dart with a notched tail, lying flat, pointing forward; small enough not to hide the way.
        static Mesh Arrow()
        {
            var shaper = new NatureKit.Shaper();
            var bright = new Color(1f, 0.62f, 0.16f);
            var outline = new[] { new Vector3(0f, 0f, 0.085f), new Vector3(0.055f, 0f, -0.055f), new Vector3(0f, 0f, -0.022f), new Vector3(-0.055f, 0f, -0.055f) };
            const float thick = 0.007f;
            foreach (var side in new[] { 1f, -1f })
            {
                var first = shaper.Points.Count;
                foreach (var p in outline)
                    shaper.Add(p + Vector3.up * (thick * side), Vector3.up * side, bright, default, new Vector2(k_Light, 0f));
                foreach (var (a, b, c) in side > 0f ? new[] { (0, 1, 2), (0, 2, 3) } : new[] { (0, 2, 1), (0, 3, 2) })
                    shaper.Triangle(first + a, first + b, first + c);
            }
            for (var i = 0; i < 4; i++)
            {
                Vector3 a = outline[i], b = outline[(i + 1) % 4];
                var first = shaper.Points.Count;
                var out3 = Vector3.Cross(b - a, Vector3.up).normalized * -1f;
                foreach (var p in new[] { a + Vector3.up * thick, b + Vector3.up * thick, b - Vector3.up * thick, a - Vector3.up * thick })
                    shaper.Add(p, out3, bright * 0.45f, default, new Vector2(k_Light, 0f));
                foreach (var (p, q, r) in new[] { (0, 1, 2), (0, 2, 3), (0, 2, 1), (0, 3, 2) })
                    shaper.Triangle(first + p, first + q, first + r);
            }
            return shaper.Mesh();
        }

        static Mesh Blades()
        {
            var shaper = new NatureKit.Shaper();
            for (var i = 0; i < 3; i++)
            {
                var turn = Quaternion.Euler(0f, i * 120f, 0f);
                Block(shaper, turn * new Vector3(0f, 0f, 0.13f), new Vector3(0.017f, 0.0015f, 0.12f), turn * Quaternion.Euler(0f, 0f, 14f), new Color(0.55f, 0.60f, 0.68f), k_Plain);
                Block(shaper, turn * new Vector3(0f, 0f, 0.245f), new Vector3(0.012f, 0.002f, 0.008f), turn, s_Neon[2], k_Light);
            }
            return shaper.Mesh();
        }

        static Mesh Ring()
        {
            var shaper = new NatureKit.Shaper();
            const int around = 40;
            for (var a = 0; a <= around; a++)
            {
                var angle = a * Mathf.PI * 2f / around;
                foreach (var (r, dark) in new[] { (0.46f, 0f), (0.66f, 0.55f), (0.86f, 1f), (3.5f, 1f) })
                    shaper.Add(new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, 0f), Vector3.back, new Color(0f, 0f, 0f, dark));
            }
            NatureKit.Weave(shaper, 0, around, 4);
            var mesh = shaper.Mesh();
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 40f);
            return mesh;
        }
    }
}
