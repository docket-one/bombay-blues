using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // The light that runs round players and the ball. Each strand is a rope of points with weight: its first point
    // is tied to a hand, foot, back or the ball; the rest are dragged by the air, lifted like flame and stirred by a
    // swirling wind, so running, turning and striking shape it. All strands are one mesh and one draw call.
    // Works in the space of the object it is on.
    public sealed class PulseLight
    {
        public const int Points = 14;
        const float k_Step = 1f / 60f;

        public struct Strand
        {
            public Vector3 Anchor, Drift;     // where it is tied, and the way it leaves the body
            public float Length, Width, Power, Lift, Lash;
            public Color Color;
            public float Curl;                // turns about the ball's path: shows the true spin
            public Vector3 Axis;
        }

        public readonly Strand[] Strands;
        public readonly Mesh Mesh;
        readonly Vector3[] m_Now, m_Before, m_Position, m_Along;
        readonly Vector4[] m_Uv;
        readonly Color[] m_Color;
        float m_Time;

        public PulseLight(int strands)
        {
            Strands = new Strand[strands];
            m_Now = new Vector3[strands * Points];
            m_Before = new Vector3[strands * Points];
            m_Position = new Vector3[strands * Points * 2];
            m_Along = new Vector3[m_Position.Length];
            m_Uv = new Vector4[m_Position.Length];
            m_Color = new Color[m_Position.Length];
            var triangles = new int[strands * (Points - 1) * 6];
            for (int s = 0, t = 0; s < strands; s++)
                for (var p = 0; p < Points - 1; p++)
                {
                    var a = (s * Points + p) * 2;
                    foreach (var corner in new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 })
                        triangles[t++] = corner;
                }
            Mesh = new Mesh { name = "Pulse light" };
            Mesh.MarkDynamic();
            Mesh.SetVertices(m_Position);
            Mesh.SetTriangles(triangles, 0);
            Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 300f);
        }

        // Ties a strand to a new place without it whipping across the pitch.
        public void Place(int strand, Vector3 at)
        {
            for (var p = 0; p < Points; p++)
                m_Now[strand * Points + p] = m_Before[strand * Points + p] = at;
        }

        public void Advance(float seconds)
        {
            for (var left = seconds; left > 1e-4f; left -= k_Step)
                One(Mathf.Min(left, k_Step));
        }

        void One(float dt)
        {
            m_Time += dt;
            for (var s = 0; s < Strands.Length; s++)
            {
                ref var strand = ref Strands[s];
                if (strand.Power <= 0f)
                    continue;
                var first = s * Points;
                var gap = strand.Length / (Points - 1);
                m_Now[first] = strand.Anchor;
                for (var p = 1; p < Points; p++)
                {
                    var i = first + p;
                    var speed = (m_Now[i] - m_Before[i]) / dt;
                    var part = p / (Points - 1f);
                    var wind = Swirl(m_Now[i] * 1.7f + new Vector3(s * 3.1f, -m_Time * 1.9f, s * 1.7f)) * (strand.Lash * (0.4f + part));
                    // Air holds light things back, so they trail; flame rises; and it leaves the body before it bends.
                    var pull = (wind - speed) * 5.5f + Vector3.up * strand.Lift + strand.Drift * ((1f - part) * 22f);
                    m_Before[i] = m_Now[i];
                    m_Now[i] += speed * dt + pull * (dt * dt);
                }
                for (var pass = 0; pass < 3; pass++)
                    for (var p = 1; p < Points; p++)
                    {
                        var i = first + p;
                        var between = m_Now[i] - m_Now[i - 1];
                        var length = between.magnitude;
                        if (length < 1e-5f)
                            continue;
                        // It can bunch up to a third, and stretches a little when the player is fast.
                        var wanted = Mathf.Clamp(length, gap * 0.35f, gap * 1.15f);
                        var fix = between * ((wanted - length) / length);
                        if (p > 1)
                        {
                            m_Now[i - 1] -= fix * 0.35f;
                            m_Now[i] += fix * 0.65f;
                        }
                        else
                            m_Now[i] += fix;
                    }
            }
        }

        public void Draw()
        {
            for (var s = 0; s < Strands.Length; s++)
            {
                ref var strand = ref Strands[s];
                var first = s * Points;
                for (var p = 0; p < Points; p++)
                {
                    var part = p / (Points - 1f);
                    var at = Turned(strand, first, p);
                    var along = Turned(strand, first, Mathf.Min(p + 1, Points - 1)) - Turned(strand, first, Mathf.Max(p - 1, 0));
                    var color = strand.Color;
                    color.a = Mathf.Max(0f, strand.Power);
                    for (var side = 0; side < 2; side++)
                    {
                        var v = (first + p) * 2 + side;
                        m_Position[v] = at;
                        m_Along[v] = along.sqrMagnitude > 1e-10f ? along.normalized : Vector3.up;
                        m_Uv[v] = new Vector4(side * 2f - 1f, part, strand.Power > 0f ? strand.Width : 0f, s * 0.37f);
                        m_Color[v] = color;
                    }
                }
            }
            Mesh.SetVertices(m_Position);
            Mesh.SetNormals(m_Along);
            Mesh.SetUVs(0, m_Uv);
            Mesh.SetColors(m_Color);
        }

        Vector3 Turned(in Strand strand, int first, int p)
        {
            var at = m_Now[first + p];
            if (strand.Curl == 0f)
                return at;
            var part = p / (Points - 1f);
            var turn = Quaternion.AngleAxis(strand.Curl * part, strand.Axis);
            var away = Vector3.Cross(strand.Axis, Mathf.Abs(strand.Axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            return at + turn * away * (0.16f + 0.5f * part);
        }

        // Wind that swirls and never piles up or thins out.
        static Vector3 Swirl(Vector3 p) => new(
            Mathf.Sin(p.y * 1.9f + p.z) - Mathf.Cos(p.z * 2.3f + p.x * 0.7f),
            Mathf.Sin(p.z * 1.7f + p.x) - Mathf.Cos(p.x * 2.1f + p.y * 0.6f),
            Mathf.Sin(p.x * 1.8f + p.y) - Mathf.Cos(p.y * 2.2f + p.z * 0.8f));
    }
}
