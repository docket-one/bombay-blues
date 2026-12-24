using System.Collections.Generic;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // A Drone Racer stage, in metres (street and sea at y = 0): the racing line, the gates on it, and every
    // solid thing. The scene's builder draws exactly these walls and the race collides
    // with them, so what you see is what you hit. Made from numbers alone: the same place every time.
    // Gates come at the pace of real races (docs/references/drone-racing.md): one about every 1.2 s, with a
    // light hoop, which isn't scored, halfway to each.
    public sealed class DroneCourse
    {
        // Midnight Monsoon: towers, a tunnel and a sea bridge in the rain. Kite Day: a sunny old town flown
        // like parkour, over its roofs, down a market lane, through a half-built block and round a crane.
        // The Old Works: a derelict coal plant flown for stunt points, down inside its cooling tower.
        public enum Stage { MidnightMonsoon, KiteDay, OldWorks }
        // Round is a silo or chimney (solid as a box just inside it). Shell and Leg are the cooling tower's.
        public enum Kind { Tower, Concrete, Tunnel, Frame, Hut, Tank, Plank, Crane, Old, Steel, Round, Shell, Leg, Wagon }

        // A solid block, turned about the vertical.
        public struct Wall
        {
            public Vector3 Centre, Half;
            public float Yaw;
            public Kind Kind;
            public float Seed;
        }

        public struct Gate
        {
            public Vector3 Centre, Forward;
            public float At;
            // Worth points for whoever goes through it in the middle of a stunt.
            public bool Stunt;
        }

        public const float GateRadius = 4.6f;
        const float k_Step = 2f;
        // South of here the city ends and the sea begins.
        public float Shore { get; }
        public Stage Place { get; }

        static readonly Vector3[] s_Monsoon =
        {
            // The boulevard, under the metro, then up the tower quarter.
            new(0f, 6f, 0f), new(0f, 6f, 90f), new(12f, 8f, 180f), new(62f, 15f, 246f), new(140f, 32f, 268f), new(204f, 62f, 232f),
            // Over the crown, and straight down the far face.
            new(224f, 94f, 166f), new(221f, 82f, 122f), new(214f, 42f, 74f), new(206f, 12f, 32f),
            // The tunnel, out over the sea and along the bridge.
            new(194f, 7f, -20f), new(176f, 7f, -92f), new(134f, 11f, -176f), new(60f, 17f, -222f), new(-40f, 15f, -230f), new(-122f, 22f, -196f),
            // Inland through the tower with the hole in it, and a hairpin home.
            new(-168f, 32f, -122f), new(-154f, 24f, -44f), new(-100f, 13f, -6f), new(-56f, 9f, -46f), new(-18f, 7f, -64f),
        };

        static readonly Vector3[] s_Kites =
        {
            // Skimming the roofs, then down into the market lane.
            new(0f, 25f, 0f), new(0f, 24f, 80f), new(18f, 21f, 146f), new(68f, 11f, 186f), new(130f, 8f, 180f), new(182f, 10f, 134f),
            // Up out of it, through the open floor of a half-built block, and down to the waterfront.
            new(198f, 27f, 70f), new(192f, 40f, 8f), new(160f, 31f, -56f), new(104f, 14f, -104f), new(40f, 9f, -140f), new(-34f, 11f, -150f),
            // Up round the crane, over the top, and a hairpin home between the houses.
            new(-100f, 26f, -122f), new(-138f, 46f, -62f), new(-140f, 50f, 6f), new(-134f, 33f, 70f), new(-98f, 21f, 112f), new(-58f, 17f, 74f), new(-52f, 15f, 6f), new(-28f, 20f, -58f),
        };

        static readonly Vector3[] s_Works =
        {
            // Through the washing hall, up between the silos.
            new(0f, 9f, 10f), new(0f, 9f, 70f), new(2f, 11f, 136f), new(28f, 21f, 184f), new(80f, 32f, 197f), new(130f, 48f, 164f),
            // Over the lip of the cooling tower, down inside it, and out between its legs.
            new(150f, 64f, 106f), new(150f, 64f, 68f), new(150f, 32f, 32f), new(149f, 8f, 0f), new(138f, 7f, -52f),
            // Down the rail yard between wagons, past the chimneys, through the block that fell in.
            new(94f, 7f, -98f), new(34f, 9f, -112f), new(-36f, 20f, -104f), new(-84f, 33f, -58f), new(-98f, 31f, 6f), new(-92f, 19f, 72f),
            new(-68f, 13f, 112f), new(-50f, 12f, 70f), new(-50f, 11f, 6f), new(-34f, 10f, -46f), new(-8f, 9f, -40f),
        };

        // The cooling tower: middle, and its outline as radius and height.
        public static readonly Vector3 Cooling = new(150f, 0f, 36f);
        public static readonly Vector2[] CoolingShape = { new(37f, 14f), new(33f, 20f), new(29f, 27f), new(26f, 34f), new(24.6f, 41f), new(24.8f, 47f), new(26f, 53f) };

        public bool Stunts => Place == Stage.OldWorks;

        readonly Vector3[] m_Points;

        readonly List<Vector3> m_Path = new();
        readonly List<Vector3> m_Tangent = new();
        public readonly List<Gate> Gates = new();
        public readonly List<Gate> Hoops = new();
        public readonly List<Wall> Walls = new();
        public float Length { get; }

        public DroneCourse(Stage stage = Stage.MidnightMonsoon)
        {
            Place = stage;
            m_Points = stage == Stage.OldWorks ? s_Works : stage == Stage.KiteDay ? s_Kites : s_Monsoon;
            // No sea near the works.
            Shore = stage == Stage.OldWorks ? -9999f : stage == Stage.KiteDay ? -172f : -150f;
            // Evenly spaced points along a smooth closed curve through the numbers above.
            var fine = new List<Vector3>();
            for (var i = 0; i < m_Points.Length; i++)
            {
                for (var k = 0; k < 60; k++)
                    fine.Add(Curve(i, k / 60f));
            }
            var total = 0f;
            for (var i = 0; i < fine.Count; i++)
                total += Vector3.Distance(fine[i], fine[(i + 1) % fine.Count]);
            var count = Mathf.RoundToInt(total / k_Step);
            var each = total / count;
            float walked = 0f, next = 0f;
            for (var i = 0; i < fine.Count && m_Path.Count < count; i++)
            {
                var a = fine[i];
                var b = fine[(i + 1) % fine.Count];
                var part = Vector3.Distance(a, b);
                while (next <= walked + part && m_Path.Count < count)
                {
                    m_Path.Add(Vector3.Lerp(a, b, (next - walked) / part));
                    next += each;
                }
                walked += part;
            }
            Length = m_Path.Count * k_Step;
            for (var i = 0; i < m_Path.Count; i++)
                m_Tangent.Add((m_Path[(i + 1) % m_Path.Count] - m_Path[(i + m_Path.Count - 1) % m_Path.Count]).normalized);

            Measure();
            var gates = Mathf.RoundToInt(Length / 36f);
            for (var i = 0; i < gates; i++)
            {
                // The last is the finish line, at the start of the boulevard.
                var at = (i + 1f) / gates * Length;
                Gates.Add(new Gate { Centre = Point(at), Forward = Along(at), At = at, Stunt = stage == Stage.OldWorks && i % 3 == 1 });
            }
            if (stage == Stage.KiteDay)
                Town();
            else if (stage == Stage.OldWorks)
                Works();
            else
                City();
            for (var i = 0; i < gates; i++)
            {
                var at = (i + 0.5f) / gates * Length;
                var hoop = new Gate { Centre = Point(at), Forward = Along(at), At = at };
                if (Fits(hoop, HoopRadius + 0.2f))
                    Hoops.Add(hoop);
            }
        }

        public const float HoopRadius = 5f;

        bool Fits(Gate gate, float radius)
        {
            var across = Vector3.Cross(Vector3.up, gate.Forward).normalized;
            var up = Vector3.Cross(gate.Forward, across);
            for (var a = 0; a < 12; a++)
                if (Clear(gate.Centre + (across * Mathf.Cos(a * Mathf.PI / 6f) + up * Mathf.Sin(a * Mathf.PI / 6f)) * radius, 0.05f, out _) < 0f)
                    return false;
            return true;
        }

        Vector3 Curve(int i, float t)
        {
            var n = m_Points.Length;
            Vector3 a = m_Points[(i + n - 1) % n], b = m_Points[i], c = m_Points[(i + 1) % n], d = m_Points[(i + 2) % n];
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
        }

        // The middle of the place, and how far out there is something to fly round: freestyle turns back there.
        public Vector3 Middle { get; private set; }
        public float Reach { get; private set; }

        void Measure()
        {
            var low = m_Path[0];
            var high = m_Path[0];
            foreach (var p in m_Path)
                (low, high) = (Vector3.Min(low, p), Vector3.Max(high, p));
            Middle = new Vector3((low.x + high.x) / 2f, 0f, (low.z + high.z) / 2f);
            Reach = new Vector2(high.x - low.x, high.z - low.z).magnitude / 2f + 40f;
        }

        public Vector3 Point(float at) => Sample(m_Path, at);

        public Vector3 Along(float at) => Sample(m_Tangent, at).normalized;

        static Vector3 Sample(List<Vector3> list, float at)
        {
            var f = Mathf.Repeat(at / k_Step, list.Count);
            var i = Mathf.Min((int)f, list.Count - 1);
            return Vector3.Lerp(list[i], list[(i + 1) % list.Count], f - i);
        }

        // How far round the lap the nearest part of the line is, looking only near where it last was.
        public float Nearest(Vector3 p, float last, float within = 40f)
        {
            float best = float.MaxValue, at = last;
            for (var d = -within; d <= within; d += k_Step)
            {
                var far = (Point(last + d) - p).sqrMagnitude;
                if (far < best)
                    (best, at) = (far, last + d);
            }
            return Mathf.Repeat(at, Length);
        }

        // ---- The city ----

        void City()
        {
            var random = new System.Random(26);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());

            // The metro viaduct over the boulevard, on piers that miss the line.
            Walls.Add(new Wall { Centre = new Vector3(0f, 16.5f, 150f), Half = new Vector3(330f, 1.2f, 5f), Kind = Kind.Concrete });
            for (var x = -315f; x <= 320f; x += 30f)
                Walls.Add(new Wall { Centre = new Vector3(x, 7.6f, 150f), Half = new Vector3(1.3f, 7.7f, 1.6f), Kind = Kind.Concrete });

            // The tunnel follows the line.
            for (var at = At(10) + 6f; at < At(11) - 4f; at += 9f)
                Bay(at, 4.8f, 7.6f, 14f, 0.8f, Kind.Tunnel);
            // The bridge: a deck under the line and two pylons round it.
            for (var at = At(12) + 30f; at < At(15) - 20f; at += 11f)
            {
                var p = Point(at);
                Walls.Add(new Wall { Centre = new Vector3(p.x, 5f, p.z), Half = new Vector3(9f, 0.6f, 6.2f), Yaw = Facing(at), Kind = Kind.Concrete });
            }
            foreach (var at in Pylons())
                Bay(at, 1.6f, 11.5f, 0f, 1.6f, Kind.Frame, 78f);
            // The tower with a hole through it: two halves, and the floors above.
            {
                var at = At(17);
                var p = Point(at);
                var turn = Quaternion.Euler(0f, Facing(at), 0f);
                foreach (var side in new[] { -1f, 1f })
                    Walls.Add(new Wall { Centre = new Vector3(p.x, 43f, p.z) + turn * new Vector3(side * 17f, 0f, 0f), Half = new Vector3(8f, 43f, 10f), Yaw = Facing(at), Kind = Kind.Tower, Seed = 0.31f });
                Walls.Add(new Wall { Centre = new Vector3(p.x, (p.y + 9f + 86f) / 2f, p.z), Half = new Vector3(9f, (86f - p.y - 9f) / 2f, 10f), Yaw = Facing(at), Kind = Kind.Tower, Seed = 0.31f });
                Walls.Add(new Wall { Centre = new Vector3(p.x, (p.y - 9f) / 2f, p.z), Half = new Vector3(9f, (p.y - 9f) / 2f, 10f), Yaw = Facing(at), Kind = Kind.Tower, Seed = 0.31f });
            }

            // Blocks of towers, lower where the line passes over them and none where it passes through.
            for (var gx = -9; gx <= 9; gx++)
            {
                for (var gz = -3; gz <= 11; gz++)
                {
                    var half = new Vector3(Next(8.5f, 12.5f), 0f, Next(8.5f, 12.5f));
                    var centre = new Vector3(gx * 37f + 18.5f + Next(-2f, 2f), 0f, gz * 37f - 14f + Next(-2f, 2f));
                    var tall = Mathf.Lerp(24f, 128f, Mathf.Pow(Next(0f, 1f), 1.7f)) + (Mathf.Abs(gx - 5) < 3 && gz > 2 && gz < 7 ? 22f : 0f);
                    var seed = Next(0f, 1f);
                    if (centre.z - half.z < Shore + 12f || Mathf.Abs(centre.z - 150f) < half.z + 8f)
                        continue;
                    var limit = tall;
                    foreach (var p in m_Path)
                    {
                        if (Mathf.Abs(p.x - centre.x) < half.x + 9.5f && Mathf.Abs(p.z - centre.z) < half.z + 9.5f)
                            limit = Mathf.Min(limit, p.y - 10f);
                    }
                    foreach (var wall in Walls)
                    {
                        var reach = new Vector2(wall.Half.x, wall.Half.z).magnitude;
                        if (wall.Half.x < 100f && Mathf.Abs(wall.Centre.x - centre.x) < reach + half.x + 1f && Mathf.Abs(wall.Centre.z - centre.z) < reach + half.z + 1f)
                            limit = 0f;
                    }
                    if (limit < 7f)
                        continue;
                    half.y = limit / 2f;
                    centre.y = half.y;
                    Walls.Add(new Wall { Centre = centre, Half = half, Kind = Kind.Tower, Seed = seed });
                    // A narrower top on the tall ones.
                    if (limit > 60f && limit == tall)
                        Walls.Add(new Wall { Centre = new Vector3(centre.x, limit + 7f, centre.z), Half = new Vector3(half.x * 0.62f, 7f, half.z * 0.62f), Kind = Kind.Tower, Seed = seed });
                }
            }
        }

        public float[] Pylons() => new[] { At(13) + 6f, At(15) - 34f };

        // ---- Kite Day ----

        void Town()
        {
            var random = new System.Random(41);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());

            // The half-built block: bare floors on columns, the line through the open one.
            {
                var at = At(7);
                var p = Point(at);
                var turn = Quaternion.Euler(0f, Facing(at), 0f);
                foreach (var y in new[] { 6f, 12f, 18f, 24f, 30f, p.y - 6.4f, p.y + 6.4f, p.y + 12f, p.y + 18f })
                    Walls.Add(new Wall { Centre = new Vector3(p.x, y, p.z), Half = new Vector3(12f, 0.35f, 13f), Yaw = Facing(at), Kind = Kind.Concrete });
                foreach (var x in new[] { -10.5f, 10.5f })
                    foreach (var z in new[] { -11.5f, 0f, 11.5f })
                        Walls.Add(new Wall { Centre = new Vector3(p.x, (p.y + 20f) / 2f, p.z) + turn * new Vector3(x, 0f, z), Half = new Vector3(0.45f, (p.y + 20f) / 2f, 0.45f), Yaw = Facing(at), Kind = Kind.Concrete });
            }
            // Footbridges and planks over the lanes.
            foreach (var at in new[] { At(3) + 14f, At(4) - 12f, At(4) + 26f, At(5) - 8f, At(17) + 6f, At(18) - 8f, At(18) + 26f })
            {
                var p = Point(at);
                Walls.Add(new Wall { Centre = new Vector3(p.x, p.y + 6.6f, p.z), Half = new Vector3(10.5f, 0.22f, 1.3f), Yaw = Facing(at), Kind = Kind.Plank });
            }
            // The crane: its mast beside the line and its arm over it; and two more off the course.
            foreach (var (x, z, tall, yaw, kind) in new[] { (0f, 0f, 74f, 0f, 1), (118f, 40f, 66f, 40f, 0), (-60f, -76f, 58f, -65f, 0) })
            {
                var foot = new Vector3(x, 0f, z);
                var turn = yaw;
                if (kind == 1)
                {
                    var at = At(13) + 10f;
                    turn = Facing(at);
                    foot = Point(at) + Quaternion.Euler(0f, turn, 0f) * Vector3.right * 8.5f;
                }
                Walls.Add(new Wall { Centre = new Vector3(foot.x, tall / 2f, foot.z), Half = new Vector3(1.1f, tall / 2f, 1.1f), Yaw = turn, Kind = Kind.Crane });
                var arm = new Vector3(foot.x, tall + 1f, foot.z) + Quaternion.Euler(0f, turn, 0f) * Vector3.left * 14f;
                Walls.Add(new Wall { Centre = arm, Half = new Vector3(27f, 0.9f, 0.9f), Yaw = turn, Kind = Kind.Crane });
            }

            var special = Walls.Count;
            // The old town: narrow houses close to the line wherever it runs, cut back to let it by.
            for (var gx = -21; gx <= 24; gx++)
            {
                for (var gz = -13; gz <= 22; gz++)
                {
                    var half = new Vector3(Next(6.2f, 7.4f), 0f, Next(6.2f, 7.4f));
                    var centre = new Vector3(gx * 15f + Mathf.Floor(gx / 5f) * 6f + 4f, 0f, gz * 15f + Mathf.Floor(gz / 6f) * 6f + 4f);
                    var tall = Mathf.Lerp(9f, 21f, Next(0f, 1f));
                    // Now and then something taller, and a newer town far off.
                    if (Next(0f, 1f) > 0.93f || (centre.magnitude > 260f && Next(0f, 1f) > 0.6f))
                        tall += Next(14f, 34f);
                    var seed = Next(0f, 1f);
                    if (centre.z - half.z < Shore + 16f)
                        continue;
                    var limit = Limit(centre, half);
                    if (limit < 8f)
                    {
                        // Cut one side back until the line gets by: the least that does.
                        var best = float.MaxValue;
                        var (c, h) = (centre, half);
                        foreach (var side in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                        {
                            for (var cut = 1f; cut <= 4f && cut < best; cut += 0.5f)
                            {
                                var trial = half - new Vector3(Mathf.Abs(side.x), 0f, Mathf.Abs(side.z)) * cut;
                                if (Limit(centre + side * cut, trial) < 8f)
                                    continue;
                                (best, c, h) = (cut, centre + side * cut, trial);
                            }
                        }
                        (centre, half) = (c, h);
                        limit = Limit(centre, half);
                    }
                    for (var i = 0; i < special; i++)
                    {
                        var wall = Walls[i];
                        if (wall.Kind == Kind.Plank || wall.Centre.y > 60f)
                            continue;
                        var reach = Mathf.Max(wall.Half.x, wall.Half.z) + 1f;
                        if (Mathf.Abs(wall.Centre.x - centre.x) < reach + half.x && Mathf.Abs(wall.Centre.z - centre.z) < reach + half.z)
                            limit = 0f;
                    }
                    tall = Mathf.Min(tall, limit);
                    if (tall < 4f)
                        continue;
                    half.y = tall / 2f;
                    centre.y = half.y;
                    Walls.Add(new Wall { Centre = centre, Half = half, Kind = Kind.Tower, Seed = seed });
                    // On the roofs you pass: stair huts and water tanks, the parkour of it.
                    if (Far(centre) > 60f)
                        continue;
                    for (var i = 0; i < 3; i++)
                    {
                        var hut = i == 0;
                        var size = hut ? new Vector3(1.7f, 1.4f, 2.2f) : new Vector3(0.95f, 1.5f, 0.95f);
                        var place = new Vector3(centre.x + Next(-1f, 1f) * (half.x - size.x - 0.6f), tall - 0.8f + size.y, centre.z + Next(-1f, 1f) * (half.z - size.z - 0.6f));
                        if (Next(0f, 1f) > (hut ? 0.62f : 0.55f) || half.x < 3f || half.z < 3f || !Wide(place, size, 5.4f))
                            continue;
                        Walls.Add(new Wall { Centre = place, Half = size, Kind = hut ? Kind.Hut : Kind.Tank, Seed = Next(0f, 1f) });
                    }
                }
            }
        }

        // ---- The Old Works ----

        void Works()
        {
            void Add(float x, float y, float z, float hx, float hy, float hz, Kind kind = Kind.Old, float yaw = 0f, float seed = 0.5f) =>
                Walls.Add(new Wall { Centre = new Vector3(x, y, z), Half = new Vector3(hx, hy, hz), Kind = kind, Yaw = yaw, Seed = seed });
            var random = new System.Random(63);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());

            // The washing hall, z 18 to 122: end walls with the middle knocked out, sides of piers and sills
            // with every window gone, trusses and what is left of the roof.
            foreach (var z in new[] { 18f, 122f })
            {
                foreach (var side in new[] { -1f, 1f })
                    Add(side * 13f, 12f, z, 4f, 12f, 0.6f);
                Add(0f, 21f, z, 9f, 3f, 0.6f);
            }
            for (var i = 0; i <= 13; i++)
            {
                var z = 18f + i * 8f;
                foreach (var side in new[] { -1f, 1f })
                {
                    Add(side * 16.4f, 12f, z, 0.6f, 12f, 0.7f);
                    if (i < 13)
                    {
                        Add(side * 16.4f, 1.2f, z + 4f, 0.35f, 1.2f, 3.4f);
                        Add(side * 16.4f, 11.6f, z + 4f, 0.4f, 0.8f, 3.4f);
                        Add(side * 16.4f, 22.8f, z + 4f, 0.4f, 1.2f, 3.4f);
                    }
                    if (i is > 0 and < 13 && i % 2 == 0)
                        Add(side * 8.6f, 9.5f, z, 0.45f, 9.5f, 0.45f, Kind.Steel);
                }
                if (i is > 0 and < 13)
                    Add(0f, 19.4f, z, 16f, 0.45f, 0.3f, Kind.Steel);
                // Roof slabs, half of them fallen in.
                if (i < 13)
                    foreach (var side in new[] { -1f, 1f })
                        if (Next(0f, 1f) < 0.55f)
                            Add(side * 8.2f, 24.2f, z + 4f, 8.1f, 0.25f, 3.9f);
            }
            // Machines left along its sides.
            for (var i = 0; i < 9; i++)
                Add((i % 2 == 0 ? -1f : 1f) * Next(11.8f, 13f), Next(1.2f, 2.4f), 28f + i * 10.4f, Next(1f, 1.8f), 2.4f, Next(1.4f, 3f), Kind.Steel);

            // Silos either side of the climb, and a row beyond.
            {
                var at = At(4);
                var p = Point(at);
                var turn = Quaternion.Euler(0f, Facing(at), 0f);
                foreach (var side in new[] { -1f, 1f })
                    for (var i = 0; i < 3; i++)
                    {
                        var c = p + turn * new Vector3(side * (15f + i * 17f), 0f, side * 3f);
                        Add(c.x, 23f, c.z, 7.6f, 23f, 7.6f, Kind.Round, Facing(at));
                    }
                // The belt gallery over them.
                Add(p.x, p.y + 17f, p.z, 60f, 1.8f, 2f, Kind.Steel, Facing(at));
            }

            // The cooling tower: rings of blocks under a smooth skin, a gap at the foot where the legs are.
            const int around = 24;
            for (var ring = 0; ring + 1 < CoolingShape.Length; ring++)
            {
                var r = (CoolingShape[ring].x + CoolingShape[ring + 1].x) / 2f;
                float low = CoolingShape[ring].y, high = CoolingShape[ring + 1].y;
                for (var a = 0; a < around; a++)
                {
                    var yaw = a * 360f / around;
                    var c = Cooling + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * r;
                    Add(c.x, (low + high) / 2f, c.z, r * Mathf.Tan(Mathf.PI / around) + 0.1f, (high - low) / 2f, 0.7f, Kind.Shell, yaw);
                }
            }
            for (var a = 0; a < around; a++)
            {
                var yaw = (a + 0.5f) * 360f / around;
                // The ones on the way out are gone.
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, 180f)) < 22f)
                    continue;
                var c = Cooling + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 38f;
                Add(c.x, 7f, c.z, 0.7f, 7f, 0.7f, Kind.Leg, yaw);
            }

            // Wagons standing in the yard, and pipe bridges over it.
            for (var at = At(10) + 6f; at < At(12) + 26f; at += 15f)
            {
                var p = Point(at);
                var turn = Quaternion.Euler(0f, Facing(at), 0f);
                foreach (var side in new[] { -1f, 1f })
                {
                    if (Next(0f, 1f) < 0.18f)
                        continue;
                    var c = p + turn * new Vector3(side * 7.4f, 0f, 0f);
                    Add(c.x, 2.1f, c.z, 1.6f, 2.1f, 6.2f, Kind.Wagon, Facing(at) + Next(-3f, 3f), Next(0f, 1f));
                }
            }
            foreach (var at in new[] { At(11) - 18f, At(12) - 4f, At(12) + 40f })
            {
                var p = Point(at);
                var turn = Quaternion.Euler(0f, Facing(at), 0f);
                Add(p.x, p.y + 8.8f, p.z, 17f, 0.9f, 1.5f, Kind.Steel, Facing(at));
                foreach (var side in new[] { -1f, 1f })
                {
                    var c = p + turn * new Vector3(side * 13f, 0f, 0f);
                    Add(c.x, (p.y + 6.5f) / 2f, c.z, 0.5f, (p.y + 6.5f) / 2f, 0.5f, Kind.Steel, Facing(at));
                }
            }
            // Chimneys to weave between.
            for (var i = 0; i < 4; i++)
            {
                var at = At(13) - 14f + i * 25f;
                var c = Point(at) + Quaternion.Euler(0f, Facing(at), 0f) * Vector3.right * (i % 2 == 0 ? 9.8f : -9.8f);
                Add(c.x, 36f, c.z, 2.5f, 36f, 2.5f, Kind.Round);
            }

            // The block that fell in: floors on columns, the line through the open one.
            {
                var at = At(15);
                var p = Point(at);
                var yaw = Facing(at);
                var turn = Quaternion.Euler(0f, yaw, 0f);
                foreach (var y in new[] { 5.5f, 11f, 16.5f, p.y - 7.5f, p.y + 6.6f, p.y + 12f })
                    Add(p.x, y, p.z, 13f, 0.4f, 21f, Kind.Old, yaw);
                foreach (var x in new[] { -12f, 12f })
                    for (var z = -20f; z <= 20f; z += 8f)
                    {
                        var c = p + turn * new Vector3(x, 0f, z);
                        Add(c.x, (p.y + 12f) / 2f, c.z, 0.5f, (p.y + 12f) / 2f, 0.5f, Kind.Old, yaw);
                    }
            }

            // Sheds, tanks and stumps of wall filling the site, out of the way.
            var fixedCount = Walls.Count;
            for (var i = 0; i < 260; i++)
            {
                var c = new Vector3(Next(-170f, 230f), 0f, Next(-180f, 260f));
                var tall = Next(0f, 1f) > 0.8f ? Next(12f, 26f) : Next(1.2f, 9f);
                var half = new Vector3(Next(2f, 9f), tall / 2f, Next(2f, 9f));
                var round = Next(0f, 1f) > 0.8f;
                if (round)
                    half = new Vector3(half.x * 0.6f, half.y, half.x * 0.6f);
                c.y = half.y;
                var free = Wide(c, half + new Vector3(3f, 0f, 3f), 5.4f) && (c - Cooling).magnitude > 56f && !(Mathf.Abs(c.x) < 28f && c.z > 0f && c.z < 136f);
                for (var k = 0; free && k < Walls.Count; k++)
                {
                    var w = Walls[k];
                    var reach = Mathf.Max(w.Half.x, w.Half.z) + 2f;
                    if (Mathf.Abs(w.Centre.x - c.x) < reach + half.x && Mathf.Abs(w.Centre.z - c.z) < reach + half.z && (k < fixedCount ? w.Centre.y < 60f : true))
                        free = false;
                }
                if (free)
                    Walls.Add(new Wall { Centre = c, Half = half, Kind = round ? Kind.Round : Kind.Old, Yaw = round ? 0f : Next(-20f, 20f), Seed = Next(0f, 1f) });
            }
        }

        // How tall a house here can be before it is in the way.
        float Limit(Vector3 centre, Vector3 half)
        {
            var limit = 999f;
            foreach (var p in m_Path)
                if (Mathf.Abs(p.x - centre.x) < half.x + 5.6f && Mathf.Abs(p.z - centre.z) < half.z + 5.6f)
                    limit = Mathf.Min(limit, p.y - 5.4f);
            return limit;
        }

        // Under a roof, or down in the cooling tower: sound comes back off the walls.
        public bool Inside(Vector3 p)
        {
            if (Stunts && p.y < 53f && new Vector2(p.x - Cooling.x, p.z - Cooling.z).magnitude < 26f)
                return true;
            return Clear(p + Vector3.up * 9f, 0.1f, out _) < 0f || Clear(p + Vector3.up * 5f, 0.1f, out _) < 0f;
        }

        public float Far(Vector3 p)
        {
            var best = float.MaxValue;
            foreach (var q in m_Path)
                best = Mathf.Min(best, new Vector2(q.x - p.x, q.z - p.z).sqrMagnitude);
            return Mathf.Sqrt(best);
        }

        bool Wide(Vector3 centre, Vector3 half, float gap)
        {
            foreach (var p in m_Path)
            {
                var d = p - centre;
                if (Vector3.Max(new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z)) - half, Vector3.zero).sqrMagnitude < gap * gap)
                    return false;
            }
            return true;
        }

        // Two sides and a lintel round the line.
        void Bay(float at, float deep, float aside, float height, float thick, Kind kind, float tall = 0f)
        {
            var p = Point(at);
            var yaw = Facing(at);
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var top = tall > 0f ? p.y + 13f : height;
            var side = tall > 0f ? tall : height;
            foreach (var s in new[] { -1f, 1f })
                Walls.Add(new Wall { Centre = new Vector3(p.x, side / 2f, p.z) + turn * new Vector3(s * (aside + thick), 0f, 0f), Half = new Vector3(thick, side / 2f, deep), Yaw = yaw, Kind = kind });
            Walls.Add(new Wall { Centre = new Vector3(p.x, top + thick, p.z), Half = new Vector3(aside + thick * 2f, thick, deep), Yaw = yaw, Kind = kind });
        }

        public float Facing(float at)
        {
            var d = Along(at);
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        // Where round the lap a numbered point is.
        public float At(int point)
        {
            float best = float.MaxValue, at = 0f;
            for (var i = 0; i < m_Path.Count; i++)
            {
                var far = (m_Path[i] - m_Points[point]).sqrMagnitude;
                if (far < best)
                    (best, at) = (far, i * k_Step);
            }
            return at;
        }

        // The nearest wall to a ball: how far clear of it (negative when touching) and the way out.
        public float Clear(Vector3 p, float radius, out Vector3 away)
        {
            away = Vector3.up;
            // The street and the sea.
            var best = p.y - radius;
            foreach (var wall in Walls)
            {
                var d = p - wall.Centre;
                var reach = wall.Half.x + wall.Half.z + 6f;
                if (d.x > reach || d.x < -reach || d.z > reach || d.z < -reach)
                    continue;
                var turn = Quaternion.Euler(0f, wall.Yaw, 0f);
                var local = Quaternion.Inverse(turn) * d;
                var inside = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z)) - wall.Half;
                float far;
                Vector3 outward;
                if (inside.x < 0f && inside.y < 0f && inside.z < 0f)
                {
                    far = Mathf.Max(inside.x, inside.y, inside.z);
                    outward = far == inside.x ? new Vector3(Mathf.Sign(local.x), 0f, 0f) : far == inside.y ? new Vector3(0f, Mathf.Sign(local.y), 0f) : new Vector3(0f, 0f, Mathf.Sign(local.z));
                }
                else
                {
                    var gap = Vector3.Max(inside, Vector3.zero);
                    far = gap.magnitude;
                    outward = Vector3.Scale(gap / Mathf.Max(far, 1e-5f), new Vector3(Mathf.Sign(local.x), Mathf.Sign(local.y), Mathf.Sign(local.z)));
                }
                if (far - radius < best)
                    (best, away) = (far - radius, turn * outward);
            }
            return best;
        }
    }
}
