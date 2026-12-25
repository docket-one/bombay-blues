using UnityEngine;
using UnityEngine.Rendering;

namespace BombayBlues.Experiences
{
    // Smoke, dust, stones, clods, sparks, broken carbon and fire. Each is born where a tyre or a wall made it, as much of it as
    // the tyre's load and scraping there would raise from that ground, and then goes its own way: carried by the wind,
    // stirred by passing cars, slowed by the air, pulled down. One mesh, one draw, in the circuit's space.
    public sealed class CircuitDust
    {
        public enum Kind { Smoke, Dust, Bit, Spark, Flame }

        public const int Most = 1700;
        const int k_Cars = 32;
        static readonly Vector3 s_Wind = new(0.9f, 0f, 0.5f);
        static readonly Color s_Rubber = new(0.72f, 0.72f, 0.74f), s_Turf = new(0.40f, 0.33f, 0.20f), s_Clod = new(0.36f, 0.38f, 0.20f), s_Carbon = new(0.20f, 0.20f, 0.22f), s_Wall = new(0.62f, 0.60f, 0.57f), s_Hot = new(1f, 0.62f, 0.22f), s_Mud = new(0.38f, 0.30f, 0.22f), s_Oil = new(0.13f, 0.12f, 0.12f), s_Steam = new(0.80f, 0.80f, 0.82f), s_Fire = new(1f, 0.46f, 0.10f), s_Tyre = new(0.12f, 0.12f, 0.13f);

        struct Piece
        {
            public Vector3 At, Going;
            public Color Tint;
            public float Age, Life, Size, Grow, Thick, Seed, Ground;
            public Kind What;
        }

        struct Vertex
        {
            public Vector3 At;
            public Color32 Tint;
            public Vector4 Corner;     // which corner, size, seed
            public Vector4 Stretch;    // how it streaks; w: 0 a cloud, 1 a bit, 2 a spark
        }

        // The colour of this circuit's gravel or sand.
        public Color Gravel = new(0.62f, 0.50f, 0.34f);

        readonly Piece[] m_Pieces = new Piece[Most];
        readonly Vertex[] m_Vertices = new Vertex[Most * 4];
        readonly float[] m_Owed = new float[k_Cars * 11], m_Dirt = new float[k_Cars * 4], m_LastLoad = new float[k_Cars * 4];
        System.Random m_Dice = new(7);
        Mesh m_Mesh;
        int m_Count;

        public int Count => m_Count;
        // Everything ever raised, by kind: for tests.
        public int[] Raised { get; } = new int[5];

