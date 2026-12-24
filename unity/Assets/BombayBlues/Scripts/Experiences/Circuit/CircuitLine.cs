using UnityEngine;

namespace BombayBlues.Experiences
{
    // The middle of a circuit, as a closed curve you can ask about by distance: where it is, which way it runs, how
    // hard it bends and where the racing line goes. Flat, in metres; the start line is at 0. Right is positive.
    public sealed class CircuitLine
    {
        public const float HalfRoad = 6.5f;
        const float k_Step = 2f;

        public readonly float Length;
        readonly Vector3[] m_At;
        readonly float[] m_Bend, m_Line;
        readonly float m_Every;

        // Royal Park: our own fast park circuit, in the spirit of Milan's. Long straights, two chicanes, two
        // right-handers in the trees, a left-right-left and one long last corner.
        public static CircuitLine RoyalPark() => new(new Vector2[]
        {
            new(0, 0), new(0, 200), new(0, 420), new(0, 620), new(2, 690), new(16, 733), new(44, 764), new(56, 806), new(58, 880),
            new(74, 990), new(128, 1096), new(226, 1168), new(350, 1196), new(450, 1198), new(500, 1186), new(536, 1156), new(580, 1140), new(660, 1138),
            new(742, 1128), new(798, 1080), new(812, 1006), new(812, 930), new(790, 858), new(726, 806), new(620, 728), new(500, 636), new(400, 540),
            new(326, 446), new(290, 382), new(288, 326), new(312, 276), new(310, 218), new(284, 160), new(270, 60), new(262, -80), new(256, -230),
            new(238, -340), new(182, -420), new(98, -440), new(28, -388), new(3, -290), new(0, -150),
        });

        CircuitLine(Vector2[] points)
        {
            // Through the points, then walked in even steps.
            var rough = new System.Collections.Generic.List<Vector3>();
            for (var i = 0; i < points.Length; i++)
            {
                Vector2 P(int k) => points[(i + k + points.Length) % points.Length];
                Vector2 a = P(-1), b = P(0), c = P(1), d = P(2);
                // Spaced by the root of their distance, so close points don't make the curve loop.
                float t1 = Mathf.Sqrt((b - a).magnitude), t2 = t1 + Mathf.Sqrt((c - b).magnitude), t3 = t2 + Mathf.Sqrt((d - c).magnitude);
                for (var k = 0; k < 64; k++)
                {
                    var t = Mathf.Lerp(t1, t2, k / 64f);
                    Vector2 a1 = a * ((t1 - t) / t1) + b * (t / t1), a2 = b * ((t2 - t) / (t2 - t1)) + c * ((t - t1) / (t2 - t1)), a3 = c * ((t3 - t) / (t3 - t2)) + d * ((t - t2) / (t3 - t2));
                    Vector2 b1 = a1 * ((t2 - t) / t2) + a2 * (t / t2), b2 = a2 * ((t3 - t) / (t3 - t1)) + a3 * ((t - t1) / (t3 - t1));
                    var p = b1 * ((t2 - t) / (t2 - t1)) + b2 * ((t - t1) / (t2 - t1));
                    rough.Add(new Vector3(p.x, 0f, p.y));
                }
            }
            for (var i = 0; i < rough.Count; i++)
                Length += Vector3.Distance(rough[i], rough[(i + 1) % rough.Count]);
            var count = Mathf.RoundToInt(Length / k_Step);
            m_Every = Length / count;
            m_At = new Vector3[count];
            float gone = 0f;
            for (int i = 0, n = 0; i < rough.Count && n < count; i++)
            {
                var next = rough[(i + 1) % rough.Count];
                var piece = Vector3.Distance(rough[i], next);
                for (; n < count && n * m_Every <= gone + piece; n++)
                    m_At[n] = Vector3.Lerp(rough[i], next, (n * m_Every - gone) / Mathf.Max(piece, 1e-5f));
                gone += piece;
            }
            var bend = new float[count];
            for (var i = 0; i < count; i++)
                bend[i] = Vector3.SignedAngle(m_At[i] - m_At[(i - 2 + count) % count], m_At[(i + 2) % count] - m_At[i], Vector3.up) * Mathf.Deg2Rad / (2f * m_Every);
            m_Bend = Smooth(bend, 4);
            // Wide in, close at the middle of the corner, wide out.
            float[] near = Smooth(bend, 9), far = Smooth(bend, 34);
            m_Line = new float[count];
            for (var i = 0; i < count; i++)
                m_Line[i] = Mathf.Clamp((near[i] - far[i] * 1.25f) * 430f, -4.9f, 4.9f);
            m_Line = Smooth(m_Line, 9);
        }

        static float[] Smooth(float[] from, int reach)
        {
            var n = from.Length;
            var to = new float[n];
            for (var i = 0; i < n; i++)
            {
                float sum = 0f, total = 0f;
                for (var k = -reach; k <= reach; k++)
                {
                    var w = 1f + Mathf.Cos(Mathf.PI * k / (reach + 1f));
                    sum += from[((i + k) % n + n) % n] * w;
                    total += w;
                }
                to[i] = sum / total;
            }
            return to;
        }

        (int, int, float) Find(float at)
        {
            var f = Mathf.Repeat(at, Length) / m_Every;
            var i = (int)f % m_At.Length;
            return (i, (i + 1) % m_At.Length, f - (int)f);
        }

        public Vector3 Middle(float at)
        {
            var (a, b, t) = Find(at);
            return Vector3.Lerp(m_At[a], m_At[b], t);
        }

        public Vector3 Along(float at) => (Middle(at + 1.5f) - Middle(at - 1.5f)).normalized;

        public Vector3 Point(float at, float across, float up = 0f)
        {
            var along = Along(at);
            return Middle(at) + new Vector3(along.z, 0f, -along.x) * across + Vector3.up * up;
        }

        // One over the corner's radius; right-hand corners are positive.
        public float Bend(float at)
        {
            var (a, b, t) = Find(at);
            return Mathf.Lerp(m_Bend[a], m_Bend[b], t);
        }

        // Where the racing line runs, metres from the middle.
        public float Line(float at)
        {
            var (a, b, t) = Find(at);
            return Mathf.Lerp(m_Line[a], m_Line[b], t);
        }
    }
}
