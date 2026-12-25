using System;
using System.Collections.Generic;
using System.Linq;
using BombayBlues.Experiences;
using UnityEngine;

namespace ProjectBootstrap
{
    // What makes each of Night Circuit's places itself: harbour houses and boats, a seafront of Bombay Deco under palms,
    // temple towers among blossom, hangars, a lake with its boathouses, containers and cranes under neon, a desert fort.
    internal sealed partial class CircuitPlaceSetup
    {
        NatureKit.Shaper Town(Vector3 p)
        {
            var key = (Mathf.FloorToInt(p.x / 160f), Mathf.FloorToInt(p.z / 160f));
            return m_Town.TryGetValue(key, out var town) ? town : m_Town[key] = new NatureKit.Shaper();
        }

        // A box standing on foot (the middle of its front edge), facing face, with this many panes across a metre.
        void House(Vector3 foot, Vector3 face, float wide, float deep, float low, float high, Color wall, float kind, float pane, float lamp, Color roof, float sun = 0.9f)
        {
            var into = Town(foot);
            Vector3 right = Vector3.Cross(Vector3.up, face).normalized, back = -face * deep, a = foot - right * (wide / 2f), b = foot + right * (wide / 2f);
            void Side(Vector3 p, Vector3 q, float w)
            {
                float across = Mathf.Max(1f, Mathf.Round(w * pane)), up = Mathf.Max(1f, Mathf.Round((high - low) * pane * 0.86f));
                Quad(into, p + Vector3.up * low, q + Vector3.up * low, q + Vector3.up * high, p + Vector3.up * high, wall, kind, lamp, Vector2.zero, new Vector2(across, up), sun);
            }
            Side(a, b, wide);
            Side(b, b + back, deep);
            Side(b + back, a + back, wide);
            Side(a + back, a, deep);
            Quad(into, a + Vector3.up * high, b + Vector3.up * high, b + back + Vector3.up * high, a + back + Vector3.up * high, roof, k_Paint, lamp * 0.4f, Vector2.zero, Vector2.one, 1f);
        }

        // Books the ground for something and throws its shadow. Returns its foot on the land, or nothing if there is no room.
        Vector3? Claim(float at, int side, float gap, float wide, float deep, float high, out Vector3 face)
        {
            var across = side * (Wall(at, side) + gap);
            var foot = m_Line.Point(at, across);
            var along = m_Line.Along(at);
            face = new Vector3(along.z, 0f, -along.x).normalized * -side;
            var right = Vector3.Cross(Vector3.up, face);
            if (Open(at, side) || Stand(at, side) || Stand(at - wide / 2f, side) || Stand(at + wide / 2f, side) || Pitted(at, side, 34f))
                return null;
            foreach (var (u, v) in new[] { (-0.5f, 0f), (0.5f, 0f), (0f, 0.5f), (-0.5f, 1f), (0.5f, 1f) })
            {
                var p = foot + right * (wide * u) - face * (deep * v);
                if (Nearest(p).far < m_Line.Base + 3.2f || AtSea(p, 7f) || InLake(p, 8f))
                    return null;
            }
            var middle = foot - face * (deep / 2f);
            var reach = Mathf.Min(wide, deep) / 2f;
            foreach (var (at1, wide1) in m_Taken)
                if ((new Vector3(at1.x, 0f, at1.z) - new Vector3(middle.x, 0f, middle.z)).magnitude < wide1 + reach)
                    return null;
            m_Taken.Add((middle, reach));
            foot.y = Mathf.Min(foot.y, Land(foot) + 0.6f);
            Rise(foot - right * (wide / 2f), foot + right * (wide / 2f), foot - right * (wide / 2f) - face * deep, foot.y + high);
            return foot;
        }

        static readonly Color[] s_Plaster = { new(0.72f, 0.55f, 0.36f), new(0.78f, 0.70f, 0.56f), new(0.70f, 0.42f, 0.30f), new(0.74f, 0.62f, 0.42f), new(0.66f, 0.50f, 0.44f), new(0.80f, 0.76f, 0.68f) };
        static readonly Color[] s_Deco = { new(0.80f, 0.74f, 0.60f), new(0.52f, 0.68f, 0.66f), new(0.82f, 0.58f, 0.48f), new(0.78f, 0.77f, 0.72f), new(0.80f, 0.68f, 0.42f), new(0.62f, 0.66f, 0.76f) };
        static readonly Color[] s_Neon = { new(1f, 0.10f, 0.35f), new(0.10f, 0.75f, 1f), new(0.65f, 0.20f, 1f), new(1f, 0.55f, 0.08f), new(0.10f, 1f, 0.60f) };
        static readonly Color[] s_Boxes = { new(0.52f, 0.09f, 0.05f), new(0.06f, 0.18f, 0.42f), new(0.62f, 0.32f, 0.06f), new(0.08f, 0.30f, 0.20f), new(0.42f, 0.43f, 0.45f), new(0.55f, 0.50f, 0.40f) };
        static readonly Color s_Tiles = new(0.50f, 0.20f, 0.11f);

