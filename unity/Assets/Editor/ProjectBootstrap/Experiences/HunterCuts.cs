using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ProjectBootstrap
{
    // Scores a body along the places it can come apart (neck, shoulders, elbows, waist, down the middle) and puts raw ends
    // inside. Nothing is cut while the game runs: the shader hides the cells that are gone and shows the ends beside them
    // (HunterBody.Cells), so losing an arm costs a phone nothing.
    internal sealed class HunterCuts
    {
        // Head, chest, hips, upper arm, forearm; left then right.
        const int k_Head = 0, k_Chest = 2, k_Hips = 4, k_Up = 6, k_Fore = 8, k_None = 15;

        public sealed class Point
        {
            public Vector3 At, Normal;
            public Color Tint;
            public Vector2 Eye;
            public (int joint, float weight)[] Joints;
            public Vector3[] Faces;
            public float[] Side;       // which side of each cut it is on
            public int Own = k_None, Other = k_None;
        }

        readonly string[] m_Names;
        readonly List<Point> m_Points;
        readonly bool[][] m_In;
        readonly int m_FaceCount;
        public readonly List<Point> Points = new();
        public readonly List<int> Skin = new(), Extra = new();

        public HunterCuts(string[] names, List<Point> points, int[] skin, int[] extra)
        {
            (m_Names, m_Points, m_FaceCount) = (names, points, points[0].Faces.Length);
            bool Arm(string n) => n.StartsWith("Up") || Fore(n);
            bool Fore(string n) => n.StartsWith("Fore") || n.StartsWith("Hand") || n[0] is 'F' or 'T' && n.Length <= 4;
            bool Head(string n) => n is "Head" or "Jaw" or "Crown" || n.StartsWith("Eye") || n.StartsWith("Lid");
            m_In = new[] { names.Select(Arm).ToArray(), names.Select(Fore).ToArray(), names.Select(Head).ToArray(), names.Select(n => n is "Hips" or "Belly").ToArray() };
            var neck = System.Array.IndexOf(names, "Neck");
            foreach (var p in points)
            {
                p.Side = new float[5];
                for (var f = 0; f < 4; f++)
                    p.Side[f] = p.Joints.Sum(j => m_In[f][j.joint] ? j.weight : f == 2 && j.joint == neck ? j.weight * 0.5f : 0f) - 0.5f;
                p.Side[4] = p.At.x;
            }
            var triangles = new List<int>(skin);
            for (var f = 0; f < 5; f++)
                triangles = Split(triangles, f);

            var cells = new int[triangles.Count / 3];
            for (var t = 0; t < cells.Length; t++)
                cells[t] = Cell(m_Points[triangles[t * 3]], m_Points[triangles[t * 3 + 1]], m_Points[triangles[t * 3 + 2]]);
            Add(triangles, cells, Skin);
            var parts = new int[extra.Length / 3];
            for (var t = 0; t < parts.Length; t++)
            {
                Vector3 middle = (m_Points[extra[t * 3]].At + m_Points[extra[t * 3 + 1]].At + m_Points[extra[t * 3 + 2]].At) / 3f;
                parts[t] = k_Head + (middle.x > 0f ? 1 : 0);
            }
            Add(new List<int>(extra), parts, Extra);
            Ends(triangles, cells);
        }

        static int Cell(params Point[] three)
        {
            float Side(int f) => three.Sum(p => p.Side[f]);
            var part = Side(0) > 0f ? Side(1) > 0f ? k_Fore : k_Up : Side(2) > 0f ? k_Head : Side(3) > 0f ? k_Hips : k_Chest;
            return part + (Side(4) > 0f ? 1 : 0);
        }

        // Points on a border belong to both cells, once each.
        void Add(List<int> triangles, int[] cells, List<int> into)
        {
            var made = new Dictionary<(int, int), int>();
            for (var i = 0; i < triangles.Count; i++)
            {
                var key = (triangles[i], cells[i / 3]);
                if (!made.TryGetValue(key, out var id))
                {
                    made[key] = id = Points.Count;
                    var p = Copy(m_Points[key.Item1]);
                    p.Own = key.Item2;
                    Points.Add(p);
                }
                into.Add(id);
            }
        }

        static Point Copy(Point p) => new() { At = p.At, Normal = p.Normal, Tint = p.Tint, Eye = p.Eye, Joints = p.Joints, Faces = p.Faces, Side = p.Side, Own = p.Own, Other = p.Other };

        static (int, float)[] Blend(IEnumerable<((int joint, float weight)[] joints, float share)> from)
        {
            var all = new Dictionary<int, float>();
            foreach (var (joints, share) in from)
                foreach (var (joint, weight) in joints)
                    all[joint] = all.GetValueOrDefault(joint) + weight * share;
            var best = all.OrderByDescending(p => p.Value).Take(4).ToArray();
            var total = best.Sum(p => p.Value);
            return best.Select(p => (p.Key, p.Value / total)).ToArray();
        }

        static Point Between(Point a, Point b, float t) => new()
        {
            At = Vector3.Lerp(a.At, b.At, t), Normal = Vector3.Lerp(a.Normal, b.Normal, t).normalized, Tint = Color.Lerp(a.Tint, b.Tint, t), Eye = Vector2.Lerp(a.Eye, b.Eye, t),
            Joints = Blend(new[] { (a.Joints, 1f - t), (b.Joints, t) }), Faces = a.Faces.Zip(b.Faces, (x, y) => Vector3.Lerp(x, y, t)).ToArray(), Side = a.Side.Zip(b.Side, (x, y) => Mathf.Lerp(x, y, t)).ToArray(),
        };

        List<int> Split(List<int> triangles, int f)
        {
            var into = new List<int>(triangles.Count + 600);
            var cut = new Dictionary<(int, int), int>();
            int Cross(int a, int b)
            {
                var key = a < b ? (a, b) : (b, a);
                if (cut.TryGetValue(key, out var id))
                    return id;
                float x = m_Points[key.Item1].Side[f], y = m_Points[key.Item2].Side[f];
                var p = Between(m_Points[key.Item1], m_Points[key.Item2], Mathf.Clamp(x / (x - y), 0.02f, 0.98f));
                p.Side[f] = 0f;
                m_Points.Add(p);
                return cut[key] = m_Points.Count - 1;
            }
            for (var t = 0; t < triangles.Count; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                bool In(int i) => m_Points[i].Side[f] > 0f;
                // Down the middle goes the torso and the head; the arms never reach it.
                if (In(a) == In(b) && In(b) == In(c) || f == 4 && m_Points[a].Side[0] + m_Points[b].Side[0] + m_Points[c].Side[0] > 0f)
                {
                    into.AddRange(new[] { a, b, c });
                    continue;
                }
                // Turned so that `a` is the one alone on its side.
                if (In(a) == In(b)) (a, b, c) = (c, a, b);
                else if (In(a) == In(c)) (a, b, c) = (b, c, a);
                int ab = Cross(a, b), ac = Cross(a, c);
                into.AddRange(new[] { a, ab, ac, ab, b, c, ab, c, ac });
            }
            return into;
        }

        // Raw ends wherever two cells meet: one for each side.
        void Ends(List<int> triangles, int[] cells)
        {
            var edges = new Dictionary<(int, int), int>();
            var borders = new Dictionary<(int, int), List<(int, int)>>();
            for (var t = 0; t < cells.Length; t++)
                for (var k = 0; k < 3; k++)
                {
                    int a = triangles[t * 3 + k], b = triangles[t * 3 + (k + 1) % 3];
                    if (edges.TryGetValue((b, a), out var other) && other != cells[t])
                    {
                        var key = (Mathf.Min(other, cells[t]), Mathf.Max(other, cells[t]));
                        if (!borders.TryGetValue(key, out var list))
                            borders[key] = list = new();
                        list.Add((a, b));
                    }
                    edges[(a, b)] = cells[t];
                }
            foreach (var (key, border) in borders)
                if (border.Count > 5)
                    End(key.Item1, key.Item2, border);
        }

        void End(int one, int two, List<(int a, int b)> border)
        {
            // Loose ends of the outline are joined to each other, nearest first.
            var seen = new Dictionary<int, int>();
            foreach (var (a, b) in border)
                (seen[a], seen[b]) = (seen.GetValueOrDefault(a) + 1, seen.GetValueOrDefault(b) + 1);
            var loose = seen.Where(p => p.Value == 1).Select(p => p.Key).ToList();
            // Down the middle: front goes with front only through the flesh, so the nearest in height, not the next along.
            while (loose.Count > 1)
            {
                var a = loose[0];
                loose.RemoveAt(0);
                var b = loose.OrderBy(i => Mathf.Abs(m_Points[i].At.y - m_Points[a].At.y) * 3f + (m_Points[i].At - m_Points[a].At).magnitude).First();
                loose.Remove(b);
                border.Add((a, b));
            }
            var rim = border.SelectMany(e => new[] { e.a, e.b }).Distinct().ToList();
            var middle = rim.Aggregate(Vector3.zero, (sum, i) => sum + m_Points[i].At) / rim.Count;
            var halves = one / 2 != two / 2 && Mathf.Max(one, two) < k_Up;       // neck and waist: each half ends at the spine
            if (halves)
                middle.x = 0f;
            Vector3 CellAt(int cell) => Points.Where(p => p.Own == cell && p.Other == k_None).Aggregate(Vector3.zero, (sum, p) => sum + p.At) / Mathf.Max(1, Points.Count(p => p.Own == cell && p.Other == k_None));
            var out_ = Vector3.zero;
            foreach (var (a, b) in border)
            {
                var n = Vector3.Cross(m_Points[a].At - middle, m_Points[b].At - middle);
                out_ += Vector3.Dot(n, out_) < 0f ? -n : n;
            }
            out_.Normalize();
            if (Vector3.Dot(out_, CellAt(two) - CellAt(one)) < 0f)
                out_ = -out_;
            var wide = rim.Average(i => (m_Points[i].At - middle).magnitude);
            var joints = Blend(rim.Select(i => (m_Points[i].Joints, 1f / rim.Count)));
            Vector3 u = Vector3.Cross(out_, Mathf.Abs(out_.y) > 0.9f ? Vector3.forward : Vector3.up).normalized, v = Vector3.Cross(out_, u);
            foreach (var (own, other, way) in new[] { (one, two, out_), (two, one, -out_) })
            {
                Point Flesh(Vector3 at, (int, float)[] who, Vector3 normal, Vector3[] faces, bool bone = false)
                {
                    var off = at - middle;
                    var p = new Point { At = at, Normal = normal, Tint = new Color(0.85f, 1f, 0f, 0.9f), Eye = bone ? Vector2.zero : new Vector2(Vector3.Dot(off, u), Vector3.Dot(off, v)) / wide, Joints = who, Faces = faces ?? new Vector3[m_FaceCount], Own = own, Other = other };
                    Points.Add(p);
                    return p;
                }
                void Triangle(int a, int b, int c, Vector3 facing)
                {
                    var n = Vector3.Cross(Points[b].At - Points[a].At, Points[c].At - Points[a].At);
                    Extra.AddRange(Vector3.Dot(n, facing) > 0f ? new[] { a, b, c } : new[] { a, c, b });
                }
                // The rim, a torn ring half way in that stands out unevenly, and the middle.
                var ring = new Dictionary<int, (int rim, int inner)>();
                foreach (var i in rim)
                {
                    var p = m_Points[i];
                    var id = Points.Count;
                    Flesh(p.At, p.Joints, (way + p.Normal * 0.6f).normalized, p.Faces);
                    var off = p.At - middle;
                    var torn = 0.10f + 0.12f * Mathf.Repeat(Mathf.Sin(Mathf.Atan2(Vector3.Dot(off, u), Vector3.Dot(off, v)) * 7f + own) * 43.7f, 1f);
                    Flesh(middle + off * 0.58f + way * (wide * torn), joints, (way + off.normalized * 0.35f).normalized, null);
                    ring[i] = (id, id + 1);
                }
                var hub = Points.Count;
                Flesh(middle + way * wide * 0.06f, joints, way, null);
                foreach (var (a, b) in border)
                {
                    Triangle(ring[a].rim, ring[b].rim, ring[b].inner, way);
                    Triangle(ring[a].rim, ring[b].inner, ring[a].inner, way);
                    Triangle(ring[a].inner, ring[b].inner, hub, way);
                }
                // A snapped bone: in both arms, the neck and the small of the back.
                if (halves ? one % 2 == 0 : two >= k_Up)
                {
                    const int round = 7;
                    var first = Points.Count;
                    float thick = wide * (halves ? 0.17f : 0.24f), far = wide * (halves ? 0.42f : 0.62f);
                    for (var i = 0; i < round; i++)
                    {
                        var angle = i * 2f * Mathf.PI / round;
                        var side = u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                        Flesh(middle + side * thick, joints, side, null, true);
                        Flesh(middle + side * (thick * 0.8f) + way * (far * (0.6f + 0.4f * Mathf.Repeat(Mathf.Sin(i * 5.1f + own) * 91.3f, 1f))), joints, (side + way).normalized, null, true);
                    }
                    var tip = Points.Count;
                    Flesh(middle + way * far * 0.55f, joints, way, null, true);
                    for (var i = 0; i < round; i++)
                    {
                        int a = first + i * 2, b = first + (i + 1) % round * 2;
                        var facing = Points[a].Normal + Points[b].Normal;
                        Triangle(a, b, b + 1, facing);
                        Triangle(a, b + 1, a + 1, facing);
                        Triangle(a + 1, b + 1, tip, way);
                    }
                }
            }
        }
    }
}
