using BombayBlues.Experiences;
using UnityEngine;
using Random = System.Random;

namespace ProjectBootstrap
{
    // What stands beside every one of Night Circuit's roads: tarmac, barriers and wire, floodlights, stands, arches, the pits.
    internal sealed partial class CircuitPlaceSetup
    {
        NatureKit.Shaper m_Built, m_Glows, m_Wire;

        static float Lamp(float at, float across)
        {
            var s = (Mathf.Repeat(at / 46f, 1f) - 0.5f) * 46f;
            var x = across - 4.2f;
            return 0.16f + 1.05f * Mathf.Exp(-(s * s / 225f + x * x / 169f));
        }

        // A box in track terms: along from..to, across from..to, height from..to.
        void Box(float a0, float a1, float x0, float x1, float y0, float y1, Color color, float lamp, float sun = 0.8f, float kind = k_Paint)
        {
            Vector3 P(int a, int x, int y) => m_Line.Point(a == 0 ? a0 : a1, x == 0 ? x0 : x1, y == 0 ? y0 : y1);
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => Quad(m_Built, a, b, c, d, color, kind, lamp, Vector2.zero, Vector2.one, sun);
            Face(P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1));
            Face(P(1, 1, 0), P(1, 0, 0), P(1, 0, 1), P(1, 1, 1));
            Face(P(0, 0, 0), P(0, 0, 1), P(1, 0, 1), P(1, 0, 0));
            Face(P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1));
            Face(P(0, 0, 1), P(0, 1, 1), P(1, 1, 1), P(1, 0, 1));
        }

        NatureKit.Shaper Pave(float from, float to)
        {
            var ground = new NatureKit.Shaper();
            var steps = Mathf.RoundToInt((to - from) / 2.5f);
            var stops = new float[17];
            for (var i = 0; i <= steps; i++)
            {
                var at = Mathf.Lerp(from, to, i / (float)steps);
                float left = Wall(at, -1), right = Wall(at, 1), kerbs = 0f, pit = m_Line.Pits(at), edge0 = Mathf.Min(9.6f, m_Line.Base - 0.1f);
                for (var k = -24f; k <= 24f; k += 8f)
                    if (Mathf.Abs(m_Line.Bend(at + k)) > Mathf.Abs(kerbs))
                        kerbs = m_Line.Bend(at + k);
                var edge = Mathf.Abs(kerbs) > 0.0045f ? Mathf.Sign(kerbs) : 0f;
                (stops[0], stops[1], stops[2], stops[3], stops[4], stops[5], stops[6]) = (-left - 7f, -left, -m_Line.Base - 0.03f, -m_Line.Base, -edge0, -7.75f, -6.5f);
                (stops[7], stops[8], stops[9], stops[10], stops[11]) = (-4.4f, -2.2f, 0f, 2.2f, 4.4f);
                (stops[12], stops[13], stops[14], stops[15], stops[16]) = (6.5f, 7.75f, edge0, right, right + 7f);
                for (var j = 0; j < stops.Length; j++)
                {
                    var x = stops[j];
                    var over = j is 0 or 16;
                    var p = m_Line.Point(at, x, Mathf.Abs(x) is > 7f and < 8f && edge * x > 0f ? 0.045f : over ? -0.10f : 0f);
                    var wide = x < 0f ? left : right;
                    var trap = m_Line.Street || pit >= 0f && x < 0f ? 0f : Mathf.InverseLerp(14f, 20f, wide) * (Mathf.Abs(x) > 9f ? 1f : 0f);
                    // Paved from wall to wall in the streets; in the pits, and on the way in and out of them.
                    var paved = m_Line.Street && !over || pit >= 0f && j is 1 or 2 || pit >= 0f && j < 7 && !over && !m_Line.Parted(at);
                    ground.Add(p, Vector3.up, new Color(Sun(p), trap, 0f, paved ? 0f : 1f), new Vector2(at, x), new Vector2(m_Line.Line(at), edge));
                    if (i == 0 || j == 0)
                        continue;
                    int c = ground.Points.Count - 1, d = c - 1, a = c - stops.Length, b = d - stops.Length;
                    ground.Triangle(b, d, c);
                    ground.Triangle(b, c, a);
                }
            }
            return ground;
        }

        void Board(float a, float b, float xa, float xb, int side, float lamp, float sun, int row, float u0, float u1)
        {
            Vector3 pa = m_Line.Point(a, xa, -0.05f), pb = m_Line.Point(b, xb, -0.05f), up = Vector3.up * 1.05f;
            var v = 1f - (row + 1f) / 8f;
            if (side < 0)
                Quad(m_Built, pa, pb, pb + up, pa + up, Color.white, k_Board, lamp, new Vector2(u0, v + 0.004f), new Vector2(u1, v + 0.121f), sun);
            else
                Quad(m_Built, pb, pa, pa + up, pb + up, Color.white, k_Board, lamp, new Vector2(1f - u1, v + 0.004f), new Vector2(1f - u0, v + 0.121f), sun);
        }

        // The boards run three bays each, and change every few. Row 5 is the pits' own.
        static int Row(float at, int side) => new Random((int)(at / 18f) * 7 + side).Next(7) is var row && row >= 5 ? row + 1 : row;

        void Fence(float from, float to)
        {
            var bays = Mathf.Max(1, Mathf.RoundToInt((to - from) / 6f));
            float front = -(m_Line.Base + CircuitLine.PitWide), first = m_Line.Box(0) - 6f, boxes = CircuitLine.PitBoxes * CircuitLine.PitBox;
            foreach (var side in new[] { -1, 1 })
                for (var i = 0; i < bays; i++)
                {
                    float a = Mathf.Lerp(from, to, i / (float)bays), b = Mathf.Lerp(from, to, (i + 1f) / bays), third = (int)(a / 6f) % 3;
                    // The garages are the wall there.
                    if (side < 0 && Mathf.Repeat((a + b) / 2f - first, m_Length) < boxes)
                        continue;
                    float xa = side * Wall(a, side), xb = side * Wall(b, side), lamp = Lamp((a + b) / 2f, xa);
                    Vector3 pa = m_Line.Point(a, xa, -0.05f), pb = m_Line.Point(b, xb, -0.05f), up = Vector3.up * 1.05f;
                    var sun = Sun((pa + pb) / 2f + up * 0.6f);
                    Board(a, b, xa, xb, side, lamp, sun, Row(a, side), third / 3f, (third + 1f) / 3f);
                    var outward = m_Line.Point(a, xa + side * 0.35f, -0.05f) - pa;
                    Quad(m_Built, pa + up, pb + up, pb + up + outward, pa + up + outward, new Color(0.55f, 0.55f, 0.53f), k_Paint, lamp, Vector2.zero, Vector2.one, sun);
                    if (Covered((a + b) / 2f))
                        continue;
                    // The posts lean in at the top, as real ones do.
                    Vector3 foot = pa + outward * 0.6f, knee = foot + Vector3.up * 3.5f, tip = knee - outward * 2.2f + Vector3.up * 0.8f;
                    Vector3 foot2 = pb + outward * 0.6f, knee2 = foot2 + Vector3.up * 3.5f, tip2 = knee2 - outward * 2.2f + Vector3.up * 0.8f;
                    var forward = (pb - pa).normalized * 0.05f;
                    Quad(m_Built, foot - forward, foot + forward, knee + forward, knee - forward, s_Steel, k_Paint, lamp, Vector2.zero, Vector2.one, sun);
                    Quad(m_Built, foot - outward * 0.14f, foot + outward * 0.14f, knee + outward * 0.14f, knee - outward * 0.14f, s_Steel, k_Paint, lamp, Vector2.zero, Vector2.one, sun);
                    Quad(m_Built, knee - forward, knee + forward, tip + forward, tip - forward, s_Steel, k_Paint, lamp, Vector2.zero, Vector2.one, sun);
                    Quad(m_Wire, foot + up, foot2 + up, knee2, knee, Color.white, 0f, lamp, new Vector2(a, 1f), new Vector2(b, 3.5f), sun);
                    Quad(m_Wire, knee, knee2, tip2, tip, Color.white, 0f, lamp, new Vector2(a, 3.5f), new Vector2(b, 4.4f), sun);
                }
        }

        // Floodlights, both sides in turn with the pools the road shows.
        void Light(float from, float to)
        {
            for (var at = Mathf.Ceil(from / 46f) * 46f + 23f - 46f; at < to; at += 46f)
            {
                if (at < from || Covered(at))
                    continue;
                foreach (var side in new[] { -1, 1 })
                {
                    if (Stand(at, side) || Pitted(at, side))
                        continue;
                    var x = side * (Wall(at, side) + 1.6f);
                    Box(at - 0.11f, at + 0.11f, x - 0.11f, x + 0.11f, 0f, 13f, new Color(0.42f, 0.44f, 0.47f), 0.5f);
                    Box(at - 1.5f, at + 1.5f, x - side * 1.1f - 0.12f, x - side * 1.1f + 0.12f, 12.6f, 13.3f, new Color(0.30f, 0.31f, 0.33f), 0.5f);
                    CircuitSetup.Glow(m_Glows, m_Line.Point(at, x - side * 1.3f, 12.95f), 3.2f, 2f);
                    for (var i = -1; i <= 1; i++)
                        Box(at + i * 0.95f - 0.38f, at + i * 0.95f + 0.38f, x - side * 1.26f - 0.02f, x - side * 1.26f + 0.02f, 12.66f, 13.24f, Color.white, 1f, 1f, k_Lamp);
                }
            }
        }

        // Stands: rows of people under a roof held from behind.
        void Seat(float from, float to)
        {
            for (var a = from; a < to - 0.1f; a += 10f)
                foreach (var side in new[] { -1, 1 })
                {
                    var b = Mathf.Min(a + 10f, to);
                    if (!Stand((a + b) / 2f, side))
                        continue;
                    const int tiers = 14;
                    float x = Wall((a + b) / 2f, side) + 3.2f, lamp = 0.62f, back = x + 0.3f + tiers * 1.05f, high = 1.7f + tiers * 0.80f;
                    // Left stands are the same, turned round: so the people still face the road.
                    Vector3 P(float at, float across, float up) => m_Line.Point(at, side * across, up);
                    void B(float a0, float a1, float x0, float x1, float y0, float y1, Color color, float light, float sun) => Box(a0, a1, Mathf.Min(side * x0, side * x1), Mathf.Max(side * x0, side * x1), y0, y1, color, light, sun);
                    float u0 = side > 0 ? b : a, u1 = side > 0 ? a : b;
                    B(a, b, x, x + 0.3f, -0.1f, 2.2f, new Color(0.55f, 0.56f, 0.58f), lamp, 0.8f);
                    for (var t = 0; t < tiers; t++)
                    {
                        float x0 = x + 0.3f + t * 1.05f, y0 = 1.7f + t * 0.80f;
                        var shade = Mathf.Lerp(0.95f, 0.15f, t / 9f);
                        Quad(m_Built, P(u0, x0, y0), P(u1, x0, y0), P(u1, x0 + 0.55f, y0 + 0.98f), P(u0, x0 + 0.55f, y0 + 0.98f), t % 5 == 4 ? new Color(0.75f, 0.74f, 0.70f) : new Color(0.10f, 0.14f, 0.34f), k_People, lamp,
                            new Vector2(-side * u0 / 0.56f, t * 2f), new Vector2(-side * u1 / 0.56f, t * 2f + 1f), shade);
                        Quad(m_Built, P(u0, x0 + 0.5f, y0 + 0.80f), P(u1, x0 + 0.5f, y0 + 0.80f), P(u1, x0 + 1.05f, y0 + 0.80f), P(u0, x0 + 1.05f, y0 + 0.80f), new Color(0.36f, 0.36f, 0.37f), k_Paint, lamp, Vector2.zero, Vector2.one, shade);
                    }
                    B(a, b, back, back + 0.4f, -0.1f, high + 3.2f, new Color(0.13f, 0.16f, 0.30f), 0.3f, 0.25f);
                    // The roof slopes up toward the track.
                    Vector3 r0 = P(a, x + 1f, high + 4.4f), r1 = P(b, x + 1f, high + 4.4f), r2 = P(b, back + 0.6f, high + 2.8f), r3 = P(a, back + 0.6f, high + 2.8f);
                    Quad(m_Built, r1, r0, r3, r2, new Color(0.78f, 0.79f, 0.80f), k_Paint, 0.55f, Vector2.zero, Vector2.one, 1f);
                    Quad(m_Built, r0 - Vector3.up * 0.4f, r1 - Vector3.up * 0.4f, r2 - Vector3.up * 0.4f, r3 - Vector3.up * 0.4f, new Color(0.30f, 0.32f, 0.36f), k_Paint, 0.30f, Vector2.zero, Vector2.one, 0.05f);
                    Quad(m_Built, r1 - Vector3.up * 0.5f, r0 - Vector3.up * 0.5f, r0 + Vector3.up * 0.25f, r1 + Vector3.up * 0.25f, s_Navy, k_Paint, 0.9f, Vector2.zero, Vector2.one, 1f);
                    B(a - 0.15f, a + 0.15f, x + 1f, back, high + 3.15f, high + 3.7f, new Color(0.70f, 0.71f, 0.72f), 0.6f, 0.2f);
                    B(a - 0.16f, a + 0.16f, back - 5f, back - 4.7f, high - 2.6f, high + 3.1f, new Color(0.70f, 0.71f, 0.72f), 0.6f, 0.2f);
                }
        }

        // Our own arch over the start and two more on the way round; boards that count down to the hard corners.
        void Arch(float from, float to)
        {
            foreach (var at in new[] { 26f, Mathf.Repeat(m_Length * 0.47f, m_Length), Mathf.Repeat(m_Length * 0.71f, m_Length) })
                if (at >= from && at < to && !Covered(at) && !Covered(at + 2f))
                {
                    float xl = -Wall(at, -1) - 1f, xr = Wall(at, 1) + 1f, wide = Mathf.Min(12.6f, m_Line.Base - 0.2f);
                    Box(at, at + 1.2f, xl - 0.9f, xl, 0f, 8.6f, s_Navy, 0.8f);
                    Box(at, at + 1.2f, xr, xr + 0.9f, 0f, 8.6f, s_Navy, 0.8f);
                    Box(at + 0.1f, at + 1.1f, xl, xr, 6.6f, 8.6f, s_Navy, 0.8f);
                    Quad(m_Built, m_Line.Point(at + 0.06f, -wide, 6.85f), m_Line.Point(at + 0.06f, wide, 6.85f), m_Line.Point(at + 0.06f, wide, 8.4f), m_Line.Point(at + 0.06f, -wide, 8.4f), Color.white, k_Board, 1f, new Vector2(0f, 0.879f), new Vector2(1f, 0.996f), 1f);
                }
            foreach (var (corner, _) in m_Corners)
                for (var i = 1; i <= 3; i++)
                    if (Mathf.Repeat(corner - 30f - i * 50f, m_Length) is var at && at >= from && at < to && !m_Line.Street)
                        for (var bar = 0; bar < i; bar++)
                            Box(at, at + 0.06f, 9.3f + bar * 0.42f, 9.55f + bar * 0.42f, 0.5f, 1.7f, new Color(0.85f, 0.15f, 0.05f), 0.9f, 1f);
        }

        // Under the hotel: walls, a ceiling and lines of light.
        void Tunnel(float from, float to)
        {
            if (m_Tunnel < 0f)
                return;
            var stone = new Color(0.62f, 0.58f, 0.52f);
            for (var a = from; a < to - 0.1f; a += 5f)
            {
                if (!Covered(a + 2.5f))
                    continue;
                float b = Mathf.Min(a + 5f, to), l = -m_Line.Base - 0.35f, r = m_Line.Base + 0.35f;
                foreach (var x in new[] { l, r })
                {
                    Quad(m_Built, m_Line.Point(a, x, 0f), m_Line.Point(b, x, 0f), m_Line.Point(b, x, 6.4f), m_Line.Point(a, x, 6.4f), stone * 0.8f, k_Paint, 0.55f, Vector2.zero, Vector2.one, 0.10f);
                    var near = x < 0f ? x + 0.05f : x - 0.05f;
                    Quad(m_Built, m_Line.Point(a + 0.6f, near, 4.3f), m_Line.Point(b - 0.6f, near, 4.3f), m_Line.Point(b - 0.6f, near, 4.55f), m_Line.Point(a + 0.6f, near, 4.55f), new Color(1f, 0.80f, 0.50f) * 1.6f, k_Neon, 1f, Vector2.zero, Vector2.one, 1f);
                }
                Quad(m_Built, m_Line.Point(a, l, 6.4f), m_Line.Point(b, l, 6.4f), m_Line.Point(b, r, 6.4f), m_Line.Point(a, r, 6.4f), stone * 0.6f, k_Paint, 0.45f, Vector2.zero, Vector2.one, 0.08f);
                // The hotel on top.
                Box(a, b, l - 5f, r + 5f, 6.4f, 7.4f, stone, 0.5f, 0.9f);
                foreach (var x in new[] { l - 4.4f, r + 4.4f })
                    Quad(m_Built, m_Line.Point(a, x, 7.4f), m_Line.Point(b, x, 7.4f), m_Line.Point(b, x, 20.2f), m_Line.Point(a, x, 20.2f), new Color(0.80f, 0.70f, 0.56f), k_House, 0.4f, new Vector2(a / 2.5f, 0f), new Vector2(b / 2.5f, 4f), 0.85f);
                Quad(m_Built, m_Line.Point(a, l - 4.9f, 20.2f), m_Line.Point(b, l - 4.9f, 20.2f), m_Line.Point(b, r + 4.9f, 20.2f), m_Line.Point(a, r + 4.9f, 20.2f), new Color(0.50f, 0.22f, 0.13f), k_Paint, 0.2f, Vector2.zero, Vector2.one, 1f);
            }
            foreach (var at in new[] { m_Tunnel, m_Tunnel + k_Tunnel })
                if (at >= from && at < to)
                {
                    float l = -m_Line.Base - 4.75f, r = m_Line.Base + 4.75f;
                    Quad(m_Built, m_Line.Point(at, l, 7.4f), m_Line.Point(at, r, 7.4f), m_Line.Point(at, r, 20.2f), m_Line.Point(at, l, 20.2f), new Color(0.80f, 0.70f, 0.56f), k_House, 0.6f, Vector2.zero, new Vector2(10f, 4f), 0.85f);
                    foreach (var side in new[] { -1f, 1f })
                        Quad(m_Built, m_Line.Point(at, side * (m_Line.Base + 0.35f), 0f), m_Line.Point(at, side * r, 0f), m_Line.Point(at, side * r, 7.4f), m_Line.Point(at, side * (m_Line.Base + 0.35f), 7.4f), stone, k_Paint, 0.7f, Vector2.zero, Vector2.one, 0.8f);
                }
        }

        // The pits: the wall between, and eleven garages, each in its team's colours, lit inside.
        void Garages(float from, float to)
        {
            float wall = -m_Line.Base, front = -(m_Line.Base + CircuitLine.PitWide);
            var pale = new Color(0.55f, 0.55f, 0.53f);
            for (var a = from; a < to - 0.1f; a += 6f)
            {
                var b = Mathf.Min(a + 6f, to);
                if (!m_Line.Parted(a + 0.5f) || !m_Line.Parted(b - 0.5f))
                    continue;
                float lamp = Lamp((a + b) / 2f, wall), third = (int)(a / 6f) % 3, sun = Sun(m_Line.Point((a + b) / 2f, wall, 0.6f));
                Board(a, b, wall, wall, -1, lamp, sun, Row(a, -1), third / 3f, (third + 1f) / 3f);
                Board(a, b, wall - 0.5f, wall - 0.5f, 1, lamp, sun, 0, third / 3f, (third + 1f) / 3f);
                Quad(m_Built, m_Line.Point(a, wall, 1f), m_Line.Point(b, wall, 1f), m_Line.Point(b, wall - 0.5f, 1f), m_Line.Point(a, wall - 0.5f, 1f), pale, k_Paint, lamp, Vector2.zero, Vector2.one, sun);
            }
            // The ends of that wall are striped, so nobody drives into one.
            foreach (var at in new[] { m_Line.PitIn + CircuitLine.PitRamp + 0.5f, m_Line.PitIn + m_Line.PitLong - CircuitLine.PitRamp - 1.5f })
                if (Mathf.Repeat(at, m_Length) is var s && s >= from && s < to)
                    for (var i = 0; i < 4; i++)
                        Box(s, s + 1f, wall - 0.62f, wall + 0.12f, i * 0.3f, i * 0.3f + 0.3f, i % 2 == 0 ? new Color(0.62f, 0.05f, 0.03f) : new Color(0.78f, 0.76f, 0.70f), 0.9f, 0.9f);
            // The sign at the way in.
            if (Mathf.Repeat(m_Line.PitIn + 8f, m_Length) is var sign && sign >= from && sign < to)
            {
                var x = -Wall(sign, -1) - 0.2f;
                Box(sign, sign + 0.2f, x - 4.2f, x + 1.0f, 3.1f, 4.35f, s_Navy, 1f, 1f);
                Quad(m_Built, m_Line.Point(sign - 0.03f, x - 4.1f, 3.2f), m_Line.Point(sign - 0.03f, x + 0.9f, 3.2f), m_Line.Point(sign - 0.03f, x + 0.9f, 4.25f), m_Line.Point(sign - 0.03f, x - 4.1f, 4.25f), Color.white, k_Board, 1.2f, new Vector2(0.10f, 0.254f), new Vector2(0.40f, 0.371f), 1f);
                Box(sign + 0.05f, sign + 0.18f, x - 3.6f, x - 3.45f, 0f, 3.1f, s_Steel, 0.8f);
            }
            for (var i = 0; i < CircuitLine.PitBoxes; i++)
            {
                var at = m_Line.Box(i);
                if (at < from || at >= to)
                    continue;
                var (main, second, trim) = CircuitCrew.Team(i < 5 ? i + 1 : i == 5 ? 0 : i);
                float a = at - 6f, b = at + 6f, o0 = at - 4.6f, o1 = at + 4.6f, deep = front - 7f;
                var white = new Color(0.80f, 0.80f, 0.79f);
                void Q(float a0, float x0, float y0, float a1, float x1, float y1, Color color, float light, float sun, float kind = k_Paint)
                    => Quad(m_Built, m_Line.Point(a0, x0, y0), m_Line.Point(a1, x1, y0), m_Line.Point(a1, x1, y1), m_Line.Point(a0, x0, y1), color, kind, light, Vector2.zero, Vector2.one, sun);
                Q(a, front, 0f, o0, front, 4.2f, white, 0.7f, 0.9f);
                Q(o1, front, 0f, b, front, 4.2f, white, 0.7f, 0.9f);
                Q(o0, front, 3.3f, o1, front, 4.2f, main, 0.9f, 0.9f);
                Q(o0, front + 0.02f, 3.24f, o1, front + 0.02f, 3.34f, trim, 1f, 1f);
                // Inside: a pale floor and ceiling lamps, the team's band round the walls.
                Quad(m_Built, m_Line.Point(o0, front, 0.01f), m_Line.Point(o1, front, 0.01f), m_Line.Point(o1, deep, 0.01f), m_Line.Point(o0, deep, 0.01f), new Color(0.34f, 0.35f, 0.37f), k_Paint, 1.1f, Vector2.zero, Vector2.one, 0.45f);
                Quad(m_Built, m_Line.Point(o0, front, 3.3f), m_Line.Point(o1, front, 3.3f), m_Line.Point(o1, deep, 3.3f), m_Line.Point(o0, deep, 3.3f), new Color(0.30f, 0.31f, 0.33f), k_Paint, 0.9f, Vector2.zero, Vector2.one, 0.3f);
                foreach (var (y0, y1, color) in new (float, float, Color)[] { (0f, 1.1f, second), (1.1f, 1.25f, trim), (1.25f, 3.3f, white * 0.9f) })
                {
                    Q(o0, deep, y0, o1, deep, y1, color, 1.2f, 0.5f);
                    Q(o0, front, y0, o0, deep, y1, color, 1.0f, 0.4f);
                    Q(o1, front, y0, o1, deep, y1, color, 1.0f, 0.4f);
                }
                foreach (var x in new[] { front - 2f, front - 5f })
                    Box(at - 3.2f, at + 3.2f, x - 0.12f, x + 0.12f, 3.16f, 3.24f, Color.white * 0.8f, 1f, 1f, k_Neon);
                // Racks of tyres and a tool chest along the sides.
                for (var k = 0; k < 4; k++)
                    Box(o0 + 0.15f, o0 + 0.95f, front - 1.6f - k * 1.1f, front - 0.8f - k * 1.1f, 0f, 1.55f, new Color(0.025f, 0.025f, 0.027f), 0.9f, 0.4f);
                Box(o1 - 0.8f, o1 - 0.15f, front - 4.4f, front - 1.4f, 0f, 1.05f, main, 1f, 0.5f);
                // The balcony, glass above it, and a deck on top.
                Box(a, b, front - 11f, front + 1.4f, 4.2f, 4.7f, s_Navy, 0.7f, 0.9f);
                Quad(m_Built, m_Line.Point(a, front, 4.7f), m_Line.Point(b, front, 4.7f), m_Line.Point(b, front + 0.4f, 8.4f), m_Line.Point(a, front + 0.4f, 8.4f), new Color(0.72f, 0.73f, 0.74f), k_Window, 0.6f, new Vector2(a / 2.5f, 0f), new Vector2(b / 2.5f, 2f), 0.9f);
                Box(a, b, front - 11f, front + 2.6f, 8.4f, 8.9f, new Color(0.84f, 0.84f, 0.83f), 0.6f, 1f);
                Box(a, b, front - 11.2f, front - 11f, 0f, 8.4f, white, 0.3f, 0.8f);
                if (i is 0 or CircuitLine.PitBoxes - 1)
                    Box(i == 0 ? a - 0.2f : b, i == 0 ? a : b + 0.2f, front - 11f, front, 0f, 8.4f, white, 0.5f, 0.9f);
            }
        }
    }
}