        void Dress()
        {
            switch (m_Style)
            {
                case CircuitStyle.Harbour: Harbour(); break;
                case CircuitStyle.Sea: Seafront(); break;
                case CircuitStyle.Temple: Temples(); break;
                case CircuitStyle.Air: Hangars(); break;
                case CircuitStyle.Lake: Shore(); break;
                case CircuitStyle.Docks: Docks(); break;
                case CircuitStyle.Desert: Fort(); break;
                case CircuitStyle.Hills: Chalets(); break;
            }
            Palms();
        }

        // Rows of something along both sides, one after another, as long as there is room.
        void Along(float every, Action<float, int> put)
        {
            foreach (var side in new[] { -1, 1 })
                for (var at = 0f; at < m_Length - every / 2f; at += every)
                    put(at, side);
        }

        void Harbour()
        {
            // Tall plastered houses close to the street and more behind, climbing the hill.
            foreach (var gap in new[] { 3.2f, 21f, 42f })
                Along(15f, (at, side) =>
                {
                    float wide = Next(11f, 14.4f), deep = Next(10f, 15f), high = Next(11f, 19f) + gap * 0.22f;
                    var color = s_Plaster[m_Random.Next(s_Plaster.Length)];
                    if (m_Random.NextDouble() < 0.08 || Covered(at) || Covered(at + 14f) || Covered(at - 14f) || Claim(at, side, gap, wide, deep, high, out var face) is not { } foot)
                        return;
                    House(foot, face, wide, deep, -6f, high, color, k_House, 0.38f, gap < 5f ? 0.45f : 0.2f, s_Tiles);
                    // Eaves, and shop fronts below under awnings.
                    House(foot + face * 0.5f, face, wide + 1f, deep + 1f, high - 0.1f, high + 0.5f, s_Tiles, k_Paint, 0.2f, 0.2f, s_Tiles);
                    if (gap > 5f)
                        return;
                    House(foot + face * 1.6f, face, wide - 2f, 1.7f, 2.9f, 3.1f, m_Random.NextDouble() < 0.5 ? new Color(0.70f, 0.12f, 0.06f) : s_Navy, k_Paint, 0.2f, 0.8f, new Color(0.80f, 0.76f, 0.66f));
                    House(foot + face * 0.06f, face, wide - 2.4f, 0.05f, 0.2f, 2.8f, new Color(0.30f, 0.20f, 0.13f), k_Window, 0.42f, 0.8f, s_Tiles);
                });
            // Boats at rest along the quay.
            Vector3 side1 = Vector3.Cross(Vector3.up, m_Way), middle = new((m_Low.x + m_High.x) / 2f, 0f, (m_Low.y + m_High.y) / 2f);
            for (var i = -9; i <= 9; i++)
            {
                var size = Next(11f, 26f);
                var p = m_Way * (m_Shore + 26f + Next(0f, 26f) + (i & 1) * 34f) + side1 * (Vector3.Dot(middle, side1) + i * 46f + Next(-9f, 9f)) + Vector3.up * m_Level;
                Boat(p, Quaternion.AngleAxis(Next(-14f, 14f), Vector3.up) * -m_Way, size);
            }
        }

