using UnityEngine;

namespace BombayBlues.Experiences
{
    // The middle of a circuit, as a closed curve you can ask about by distance: where it is, which way it runs, how
    // hard it bends, how it rises, falls and banks, and where the racing line goes. In metres; the start line is at 0. Right is positive.
    public sealed class CircuitLine
    {
        public const float HalfRoad = 6.5f;
        const float k_Step = 2f;

        public readonly float Length;
        readonly Vector3[] m_At;
        readonly float[] m_Bend, m_Line, m_High, m_Bank;
        readonly float m_Every;

        // Royal Park: our own fast park circuit, in the spirit of Milan's. Long straights, two chicanes, two
        // right-handers in the trees, a left-right-left and one long last corner. Milan's is nearly flat; ours climbs through
        // the woods, tips over a crest and dives 24 m to a dip.
        public static CircuitLine RoyalPark() => new(new Vector2[]
        {
            new(0, 0), new(0, 200), new(0, 420), new(0, 620), new(2, 690), new(16, 733), new(44, 764), new(56, 806), new(58, 880),
            new(74, 990), new(128, 1096), new(226, 1168), new(350, 1196), new(450, 1198), new(500, 1186), new(536, 1156), new(580, 1140), new(660, 1138),
            new(742, 1128), new(798, 1080), new(812, 1006), new(812, 930), new(790, 858), new(726, 806), new(620, 728), new(500, 636), new(400, 540),
            new(326, 446), new(290, 382), new(288, 326), new(312, 276), new(310, 218), new(284, 160), new(270, 60), new(262, -80), new(256, -230),
            new(238, -340), new(182, -420), new(98, -440), new(28, -388), new(3, -290), new(0, -150),
        }, new Vector2[]
        {
            // Metres round, metres high.
            new(0, 7), new(330, 9), new(620, 3), new(790, 1), new(960, 5), new(1180, 16), new(1400, 22), new(1570, 16), new(1740, 9), new(1900, 13),
            new(2080, 25), new(2250, 31), new(2410, 27), new(2640, 8), new(2820, 3), new(2960, 8), new(3110, 15), new(3280, 13), new(3500, 5), new(3720, 2), new(3920, 5), new(4080, 7),
        });

        CircuitLine(Vector2[] points, Vector2[] heights)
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
            // Straight ramps between the heights, rounded over 45 m each way; corners tip in toward their middle.
            m_High = new float[count];
            for (int i = 0, k = 0; i < count; i++)
            {
                var at = i * m_Every;
                while (k + 1 < heights.Length && heights[k + 1].x <= at)
                    k++;
                Vector2 a = heights[k], b = k + 1 < heights.Length ? heights[k + 1] : heights[0] + new Vector2(Length, 0f);
                m_High[i] = Mathf.Lerp(a.y, b.y, (at - a.x) / (b.x - a.x));
            }
            m_High = Smooth(m_High, 22);
            m_Bank = new float[count];
            for (var i = 0; i < count; i++)
            {
                m_Bank[i] = Mathf.Clamp(far[i] * 9f, -0.09f, 0.09f);
                m_At[i].y = m_High[i];
            }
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

        public float Height(float at, float across = 0f)
        {
            var (a, b, t) = Find(at);
            return Mathf.Lerp(m_High[a], m_High[b], t) - Mathf.Clamp(across, -11f, 11f) * Mathf.Lerp(m_Bank[a], m_Bank[b], t);
        }

        // How far the barrier stands from the middle: further back on the outside of a corner.
        public float Wall(float at, int side)
        {
            var most = 0f;
            for (var k = -40f; k <= 40f; k += 10f)
                most += Mathf.Max(0f, -side * Bend(at + k)) / 9f;
            return 12.5f + Mathf.Min(16f, most * 1500f);
        }

        // Which part of the circuit a point is at, starting from where it was a moment ago.
        public (float at, float across) Locate(Vector3 p, float near)
        {
            for (var i = 0; i < 4; i++)
            {
                var way = Along(near);
                way.y = 0f;
                var gone = p - Middle(near);
                near += Mathf.Clamp(Vector3.Dot(gone, way) / way.sqrMagnitude, -30f, 30f);
            }
            var along = Along(near);
            var side = new Vector3(along.z, 0f, -along.x).normalized;
            return (Mathf.Repeat(near, Length), Vector3.Dot(p - Middle(near), side));
        }

        public Vector3 Along(float at) => (Middle(at + 1.5f) - Middle(at - 1.5f)).normalized;

        public Vector3 Point(float at, float across, float up = 0f)
        {
            var along = Along(at);
            var p = Middle(at) + new Vector3(along.z, 0f, -along.x).normalized * across;
            p.y = Height(at, across) + up;
            return p;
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
