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
        readonly float[][] m_Wall = new float[2][];      // how far the barrier stands from the middle, left and right

        // The pits, on the left beside the start: a lane behind the wall, and a box for each two cars.
        public const float PitWide = 11.5f, PitRamp = 55f, PitBox = 12f, PitLane = 3.3f, PitStand = 7.8f;
        public const int PitBoxes = 11;
        public readonly float Base, PitIn, PitLong;

        // Straights and corners one after another: x = degrees (right +) and y = radius, or x = 0 and y = metres straight on.
        internal static System.Collections.Generic.List<Vector3> Walk(Vector2[] pieces)
        {
            var rough = new System.Collections.Generic.List<Vector3>();
            var (at, way) = (Vector3.zero, 0f);
            foreach (var piece in pieces)
            {
                var turn = piece.x * Mathf.Deg2Rad;
                var far = turn == 0f ? piece.y : Mathf.Abs(turn) * piece.y;
                var steps = Mathf.Max(2, Mathf.CeilToInt(far));
                for (var i = 0; i < steps; i++)
                {
                    rough.Add(at);
                    way += turn / steps / 2f;
                    at += new Vector3(Mathf.Sin(way), 0f, Mathf.Cos(way)) * (far / steps);
                    way += turn / steps / 2f;
                }
            }
            // The last few centimetres that don't meet are spread over everything.
            for (var i = 0; i < rough.Count; i++)
                rough[i] -= at * (i / (float)rough.Count);
            return rough;
        }

        // A smooth curve through the points.
        internal static System.Collections.Generic.List<Vector3> Through(Vector2[] points)
        {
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
            return rough;
        }

        // wall: how close the barriers stand; runoff: how much further back outside a corner; heights: metres round, metres
        // high; bank: how much corners tip in.
        internal CircuitLine(System.Collections.Generic.List<Vector3> rough, Vector2[] heights, float wall = 12.5f, float runoff = 16f, float pitBack = 195f, float pitOn = 95f, float bank = 1f)
        {
            Base = wall;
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
            var far = Smooth(bend, 34);
            m_Line = Racing(m_At, 5.0f);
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
                m_Bank[i] = Mathf.Clamp(far[i] * 9f, -0.09f, 0.09f) * bank;
                m_At[i].y = m_High[i];
            }
            (PitIn, PitLong) = (Length - pitBack, pitBack + pitOn);
            for (var side = 0; side < 2; side++)
            {
                m_Wall[side] = new float[count];
                for (var i = 0; i < count; i++)
                {
                    var most = 0f;
                    for (var k = -40f; k <= 40f; k += 10f)
                        most += Mathf.Max(0f, (side == 0 ? 1f : -1f) * Bend(i * m_Every + k)) / 9f;
                    var back = Mathf.Min(runoff, most * 1500f);
                    // Where another stretch of road comes close, each has half of what lies between.
                    var (at, along) = (m_At[i], Along(i * m_Every));
                    for (var j = 0; j < count; j += 2)
                    {
                        var apart = Mathf.Abs(i - j) * m_Every;
                        if (Mathf.Min(apart, Length - apart) < 70f)
                            continue;
                        var gap = m_At[j] - at;
                        gap.y = 0f;
                        if (gap.sqrMagnitude < 3600f && (gap.x * along.z - gap.z * along.x > 0f) == (side == 1))
                            back = Mathf.Min(back, Mathf.Max(0f, gap.magnitude / 2f - 1.2f - wall));
                    }
                    if (side == 0)
                    {
                        // The pits have no gravel before them, only the way in.
                        var s = Mathf.Repeat(i * m_Every - PitIn + 60f, Length) - 60f;
                        back *= s < PitLong + 60f ? Mathf.Max(Mathf.InverseLerp(-20f, -60f, s), Mathf.InverseLerp(PitLong + 20f, PitLong + 60f, s)) : 1f;
                    }
                    m_Wall[side][i] = back;
                }
                m_Wall[side] = Smooth(m_Wall[side], 5);
                for (var i = 0; i < count; i++)
                    m_Wall[side][i] += wall;
                Unfold(side, wall);
            }
        }

        // Between two quick bends there may be less room than a barrier wants. It must never stand nearer to another piece of the
        // same road than to its own, or it crosses itself, and a car slips through where it does.
        void Unfold(int side, float least)
        {
            var count = m_At.Length;
            var most = new float[count];
            var folds = false;
            for (var i = 0; i < count; i++)
            {
                var along = Along(i * m_Every);
                var out1 = new Vector3(along.z, 0f, -along.x).normalized * (side == 0 ? -1f : 1f);
                // Inside a corner it stays well short of the middle that corner turns round.
                var inside = (side == 0 ? -1f : 1f) * m_Bend[i];
                most[i] = Mathf.Min(m_Wall[side][i], inside > 0.01f ? Mathf.Max(least, 0.8f / inside) : 999f);
                for (var fits = false; !fits && most[i] > least; most[i] -= fits ? 0f : 0.5f)
                {
                    var p = m_At[i] + out1 * most[i];
                    fits = true;
                    for (var k = -30; k <= 30 && fits; k++)
                    {
                        var gap = m_At[(i + k + count) % count] - p;
                        gap.y = 0f;
                        fits = gap.magnitude > most[i] - 0.1f;
                    }
                }
                folds |= most[i] < m_Wall[side][i];
            }
            if (!folds)
                return;
            // Narrow for a little before and after too, so it closes in gently.
            var near = new float[count];
            for (var i = 0; i < count; i++)
            {
                near[i] = m_Wall[side][i];
                for (var k = -6; k <= 6; k++)
                    near[i] = Mathf.Min(near[i], Mathf.Max(least, most[(i + k + count) % count] - (most[(i + k + count) % count] < m_Wall[side][(i + k + count) % count] ? 1.5f : 0f)));
            }
            var soft = Smooth(near, 5);
            for (var i = 0; i < count; i++)
                m_Wall[side][i] = Mathf.Min(m_Wall[side][i], soft[i]);
        }

        // The way round that turns least: wide in, close at the middle of a corner, wide out. Every fourth place slides
        // across the road until the line through its neighbours bends as little as it can.
        static float[] Racing(Vector3[] at, float room)
        {
            const int every = 4;
            var n = at.Length / every;
            Vector2[] middle = new Vector2[n], out1 = new Vector2[n], p = new Vector2[n];
            var x = new float[n + 1];
            for (var i = 0; i < n; i++)
            {
                Vector3 a = at[i * every], way = at[(i * every + 1) % at.Length] - at[(i * every - 1 + at.Length) % at.Length];
                p[i] = middle[i] = new Vector2(a.x, a.z);
                out1[i] = new Vector2(way.z, -way.x).normalized;
            }
            for (var pass = 0; pass < 1500; pass++)
                for (var i = 0; i < n; i++)
                {
                    Vector2 a = p[(i - 2 + n) % n], b = p[(i - 1 + n) % n], c = p[i], d = p[(i + 1) % n], e = p[(i + 2) % n];
                    x[i] = Mathf.Clamp(x[i] - 1.5f * Vector2.Dot(out1[i], a + e - 4f * (b + d) + 6f * c) / 6f, -room, room);
                    p[i] = middle[i] + out1[i] * x[i];
                }
            x[n] = x[0];
            var line = new float[at.Length];
            for (var i = 0; i < line.Length; i++)
            {
                var k = Mathf.Min(i / (float)every, n - 0.001f);
                line[i] = Mathf.Lerp(x[(int)k], x[(int)k + 1], k - (int)k);
            }
            return Smooth(line, 3);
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
            return Mathf.Lerp(m_High[a], m_High[b], t) - Mathf.Clamp(across, -12f, 12f) * Mathf.Lerp(m_Bank[a], m_Bank[b], t);
        }

        // How far the barrier stands from the middle: further back on the outside of a corner, and round the pits.
        public float Wall(float at, int side)
        {
            var (a, b, t) = Find(at);
            var wall = Mathf.Lerp(m_Wall[side < 0 ? 0 : 1][a], m_Wall[side < 0 ? 0 : 1][b], t);
            if (side > 0)
                return wall;
            var s = Pits(at);
            return s < 0f ? wall : wall + PitWide * Mathf.SmoothStep(0f, 1f, Mathf.Min(s, PitLong - s) / (PitRamp * 0.8f));
        }

        // Metres since the way into the pits, or -1 if they aren't beside you here.
        public float Pits(float at)
        {
            var s = Mathf.Repeat(at - PitIn, Length);
            return s < PitLong ? s : -1f;
        }

        // Whether the wall between road and pits stands here.
        public bool Parted(float at) => Pits(at) is var s && s > PitRamp && s < PitLong - PitRamp;

        // Behind that wall, or on the way to it.
        public bool InPits(float at, float across) => across < -Base + 0.3f && Pits(at) >= 0f;

        // Where a car stops: metres round, across the box's middle.
        public float Box(int which) => Mathf.Repeat(PitIn + PitLong / 2f + (which - (PitBoxes - 1) / 2f) * PitBox, Length);

        // What the ground is. kerb: which way the corner turns, if hard enough to have kerbs.
        public CircuitGround On(float at, float across, float kerb)
        {
            var a = Mathf.Abs(across);
            if (a < 6.5f)
                return CircuitGround.Road;
            if (across < 0f && Pits(at) >= 0f && (!Parted(at) || a > Base))
                return CircuitGround.Road;
            if (across * kerb > 0f && a < 9.6f)
                return a < 7.75f ? CircuitGround.Kerb : CircuitGround.Road;
            // Streets are paved from wall to wall.
            if (a < 6.8f || Street)
                return CircuitGround.Road;
            return a > 11f && Wall(at, across < 0f ? -1 : 1) > Base + 4.5f ? CircuitGround.Gravel : CircuitGround.Grass;
        }

        public bool Street;

        // Which part of the circuit a point is at, starting from where it was a moment ago. The step allows for the bend: without
        // that it swung ever further to and fro outside a tight corner, and cars drove through the wall there.
        public (float at, float across) Locate(Vector3 p, float near)
        {
            var left = 0f;
            for (var i = 0; i < 6; i++)
            {
                var way = Along(near);
                way.y = 0f;
                var gone = p - Middle(near);
                gone.y = 0f;
                left = Vector3.Dot(gone, way) / way.sqrMagnitude;
                if (Mathf.Abs(left) < 0.002f)
                    break;
                var across = (gone.x * way.z - gone.z * way.x) / way.magnitude;
                near += Mathf.Clamp(left / Mathf.Max(1f - across * Bend(near), 0.35f), -30f, 30f);
            }
            // Where the bend itself changes that may still miss: then look at every metre nearby.
            if (Mathf.Abs(left) > 0.3f)
            {
                var (best, least) = (near, float.MaxValue);
                for (var k = -40f; k <= 40f; k += 1f)
                {
                    var gone = p - Middle(near + k);
                    gone.y = 0f;
                    if (gone.sqrMagnitude < least)
                        (best, least) = (near + k, gone.sqrMagnitude);
                }
                near = best;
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