        // A hull with a sharp bow, two decks and a mast.
        void Boat(Vector3 at, Vector3 ahead, float size)
        {
            var into = Town(at);
            var right = Vector3.Cross(Vector3.up, ahead);
            float wide = size * 0.125f, high = size * 0.11f;
            Color hull = m_Random.NextDouble() < 0.3 ? s_Navy : new Color(0.82f, 0.82f, 0.80f), deck = new(0.52f, 0.36f, 0.20f);
            Vector3 P(float x, float y, float z) => at + right * x + Vector3.up * y + ahead * z;
            Vector3[] rim = { P(-wide, high, -size / 2f), P(-wide * 1.05f, high, size * 0.12f), P(0f, high * 1.35f, size / 2f), P(wide * 1.05f, high, size * 0.12f), P(wide, high, -size / 2f) };
            Vector3[] keel = { P(-wide * 0.7f, -0.4f, -size * 0.48f), P(-wide * 0.7f, -0.4f, size * 0.10f), P(0f, -0.4f, size * 0.38f), P(wide * 0.7f, -0.4f, size * 0.10f), P(wide * 0.7f, -0.4f, -size * 0.48f) };
            for (var i = 0; i < 5; i++)
                Quad(into, keel[i], keel[(i + 1) % 5], rim[(i + 1) % 5], rim[i], hull, k_Paint, 0.2f, Vector2.zero, Vector2.one, 1f);
            Quad(into, rim[0], rim[1], rim[3], rim[4], deck, k_Paint, 0.2f, Vector2.zero, Vector2.one, 1f);
            Quad(into, rim[1], rim[2], rim[2], rim[3], deck, k_Paint, 0.2f, Vector2.zero, Vector2.one, 1f);
            House(P(0f, high, size * 0.10f), ahead, wide * 1.4f, size * 0.42f, 0f, size * 0.085f, new Color(0.84f, 0.84f, 0.82f), k_Window, 0.5f, 0.3f, Color.white * 0.82f, 1f);
            if (size > 16f)
                House(P(0f, high + size * 0.085f, -size * 0.01f), ahead, wide * 1.1f, size * 0.22f, 0f, size * 0.07f, new Color(0.84f, 0.84f, 0.82f), k_Window, 0.5f, 0.3f, Color.white * 0.82f, 1f);
            House(P(0f, high, -size * 0.06f), ahead, 0.16f, 0.16f, 0f, size * 0.36f, Color.white * 0.8f, k_Paint, 0.2f, 0.3f, Color.white * 0.8f, 1f);
        }

        void Seafront()
        {
            // Bombay's own Deco: five to seven floors with balconies like ship's rails, rounded towers, and names in lights.
            foreach (var gap in new[] { 4.5f, 30f })
                Along(27f, (at, side) =>
                {
                    int floors = m_Random.Next(5, 8) + (gap > 10f ? 3 : 0);
                    float wide = Next(20f, 25f), deep = Next(14f, 18f), high = floors * 3.2f + 0.8f;
                    var color = s_Deco[m_Random.Next(s_Deco.Length)];
                    var trim = Color.Lerp(color, Color.white * 0.85f, 0.6f);
                    if (Claim(at, side, gap, wide, deep, high + 3f, out var face) is not { } foot)
                        return;
                    House(foot, face, wide, deep, -4f, high, color, k_House, 0.31f, 0.4f, trim * 0.8f);
                    for (var f = 1; f <= floors; f++)
                        House(foot + face * 1.1f, face, wide * 0.78f, 1.2f, f * 3.2f - 0.25f, f * 3.2f + (f < floors ? 0.6f : 0.3f), trim, k_Paint, 0.2f, 0.5f, trim);
                    // The tower in the middle, round at the front, with lines running up it.
                    var into = Town(foot);
                    var right = Vector3.Cross(Vector3.up, face);
                    var tall = high + 4.5f;
                    for (var i = 0; i < 6; i++)
                    {
                        Vector3 Q(int k) => foot + right * (Mathf.Cos(k * Mathf.PI / 6f) * 2.3f) + face * (0.4f + Mathf.Sin(k * Mathf.PI / 6f) * 2.0f);
                        Quad(into, Q(i), Q(i + 1), Q(i + 1) + Vector3.up * tall, Q(i) + Vector3.up * tall, i % 2 == 0 ? trim : color * 0.92f, k_Paint, 0.5f, Vector2.zero, Vector2.one, 0.95f);
                    }
                    var neon = s_Neon[m_Random.Next(s_Neon.Length)];
                    if (gap < 10f)
                        House(foot + face * 2.75f, face, 0.5f, 0.12f, high * 0.45f, tall + 1.6f, neon, k_Neon, 0.2f, 1f, neon);
                });
            Boats(6);
            // The Queen's Necklace: a string of lamps along the water.
            Vector3 side1 = Vector3.Cross(Vector3.up, m_Way);
            for (var at = 0f; at < m_Length; at += 21f)
                foreach (var side in new[] { -1, 1 })
                {
                    var p = m_Line.Point(at, side * (Wall(at, side) + 5.2f));
                    if (Vector3.Dot(p, m_Way) < m_Shore - 9f || Vector3.Dot(m_Line.Middle(at), m_Way) > Vector3.Dot(p, m_Way) || Pitted(at, side, 20f) || Stand(at, side))
                        continue;
                    p.y = Land(p);
                    House(p, m_Way, 0.16f, 0.16f, 0f, 7.2f, new Color(0.16f, 0.17f, 0.18f), k_Paint, 0.2f, 0.4f, s_Steel);
                    House(p + m_Way * 0.35f, m_Way, 0.7f, 0.7f, 7.2f, 7.8f, new Color(1f, 0.78f, 0.42f), k_Neon, 0.2f, 1f, new Color(1f, 0.78f, 0.42f));
                    // The low wall people sit on.
                    House(p + m_Way * 2.4f, side1, 0.9f, 20.6f, -2f, 0.9f, new Color(0.58f, 0.56f, 0.52f), k_Paint, 0.2f, 0.4f, new Color(0.66f, 0.64f, 0.60f));
                }
        }

