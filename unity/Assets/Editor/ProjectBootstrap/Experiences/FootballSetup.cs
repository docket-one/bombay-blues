using System;
using System.Collections.Generic;
using BombayBlues.Experiences;
using CardboardXR.Demos;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // GFC, Galactic Football Center: the look, in motion. The arena, two teams, the ball and the Pulse, played
    // by FootballGame. FootballStage films written scenes in it; FootballFilm plays a real match.
    sealed partial class FootballSetup : DemoSetup, IPosedShots
    {
        public override string Name => "Football";
        public override int Order => 33;
        public override DemoCatalog.Entry Entry => new()
        {
            Id = "gfc", Title = "GFC",
            Description = "Galactic Football Center: one player in a team of seven, with moves made of light.",
            Tagline = "Football among the stars", Icon = "games", Category = "games",
            Tint = new Color(0.10f, 0.35f, 0.55f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.On },
        };

        const string k_Art = "Assets/BombayBlues/Art/Football/";
        const float k_HalfWide = 20f, k_HalfLong = 30f, k_GoalWide = 2.5f, k_GoalHigh = 2.2f;
        static readonly Color k_Home = new(1f, 0.36f, 0.06f), k_Away = new(0.80f, 0.05f, 0.22f);
        static readonly Color k_AwayPulse = new(1f, 0.08f, 0.38f);

        FootballView m_View;

        static T Art<T>(string file) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(k_Art + file);

        public override void BuildScene(string folder)
        {
            var root = new GameObject("GFC");
            var game = root.AddComponent<FootballGame>();
            var world = new GameObject("Pitch").transform;
            world.SetParent(root.transform, false);
            m_View = world.gameObject.AddComponent<FootballView>();
            var data = (TextureImporter)AssetImporter.GetAtPath(k_Art + "silk.png");
            if (data.sRGBTexture)
            {
                data.sRGBTexture = false;
                data.SaveAndReimport();
            }

            // The menu's pictures keep their own shape and clean edges.
            foreach (var file in new[] { "badges.png", "logo.png", "menu.png", "grounds.png" })
            {
                var picture = (TextureImporter)AssetImporter.GetAtPath(k_Art + file);
                if (picture.npotScale == TextureImporterNPOTScale.None && picture.alphaIsTransparency)
                    continue;
                (picture.npotScale, picture.alphaIsTransparency, picture.wrapMode) = (TextureImporterNPOTScale.None, true, TextureWrapMode.Clamp);
                picture.textureCompression = TextureImporterCompression.CompressedHQ;
                picture.SaveAndReimport();
            }

            var grass = NatureKit.Material("Grass", "BombayBlues/Football Pitch", folder);
            grass.SetVector("_Half", new Vector4(k_HalfWide, k_HalfLong));
            grass.SetColor("_PulseColor", FootballView.HomePulse);
            var lawn = NatureKit.Place("Grass", world, Flat(k_HalfWide + 5f, k_HalfLong + 6f), grass, folder);
            var glass = NatureKit.Material("Glass", "BombayBlues/Football Glass", folder);
            glass.SetVector("_Half", new Vector4(k_HalfWide, k_HalfLong));
            glass.SetColor("_PulseColor", FootballView.HomePulse);
            glass.SetTexture("_Screens", Art<Texture2D>("screens.png"));
            var floor = NatureKit.Place("Glass", world, Flat(k_HalfWide + 5f, k_HalfLong + 6f), glass, folder);
            var bowl = NatureKit.Material("Bowl", "BombayBlues/Football Bowl", folder);
            bowl.SetColor("_Home", k_Home);
            bowl.SetColor("_Away", k_Away);
            bowl.SetTexture("_Crowd", Art<Texture2D>("crowd.png"));
            bowl.SetTexture("_Screens", Art<Texture2D>("screens.png"));
            // The stands turn round at half-time: the same as changing ends.
            var stands = new GameObject("Stands").transform;
            stands.SetParent(world, false);
            Transform Stand(string name)
            {
                var part = new GameObject(name).transform;
                part.SetParent(stands, false);
                return part;
            }
            Transform under = Stand("Under the stars"), city = Stand("In the city");
            NatureKit.Place("Bowl", under, Bowl(false), bowl, folder);
            NatureKit.Place("City bowl", city, Bowl(true), bowl, folder);
            NatureKit.Place("City", city, City(), bowl, folder);
            NatureKit.Place("Sky", stands, Sky(), bowl, folder);
            NatureKit.Place("Goals", world, Goals(), bowl, folder);

            var energy = NatureKit.Material("Energy", "BombayBlues/Football Energy", folder);
            NatureKit.Place("Lamps", under, Lamps(false), energy, folder);
            NatureKit.Place("City lamps", city, Lamps(true), energy, folder);
            var falling = NatureKit.Place("Weather", world, Falling(), NatureKit.Material("Weather", "BombayBlues/Football Weather", folder), folder);
            MeshFilter Live(string name, Material material)
            {
                var part = new GameObject(name).AddComponent<MeshFilter>();
                part.transform.SetParent(world, false);
                var seen = part.gameObject.AddComponent<MeshRenderer>();
                seen.sharedMaterial = material;
                seen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                seen.receiveShadows = false;
                return part;
            }
            var light = NatureKit.Material("Pulse", "BombayBlues/Football Light", folder);
            var ribbons = Live("Energy", energy);
            var strands = Live("Pulse", light);
            var glow = Live("Glow", light);
            var spot = Live("Ball shadow", NatureKit.Material("Spot", "BombayBlues/Football Shadow", folder));
            var shadow = NatureKit.Material("Shadow", "BombayBlues/Football Shadow", folder);
            shadow.SetFloat("_Flat", 1f);

            var round = new NatureKit.Shaper();
            NatureKit.Ball(round, 28, 18, d => (d * BallFlight.Radius, new Color(0f, 0f, 0f), new Vector2(Mathf.Atan2(d.x, d.z) / (2f * Mathf.PI) + 0.5f, d.y * 0.5f + 0.5f)));
            var leather = Cloth("Ball", "ball", folder);
            leather.SetFloat("_Plain", 1f);
            var ball = NatureKit.Place("Ball", world, round.Mesh(), leather, folder).transform;

            var model = Art<GameObject>("Footballer.fbx");
            m_View.Figures = new FootballView.Figure[14];
            for (var i = 0; i < 14; i++)
                m_View.Figures[i] = Dress(model, i < 7, i % 7, world, shadow, folder);

            // Over your own head, and over whoever a pass would go to.
            GameObject Mark(string name, Color color)
            {
                var material = Cloth(name, null, folder);
                material.SetFloat("_Plain", 1f);
                material.SetFloat("_Ink", 0.006f);
                material.SetColor("_Tint", color);
                var mark = NatureKit.Place(name, world, Arrow(), material, folder);
                mark.SetActive(false);
                return mark;
            }
            var vignette = NatureKit.Place("Vignette", root.transform, DroneRacerSetup.Ring(), NatureKit.Material("Vignette", "BombayBlues/Race Vignette", folder), folder);

            Fill(m_View, ("m_Glass", glass), ("m_GrassPlace", lawn), ("m_GrassStands", under.gameObject), ("m_CityPlace", floor), ("m_CityStands", city.gameObject), ("m_Falling", falling), ("m_BallBody", ball), ("m_Grass", grass), ("m_StrandsAt", strands), ("m_EnergyAt", ribbons), ("m_Glow", glow), ("m_Spot", spot), ("m_Silk", Art<Texture2D>("silk.png")));
            Fill(game, ("m_View", m_View), ("m_Stands", stands), ("m_Vignette", vignette.GetComponent<MeshRenderer>()), ("m_Bowl", bowl),
                ("m_YouMark", Mark("You mark", new Color(1f, 1f, 1f))), ("m_PassMark", Mark("Pass mark", new Color(1f, 0.82f, 0.15f))),
                ("m_BadgeArt", Art<Texture2D>("badges.png")), ("m_LogoArt", Art<Texture2D>("logo.png")), ("m_BackArt", Art<Texture2D>("menu.png")), ("m_GroundArt", Art<Texture2D>("grounds.png")),
                ("m_Sound", Sound(root.transform)), ("m_Trailer", AssetDatabase.LoadAssetAtPath<UnityEngine.Video.VideoClip>("Assets/BombayBlues/Video/gfc-trailer.mp4")));
        }

        internal static void Fill(UnityEngine.Object target, params (string name, UnityEngine.Object value)[] parts)
        {
            var fields = new SerializedObject(target);
            foreach (var (name, value) in parts)
                fields.FindProperty(name).objectReferenceValue = value;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        static FootballSound Sound(Transform root)
        {
            const string folder = "Assets/BombayBlues/Audio/Football/";
            AudioSource Source(string name, bool loop)
            {
                var source = new GameObject(name).AddComponent<AudioSource>();
                source.transform.SetParent(root, false);
                source.playOnAwake = false;
                source.loop = loop;
                source.spatialBlend = 0f;
                return source;
            }
            var song = Source("Song", true);
            var sound = song.gameObject.AddComponent<FootballSound>();
            AudioSource calm = Source("Crowd", true), loud = Source("Crowd loud", true);
            var (menu, menuCredit) = MusicLibrary.For("gfc-menu");
            var (match, matchCredit) = MusicLibrary.For("gfc-match");
            Fill(sound, ("m_Song", song), ("m_Calm", calm), ("m_Loud", loud), ("m_MenuSong", menu), ("m_MatchSong", match), ("m_Muffle", song.gameObject.AddComponent<AudioLowPassFilter>()));
            var weather = Source("Weather", true);
            Fill(sound, ("m_Weather", weather), ("m_RainFall", AssetDatabase.LoadAssetAtPath<AudioClip>(folder + "rain.ogg")), ("m_SnowWind", AssetDatabase.LoadAssetAtPath<AudioClip>(folder + "snow.ogg")));
            calm.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(folder + "crowd.ogg");
            loud.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(folder + "crowd-loud.ogg");
            var fields = new SerializedObject(sound);
            var cues = fields.FindProperty("m_Cues");
            var names = Enum.GetNames(typeof(FootballSound.Cue));
            cues.arraySize = names.Length;
            for (var i = 0; i < names.Length; i++)
                cues.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(folder + (names[i] == "LongWhistle" ? "whistle-long" : names[i].ToLowerInvariant()) + ".wav")
                    ?? throw new Exception("No sound for " + names[i]);
            fields.FindProperty("m_Credit").stringValue = $"{matchCredit}; {menuCredit}";
            fields.ApplyModifiedPropertiesWithoutUndo();
            return sound;
        }

        // A small solid arrowhead pointing down.
        static Mesh Arrow()
        {
            var shaper = new NatureKit.Shaper();
            Vector3 tip = Vector3.down * 0.13f, top = Vector3.up * 0.05f;
            for (var i = 0; i < 4; i++)
            {
                Vector3 a = Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0.10f, 0.03f, 0f), b = Quaternion.Euler(0f, i * 90f + 90f, 0f) * new Vector3(0.10f, 0.03f, 0f);
                foreach (var (p, q, r) in new[] { (b, a, tip), (a, b, top) })
                {
                    var first = shaper.Points.Count;
                    var normal = Vector3.Cross(q - p, r - p).normalized;
                    foreach (var at in new[] { p, q, r })
                        shaper.Add(at, normal, Color.black);
                    shaper.Triangle(first, first + 1, first + 2);
                }
            }
            return shaper.Mesh();
        }

        static Material Cloth(string name, string picture, string folder)
        {
            var material = NatureKit.Material(name, "BombayBlues/Football Player", folder);
            if (picture != null)
                material.SetTexture("_BaseMap", Art<Texture2D>(picture + ".png"));
            return material;
        }

        // Seven looks in each team: a hairstyle and its colour.
        static readonly (int style, Color color)[] k_HomeHair =
        {
            (0, new(0.86f, 0.10f, 0.03f)), (2, new(0.06f, 0.10f, 0.42f)), (4, new(0.05f, 0.04f, 0.06f)), (1, new(0.95f, 0.72f, 0.16f)), (3, new(0.10f, 0.05f, 0.04f)), (0, new(0.10f, 0.42f, 0.44f)), (4, new(0.62f, 0.20f, 0.05f)),
        };
        static readonly (int style, Color color)[] k_AwayHair =
        {
            (1, new(0.88f, 0.90f, 1f)), (3, new(0.24f, 0.07f, 0.05f)), (2, new(0.70f, 0.06f, 0.20f)), (0, new(0.06f, 0.06f, 0.10f)), (4, new(0.80f, 0.80f, 0.90f)), (3, new(0.04f, 0.04f, 0.06f)), (1, new(0.10f, 0.62f, 0.46f)),
        };

        static FootballView.Figure Dress(GameObject model, bool home, int number, Transform world, Material shadow, string folder)
        {
            var name = (home ? "Home " : "Away ") + (number + 1);
            var root = new GameObject(name).transform;
            root.SetParent(world, false);
            var body = UnityEngine.Object.Instantiate(model, root).transform;
            // The model looks along its own -z.
            body.localRotation = Quaternion.Euler(0f, 180f, 0f) * body.localRotation;
            var pulse = home ? FootballView.HomePulse : k_AwayPulse;
            var (style, color) = (home ? k_HomeHair : k_AwayHair)[number];
            var figure = new FootballView.Figure { Root = root, Home = home, Style = style, Shadow = shadow, Details = new SkinnedMeshRenderer[3] };
            var suit = Cloth(name + " suit", (home ? "kit-" : "rival-") + number, folder);
            var eyes = Cloth(name + " eyes", "eyes", folder);
            var brows = Cloth(name + " brows", null, folder);
            foreach (var material in new[] { eyes, brows })
            {
                material.SetFloat("_Plain", 1f);
                material.SetFloat("_Ink", 0f);
            }
            brows.SetColor("_Tint", color * 0.45f);
            figure.Suit = new[] { suit, eyes, brows };
            foreach (var material in figure.Suit)
                material.SetColor("_PulseColor", pulse);
            foreach (var part in body.GetComponentsInChildren<Renderer>(true))
            {
                part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                part.receiveShadows = false;
                if (part is SkinnedMeshRenderer skin)
                {
                    // Arms, leaps and swollen light reach past the body as it was made.
                    skin.localBounds = new Bounds(skin.localBounds.center, skin.localBounds.size * 2.4f);
                    if (part.name.StartsWith("Player"))
                    {
                        figure.Details[part.name[^1] - '0'] = skin;
                        skin.sharedMaterials = Array.ConvertAll(skin.sharedMaterials, m => figure.Suit[m.name switch { "Suit" => 0, "Eyes" => 1, _ => 2 }]);
                    }
                    else
                    {
                        figure.Simple = skin;
                        skin.sharedMaterial = shadow;
                    }
                }
                else if (part.name == "Hair_" + style)
                {
                    var locks = Cloth(name + " hair", null, folder);
                    locks.SetFloat("_Hair", 1f);
                    locks.SetFloat("_Ink", 0.003f);
                    locks.SetColor("_Tint", color);
                    locks.SetColor("_PulseColor", pulse);
                    part.sharedMaterial = locks;
                    figure.Hair = (MeshRenderer)part;
                    foreach (var bone in body.GetComponentsInChildren<Transform>(true))
                        if (bone.name == "Head")
                            part.transform.SetParent(bone, true);
                }
                else
                    UnityEngine.Object.DestroyImmediate(part.gameObject);
            }
            figure.Mirror = NatureKit.Material(name + " mirror", "BombayBlues/Football Mirror", folder);
            figure.Mirror.SetTexture("_BaseMap", Art<Texture2D>((home ? "kit-" : "rival-") + number + ".png"));
            figure.Mirror.SetColor("_PulseColor", pulse);
            // Three skins of flame: hot and close, wide, and the last wisps.
            var layers = new[] { (0.07f, 0.22f, 0.85f), (0.17f, 0.62f, 0.52f), (0.32f, 1.15f, 0.36f) };
            figure.Flames = new Material[layers.Length];
            for (var i = 0; i < layers.Length; i++)
            {
                var flame = figure.Flames[i] = NatureKit.Material($"{name} aura {i}", "BombayBlues/Football Aura", folder);
                flame.SetColor("_PulseColor", pulse);
                flame.SetFloat("_Swell", layers[i].Item1);
                flame.SetFloat("_Rise", layers[i].Item2);
                flame.SetFloat("_Scale", layers[i].Item3);
                flame.renderQueue = 3012 - i;
            }
            return figure;
        }

        // ---- The place ----

        static Mesh Flat(float x, float z)
        {
            var flat = new NatureKit.Shaper();
            for (var i = 0; i < 4; i++)
                flat.Add(new Vector3(i % 2 == 0 ? -x : x, 0f, i < 2 ? -z : z), Vector3.up, Color.white);
            flat.Triangle(0, 2, 1);
            flat.Triangle(1, 2, 3);
            return flat.Mesh();
        }

        // A rounded rectangle round the pitch, "out" metres from its edge.
        static Vector3 Ring(float turn, float out_, float y)
        {
            var a = turn * Mathf.PI * 2f;
            float s = Mathf.Sin(a), c = Mathf.Cos(a);
            const float power = 0.62f;
            return new Vector3(Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), power) * (k_HalfWide + out_), y, Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), power) * (k_HalfLong + out_));
        }

        static void Band(NatureKit.Shaper shaper, float out0, float y0, float out1, float y1, Color color, float kind, float across, float up, float from = 0f, float to = 1f)
        {
            const int steps = 96;
            var first = shaper.Points.Count;
            var length = 0f;
            for (var i = 0; i <= steps; i++)
            {
                var turn = Mathf.Lerp(from, to, i / (float)steps);
                Vector3 a = Ring(turn, out0, y0), b = Ring(turn, out1, y1);
                if (i > 0)
                    length += Vector3.Distance(a, Ring(Mathf.Lerp(from, to, (i - 1f) / steps), out0, y0));
                var normal = Vector3.Cross(Ring(turn + 0.002f, out0, y0) - a, b - a).normalized;
                if (normal.y < 0f)
                    normal = -normal;
                shaper.Add(a, normal, color, new Vector2(length * across, 0f), new Vector2(kind, 0f));
                shaper.Add(b, normal, color, new Vector2(length * across, up), new Vector2(kind, 0f));
            }
            for (var i = 0; i < steps; i++)
            {
                var v = first + i * 2;
                shaper.Triangle(v, v + 1, v + 2);
                shaper.Triangle(v + 2, v + 1, v + 3);
            }
        }

        // city: the lower stand alone, open to the towers, under one hanging ring of light.
        static Mesh Bowl(bool city)
        {
            var bowl = new NatureKit.Shaper();
            Color steel = new(0.030f, 0.038f, 0.080f), dark = new(0.012f, 0.016f, 0.040f), white = new(1.5f, 1.7f, 2.0f);
            Band(bowl, 5.4f, 0f, 5.4f, 0.95f, Color.white, 3f, 0.5f, 1f);
            Band(bowl, 5.4f, 0.95f, 5.9f, 1.05f, steel, 0f, 1f, 1f);
            Rows(bowl, 13, 6.1f, 1.0f, 0.72f, 0.43f, 0, 1.15f, 0.70f);
            Band(bowl, 15.4f, 6.4f, 15.4f, 6.8f, steel, 0f, 1f, 1f);
            Band(bowl, 15.3f, 6.85f, 15.3f, 7.25f, white, 2f, 1f, 1f);
            // A screen runs all the way round between the tiers.
            var screens = bowl.Points.Count;
            Band(bowl, 15.2f, 7.4f, 15.0f, 9.1f, Color.white, 6f, 1f, 1f);
            // Whole pictures only, so the join doesn't show.
            var round = bowl.Uv0[^1].x;
            for (var v = screens; v < bowl.Points.Count; v++)
                bowl.Uv0[v] = new Vector2(bowl.Uv0[v].x * (Mathf.Round(round / 44f) * 44f / round), bowl.Uv0[v].y);
            Band(bowl, 15.0f, 9.1f, 15.4f, 9.4f, steel, 0f, 1f, 1f);
            if (city)
            {
                Band(bowl, 15.4f, 9.4f, 16.6f, 9.4f, steel, 0f, 1f, 1f);
                Band(bowl, 16.6f, 9.4f, 16.6f, 9.75f, white, 2f, 1f, 1f);
                Band(bowl, 9.5f, 19.0f, 9.5f, 19.7f, white, 2f, 1f, 1f);
                Band(bowl, 9.5f, 19.7f, 10.6f, 19.9f, dark, 0f, 1f, 1f);
                return bowl.Mesh();
            }
            Rows(bowl, 17, 15.6f, 9.0f, 0.68f, 0.53f, 40, 0.75f, 0.42f);
            Band(bowl, 27f, 18f, 27f, 21f, dark, 0f, 1f, 1f);
            Band(bowl, 27f, 21f, 17f, 24.5f, dark, 0f, 1f, 1f);
            Band(bowl, 17f, 24.5f, 10f, 25.6f, dark, 0f, 1f, 1f);
            // Rings of light, one over another up to the open roof.
            Band(bowl, 26.8f, 18.6f, 26.8f, 19.3f, white, 2f, 1f, 1f);
            Band(bowl, 22.6f, 22.4f, 21.6f, 22.8f, white, 2f, 1f, 1f);
            Band(bowl, 16.8f, 24.2f, 15.6f, 24.45f, white, 2f, 1f, 1f);
            Band(bowl, 12.6f, 24.9f, 11.6f, 25.05f, white, 2f, 1f, 1f);
            Band(bowl, 10f, 25.2f, 10f, 25.9f, white, 2f, 1f, 1f);
            for (var i = 0; i < 20; i++)
                Band20(bowl, (i + 0.5f) / 20f, new Color(0.05f, 0.07f, 0.14f));
            return bowl.Mesh();
        }

        // People stand upright in rows, each a step up and back, with dark terrace between.
        static void Rows(NatureKit.Shaper bowl, int rows, float out_, float y, float back, float up, int first, float near, float far)
        {
            for (var row = 0; row < rows; row++)
            {
                var start = bowl.Points.Count;
                float o = out_ + row * back, h = y + row * up, bright = Mathf.Lerp(near, far, row / (rows - 1f));
                Band(bowl, o, h, o + 0.02f, h + 1.22f, new Color(bright, (first + row) / 255f, 0f), 1f, 1.42f, 1f);
                for (var v = start; v < bowl.Points.Count; v++)
                    bowl.Uv0[v] += new Vector2(row * 0.37f, 0f);
                Band(bowl, o, h - 0.05f, o + back, h - 0.05f, new Color(0.010f, 0.013f, 0.030f), 0f, 1f, 1f);
                Band(bowl, o + back, h - 0.05f, o + back, h + up, new Color(0.014f, 0.018f, 0.042f), 0f, 1f, 1f);
            }
        }

        // Ribs of the roof with a lamp at each foot.
        static void Band20(NatureKit.Shaper bowl, float turn, Color white)
        {
            const float half = 0.0022f;
            var first = bowl.Points.Count;
            foreach (var (out_, y) in new[] { (26.9f, 18f), (26.6f, 21f), (17f, 24.2f), (10f, 25.3f) })
                for (var side = -1; side <= 1; side += 2)
                    bowl.Add(Ring(turn + side * half, out_, y), Vector3.down, white, default, new Vector2(0f, 0f));
            for (var i = 0; i < 3; i++)
            {
                var v = first + i * 2;
                bowl.Triangle(v, v + 1, v + 2);
                bowl.Triangle(v + 2, v + 1, v + 3);
            }
        }

        // Towers all round the roof the pitch is on, near ones low and far ones tall, with signs on the sides that face you.
        static Mesh City()
        {
            var city = new NatureKit.Shaper();
            var random = new System.Random(26);
            float Any(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            Color[] lights = { new(0.05f, 0.75f, 1f), new(1f, 0.08f, 0.60f), new(1f, 0.55f, 0.10f), new(0.45f, 0.20f, 1f), new(0.15f, 1f, 0.65f) };
            void Wall(Vector3 a, Vector3 b, float low, float high, Color color, float kind, Vector2 uv0, Vector2 uv1)
            {
                var first = city.Points.Count;
                var normal = Vector3.Cross(Vector3.up, b - a).normalized;
                city.Add(a + Vector3.up * low, normal, color, uv0, new Vector2(kind, 0f));
                city.Add(b + Vector3.up * low, normal, color, new Vector2(uv1.x, uv0.y), new Vector2(kind, 0f));
                city.Add(a + Vector3.up * high, normal, color, new Vector2(uv0.x, uv1.y), new Vector2(kind, 0f));
                city.Add(b + Vector3.up * high, normal, color, uv1, new Vector2(kind, 0f));
                city.Triangle(first, first + 2, first + 1);
                city.Triangle(first + 1, first + 2, first + 3);
            }
            foreach (var (count, far, short_, tall) in new[] { (20, 62f, 20f, 46f), (26, 100f, 40f, 88f), (30, 165f, 70f, 150f) })
                for (var i = 0; i < count; i++)
                {
                    var turn = (i + Any(-0.3f, 0.3f)) / count * 360f;
                    var face = Quaternion.Euler(0f, turn, 0f);
                    var middle = face * new Vector3(0f, 0f, far * Any(0.92f, 1.2f));
                    float wide = Any(5.5f, 10f) * Mathf.Sqrt(far / 62f), high = Any(short_, tall);
                    var light = lights[random.Next(lights.Length)];
                    var tint = Color.Lerp(light, light * Any(0.6f, 1f), 0.5f);
                    // Three sides: the one turned to you and its neighbours; no one sees the back.
                    Vector3 Corner(float x, float z) => middle + face * new Vector3(x * wide, 0f, z * wide);
                    foreach (var (from, to) in new[] { (Corner(-1f, -1f), Corner(1f, -1f)), (Corner(1f, -1f), Corner(1f, 1f)), (Corner(-1f, 1f), Corner(-1f, -1f)) })
                        Wall(from, to, -20f, high, tint, 7f, new Vector2(0f, 0f), new Vector2(wide * 2f, high + 20f));
                    // A cap of light along the top.
                    Wall(Corner(-1.01f, -1.02f), Corner(1.01f, -1.02f), high - 0.5f, high, light * 1.3f, 0f, default, default);
                    if (random.NextDouble() > 0.62 && far > 120f)
                        continue;
                    var sign = lights[random.Next(lights.Length)];
                    float half = wide * Any(0.16f, 0.30f), at = Any(-0.6f, 0.6f) * wide, letter = half * 2.3f;
                    var letters = Mathf.Clamp(random.Next(3, 7), 1, Mathf.FloorToInt((high - 12f) / letter));
                    if (letters < 1)
                        continue;
                    var top = high - Any(1f, 4f);
                    Vector3 Out(float x) => middle + face * new Vector3(at + x, 0f, -wide - 0.5f);
                    Wall(Out(-half), Out(half), top - letters * letter, top, sign, 8f, new Vector2(0f, 0f), new Vector2(1f, letters));
                }
            return city.Mesh();
        }

        // 1,100 loose flakes; the shader makes rain or snow of them.
        static Mesh Falling()
        {
            var flakes = new NatureKit.Shaper();
            var random = new System.Random(7);
            for (var i = 0; i < 1100; i++)
            {
                var seed = new Vector3((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
                var first = flakes.Points.Count;
                for (var c = 0; c < 4; c++)
                    flakes.Add(seed, Vector3.up, Color.white, new Vector2(c % 2 * 2 - 1, c / 2 * 2 - 1));
                flakes.Triangle(first, first + 2, first + 1);
                flakes.Triangle(first + 1, first + 2, first + 3);
            }
            var mesh = flakes.Mesh();
            // They are wherever you are: never left out for being out of view.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
            return mesh;
        }

        static Mesh Goals()
        {
            var goals = new NatureKit.Shaper();
            Color post = new(1.1f, 1.2f, 1.35f);
            foreach (var end in new[] { -1f, 1f })
            {
                var z = end * k_HalfLong;
                Bar(goals, new Vector3(-k_GoalWide, 0f, z), new Vector3(-k_GoalWide, k_GoalHigh, z), post);
                Bar(goals, new Vector3(k_GoalWide, 0f, z), new Vector3(k_GoalWide, k_GoalHigh, z), post);
                Bar(goals, new Vector3(-k_GoalWide, k_GoalHigh, z), new Vector3(k_GoalWide, k_GoalHigh, z), post);
                float back = z + end * 1.7f, top = z + end * 0.8f;
                Net(goals, new(-k_GoalWide, 0f, back), new(k_GoalWide, 0f, back), new(-k_GoalWide, k_GoalHigh, top), new(k_GoalWide, k_GoalHigh, top));
                Net(goals, new(-k_GoalWide, k_GoalHigh, top), new(k_GoalWide, k_GoalHigh, top), new(-k_GoalWide, k_GoalHigh, z), new(k_GoalWide, k_GoalHigh, z));
                foreach (var x in new[] { -k_GoalWide, k_GoalWide })
                    Net(goals, new(x, 0f, z), new(x, 0f, back), new(x, k_GoalHigh, z), new(x, k_GoalHigh, top));
            }
            return goals.Mesh();
        }

        static void Bar(NatureKit.Shaper shaper, Vector3 from, Vector3 to, Color color)
        {
            var along = (to - from).normalized;
            var side = Vector3.Cross(along, Vector3.forward).normalized;
            var first = shaper.Points.Count;
            for (var i = 0; i <= 8; i++)
            {
                var out_ = Quaternion.AngleAxis(i * 45f, along) * side;
                shaper.Add(from + out_ * 0.06f, out_, color, default, new Vector2(0f, 0f));
                shaper.Add(to + out_ * 0.06f, out_, color, default, new Vector2(0f, 0f));
            }
            for (var i = 0; i < 8; i++)
            {
                var v = first + i * 2;
                shaper.Triangle(v, v + 1, v + 2);
                shaper.Triangle(v + 2, v + 1, v + 3);
            }
        }

        static void Net(NatureKit.Shaper shaper, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var first = shaper.Points.Count;
            float wide = Vector3.Distance(a, b) / 0.14f, high = Vector3.Distance(a, c) / 0.14f;
            shaper.Add(a, Vector3.up, Color.white, Vector2.zero, new Vector2(5f, 0f));
            shaper.Add(b, Vector3.up, Color.white, new Vector2(wide, 0f), new Vector2(5f, 0f));
            shaper.Add(c, Vector3.up, Color.white, new Vector2(0f, high), new Vector2(5f, 0f));
            shaper.Add(d, Vector3.up, Color.white, new Vector2(wide, high), new Vector2(5f, 0f));
            shaper.Triangle(first, first + 2, first + 1);
            shaper.Triangle(first + 1, first + 2, first + 3);
        }

        static Mesh Sky()
        {
            var sky = new NatureKit.Shaper();
            NatureKit.Ball(sky, 32, 20, d => (d * 400f, Color.white, default));
            for (var i = 0; i < sky.Uv1.Count; i++)
                sky.Uv1[i] = new Vector2(4f, 0f);
            return sky.Mesh();
        }

        // The glow round every ring of light, and shafts of it falling to the grass.
        static Mesh Lamps(bool city)
        {
            var lamps = new FootballView.Ribbons();
            var rings = city ? new[] { (15.2f, 7.05f, 1.5f, 0.40f), (16.5f, 9.6f, 1.2f, 0.30f), (9.4f, 19.35f, 1.9f, 0.34f) } : new[] { (15.2f, 7.05f, 1.5f, 0.34f), (26.6f, 18.95f, 2.6f, 0.34f), (22f, 22.5f, 2.2f, 0.26f), (16f, 24.2f, 1.7f, 0.26f), (12f, 24.8f, 1.4f, 0.22f), (9.9f, 25.5f, 1.6f, 0.28f) };
            foreach (var (out_, y, high, power) in rings)
            {
                const int steps = 96;
                var first = lamps.Count;
                for (var i = 0; i <= steps; i++)
                {
                    var at = Ring(i / (float)steps, out_ - 0.12f, y);
                    foreach (var side in new[] { -1f, 1f })
                        lamps.Point(at + Vector3.up * (side * high), Vector3.zero, new Vector4(side, 0.5f, 0f, 3f), city ? (at.z > 0f ? new Color(1f, 0.10f, 0.65f, power) : new Color(0.05f, 0.70f, 1f, power)) : new Color(0.20f, 0.42f, 1f, power));
                    if (i > 0)
                        lamps.Join(first + i * 2 - 2);
                }
            }
            for (var i = 0; i < (city ? 0 : 10); i++)
            {
                var from = Ring((i + 0.5f) / 10f, 13f, 24f);
                var to = new Vector3(from.x * 0.12f, 0f, from.z * 0.25f);
                lamps.Add(new[] { from, Vector3.Lerp(from, to, 0.5f), to }, t => Mathf.Lerp(0.7f, 5.5f, t), new Color(0.45f, 0.65f, 1f, 0.16f), 2f);
            }
            return lamps.Draw();
        }

    }
}
