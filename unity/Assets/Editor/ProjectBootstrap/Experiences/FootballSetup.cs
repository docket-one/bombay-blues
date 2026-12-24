using System;
using System.Collections.Generic;
using BombayBlues.Experiences;
using CardboardXR.Demos;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // GFC, Galactic Football Center: the first look. The stadium, two teams, the ball and the Pulse, posed at the
    // Pro camera's three measured positions and at the moments of a special move. Nothing is played yet.
    sealed class FootballSetup : DemoSetup, IPosedShots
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
        static readonly Color k_Home = new(1f, 0.42f, 0.10f), k_Away = new(0.10f, 0.66f, 0.60f);
        static readonly Color k_HomePulse = new(0.12f, 0.62f, 1f), k_AwayPulse = new(1f, 0.16f, 0.52f);

        sealed class Player
        {
            public Transform Root;
            public FootballMoves.Body Body;
            public SkinnedMeshRenderer[] Details;
            public MeshFilter Seen;
            public Material[] Materials;
            public bool Home;
        }

        Transform m_Root, m_Ball, m_Glow;
        readonly List<Player> m_Players = new();
        FootballMoves m_Moves;
        Material m_Grass, m_Light;
        Mesh m_Shadows;
        PulseLight m_Strands;
        MeshFilter m_GlowMesh;

        public override void BuildScene(string folder)
        {
            m_Players.Clear();
            m_Root = new GameObject("GFC").transform;
            m_Moves = new FootballMoves(AssetDatabase.LoadAssetAtPath<TextAsset>(k_Art + "football-moves.bytes").bytes);

            m_Grass = NatureKit.Material("Grass", "BombayBlues/Football Pitch", folder);
            m_Grass.SetVector("_Half", new Vector4(k_HalfWide, k_HalfLong));
            m_Grass.SetColor("_PulseColor", k_HomePulse);
            NatureKit.Place("Grass", m_Root, Flat(k_HalfWide + 5f, k_HalfLong + 6f), m_Grass, folder);
            var bowl = NatureKit.Material("Bowl", "BombayBlues/Football Bowl", folder);
            bowl.SetColor("_Home", k_Home);
            bowl.SetColor("_Away", k_Away);
            NatureKit.Place("Bowl", m_Root, Bowl(), bowl, folder);
            NatureKit.Place("Goals", m_Root, Goals(), bowl, folder);
            NatureKit.Place("Sky", m_Root, Sky(), bowl, folder);

            var shadow = NatureKit.Material("Shadow", "BombayBlues/Football Shadow", folder);
            m_Shadows = Shadows(15);
            NatureKit.Place("Shadows", m_Root, m_Shadows, shadow, folder);
            m_Light = NatureKit.Material("Pulse", "BombayBlues/Football Light", folder);
            m_Strands = new PulseLight(80);
            NatureKit.Place("Pulse", m_Root, m_Strands.Mesh, m_Light, folder);
            m_GlowMesh = NatureKit.Place("Glow", m_Root, Glow(), m_Light, folder).GetComponent<MeshFilter>();
            m_Glow = m_GlowMesh.transform;

            var ball = new NatureKit.Shaper();
            NatureKit.Ball(ball, 28, 18, d => (d * BallFlight.Radius, Color.white, new Vector2(Mathf.Atan2(d.x, d.z) / (2f * Mathf.PI) + 0.5f, d.y * 0.5f + 0.5f)));
            m_Ball = NatureKit.Place("Ball", m_Root, ball.Mesh(), Cloth("Ball", "ball", folder), folder).transform;

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(k_Art + "Footballer.fbx");
            for (var team = 0; team < 2; team++)
                for (var number = 0; number < 7; number++)
                    m_Players.Add(Dress(model, team == 0, number, folder));
        }

        static Material Cloth(string name, string picture, string folder)
        {
            var material = NatureKit.Material(name, "BombayBlues/Football Player", folder);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{k_Art}{picture}.png"));
            return material;
        }

        Player Dress(GameObject model, bool home, int number, string folder)
        {
            var name = (home ? "Home " : "Away ") + (number + 1);
            var root = new GameObject(name).transform;
            root.SetParent(m_Root, false);
            var figure = UnityEngine.Object.Instantiate(model, root).transform;
            // The model looks along its own -z.
            figure.localRotation = Quaternion.Euler(0f, 180f, 0f) * figure.localRotation;
            var player = new Player { Root = root, Home = home, Body = new FootballMoves.Body(root), Details = new SkinnedMeshRenderer[3] };
            foreach (var skin in figure.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                player.Details[skin.name[^1] - '0'] = skin;
            var pulse = home ? k_HomePulse : k_AwayPulse;
            var pale = (number + (home ? 0 : 1)) % 3 == 1;
            var body = Cloth(name + " skin", pale ? "skin-b" : "skin-a", folder);
            body.SetFloat("_Skin", 1f);
            var kit = Cloth(name + " kit", (home ? "kit-" : "rival-") + number, folder);
            var eyes = Cloth(name + " eyes", "eyes", folder);
            var hair = Cloth(name + " hair", "hair", folder);
            var tones = new[] { new Color(0.16f, 0.11f, 0.10f), new Color(0.50f, 0.26f, 0.10f), new Color(0.55f, 0.36f, 0.16f), new Color(0.10f, 0.10f, 0.16f) };
            hair.SetColor("_Tint", tones[(number * 2 + (home ? 0 : 1)) % tones.Length] * 1.6f);
            player.Materials = new[] { body, kit, eyes, hair, hair };
            foreach (var material in player.Materials)
                material.SetColor("_PulseColor", pulse);
            var seen = new GameObject("Seen");
            seen.transform.SetParent(root, false);
            player.Seen = seen.AddComponent<MeshFilter>();
            seen.AddComponent<MeshRenderer>();
            foreach (var detail in player.Details)
                detail.gameObject.SetActive(false);
            return player;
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

        static Mesh Bowl()
        {
            var bowl = new NatureKit.Shaper();
            Color steel = new(0.07f, 0.09f, 0.17f), dark = new(0.03f, 0.04f, 0.085f), white = new(1.25f, 1.35f, 1.5f), cyan = new(0.25f, 0.95f, 1.25f);
            Band(bowl, 4.4f, 0f, 4.4f, 0.95f, Color.white, 3f, 0.5f, 1f);
            Band(bowl, 4.4f, 0.95f, 4.9f, 1.05f, steel, 0f, 1f, 1f);
            // Two tiers of people with a ring of light between them, and the roof's bands above.
            Band(bowl, 4.9f, 1.05f, 15f, 6.6f, Color.white * 0.95f, 1f, 1.75f, 13f);
            Band(bowl, 15f, 6.6f, 15f, 7.0f, steel, 0f, 1f, 1f);
            Band(bowl, 15f, 7.0f, 15f, 7.35f, cyan, 2f, 1f, 1f);
            Band(bowl, 15f, 7.35f, 15f, 9.2f, dark, 0f, 1f, 1f);
            Band(bowl, 14.4f, 9.2f, 27f, 18f, Color.white * 0.75f, 1f, 1.75f, 17f);
            Band(bowl, 27f, 18f, 27f, 21f, dark, 0f, 1f, 1f);
            Band(bowl, 27f, 21f, 17f, 24.5f, steel, 0f, 1f, 1f);
            Band(bowl, 17f, 24.5f, 10f, 25.6f, dark, 0f, 1f, 1f);
            Band(bowl, 16.8f, 24.2f, 15.6f, 24.45f, white, 2f, 1f, 1f);
            Band(bowl, 12.6f, 24.9f, 11.6f, 25.05f, white, 2f, 1f, 1f);
            Band(bowl, 10f, 25.2f, 10f, 25.9f, cyan, 2f, 1f, 1f);
            for (var i = 0; i < 20; i++)
            {
                var turn = (i + 0.5f) / 20f;
                Band20(bowl, turn, white);
            }
            return bowl.Mesh();
        }

        // Ribs of the roof with a lamp at each foot.
        static void Band20(NatureKit.Shaper bowl, float turn, Color white)
        {
            const float half = 0.0022f;
            var first = bowl.Points.Count;
            foreach (var (out_, y) in new[] { (26.9f, 18f), (26.6f, 21f), (17f, 24.2f), (10f, 25.3f) })
                for (var side = -1; side <= 1; side += 2)
                    bowl.Add(Ring(turn + side * half, out_, y), Vector3.down, white * 0.55f, default, new Vector2(2f, 0f));
            for (var i = 0; i < 3; i++)
            {
                var v = first + i * 2;
                bowl.Triangle(v, v + 1, v + 2);
                bowl.Triangle(v + 2, v + 1, v + 3);
            }
        }

        static Mesh Goals()
        {
            var goals = new NatureKit.Shaper();
            Color post = new(1.2f, 1.3f, 1.45f);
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

        static Mesh Shadows(int count)
        {
            var shadows = new NatureKit.Shaper();
            for (var i = 0; i < count; i++)
            {
                for (var c = 0; c < 4; c++)
                    shadows.Add(new Vector3(0f, -1f, 0f), Vector3.up, Color.white, new Vector2(c % 2, c / 2));
                shadows.Triangle(i * 4, i * 4 + 2, i * 4 + 1);
                shadows.Triangle(i * 4 + 1, i * 4 + 2, i * 4 + 3);
            }
            return shadows.Mesh();
        }

        static Mesh Glow()
        {
            var mesh = new Mesh();
            mesh.SetVertices(new Vector3[4]);
            mesh.SetNormals(new Vector3[4]);
            mesh.SetColors(new Color[4]);
            mesh.SetUVs(0, new Vector4[4]);
            mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
            return mesh;
        }

        // ---- The moments ----

        struct Spot
        {
            public Vector2 At;
            public float Yaw, Time, Speed, Pulse;
            public string Move;
            public Spot(float x, float z, float yaw, string move, float time, float speed = 0f, float pulse = 0f) =>
                (At, Yaw, Move, Time, Speed, Pulse) = (new Vector2(x, z), yaw, move, time, speed, pulse);
        }

        const string k_Stand = "movement/idle/000_idlelevel1", k_Run = "movement/sprint/000_idlelevel1", k_Jog = "movement/walk/000_accel", k_Shoot = "shot/sprint/010_close";

        void Show(Vector3 eye, Spot[] spots, Vector3 ball, Vector3 ballSpeed, float charge, Color ballColor, Vector4 ring = default, float pillar = 0f)
        {
            // The picture is taken from the middle of the world, so the world moves.
            m_Root.position = -eye;
            Shader.SetGlobalFloat("_PulseTime", 3.7f);
            Shader.SetGlobalFloat("_Cheer", charge > 0f ? 1f : 0.35f);
            Shader.SetGlobalVectorArray("_PulseRings", new[] { ring, Vector4.zero, Vector4.zero });
            m_Grass.SetColor("_PulseColor", ballColor);
            var strand = 0;
            for (var s = 0; s < m_Strands.Strands.Length; s++)
                m_Strands.Strands[s] = default;
            var shadows = new Vector3[m_Shadows.vertexCount];
            var shades = new Color[shadows.Length];
            for (var i = 0; i < m_Players.Count; i++)
            {
                var player = m_Players[i];
                var spot = spots[i];
                var move = m_Moves[spot.Move];
                var turn = Quaternion.Euler(0f, spot.Yaw, 0f);
                var home = new Vector3(spot.At.x, 0f, spot.At.y);
                player.Root.localRotation = turn;
                player.Root.localPosition = home;
                if (spot.Pulse > 0f)
                    strand = Flow(player, spot, move, turn, home, strand);
                player.Body.Pose(move, spot.Time);
                var far = Vector3.Distance(home, eye);
                var skin = player.Details[far < 7f ? 0 : far < 16f ? 1 : 2];
                var baked = new Mesh();
                skin.BakeMesh(baked, true);
                player.Seen.sharedMesh = baked;
                player.Seen.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                player.Seen.transform.localScale = Vector3.one;
                var scale = skin.transform.lossyScale;
                player.Seen.transform.localScale = scale;
                player.Seen.GetComponent<MeshRenderer>().sharedMaterials = Array.ConvertAll(skin.sharedMaterials, m => player.Materials[m.name switch
                { "Skin" => 0, "Kit" => 1, "MI_Eyes" => 2, "MI_Hair_1" => 3, _ => 4 }]);
                foreach (var material in player.Materials)
                    material.SetFloat("_Pulse", spot.Pulse);
                Shade(shadows, shades, i, home, 0.62f, 0.62f);
            }
            m_Ball.localPosition = ball;
            m_Ball.localRotation = Quaternion.Euler(35f, 60f, 20f);
            Shade(shadows, shades, 14, new Vector3(ball.x, 0f, ball.z), 0.2f, Mathf.Clamp01(0.7f - ball.y * 0.4f));
            m_Shadows.SetVertices(shadows);
            m_Shadows.SetColors(shades);
            m_Shadows.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
            if (charge > 0f)
                Comet(ball, ballSpeed, charge, ballColor, strand);
            if (pillar > 0f)
                Pillar(m_Players[0].Root.localPosition, ballColor, pillar);
            m_Strands.Draw();
            var c = ballColor;
            c.a = charge;
            m_GlowMesh.sharedMesh.SetVertices(new[] { ball, ball, ball, ball });
            m_GlowMesh.sharedMesh.SetColors(new[] { c, c, c, c });
            m_GlowMesh.sharedMesh.SetUVs(0, new[] { new Vector4(-1, 0, -0.95f, 0), new Vector4(1, 0, -0.95f, 0), new Vector4(-1, 1, -0.95f, 0), new Vector4(1, 1, -0.95f, 0) });
        }

        static void Shade(Vector3[] at, Color[] shade, int i, Vector3 where, float size, float dark)
        {
            for (var c = 0; c < 4; c++)
            {
                at[i * 4 + c] = where + new Vector3((c % 2 * 2 - 1) * size, 0.012f, (c / 2 * 2 - 1) * size);
                shade[i * 4 + c] = new Color(1f, 1f, 1f, dark);
            }
        }

        // The second and a half before the picture, so the light has been shaped by the run that led here.
        int Flow(Player player, Spot spot, FootballMoves.Move move, Quaternion turn, Vector3 home, int first)
        {
            const float before = 1.5f, step = 1f / 60f;
            const int each = 18;
            var color = player.Home ? k_HomePulse : k_AwayPulse;
            var forward = turn * Vector3.forward;
            for (var t = -before; t <= 1e-4f; t += step)
            {
                player.Root.localPosition = home + forward * (spot.Speed * t);
                player.Body.Pose(move, Mathf.Max(0f, spot.Time + t) + (spot.Time + t < 0f ? Mathf.Repeat(spot.Time + t, move.Seconds) : 0f));
                for (var s = 0; s < each; s++)
                {
                    var bone = s switch { 0 or 1 => player.Body.LeftHand, 2 or 3 => player.Body.RightHand, 4 => player.Body.LeftFoot, 5 => player.Body.RightFoot, < 10 => player.Body.Head, _ => player.Body.Back };
                    var out_ = turn * (Quaternion.Euler(0f, s * 137f, 0f) * new Vector3(0f, 0.25f, 1f)).normalized;
                    var at = m_Root.InverseTransformPoint(bone.position) + out_ * (s < 6 ? 0.03f : 0.16f);
                    ref var strand = ref m_Strands.Strands[first + s];
                    strand = new PulseLight.Strand
                    {
                        Anchor = at, Drift = out_, Color = color, Power = spot.Pulse * (s % 2 == 0 ? 1f : 0.7f),
                        Length = (s < 6 ? 0.55f : 0.95f) + s * 137 % 5 * 0.09f, Width = s < 6 ? 0.10f : 0.21f, Lift = 34f, Lash = 2.6f,
                    };
                    if (t <= -before)
                        m_Strands.Place(first + s, at);
                }
                m_Strands.Advance(step);
            }
            return first + each;
        }

        void Comet(Vector3 ball, Vector3 speed, float charge, Color color, int first)
        {
            const int each = 9;
            const float before = 0.7f, step = 1f / 60f;
            var ahead = speed.normalized;
            for (var t = -before; t <= 1e-4f; t += step)
            {
                for (var s = 0; s < each; s++)
                {
                    var side = Quaternion.AngleAxis(s * 360f / each + t * 900f, ahead) * Vector3.Cross(ahead, Vector3.up).normalized;
                    var at = ball + speed * t + side * 0.1f;
                    m_Strands.Strands[first + s] = new PulseLight.Strand
                    {
                        Anchor = at, Drift = side * 1.2f - ahead * 2f, Color = color, Power = charge, Length = 3.2f + s % 3 * 1.6f,
                        Width = s % 3 == 0 ? 0.26f : 0.13f, Lift = 2f, Lash = 3f,
                    };
                    if (t <= -before)
                        m_Strands.Place(first + s, at);
                }
                m_Strands.Advance(step);
            }
        }

        void Pillar(Vector3 at, Color color, float power)
        {
            const int each = 14;
            var first = m_Strands.Strands.Length - each;
            for (var s = 0; s < each; s++)
            {
                var side = Quaternion.Euler(0f, s * 360f / each, 0f) * Vector3.forward;
                m_Strands.Strands[first + s] = new PulseLight.Strand
                {
                    Anchor = at + side * (0.45f + s % 3 * 0.2f), Drift = side + Vector3.up, Color = color, Power = power * (s % 3 == 0 ? 1f : 0.6f),
                    Length = 9f + s % 4 * 3f, Width = s % 3 == 0 ? 0.26f : 0.12f, Lift = 160f, Lash = 9f,
                };
                m_Strands.Place(first + s, at + side * 0.5f);
            }
            m_Strands.Advance(1.4f);
        }

        // Where everyone is in ordinary play, told from the player's own place.
        static Spot[] Play(Spot you, float push = 0f) => new[]
        {
            you,
            new Spot(-11f, push + 2f, 8f, k_Run, 0.12f, 6f), new Spot(10f, push + 5f, -6f, k_Run, 0.30f, 6f), new Spot(4.5f, push + 13f, 10f, k_Jog, 0.1f, 3f),
            new Spot(-5f, push - 6f, 0f, k_Jog, 0.2f, 3f), new Spot(7f, push - 8f, 0f, k_Stand, 0.1f), new Spot(0f, -28.5f, 0f, k_Stand, 0.2f),
            new Spot(-1.6f, push + 9f, 186f, k_Jog, 0.05f, 3f), new Spot(-8.6f, push + 8f, 170f, k_Run, 0.2f, 6f), new Spot(7.6f, push + 10f, 200f, k_Jog, 0.15f, 3f),
            new Spot(3f, push + 17f, 180f, k_Stand, 0.3f), new Spot(-4.4f, push + 17.5f, 172f, k_Stand, 0.05f), new Spot(12f, push + 14f, 200f, k_Run, 0.08f, 6f),
            new Spot(0.2f, 28.8f, 180f, k_Stand, 0.12f),
        };

        public (string name, float yaw, float pitch, Action pose)[] Poses()
        {
            var tide = k_HomePulse;
            var none = Vector3.zero;
            return new (string, float, float, Action)[]
            {
                ("8-own-half", 0f, 8f, () => Show(new Vector3(0f, 5.6f, -29f), Play(new Spot(0f, -9f, 0f, k_Run, 0.1f, 6f), -9f), new Vector3(0.25f, 0.11f, -8.1f), none, 0f, tide)),
                ("9-midfield", 0f, 7f, () => Show(new Vector3(0f, 2.6f, -13f), Play(new Spot(0f, 1f, 0f, k_Run, 0.1f, 6f), 1f), new Vector3(0.25f, 0.11f, 1.9f), none, 0f, tide)),
                ("10-sprint", 0f, 8f, () => Show(new Vector3(0.5f, 2.4f, 4f), Play(new Spot(0f, 8f, 0f, k_Run, 0.1f, 8f, 0.55f), 5f), new Vector3(0.3f, 0.11f, 9.2f), none, 0f, tide)),
                ("11-charge", 12f, 2f, () => Show(new Vector3(-1.2f, 1.25f, 6.0f), Play(new Spot(0f, 9.6f, 12f, k_Stand, 0.1f, 0f, 1f), 6f), new Vector3(0.4f, 0.11f, 10.4f), none, 0f, tide, new Vector4(0f, 9.6f, 3.4f, 0.8f), 0.9f)),
                ("12-strike", 24f, 3f, () => Show(new Vector3(-2.8f, 1.35f, 8.6f), Play(new Spot(0f, 12f, 0f, k_Shoot, 0.17f, 4f, 1f), 6f), new Vector3(-0.7f, 1.5f, 16.2f), new Vector3(-3f, 5f, 26f), 1f, tide, new Vector4(0f, 12f, 2.2f, 1f))),
                ("14-roof", 0f, -42f, () => Show(new Vector3(0f, 1.7f, -8f), Play(new Spot(0f, 1f, 0f, k_Run, 0.1f, 6f), 1f), new Vector3(0.25f, 0.11f, 1.9f), none, 0f, tide)),
                ("13-keeper", -56f, 2f, () =>
                {
                    var spots = Play(new Spot(0.5f, 14f, 0f, k_Jog, 0.1f, 2f, 0.4f), 8f);
                    spots[13] = new Spot(0.4f, 28.4f, 180f, "deflect/idle/000_trunk_holdball", 0.10f, 0f, 1f);
                    Show(new Vector3(4.9f, 1.4f, 24.6f), spots, new Vector3(0.35f, 1.42f, 27.3f), new Vector3(1f, 1f, 27f), 1f, tide, new Vector4(0.4f, 28f, 2.6f, 0.8f));
                }),
            };
        }
    }
}