        void Boats(int many)
        {
            Vector3 side = Vector3.Cross(Vector3.up, m_Way), middle = new((m_Low.x + m_High.x) / 2f, 0f, (m_Low.y + m_High.y) / 2f);
            for (var i = 0; i < many; i++)
                Boat(m_Way * (m_Shore + Next(120f, 420f)) + side * (Vector3.Dot(middle, side) + (i - many / 2f) * 170f + Next(-50f, 50f)) + Vector3.up * m_Level, Quaternion.AngleAxis(Next(0f, 360f), Vector3.up) * Vector3.forward, Next(12f, 28f));
        }

        void Temples()
        {
            // Towers that narrow as they climb, floor by floor, each floor's edge set with small domes; gold on top.
            Color stone = new(0.72f, 0.52f, 0.32f), gold = new(0.85f, 0.58f, 0.16f);
            void Tower(float at, int side, float size)
            {
                if (Claim(at, side, 7f, size, size * 0.8f, size * 1.75f, out var face) is not { } foot)
                    return;
                var middle = foot - face * (size * 0.4f);
                const int floors = 8;
                var y = -3f;
                for (var f = 0; f < floors; f++)
                {
                    float w = size * Mathf.Lerp(1f, 0.30f, Mathf.Pow(f / (floors - 1f), 0.85f)), top = f == 0 ? size * 0.34f : y + size * 0.17f;
                    var color = Color.Lerp(stone, f % 2 == 0 ? new Color(0.74f, 0.36f, 0.22f) : new Color(0.80f, 0.68f, 0.48f), 0.55f);
                    House(middle + face * (w * 0.4f), face, w, w * 0.8f, y, top, color, k_House, f == 0 ? 0.14f : 0.45f, 0.35f, stone);
                    House(middle + face * (w * 0.4f + 0.35f), face, w + 0.7f, w * 0.8f + 0.7f, top - 0.35f, top + 0.05f, gold * 0.8f, k_Paint, 0.2f, 0.4f, stone);
                    var many = Mathf.Max(2, Mathf.RoundToInt(w / 2.2f));
                    for (var i = 0; i < many; i++)
                        foreach (var front in new[] { -1f, 1f })
                            Dome(middle + Vector3.Cross(Vector3.up, face) * ((i + 0.5f) / many - 0.5f) * w * 0.94f + face * (front * w * 0.37f) + Vector3.up * top, 0.52f, i % 2 == 0 ? new Color(0.20f, 0.42f, 0.40f) : new Color(0.72f, 0.30f, 0.20f));
                    y = top;
                }
                for (var i = -1; i <= 1; i++)
                    Dome(middle + Vector3.Cross(Vector3.up, face) * (i * size * 0.09f) + Vector3.up * y, size * 0.055f, gold);
            }
            for (var i = 0; i < 16; i++)
                foreach (var side in new[] { 1, -1 })
                    Tower(m_Length * (0.07f + i * 0.058f) + side * 22f, side, i % 3 == 0 ? 21f : 14f);
            // Lanterns between the trees.
            Along(23f, (at, side) =>
            {
                if (Stand(at, side) || Pitted(at, side, 20f))
                    return;
                var p = m_Line.Point(at, side * (Wall(at, side) + 2.6f));
                if (Nearest(p).far < m_Line.Base + 1f)
                    return;
                House(p, m_Line.Along(at), 0.5f, 0.5f, -1f, 1.5f, stone * 0.8f, k_Paint, 0.2f, 0.5f, stone);
                House(p + m_Line.Along(at) * 0.15f, m_Line.Along(at), 0.8f, 0.8f, 1.5f, 2.3f, new Color(1f, 0.55f, 0.18f), k_Neon, 0.2f, 1f, stone);
                House(p + m_Line.Along(at) * 0.35f, m_Line.Along(at), 1.2f, 1.2f, 2.3f, 2.5f, stone * 0.7f, k_Paint, 0.2f, 0.5f, stone * 0.7f);
            });
        }