        public Mesh Begin()
        {
            m_Mesh = new Mesh { name = "Dust", indexFormat = IndexFormat.UInt32 };
            m_Mesh.MarkDynamic();
            m_Mesh.SetVertexBufferParams(Most * 4, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4));
            var triangles = new int[Most * 6];
            for (var i = 0; i < Most; i++)
                (triangles[i * 6], triangles[i * 6 + 1], triangles[i * 6 + 2], triangles[i * 6 + 3], triangles[i * 6 + 4], triangles[i * 6 + 5]) = (i * 4, i * 4 + 1, i * 4 + 2, i * 4, i * 4 + 2, i * 4 + 3);
            m_Mesh.SetTriangles(triangles, 0, false);
            m_Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 8000f);
            return m_Mesh;
        }

        public void Clear()
        {
            m_Count = 0;
            System.Array.Clear(m_Owed, 0, m_Owed.Length);
            System.Array.Clear(m_Dirt, 0, m_Dirt.Length);
            System.Array.Clear(m_LastLoad, 0, m_LastLoad.Length);
            System.Array.Clear(Raised, 0, Raised.Length);
            m_Dice = new System.Random(7);
        }

        float Roll(float from, float to) => from + (float)m_Dice.NextDouble() * (to - from);

        Vector3 Ball(float wide) => new(Roll(-wide, wide), Roll(-wide, wide), Roll(-wide, wide));

        void Add(Kind what, Vector3 at, Vector3 going, Color tint, float life, float size, float grow, float thick, float ground)
        {
            // Full: the oldest makes way.
            int i;
            if (m_Count < Most)
                i = m_Count++;
            else
            {
                i = 0;
                for (var k = 1; k < 40; k++)
                {
                    var j = m_Dice.Next(Most);
                    if (m_Pieces[j].Age / m_Pieces[j].Life > m_Pieces[i].Age / m_Pieces[i].Life)
                        i = j;
                }
            }
            m_Pieces[i] = new Piece { What = what, At = at, Going = going, Tint = tint, Life = life, Size = size, Grow = grow, Thick = thick, Seed = Roll(0f, 1f), Ground = ground };
            Raised[(int)what]++;
        }

        // How many whole pieces a rate comes to this frame; the rest is owed.
        int Due(int owed, float rate, float seconds)
        {
            m_Owed[owed] = Mathf.Min(m_Owed[owed] + rate * seconds, 12f);
            var n = (int)m_Owed[owed];
            m_Owed[owed] -= n;
            return n;
        }

        // What one car's tyres raise. foot: where each wheel touches.
        public void Raise(int which, CircuitCar car, System.Func<CircuitCar, int, Vector3> foot, float seconds)
        {
            Vector3 going = car.Going, ahead = car.Ahead, right = car.Right;
            for (var w = 0; w < 4; w++)
            {
                ref var wheel = ref car.Wheels[w];
                var id = which * 4 + w;
                var at = foot(car, w);
                float arm = w < 2 ? CircuitCar.FrontAxle : CircuitCar.RearAxle, off = w % 2 == 0 ? -0.78f : 0.78f, steer = w < 2 ? car.Wheeled : 0f;
                var patch = ahead * (car.Forward - car.Turning * off) + right * (car.Sideways + car.Turning * arm);
                var rolls = ahead * Mathf.Cos(steer) + right * Mathf.Sin(steer);
                // How the rubber moves over the ground, and how hard it is pressed there.
                var scrub = patch - rolls * (wheel.Spin * 0.36f);
                float scraping = scrub.magnitude, rolling = patch.magnitude, press = Mathf.Clamp(wheel.Load / 2500f, 0f, 3f);
                // A wheel that comes down hard, or strikes a bump, throws up more than one that leans on the ground.
                var thump = Mathf.Clamp((wheel.Load - m_LastLoad[id]) / 5000f, 0f, 2f);
                m_LastLoad[id] = Mathf.Lerp(m_LastLoad[id], wheel.Load, 0.35f);
                var loose = wheel.On is CircuitGround.Grass or CircuitGround.Gravel;
                m_Dirt[id] = loose ? Mathf.MoveTowards(m_Dirt[id], wheel.On == CircuitGround.Gravel ? 1f : 0.6f, rolling * seconds * 0.12f) : Mathf.MoveTowards(m_Dirt[id], 0f, rolling * seconds / 45f);
                var dry = 1f - car.Wet;
                // Along the way it came this frame, so a fast car leaves a trail and not a row of dots.
                Vector3 Born() => at - patch * (seconds * Roll(0f, 1f));
                switch (wheel.On)
                {
                    case CircuitGround.Gravel:
                    {
                        // Fine dust hangs; stones fly off the back of a turning wheel, or are ploughed up ahead of a stopped one.
                        var stir = press * (rolling * 0.75f + scraping * 1.3f) * (1f + 2f * thump);
                        for (var n = Due(id * 2, Mathf.Min(stir * 1.1f, 42f) * dry, seconds); n > 0; n--)
                            Add(Kind.Dust, Born() + Vector3.up * 0.2f, patch * Roll(0.12f, 0.42f) - rolls * (wheel.Spin * 0.02f) + Ball(1.1f) + Vector3.up * Roll(0.5f, 1.4f + 1.6f * thump), Gravel * Roll(0.85f, 1.1f), Roll(1.6f, 3.2f), Roll(0.35f, 0.6f), Roll(1.1f, 1.9f), Mathf.Clamp(0.20f + stir * 0.007f, 0f, 0.55f), at.y);
                        for (var n = Due(id * 2 + 1, Mathf.Min(stir * 1.2f, 45f), seconds); n > 0; n--)
                            Add(Kind.Bit, Born(), patch * Roll(0.35f, 0.75f) - scrub * Roll(0f, 0.25f) + right * Roll(-2.2f, 2.2f) + Vector3.up * Roll(0.8f, 1.6f + Mathf.Min(rolling, 30f) * 0.13f), Gravel * Roll(0.7f, 1.15f), Roll(1.2f, 1.9f), Roll(0.010f, 0.026f), 0f, 1f, at.y);
                        break;
                    }
                    case CircuitGround.Grass:
                    {
                        // Turf holds its soil until something tears it.
                        var tear = press * (scraping * 1.0f + Mathf.Max(0f, rolling - 12f) * 0.10f) * (1f + 2.5f * thump);
                        for (var n = Due(id * 2, Mathf.Min(tear * 2.2f, 40f) * dry, seconds); n > 0; n--)
                            Add(Kind.Dust, Born() + Vector3.up * 0.15f, patch * Roll(0.15f, 0.4f) + Ball(0.7f) + Vector3.up * Roll(0.3f, 1.0f), s_Turf * Roll(0.8f, 1.15f), Roll(0.7f, 1.5f), Roll(0.14f, 0.32f), Roll(0.7f, 1.3f), Mathf.Clamp(0.08f + tear * 0.005f, 0f, 0.26f), at.y);
                        for (var n = Due(id * 2 + 1, Mathf.Min(tear * 1.1f, 32f), seconds); n > 0; n--)
                            Add(Kind.Bit, Born(), patch * Roll(0.35f, 0.7f) - scrub * Roll(0f, 0.25f) + right * Roll(-1.6f, 1.6f) + Vector3.up * Roll(0.8f, 3.6f), Color.Lerp(s_Clod, s_Mud, Roll(0f, 0.5f + 0.5f * car.Wet)), Roll(1.0f, 1.7f), Roll(0.010f, 0.032f), 0f, 1f, at.y);
                        break;
                    }
                    default:
                    {
                        // Rubber only smokes once it has let go and is dragged hard enough to cook; a wet road keeps it cold.
                        var cook = (press * scraping * Mathf.InverseLerp(1.25f, 2.6f, wheel.Sliding) - 2.4f) * dry * (wheel.On == CircuitGround.Kerb ? 0.5f : 1f);
                        if (cook > 0f)
                            for (var n = Due(id * 2, Mathf.Min(6f + cook * 3.2f, 42f), seconds); n > 0; n--)
                                Add(Kind.Smoke, Born() + Vector3.up * 0.12f, patch * Roll(0.10f, 0.30f) - scrub.normalized * Mathf.Min(scraping, 6f) * 0.25f + Ball(0.5f), s_Rubber * Roll(0.92f, 1.05f), Roll(1.1f, 2.3f), Roll(0.28f, 0.42f), Roll(1.0f, 1.8f), Mathf.Clamp(0.08f + cook * 0.022f, 0f, 0.42f), at.y);
                        // What the tyre picked up out there comes off again on the road.
                        for (var n = Due(id * 2 + 1, m_Dirt[id] * Mathf.Min(rolling, 40f) * 0.55f * dry, seconds); n > 0; n--)
                            Add(Kind.Dust, Born() + Vector3.up * 0.15f, patch * Roll(0.2f, 0.45f) + Ball(0.5f), Gravel * Roll(0.8f, 1f), Roll(0.6f, 1.1f), 0.25f, Roll(0.8f, 1.2f), 0.16f * m_Dirt[id], at.y);
                        // On its rim, or with no wheel at all, metal meets the road.
                        if ((wheel.Burst || wheel.Lost) && rolling > 7f)
                            for (var n = Due(id * 2 + 1, Mathf.Min(rolling * (wheel.Lost ? 2.2f : 0.8f), 60f), seconds); n > 0; n--)
                                Add(Kind.Spark, Born() + Vector3.up * 0.03f, patch * Roll(0.4f, 0.85f) + right * Roll(-1.2f, 1.2f) + Vector3.up * Roll(0.4f, 2.6f), s_Hot, Roll(0.25f, 0.7f), 0.009f, 0f, 1f, at.y);
                        // The floor touching down at speed.
                        if (wheel.On == CircuitGround.Road && wheel.Squash > 0.0695f && rolling > 45f && w >= 2)
                            for (var n = 1 + (int)(dry * 2f); n > 0; n--)
                                Add(Kind.Spark, at + Vector3.up * 0.03f - ahead * 0.3f, patch * Roll(0.55f, 0.85f) + right * Roll(-1.5f, 1.5f) + Vector3.up * Roll(0.3f, 2.4f), s_Hot, Roll(0.25f, 0.6f), 0.008f, 0f, 1f, at.y);
                        break;
                    }
                }
            }
            // A tyre lets go: a bang of dust and strips of rubber.
            if (car.Popped >= 0)
            {
                var at = foot(car, car.Popped) + Vector3.up * 0.3f;
                for (var n = 0; n < 22; n++)
                    Add(Kind.Bit, at + Ball(0.2f), going * Roll(0.4f, 0.95f) + Ball(3.5f) + Vector3.up * Roll(0.5f, 5f), s_Tyre, Roll(1.4f, 2.6f), Roll(0.02f, 0.055f), 0f, 1f, at.y - 0.3f);
                for (var n = 0; n < 9; n++)
                    Add(Kind.Smoke, at + Ball(0.25f), going * Roll(0.2f, 0.5f) + Ball(1.6f), s_Rubber * Roll(0.6f, 0.9f), Roll(1.2f, 2.4f), 0.4f, Roll(1.2f, 2f), 0.45f, at.y - 0.3f);
                car.Popped = -1;
            }
            // A cooked engine: steam first, then oil smoke, then fire.
            var engine = car.At - ahead * 1.15f + Vector3.up * (car.Lift + 0.55f);
            var low1 = car.Wheels[2].Ground;
            Vector3 Out1() => engine + ahead * Roll(-0.7f, 0.5f) + right * Roll(-0.25f, 0.25f) - going * (seconds * Roll(0f, 1f));
            var fumes = Mathf.Max(car.Smoke, car.Fire);
            var owed = k_Cars * 8 + which * 3;
            // The flames burn it at first: it turns to smoke behind and above them.
            var over = Mathf.Clamp01(car.Fire * 3f);
            if (fumes > 0.02f)
                for (var n = Due(owed, (8f + fumes * 52f) * (0.7f + car.Speed / 32f) * (1f - 0.35f * over), seconds); n > 0; n--)
                    Add(Kind.Smoke, Out1() + Vector3.up * (0.15f + 0.75f * over) - ahead * (1.9f * over), going * Roll(0.5f, 0.92f - 0.25f * over) + Ball(0.5f) + Vector3.up * Roll(0.6f, 1.8f), Color.Lerp(s_Steam, s_Oil, Mathf.Max(car.Fire * 4f, Mathf.InverseLerp(0.3f, 0.9f, fumes))) * Roll(0.85f, 1.1f), Roll(1.4f, 3.2f), Roll(0.32f, 0.55f), Roll(1.0f, 2.1f), 0.40f + 0.55f * fumes, low1);
            if (car.Fire > 0.02f)
                for (var n = Due(owed + 1, 14f + car.Fire * 60f, seconds); n > 0; n--)
                    Add(Kind.Flame, Out1(), going * Roll(0.72f, 0.92f) + Ball(0.5f) + Vector3.up * Roll(1.2f, 2.8f), s_Fire * Roll(0.9f, 1.1f), Roll(0.22f, 0.55f), Roll(0.12f, 0.20f) + 0.16f * car.Fire, Roll(0.1f, 0.5f), 0.9f, low1);
            // Brakes that glow smoke when the car slows down enough.
            for (var w = 0; w < 4; w++)
                if (car.Wheels[w].Disc > 1080f && !car.Wheels[w].Lost && car.Speed < 45f)
                    for (var n = Due(owed + 2, 7f, seconds); n > 0; n--)
                        Add(Kind.Smoke, foot(car, w) + Vector3.up * 0.4f, going * 0.3f + Ball(0.3f) + Vector3.up * 0.6f, s_Rubber, Roll(0.8f, 1.5f), 0.12f, 0.6f, 0.2f, low1);
            // A hit: as much as it was hard. A wall gives dust and sparks, a car only carbon.
            var bump = car.Struck;
            if (bump.Into > 0.8f)
            {
                var hard = Mathf.Min(bump.Into, 22f);
                var place = bump.At + Vector3.up * Roll(0.25f, 0.5f);
                var slid = going - bump.Away * Vector3.Dot(going, bump.Away);
                var low = car.Wheels[0].Ground;
                for (var n = (int)(hard * 1.5f); n > 0; n--)
                    Add(Kind.Bit, place + Ball(0.3f), slid * Roll(0.3f, 0.9f) + bump.Away * Roll(0f, hard * 0.45f) + Ball(hard * 0.16f) + Vector3.up * Roll(0.5f, 1f + hard * 0.25f), s_Carbon, Roll(1.4f, 2.4f), Roll(0.012f, 0.026f + hard * 0.0018f), 0f, 1f, low);
                if (bump.Wall)
                    for (var n = (int)(hard * 0.8f); n > 0; n--)
                        Add(Kind.Dust, place + Ball(0.3f), slid * Roll(0.05f, 0.3f) + bump.Away * Roll(0.3f, 1f + hard * 0.12f) + Ball(0.6f), s_Wall * Roll(0.85f, 1.1f), Roll(1.0f, 2.2f), 0.35f, Roll(0.9f, 1.8f), Mathf.Clamp(0.12f + hard * 0.02f, 0f, 0.45f) * (1f - 0.6f * car.Wet), low);
            }
            if (bump.Wall && bump.Along > 9f)
                for (var n = 1 + (int)Mathf.Min(bump.Along * 0.1f, 6f); n > 0; n--)
                    Add(Kind.Spark, bump.At + Vector3.up * Roll(0.15f, 0.5f), going * Roll(0.5f, 0.95f) + bump.Away * Roll(0.2f, 3f) + Vector3.up * Roll(-0.5f, 2.6f), s_Hot, Roll(0.25f, 0.7f), 0.009f, 0f, 1f, car.Wheels[0].Ground);
            car.Struck = default;
        }

        // Everything in the air moves on. A car passing through drags the clouds along and stirs them.
        public void Blow(CircuitCar[] cars, float seconds)
        {
            for (var i = m_Count - 1; i >= 0; i--)
            {
                ref var p = ref m_Pieces[i];
                p.Age += seconds;
                if (p.Age >= p.Life)
                {
                    m_Pieces[i] = m_Pieces[--m_Count];
                    continue;
                }
                if (p.What is Kind.Smoke or Kind.Dust or Kind.Flame)
                {
                    var size = p.Size + p.Grow * Mathf.Sqrt(p.Age);
                    // The bigger the cloud, the more air it has taken on, and the sooner it only drifts.
                    p.Going = Vector3.Lerp(s_Wind + Vector3.up * (p.What == Kind.Flame ? 2.6f : p.What == Kind.Smoke ? 0.55f : 0.10f - 0.22f * p.Age), p.Going, Mathf.Exp(-seconds * (p.What == Kind.Flame ? 1.2f : 3.4f)));
                    foreach (var car in cars)
                    {
                        if (car.Gone)
                            continue;
                        var gap = p.At - car.At;
                        gap.y = 0f;
                        if (car.Speed < 8f || gap.sqrMagnitude > 90f)
                            continue;
                        float back = -Vector3.Dot(gap, car.Ahead), side = Vector3.Dot(gap, car.Right);
                        if (back < -3f || back > 9f || Mathf.Abs(side) > 1.9f)
                            continue;
                        var pull = seconds * 3.5f * (1f - Mathf.Abs(side) / 1.9f) * Mathf.InverseLerp(9f, 1f, back);
                        p.Going += (car.Going * 0.45f - p.Going) * Mathf.Min(pull, 0.5f) + (car.Right * (side > 0f ? 1f : -1f) + Vector3.up * 0.7f) * (car.Speed * 0.10f * pull);
                    }
                    p.At += p.Going * seconds;
                    p.At.y = Mathf.Max(p.At.y, p.Ground + size * 0.32f);
                }
                else
                {
                    p.Going += Vector3.down * (9.81f * seconds);
                    p.Going *= Mathf.Exp(-seconds * (p.What == Kind.Spark ? 1.2f : 0.5f));
                    p.At += p.Going * seconds;
                    if (p.At.y < p.Ground + 0.01f && p.Going.y < 0f)
                    {
                        // Bounces a little, rolls less.
                        p.At.y = p.Ground + 0.01f;
                        p.Going = new Vector3(p.Going.x * 0.45f, p.Going.y < -1f ? -p.Going.y * 0.28f : 0f, p.Going.z * 0.45f);
                    }
                }
            }
        }

        public void Show()
        {
            for (var i = 0; i < m_Count; i++)
            {
                ref var p = ref m_Pieces[i];
                var cloud = p.What is Kind.Smoke or Kind.Dust or Kind.Flame;
                var old = p.Age / p.Life;
                var size = p.Size + p.Grow * Mathf.Sqrt(p.Age);
                // A cloud thins as it spreads; a stone stays a stone.
                var thick = cloud ? p.Thick * Mathf.Clamp01(p.Age * 30f) * Mathf.Pow(1f - old, 1.5f) : Mathf.Clamp01((1f - old) * 5f);
                Color32 tint = new Color(p.Tint.r, p.Tint.g, p.Tint.b, thick);
                var stretch = cloud ? new Vector4(0f, 0f, p.What == Kind.Flame ? 1f + old : 0f, 0f) : new Vector4(p.Going.x, p.Going.y, p.Going.z, p.What == Kind.Spark ? 2f : 1f);
                for (var k = 0; k < 4; k++)
                    m_Vertices[i * 4 + k] = new Vertex { At = p.At, Tint = tint, Corner = new Vector4(k is 0 or 3 ? -1f : 1f, k < 2 ? -1f : 1f, size, p.Seed), Stretch = stretch };
            }
            m_Mesh.SetVertexBufferData(m_Vertices, 0, 0, m_Count * 4, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            m_Mesh.SetSubMesh(0, new SubMeshDescriptor(0, m_Count * 6) { vertexCount = m_Count * 4, bounds = m_Mesh.bounds }, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        }
    }
}
