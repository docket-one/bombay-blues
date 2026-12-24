using System;
using System.Collections.Generic;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // Everything you see of GFC that moves: players posed by their movement, hair with weight, the light round them,
    // the ball and its comet, shadows, and the light all of it throws on the grass and the stands. A match, a trailer
    // or a picture sets the public fields; this draws them.
    public sealed class FootballView : MonoBehaviour
    {
        public static readonly Color HomePulse = new(0.06f, 0.42f, 1f);

        // One player's parts, put together by the scene builder.
        [Serializable]
        public sealed class Figure
        {
            public Transform Root;
            public bool Home;
            public int Style;
            public SkinnedMeshRenderer[] Details;
            public SkinnedMeshRenderer Simple;
            public MeshRenderer Hair;
            public Material[] Suit, Flames;
            public Material Shadow, Mirror;

            [NonSerialized] public FootballMoves.Body Body;
            [NonSerialized] public FootballMotion Motion;
            [NonSerialized] public float Pulse;
            [NonSerialized] public int First = -1;           // its strands of light
            internal FootballHair Locks;
            internal Quaternion Rest;
            internal Material HairMaterial;
            internal Material[] Plain, Lit;
            internal bool WasLit, Hidden;
            // For films, where many moments are drawn in one go and the bodies are worked out by hand.
            internal Mesh Baked, SimpleBaked;
            internal MeshFilter Seen, Ground;
            internal MeshFilter[] Auras;
            public Transform Head => Body.Head;
        }

        public Figure[] Figures;
        [SerializeField] Transform m_BallBody;
        [SerializeField] Material m_Grass, m_Glass;
        // The grass under the stars, and the glass in the city: floor, stands and sky of each.
        [SerializeField] GameObject m_GrassPlace, m_GrassStands, m_CityPlace, m_CityStands, m_Falling;
        [SerializeField] MeshFilter m_StrandsAt, m_EnergyAt, m_Glow, m_Spot;
        [SerializeField] Texture m_Silk;

        // ---- What to draw ----
        [NonSerialized] public BallFlight Ball;
        [NonSerialized] public bool Flying;
        [NonSerialized] public float Charge, Pillar, Streak, Cheer, Seconds;   // light on the ball, over a figure, a plain strike's streak
        [NonSerialized] public Color ChargeColor = HomePulse, AwayPulse = new(1f, 0.08f, 0.38f);
        [NonSerialized] public Figure Shining;               // who the pillar stands on
        [NonSerialized] public float Shock, ShockAge = 9f;
        [NonSerialized] public Vector3 ShockAt;
        public readonly List<Vector3> Trail = new();
        public readonly List<(Vector3 at, Vector3 way, float born, float size, Color color)> Sparks = new();

        PulseLight m_Strands;
        Ribbons m_Energy;
        Mesh m_GlowMesh, m_SpotMesh;
        Quaternion m_BallTurn = Quaternion.identity;
        Vector3 m_BallWas;
        bool m_Bake;
        readonly Vector4[] m_Lights = new Vector4[4], m_Colors = new Vector4[4], m_Rings = new Vector4[3];
        readonly Vector3[] m_Four = new Vector3[4];
        readonly Color[] m_FourColors = new Color[4];
        readonly Vector4[] m_FourUv = new Vector4[4];
        readonly List<Vector3> m_Short = new();
        readonly Vector3[] m_Spark = new Vector3[3], m_Column = new Vector3[6];

        public Transform World => transform;

        public void Prepare(bool bake = false)
        {
            m_Bake = bake;
            m_Strands = new PulseLight(80);
            m_Energy = new Ribbons();
            (m_GlowMesh, m_SpotMesh) = (Quad(), Quad());
            m_StrandsAt.sharedMesh = m_Strands.Mesh;
            m_EnergyAt.sharedMesh = m_Energy.Mesh;
            m_Glow.sharedMesh = m_GlowMesh;
            m_Spot.sharedMesh = m_SpotMesh;
            Shader.SetGlobalTexture("_Silk", m_Silk);
            var keep = Application.isPlaying;
            Material Own(Material material) => keep ? new Material(material) : material;
            if (keep)
                (m_Grass, m_Glass) = (Swap(m_Grass), Swap(m_Glass));
            for (var i = 0; i < Figures.Length; i++)
            {
                var figure = Figures[i];
                figure.Motion ??= new FootballMotion(i + 1);
                figure.Body = new FootballMoves.Body(figure.Root);
                figure.Rest = Quaternion.Inverse(Quaternion.Inverse(transform.rotation) * figure.Head.rotation);
                // Long hair is loose and slow; a crest hardly moves.
                var (reach, stiff) = figure.Style switch { 3 => (0.30f, 46f), 4 => (0.28f, 60f), 0 => (0.16f, 120f), 1 => (0.11f, 170f), _ => (0.09f, 220f) };
                figure.Locks = new FootballHair(reach, stiff);
                figure.Suit = Array.ConvertAll(figure.Suit, Own);
                figure.Flames = Array.ConvertAll(figure.Flames, Own);
                figure.Mirror = Own(figure.Mirror);
                figure.Hair.sharedMaterial = figure.HairMaterial = Own(figure.Hair.sharedMaterial);
                foreach (var detail in figure.Details)
                {
                    detail.sharedMaterials = Array.ConvertAll(detail.sharedMaterials, m => figure.Suit[m.name.Contains("eyes") ? 1 : m.name.Contains("brows") ? 2 : 0]);
                    detail.gameObject.SetActive(false);
                }
                figure.Plain = new[] { figure.Shadow };
                figure.Lit = new[] { figure.Shadow, figure.Flames[0], figure.Flames[1], figure.Flames[2] };
                figure.Simple.sharedMaterials = figure.Plain;
                figure.Simple.gameObject.SetActive(!bake);
                if (!bake)
                    continue;
                (figure.Baked, figure.SimpleBaked) = (new Mesh(), new Mesh());
                MeshFilter Child(string called, Mesh mesh, params Material[] materials)
                {
                    var child = new GameObject(called).AddComponent<MeshFilter>();
                    child.transform.SetParent(figure.Root, false);
                    child.sharedMesh = mesh;
                    child.gameObject.AddComponent<MeshRenderer>().sharedMaterials = materials;
                    return child;
                }
                figure.Seen = Child("Seen", figure.Baked);
                figure.Ground = Child("Shadow", figure.SimpleBaked, figure.Shadow);
                figure.Auras = Array.ConvertAll(figure.Flames, flame => Child("Aura", figure.SimpleBaked, flame));
            }
            Stage(false, 0f, 0f);
        }

        // Where the match is, and what falls on it. Weather is for the eyes and ears only: the ball plays the same.
        public void Stage(bool city, float rain, float snow)
        {
            m_GrassPlace.SetActive(!city);
            m_GrassStands.SetActive(!city);
            m_CityPlace.SetActive(city);
            m_CityStands.SetActive(city);
            m_Falling.SetActive(rain + snow > 0f);
            Shader.SetGlobalFloat("_Neon", city ? 1f : 0f);
            Shader.SetGlobalFloat("_Rain", rain);
            Shader.SetGlobalFloat("_Snow", snow);
            foreach (var figure in Figures)
            {
                figure.Plain[0] = figure.Lit[0] = city ? figure.Mirror : figure.Shadow;
                if (m_Bake)
                    figure.Ground.GetComponent<MeshRenderer>().sharedMaterial = figure.Plain[0];
                else
                    figure.Simple.sharedMaterials = figure.WasLit && !figure.Hidden ? figure.Lit : figure.Plain;
            }
        }

        Material Swap(Material shared)
        {
            var own = new Material(shared);
            foreach (var part in GetComponentsInChildren<MeshRenderer>(true))
                if (part.sharedMaterial == shared)
                    part.sharedMaterial = own;
            return own;
        }

        // Rivals from another club: their light, and a wash of it over their suits.
        public void Dress(Color pulse)
        {
            AwayPulse = pulse;
            foreach (var figure in Figures)
            {
                if (figure.Home)
                    continue;
                foreach (var material in figure.Suit)
                    material.SetColor("_PulseColor", pulse);
                foreach (var material in figure.Flames)
                    material.SetColor("_PulseColor", pulse);
                figure.HairMaterial.SetColor("_PulseColor", pulse);
                figure.Mirror.SetColor("_PulseColor", pulse);
            }
        }

        // From behind your own eyes: your arms and legs, but no head, hair, ink lines or flames in the way.
        public void Inside(Figure figure, bool inside)
        {
            if (m_Bake)
                return;
            if (figure.Hidden != inside)
            {
                figure.Hidden = inside;
                figure.Hair.enabled = !inside;
                foreach (var material in figure.Suit)
                {
                    material.SetShaderPassEnabled("SRPDefaultUnlit", !inside);
                    if (inside)
                        material.EnableKeyword("_INSIDE");
                    else
                        material.DisableKeyword("_INSIDE");
                }
                figure.Simple.sharedMaterials = figure.WasLit && !inside ? figure.Lit : figure.Plain;
            }
            if (inside)
                foreach (var material in figure.Suit)
                    material.SetVector("_HeadAt", figure.Head.position);
        }

        public void Clear()
        {
            (Charge, Pillar, Streak, Shock, ShockAge, Flying, m_BallWas) = (0f, 0f, 0f, 0f, 9f, false, Ball.Position);
            m_Bright[0] = m_Bright[1] = null;
            Trail.Clear();
            Sparks.Clear();
            for (var s = 0; s < m_Strands.Strands.Length; s++)
                m_Strands.Strands[s] = default;
            foreach (var figure in Figures)
                (figure.Pulse, figure.First) = (0f, -1);
        }

        // Everyone has been put somewhere else: nothing swings across the pitch after them.
        public void Cut()
        {
            Trail.Clear();
            foreach (var figure in Figures)
            {
                figure.Body.Place();
                figure.Locks.Place();
            }
            m_BallWas = Ball.Position;
        }

        public void Burst(Vector3 at, float strength, Color color, int count = 26)
        {
            (ShockAt, Shock, ShockAge) = (at, strength, 0f);
            var random = new System.Random(5);
            for (var i = 0; i < count; i++)
            {
                var way = Quaternion.Euler(-8f - (float)random.NextDouble() * 60f, i * 137.5f, 0f) * Vector3.forward;
                Sparks.Add((at, way * (5f + (float)random.NextDouble() * 12f), Seconds, 0.012f + (float)random.NextDouble() * 0.03f, color));
            }
        }


        // One moment on: bodies, hair, strands and the ball's roll. slow: for all but the one who shines.
        public void Step(float dt, float slow = 1f, Figure quick = null)
        {
            Seconds += dt;
            ShockAge += dt;
            var moved = Ball.Position - m_BallWas;
            m_BallWas = Ball.Position;
            if (moved.sqrMagnitude is > 1e-9f and < 4f)
                m_BallTurn = Quaternion.AngleAxis(moved.magnitude / BallFlight.Radius * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, moved + Vector3.forward * 1e-6f).normalized) * m_BallTurn;
            Trail.Insert(0, Ball.Position);
            if (Trail.Count > 90)
                Trail.RemoveAt(90);
            Sparks.RemoveAll(spark => Seconds - spark.born > 0.7f);
            var back = Quaternion.Inverse(transform.rotation);
            foreach (var figure in Figures)
            {
                var own = figure == quick ? dt : dt * slow;
                figure.Body.Pose(figure.Motion, own);
                figure.Locks.Step(transform.InverseTransformPoint(figure.Head.position), back * figure.Head.rotation * figure.Rest, figure.Pulse, Seconds, own);
                Tie(figure);
            }
            Comet();
            m_Strands.Advance(dt);
        }

        const int k_Each = 20;

        // White-hot threads tied to hands, feet, head and back.
        void Tie(Figure figure)
        {
            if (figure.First < 0)
                return;
            for (var s = 0; s < k_Each; s++)
            {
                var bone = s switch { < 3 => figure.Body.LeftHand, < 6 => figure.Body.RightHand, < 8 => figure.Body.LeftFoot, < 11 => figure.Body.RightFoot, < 14 => figure.Head, _ => figure.Body.Back };
                var out_ = (Quaternion.Euler(0f, s * 137f, 0f) * new Vector3(0f, 0.3f, 1f)).normalized;
                var at = transform.InverseTransformPoint(bone.position) + out_ * (s < 11 ? 0.04f : 0.15f);
                if (m_Strands.Strands[figure.First + s].Power <= 0f)
                    m_Strands.Place(figure.First + s, at);
                m_Strands.Strands[figure.First + s] = new PulseLight.Strand
                {
                    Anchor = at, Drift = out_, Color = figure.Home ? HomePulse : AwayPulse, Power = figure.Pulse * (0.55f + s * 53 % 7 * 0.09f),
                    Length = (s < 11 ? 0.8f : 1.2f) + s * 137 % 5 * 0.16f, Width = 0.05f + s * 31 % 4 * 0.035f, Lift = 30f, Lash = 3.2f,
                };
            }
        }

        // Strands wound round a charged ball the way it spins.
        void Comet()
        {
            const int first = 40, each = 9;
            var speed = Ball.Velocity;
            var ahead = speed.sqrMagnitude > 1f ? speed.normalized : Vector3.up;
            var power = Flying ? Charge : 0f;
            for (var s = 0; s < each; s++)
            {
                var side = Quaternion.AngleAxis(s * 360f / each + Seconds * 1300f, ahead) * Vector3.Cross(ahead, Vector3.right + Vector3.up * 0.3f).normalized;
                var at = Ball.Position + side * 0.13f;
                if (m_Strands.Strands[first + s].Power <= 0f)
                    m_Strands.Place(first + s, at);
                m_Strands.Strands[first + s] = new PulseLight.Strand { Anchor = at, Drift = side * 2f - ahead * 2f, Color = ChargeColor, Power = power, Length = 2.6f + s % 3 * 1.5f, Width = 0.05f + s % 3 * 0.05f, Lift = 2f, Lash = 4f };
            }
        }

        // ---- Drawing one moment ----

        // Which of each side has the strands: whoever shines most, once the last one has gone dark.
        readonly Figure[] m_Bright = new Figure[2];

        Figure Bright(bool home)
        {
            ref var now = ref m_Bright[home ? 0 : 1];
            Figure most = null;
            foreach (var figure in Figures)
                if (figure.Home == home && (most == null || figure.Pulse > most.Pulse))
                    most = figure;
            if (now == null || now != most && most.Pulse > now.Pulse + 0.05f)
            {
                if (now != null)
                    now.First = -1;
                now = most;
            }
            if (now.First < 0)
            {
                now.First = home ? 0 : k_Each;
                for (var s = 0; s < k_Each; s++)
                    m_Strands.Strands[now.First + s].Power = 0f;
            }
            return now;
        }

        void Light(int i, Vector3 at, float reach, Color color, float power)
        {
            var world = transform.TransformPoint(at);
            m_Lights[i] = new Vector4(world.x, world.y, world.z, reach);
            var linear = color.linear;
            m_Colors[i] = new Vector4(linear.r + 0.05f, linear.g + 0.05f, linear.b + 0.05f, power);
        }

        Vector3 Chest(Figure figure) => transform.InverseTransformPoint(figure.Body.Back.position);

        Vector4 Pool(Figure figure)
        {
            var at = Chest(figure);
            return new Vector4(at.x, at.z, 0.6f + 3.6f * figure.Pulse, figure.Pulse);
        }

        // eye: where you are, on the pitch.
        public void Draw(Vector3 eye)
        {
            Shader.SetGlobalFloat("_PulseTime", Seconds + 20f);
            Shader.SetGlobalFloat("_Cheer", Cheer);
            Shader.SetGlobalFloat("_Ground", transform.position.y);
            Figure ours = Bright(true), theirs = Bright(false);
            var flicker = 0.9f + 0.1f * Mathf.Sin(Seconds * 47f);
            Light(0, Chest(ours) + Vector3.up * 0.3f, 8f, HomePulse, ours.Pulse * 1.9f * flicker);
            Light(1, Chest(theirs), 8f, AwayPulse, theirs.Pulse * 1.9f * flicker);
            Light(2, Ball.Position, 6f + Charge * 3f, ChargeColor, Charge * 2.6f + Streak * 0.4f);
            Light(3, ShockAt + Vector3.up, 26f, ChargeColor, Shock * Mathf.Exp(-ShockAge * 5f) * 3.4f);
            Shader.SetGlobalVectorArray("_PulseLights", m_Lights);
            Shader.SetGlobalVectorArray("_PulseColors", m_Colors);
            m_Rings[0] = Pool(ours);
            m_Rings[1] = ShockAge < 1.1f ? new Vector4(ShockAt.x, ShockAt.z, 1f + ShockAge * 17f, Shock * (1f - ShockAge / 1.1f)) : Vector4.zero;
            m_Rings[2] = theirs.Pulse > ours.Pulse ? Pool(theirs) : Vector4.zero;
            Shader.SetGlobalVectorArray("_PulseRings", m_Rings);
            Shader.SetGlobalVector("_BallAt", Ball.Position);
            var ring = Charge > 0.05f ? ChargeColor : theirs.Pulse > ours.Pulse ? AwayPulse : HomePulse;
            m_Grass.SetColor("_PulseColor", ring);
            m_Glass.SetColor("_PulseColor", ring);

            foreach (var figure in Figures)
                Show(figure, Vector3.Distance(figure.Motion.Position, eye));

            m_BallBody.localPosition = Ball.Position;
            m_BallBody.localRotation = m_BallTurn;
            var high = Ball.Position.y;
            // The lamps are fixed in the world the picture is taken in, so shadows fall the same way for everything.
            var spot = new Vector3(Ball.Position.x, 0.013f, Ball.Position.z) + Quaternion.Inverse(transform.rotation) * new Vector3(-high * 0.42f, 0f, high * 0.40f);
            var size = 0.17f + high * 0.05f;
            for (var i = 0; i < 4; i++)
            {
                m_Four[i] = spot + new Vector3(i % 2 == 0 ? -size : size, 0f, i < 2 ? -size : size);
                m_FourUv[i] = new Vector4(i % 2, i / 2, 0f, 0f);
                m_FourColors[i] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.8f - high * 0.22f));
            }
            Four(m_SpotMesh);
            var glow = ChargeColor;
            glow.a = Mathf.Max(Charge, Shock * Mathf.Exp(-ShockAge * 9f));
            var round = -(0.5f + 1.4f * glow.a);
            for (var i = 0; i < 4; i++)
            {
                m_Four[i] = ShockAge < 0.25f && Shock > Charge ? ShockAt : Ball.Position;
                m_FourUv[i] = new Vector4(i % 2 * 2 - 1, i / 2, round, 0f);
                m_FourColors[i] = glow;
            }
            Four(m_GlowMesh);

            m_Energy.Clear();
            if (Flying && Trail.Count > 8 && (Charge > 0.02f || Streak > 0.02f))
            {
                m_Short.Clear();
                var most = Mathf.Min(Trail.Count, Charge > 0.02f ? 54 : 26);
                for (var i = 0; i < most; i++)
                    m_Short.Add(Trail[i]);
                if (Charge > 0.02f)
                    m_Energy.Add(m_Short, t => Mathf.Lerp(0.42f, 0.9f, Mathf.Sqrt(t)) * (0.4f + 0.6f * Charge), With(ChargeColor, Charge), 0f);
                else
                    m_Energy.Add(m_Short, t => 0.10f * (1f - t), new Color(0.85f, 0.93f, 1f, Streak * 0.55f), 4f);
            }
            if (Pillar > 0.02f && (Shining ?? ours) is { } under)
            {
                for (var i = 0; i < m_Column.Length; i++)
                    m_Column[i] = under.Motion.Position + Vector3.up * (i switch { 0 => 0f, 1 => 1.2f, 2 => 3f, 3 => 8f, 4 => 18f, _ => 34f });
                m_Energy.Add(m_Column, t => t < 0.1f ? 1.9f : t < 0.3f ? 1.15f : 0.85f, With(under.Home ? HomePulse : AwayPulse, Pillar), 1f);
            }
            foreach (var (at, way, born, wide, color) in Sparks)
            {
                var age = Seconds - born;
                const float life = 0.7f;
                if (age > life || age < 0f)
                    continue;
                for (var i = 0; i < 3; i++)
                {
                    var t = Mathf.Max(0f, age - i * 0.035f);
                    m_Spark[i] = at + way * ((1f - Mathf.Exp(-3.2f * t)) / 3.2f) + Vector3.down * (3.2f * t * t);
                }
                m_Energy.Add(m_Spark, _ => wide, With(color, 1.4f * (1f - age / life)), 4f);
            }
            m_Energy.Draw();
            m_Strands.Draw();
        }

        void Four(Mesh mesh)
        {
            mesh.SetVertices(m_Four);
            mesh.SetUVs(0, m_FourUv);
            mesh.SetColors(m_FourColors);
        }

        void Show(Figure figure, float far)
        {
            var detail = far < 9f ? 0 : far < 20f ? 1 : 2;
            var lit = figure.Pulse > 0.02f;
            if (m_Bake)
            {
                Bake(figure.Details[detail], figure.Baked, figure.Seen.transform);
                Bake(figure.Simple, figure.SimpleBaked, figure.Ground.transform);
                figure.Seen.GetComponent<MeshRenderer>().sharedMaterials = figure.Details[detail].sharedMaterials;
                foreach (var aura in figure.Auras)
                {
                    aura.gameObject.SetActive(lit);
                    aura.transform.SetPositionAndRotation(figure.Ground.transform.position, figure.Ground.transform.rotation);
                    aura.transform.localScale = figure.Ground.transform.localScale;
                }
            }
            else
            {
                for (var i = 0; i < figure.Details.Length; i++)
                    if (figure.Details[i].gameObject.activeSelf != (i == detail))
                        figure.Details[i].gameObject.SetActive(i == detail);
                if (lit != figure.WasLit)
                    figure.Simple.sharedMaterials = lit && !figure.Hidden ? figure.Lit : figure.Plain;
                figure.WasLit = lit;
            }
            foreach (var material in figure.Suit)
                material.SetFloat("_Pulse", figure.Pulse);
            figure.HairMaterial.SetFloat("_Pulse", figure.Pulse);
            figure.Mirror.SetFloat("_Pulse", figure.Pulse);
            figure.HairMaterial.SetVector("_Middle", transform.TransformVector(figure.Locks.Middle));
            figure.HairMaterial.SetVector("_Tip", transform.TransformVector(figure.Locks.Tip));
            if (!lit)
                return;
            var centre = transform.TransformPoint(figure.Motion.Position);
            var drag = transform.TransformVector(Vector3.ClampMagnitude(figure.Motion.Velocity * -0.11f, 1.0f));
            for (var i = 0; i < figure.Flames.Length; i++)
            {
                figure.Flames[i].SetVector("_Centre", centre);
                figure.Flames[i].SetVector("_Drag", drag * (0.4f + i * 0.4f));
                figure.Flames[i].SetFloat("_Pulse", figure.Pulse);
            }
        }

        static Color With(Color color, float alpha) => new(color.r, color.g, color.b, alpha);

        static void Bake(SkinnedMeshRenderer skin, Mesh into, Transform at)
        {
            skin.BakeMesh(into, true);
            at.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            at.localScale = skin.transform.lossyScale;
        }

        static Mesh Quad()
        {
            var mesh = new Mesh();
            mesh.SetVertices(new Vector3[4]);
            mesh.SetNormals(new Vector3[4]);
            mesh.SetColors(new Color[4]);
            mesh.SetUVs(0, new Vector4[4]);
            mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 300f);
            return mesh;
        }

        // Ribbons of light that turn to each eye (BBFootballEnergy.shader).
        public sealed class Ribbons
        {
            public readonly Mesh Mesh = new() { name = "Energy" };
            readonly List<Vector3> m_At = new(), m_Along = new();
            readonly List<Vector4> m_Uv = new();
            readonly List<Color> m_Color = new();
            readonly List<int> m_Triangles = new();

            public void Clear()
            {
                m_At.Clear(); m_Along.Clear(); m_Uv.Clear(); m_Color.Clear(); m_Triangles.Clear();
            }

            public void Add(IReadOnlyList<Vector3> path, Func<float, float> wide, Color color, float kind)
            {
                var first = m_At.Count;
                for (var i = 0; i < path.Count; i++)
                {
                    var along = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                    var t = i / (path.Count - 1f);
                    for (var side = -1; side <= 1; side += 2)
                        Point(path[i], along, new Vector4(side, t, wide(t), kind), color);
                    if (i > 0)
                        Join(first + i * 2 - 2);
                }
            }

            public void Point(Vector3 at, Vector3 along, Vector4 uv, Color color)
            {
                m_At.Add(at); m_Along.Add(along); m_Uv.Add(uv); m_Color.Add(color);
            }

            public void Join(int v) => m_Triangles.AddRange(new[] { v, v + 1, v + 2, v + 2, v + 1, v + 3 });
            public int Count => m_At.Count;

            public Mesh Draw()
            {
                Mesh.Clear();
                if (m_At.Count == 0)
                {
                    Clear();
                    Add(new[] { Vector3.down * 9f, Vector3.down * 9.1f }, _ => 0f, Color.clear, 4f);
                }
                Mesh.SetVertices(m_At);
                Mesh.SetNormals(m_Along);
                Mesh.SetUVs(0, m_Uv);
                Mesh.SetColors(m_Color);
                Mesh.SetTriangles(m_Triangles, 0);
                Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 300f);
                return Mesh;
            }
        }
    }
}