        void Dome(Vector3 at, float size, Color color)
        {
            var into = Town(at);
            const int round = 7, rows = 3;
            Vector3 P(int i, int j)
            {
                float a = i * 2f * Mathf.PI / round, b = j / (float)rows * Mathf.PI / 2f;
                return at + new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b) * 1.35f, Mathf.Sin(a) * Mathf.Cos(b)) * size;
            }
            for (var i = 0; i < round; i++)
                for (var j = 0; j < rows; j++)
                    Quad(into, P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1), color, k_Paint, 0.35f, Vector2.zero, Vector2.one, 0.95f);
        }

        void Hangars()
        {
            // Round-roofed sheds from when it was an airfield, and the control tower.
            void Shed(float at, int side)
            {
                const float wide = 44f, deep = 34f, high = 13f;
                if (Claim(at, side, 13f, wide, deep, high, out var face) is not { } foot)
                    return;
                var into = Town(foot);
                var right = Vector3.Cross(Vector3.up, face);
                Color skin = new(0.40f, 0.44f, 0.42f), door = new(0.30f, 0.34f, 0.36f);
                const int steps = 12;
                Vector3 P(int i, float back) => foot + right * (-Mathf.Cos(i * Mathf.PI / steps) * wide / 2f) + Vector3.up * (Mathf.Sin(i * Mathf.PI / steps) * high - 0.5f) - face * back;
                for (var i = 0; i < steps; i++)
                {
                    Quad(into, P(i, 0f), P(i + 1, 0f), P(i + 1, deep), P(i, deep), skin, k_Ribs, 0.25f, Vector2.zero, new Vector2(3f, 1f), 0.95f);
                    foreach (var back in new[] { 0f, deep })
                        Quad(into, P(i, back), P(i + 1, back), foot - face * back + Vector3.down, foot - face * back + Vector3.down, door * 1.15f, k_Paint, 0.35f, Vector2.zero, Vector2.one, 0.9f);
                }
                // Sliding doors, one open on the dark.
                for (var i = 0; i < 6; i++)
                    House(foot + right * ((i - 2.5f) * 5.1f) + face * (0.25f + 0.15f * (i % 2)), face, 5f, 0.12f, -1f, 7.6f, i == 3 ? Color.black : door, k_Ribs, 0.35f, 0.4f, door);
                Quad(into, foot + right * -7f + face * 0.7f + Vector3.up * 8.4f, foot + right * 7f + face * 0.7f + Vector3.up * 8.4f, foot + right * 7f + face * 0.7f + Vector3.up * 9.9f, foot + right * -7f + face * 0.7f + Vector3.up * 9.9f, Color.white, k_Board, 0.5f, new Vector2(1f, 0.879f), new Vector2(0f, 0.996f), 0.95f);
            }
            for (var i = 0; i < 26; i++)
                Shed(m_Length * (0.04f + i * 0.036f), i % 3 == 0 ? -1 : 1);
            for (var at = 330f; at < m_Length; at += 60f)
                if (Claim(at, 1, 14f, 9f, 9f, 27f, out var face) is { } foot)
                {
                    House(foot, face, 9f, 9f, -1f, 19f, new Color(0.76f, 0.76f, 0.73f), k_House, 0.3f, 0.4f, s_Steel);
                    House(foot + face * 1.6f, face, 12.2f, 12.2f, 19f, 19.6f, s_Navy, k_Paint, 0.2f, 0.5f, s_Steel);
                    House(foot + face * 1.2f, face, 11.4f, 11.4f, 19.6f, 23.4f, new Color(0.7f, 0.72f, 0.73f), k_Window, 0.45f, 0.5f, s_Navy);
                    House(foot - face * 4f, face, 0.3f, 0.3f, 23.4f, 31f, new Color(0.70f, 0.10f, 0.06f), k_Paint, 0.2f, 0.4f, s_Steel);
                    break;
                }
        }

        void Shore()
        {
            // Wooden houses along the water, a jetty, and small sails.
            Color wood = new(0.34f, 0.17f, 0.09f), white = new(0.80f, 0.79f, 0.74f);
            Along(64f, (at, side) =>
            {
                if (Claim(at, side, 9f, 12f, 9f, 8.5f, out var face) is { } foot)
                    Gable(foot, face, 12f, 9f, 4.6f, 8.4f, m_Random.NextDouble() < 0.6 ? wood : white, new Color(0.16f, 0.17f, 0.19f));
            });
            Vector3 middle = new(m_Lake.x, m_Lake.w, m_Lake.y);
            for (var i = 0; i < 9; i++)
            {
                var p = middle + Quaternion.Euler(0f, i * 141f, 0f) * Vector3.forward * (m_Lake.z * Next(0.1f, 0.75f));
                var ahead = Quaternion.Euler(0f, Next(0f, 360f), 0f) * Vector3.forward;
                Sail(p, ahead, Next(5f, 8f));
            }
        }

        void Gable(Vector3 foot, Vector3 face, float wide, float deep, float eave, float ridge, Color wall, Color roof)
        {
            House(foot, face, wide, deep, -4f, eave, wall, k_House, 0.34f, 0.3f, roof);
            var into = Town(foot);
            Vector3 right = Vector3.Cross(Vector3.up, face), a = foot - right * (wide / 2f + 0.5f) + face * 0.6f, b = foot + right * (wide / 2f + 0.5f) + face * 0.6f, back = -face * (deep + 1.2f), up = Vector3.up * eave, top = Vector3.up * ridge;
            Quad(into, a + up, b + up, b + back * 0.5f + top, a + back * 0.5f + top, roof, k_Paint, 0.2f, Vector2.zero, Vector2.one, 1f);
            Quad(into, a + back + up, b + back + up, b + back * 0.5f + top, a + back * 0.5f + top, roof, k_Paint, 0.2f, Vector2.zero, Vector2.one, 1f);
            foreach (var end in new[] { a + right * 0.5f, b - right * 0.5f })
                Quad(into, end + up, end + back + up, end + back * 0.5f + top, end + back * 0.5f + top, wall, k_Paint, 0.2f, Vector2.zero, Vector2.one, 0.9f);
        }

        void Sail(Vector3 at, Vector3 ahead, float size)
        {
            var into = Town(at);
            var right = Vector3.Cross(Vector3.up, ahead);
            House(at + ahead * size * 0.4f, ahead, size * 0.22f, size * 0.8f, -0.2f, 0.5f, Color.white * 0.82f, k_Paint, 0.2f, 0.2f, new Color(0.5f, 0.35f, 0.2f), 1f);
            Vector3 mast = at + ahead * size * 0.08f;
            House(mast, ahead, 0.1f, 0.1f, 0f, size * 1.25f, Color.white * 0.7f, k_Paint, 0.2f, 0.2f, Color.white, 1f);
            Vector3 low = mast + Vector3.up * 0.9f, tip = mast + Vector3.up * size * 1.2f, end = low - ahead * size * 0.45f + right * size * 0.10f, bow = low + ahead * size * 0.36f + right * size * 0.06f;
            Quad(into, low, end, tip, tip, m_Random.NextDouble() < 0.3 ? new Color(0.85f, 0.24f, 0.10f) : Color.white * 0.86f, k_Paint, 0.2f, Vector2.zero, Vector2.one, 1f);
            Quad(into, low, bow, tip, tip, Color.white * 0.84f, k_Paint, 0.2f, Vector2.zero, Vector2.one, 1f);
        }

        void Docks()
        {
            // Containers in stacks by the wall, glass towers edged in light behind, and cranes over the water.
            Along(13.4f, (at, side) =>
            {
                if (NatureKit.Fbm(at * 0.011f + side * 17f, 5f, 3) < 0.46f)
                    return;
                var high = m_Random.Next(2, 5);
                if (Claim(at, side, 2.4f, 12.2f, 2.5f, high * 2.6f, out var face) is not { } foot)
                    return;
                for (var i = 0; i < high; i++)
                {
                    var color = s_Boxes[m_Random.Next(s_Boxes.Length)];
                    House(foot, face, 12.2f, 2.44f, i * 2.6f + (i == 0 ? -1f : 0f), i * 2.6f + 2.55f, color, k_Ribs, 1.6f, 0.75f, color);
                }
            });
            foreach (var gap in new[] { 8f, 36f, 70f })
                Along(31f, (at, side) =>
                {
                    float wide = Next(17f, 27f), deep = Next(17f, 24f), high = Next(26f, 60f) + gap * 0.7f;
                    if (Claim(at, side, gap, wide, deep, high, out var face) is not { } foot)
                        return;
                    var glass = Color.Lerp(new Color(0.20f, 0.24f, 0.30f), new Color(0.34f, 0.30f, 0.34f), Next(0f, 1f));
                    House(foot, face, wide, deep, -3f, high, glass, k_Window, 0.46f, 0.2f, new Color(0.14f, 0.15f, 0.17f));
                    var right = Vector3.Cross(Vector3.up, face);
                    var neon = s_Neon[m_Random.Next(s_Neon.Length)];
                    foreach (var x in new[] { -0.5f, 0.5f })
                        House(foot + right * (wide * x) + face * 0.18f, face, 0.36f, 0.36f, 3f, high + 0.4f, neon, k_Neon, 0.2f, 1f, neon);
                    House(foot + face * 0.18f, face, wide, 0.3f, high, high + 0.45f, neon, k_Neon, 0.2f, 1f, neon);
                    // A lit sign, low enough to read.
                    if (gap > 40f)
                        return;
                    Vector3 sign = foot + face * 0.4f + Vector3.up * 13f, half = right * (wide * 0.42f), up = Vector3.up * 2.2f;
                    var v = 1f - (m_Random.Next(5) + 1f) / 8f;
                    Quad(Town(foot), sign + half, sign - half, sign - half + up, sign + half + up, Color.white, k_Board, 1.3f, new Vector2(0f, v + 0.004f), new Vector2(1f, v + 0.121f), 0.9f);
                });
            Vector3 along = Vector3.Cross(Vector3.up, m_Way), middle = new((m_Low.x + m_High.x) / 2f, 0f, (m_Low.y + m_High.y) / 2f);
            for (var i = -3; i <= 3; i++)
            {
                var p = m_Way * (m_Shore + 10f) + along * (Vector3.Dot(middle, along) + i * 95f) + Vector3.up * m_Level;
                var color = i % 2 == 0 ? new Color(0.62f, 0.13f, 0.06f) : new Color(0.08f, 0.24f, 0.46f);
                foreach (var x in new[] { -8f, 8f })
                    foreach (var z in new[] { 0f, 16f })
                        House(p + along * x + m_Way * z, m_Way, 1.3f, 1.3f, -3f, 42f, color, k_Paint, 0.2f, 0.3f, color);
                House(p + m_Way * 52f, m_Way, 3f, 76f, 38f, 40.6f, color, k_Paint, 0.2f, 0.3f, color);
                House(p + m_Way * 9f, m_Way, 17.5f, 1.3f, 24f, 25.4f, color, k_Paint, 0.2f, 0.3f, color);
                House(p + m_Way * 2f, m_Way, 1.2f, 1.2f, 42f, 58f, color, k_Paint, 0.2f, 0.3f, color);
                House(p + m_Way * 24f, m_Way, 0.7f, 0.7f, 40.7f, 41.4f, new Color(1f, 0.12f, 0.06f), k_Neon, 0.2f, 1f, color);
            }
        }

        void Fort()
        {
            // A sandstone fort with a wall that steps along the dunes, and white tents.
            Color sand = new(0.66f, 0.44f, 0.26f);
            for (var i = 0; i < 26; i++)
            {
                var at = m_Length * 0.30f + i * 14f;
                foreach (var side in new[] { -1, 1 })
                    if (Claim(at, side, 40f, 14.2f, 5f, 10f, out var face) is { } foot)
                    {
                        var tower = i % 5 == 0;
                        float wide = tower ? 9f : 14.4f, high = tower ? 17f : 10f;
                        House(foot + face * (tower ? 2f : 0f), face, wide, tower ? 9f : 5f, -12f, high, sand * (tower ? 1.06f : 0.96f), tower ? k_House : k_Paint, 0.18f, 0.3f, sand);
                        for (var k = 0; k < (tower ? 4 : 6); k++)
                            House(foot + face * (tower ? 2f : 0f) + Vector3.Cross(Vector3.up, face) * ((k + 0.5f) / (tower ? 4 : 6) - 0.5f) * wide, face, wide / (tower ? 7f : 11f), 0.9f, high, high + 1.5f, sand, k_Paint, 0.2f, 0.3f, sand);
                    }
            }
            Along(38f, (at, side) =>
            {
                if (NatureKit.Fbm(at * 0.004f + side * 23f, 8f, 3) < 0.52f || Claim(at, side, 8f, 9f, 9f, 5.2f, out var face) is not { } foot)
                    return;
                var into = Town(foot);
                Vector3 right = Vector3.Cross(Vector3.up, face), middle = foot - face * 4.5f, top = middle + Vector3.up * 5.6f;
                Vector3[] eave = { foot - right * 4.5f, foot + right * 4.5f, foot + right * 4.5f - face * 9f, foot - right * 4.5f - face * 9f };
                for (var i = 0; i < 4; i++)
                {
                    Vector3 a = eave[i], b = eave[(i + 1) % 4], up = Vector3.up * 2.4f;
                    // Cloth hangs in a curve from the pole.
                    Vector3 a1 = Vector3.Lerp(a + up, top, 0.45f) - Vector3.up * 0.55f, b1 = Vector3.Lerp(b + up, top, 0.45f) - Vector3.up * 0.55f;
                    Quad(into, a + up, b + up, b1, a1, Color.white * 0.84f, k_Paint, 0.5f, Vector2.zero, Vector2.one, 1f);
                    Quad(into, a1, b1, top, top, Color.white * 0.80f, k_Paint, 0.5f, Vector2.zero, Vector2.one, 1f);
                    Quad(into, a + up * 0.86f, b + up * 0.86f, b + up, a + up, new Color(0.70f, 0.14f, 0.07f), k_Paint, 0.6f, Vector2.zero, Vector2.one, 1f);
                    House(a, face, 0.12f, 0.12f, -2f, 2.4f, s_Steel, k_Paint, 0.2f, 0.5f, s_Steel);
                }
            });
        }

        // Timber houses in the clearings.
        void Chalets() => Along(118f, (at, side) =>
        {
            if (Claim(at, side, 13f, 13f, 10f, 9f, out var face) is { } foot)
                Gable(foot, face, 13f, 10f, 4.8f, 9.6f, m_Random.NextDouble() < 0.5 ? new Color(0.30f, 0.16f, 0.08f) : new Color(0.74f, 0.70f, 0.62f), new Color(0.24f, 0.09f, 0.06f));
        });

        // A palm light enough to plant two hundred of: nine fronds of four pieces, folded along the middle.
        void Palms()
        {
            if (m_Look.Palms <= 0f)
                return;
            Along(m_Look.Palms, (at, side) =>
            {
                if (Stand(at, side) || Pitted(at, side, 24f) || Covered(at) || Covered(at + 8f) || Covered(at - 8f))
                    return;
                var many = m_Style == CircuitStyle.Desert ? m_Random.Next(2, 6) : 1;
                for (var i = 0; i < many; i++)
                {
                    var p = m_Line.Point(at + (many > 1 ? Next(-9f, 9f) : 0f), side * (Wall(at, side) + (many > 1 ? Next(5f, 22f) : 2.1f)));
                    if (Nearest(p).far < m_Line.Base + 1.2f || AtSea(p, 6f))
                        continue;
                    p.y = Land(p);
                    Palm(p, Next(7.5f, 12f));
                }
            });
        }

        void Palm(Vector3 foot, float high)
        {
            var into = Town(foot);
            var lean = Quaternion.Euler(0f, Next(0f, 360f), 0f) * Vector3.forward * Next(0.3f, 1.4f);
            Vector3 Trunk(float t) => foot + Vector3.up * (high * t - 0.4f) + lean * (t * t);
            const int sides = 5, rings = 5;
            for (var r = 0; r < rings; r++)
                for (var i = 0; i < sides; i++)
                {
                    Vector3 P(int k, int row) => Trunk(row / (float)rings) + Quaternion.Euler(0f, k * 360f / sides, 0f) * Vector3.forward * Mathf.Lerp(0.24f, 0.12f, row / (float)rings);
                    Quad(into, P(i, r), P(i + 1, r), P(i + 1, r + 1), P(i, r + 1), new Color(0.27f, 0.22f, 0.17f) * (r % 2 == 0 ? 1f : 0.82f), k_Paint, 0.4f, Vector2.zero, Vector2.one, 0.9f);
                }
            var crown = Trunk(1f);
            const int fronds = 11, parts = 4;
            for (var f = 0; f < fronds; f++)
            {
                var way = Quaternion.Euler(0f, f * 137.5f + Next(-10f, 10f), 0f) * Vector3.forward;
                var across = Vector3.Cross(Vector3.up, way);
                float reach = high * 0.10f + Next(1.9f, 2.7f), lift = Mathf.Lerp(1.5f, -0.1f, f / (fronds - 1f));
                Vector3 Spine(float t) => crown + way * (reach * Mathf.Sin(t * 1.35f)) + Vector3.up * (lift * t * 1.4f - reach * 0.85f * t * t * t);
                var green = Color.Lerp(new Color(0.10f, 0.19f, 0.045f), new Color(0.22f, 0.22f, 0.07f), f / (float)fronds) * Next(0.85f, 1.15f);
                for (var k = 0; k < parts; k++)
                {
                    float a = k / (float)parts, b = (k + 1f) / parts;
                    float Wide(float t) => 0.52f * Mathf.Sin(Mathf.Lerp(0.35f, 3.05f, t));
                    foreach (var side in new[] { -1f, 1f })
                        Quad(into, Spine(a), Spine(b), Spine(b) + (across * side - Vector3.up * 0.55f) * Wide(b), Spine(a) + (across * side - Vector3.up * 0.55f) * Wide(a), green * (side > 0f ? 1f : 0.86f), k_Paint, 0.4f, Vector2.zero, Vector2.one, 0.95f);
                }
            }
            var key = (Mathf.FloorToInt(foot.x / 24f), Mathf.FloorToInt(foot.z / 24f));
            if (!m_Near.TryGetValue(key, out var list))
                m_Near[key] = list = new List<Tree>();
            // For its shadow only.
            list.Add(new Tree { Foot = foot + Vector3.up * (high * 0.45f), Size = high * 0.9f, Kind = 0 });
        }
    }
}
