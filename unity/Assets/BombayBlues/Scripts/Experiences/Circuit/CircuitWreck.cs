using UnityEngine;

namespace BombayBlues.Experiences
{
    // Wings, panels and wheels that have come off: they leave with the car's speed, tumble, bounce and lie where they stop.
    // Seen, not felt: driving over one does nothing.
    public sealed class CircuitWreck
    {
        const int k_Most = 14;
        static readonly int s_At = Shader.PropertyToID("_CarAt"), s_Sun = Shader.PropertyToID("_CarSun"), s_Hurt = Shader.PropertyToID("_CarHurt"), s_Wheel = Shader.PropertyToID("_CarWheel");

        struct Piece
        {
            public Transform At;
            public MeshRenderer Seen;
            public MeshFilter Shape;
            public Vector3 Place, Middle, Going, Spin;
            public Quaternion Turn;
            public float Left, Reach, Round;
            public bool Rolls;
        }

        readonly Piece[] m_Pieces = new Piece[k_Most];
        readonly CircuitLine m_Line;
        readonly System.Random m_Dice = new(11);
        readonly MaterialPropertyBlock m_Block = new();
        int m_Next;

        public CircuitWreck(CircuitLine line, Transform world)
        {
            m_Line = line;
            for (var i = 0; i < k_Most; i++)
            {
                var go = new GameObject("Broken piece", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(world, false);
                go.SetActive(false);
                m_Pieces[i] = new Piece { At = go.transform, Shape = go.GetComponent<MeshFilter>(), Seen = go.GetComponent<MeshRenderer>() };
            }
        }

        public void Clear()
        {
            for (var i = 0; i < k_Most; i++)
                Hide(i);
        }

        void Hide(int i)
        {
            m_Pieces[i].Left = 0f;
            m_Pieces[i].At.gameObject.SetActive(false);
        }

        public void Drop()
        {
            foreach (var piece in m_Pieces)
                if (piece.At != null)
                    Object.Destroy(piece.At.gameObject);
        }

        // from: the part as it still sits on the car; its place in the circuit's own space.
        public void Fly(MeshFilter from, Matrix4x4 inWorld, CircuitCar car, bool rolls, float sun)
        {
            float Roll(float a, float b) => a + (float)m_Dice.NextDouble() * (b - a);
            ref var piece = ref m_Pieces[m_Next++ % k_Most];
            piece.Shape.sharedMesh = from.sharedMesh;
            piece.Seen.sharedMaterial = from.GetComponent<MeshRenderer>().sharedMaterial;
            piece.At.localScale = from.transform.lossyScale;
            var bounds = from.sharedMesh.bounds;
            (piece.Middle, piece.Turn) = (Vector3.Scale(bounds.center, piece.At.localScale), inWorld.rotation);
            piece.Place = (Vector3)inWorld.GetColumn(3) + piece.Turn * piece.Middle;
            var out1 = piece.Place - car.At;
            out1.y = 0f;
            piece.Going = car.Going * Roll(0.65f, 0.95f) + out1.normalized * Roll(1.5f, 4.5f) + Vector3.up * Roll(1.5f, 5f);
            piece.Spin = rolls ? piece.Turn * Vector3.right * (car.Speed / 0.36f) : new Vector3(Roll(-9f, 9f), Roll(-9f, 9f), Roll(-9f, 9f));
            (piece.Reach, piece.Rolls, piece.Left, piece.Round) = (rolls ? 0.36f : Mathf.Max(0.05f, Mathf.Min(bounds.extents.x, Mathf.Min(bounds.extents.y, bounds.extents.z)) * 1.2f), rolls, 40f, car.Round);
            m_Block.Clear();
            m_Block.SetVector(s_At, new Vector4(car.Round, car.Across, 0f, 0f));
            m_Block.SetFloat(s_Sun, sun);
            m_Block.SetFloat(s_Hurt, 0.8f);
            m_Block.SetVector(s_Wheel, new Vector4(0.6f, 0f, 0f, (int)car.Tyre));
            piece.Seen.SetPropertyBlock(m_Block);
            piece.At.gameObject.SetActive(true);
        }

        public void Move(float seconds)
        {
            for (var i = 0; i < k_Most; i++)
            {
                ref var p = ref m_Pieces[i];
                if (p.Left <= 0f)
                    continue;
                if ((p.Left -= seconds) <= 0f)
                {
                    Hide(i);
                    continue;
                }
                if (p.Going.sqrMagnitude > 0.002f)
                {
                    p.Going += Vector3.down * (9.81f * seconds);
                    p.Place += p.Going * seconds;
                    var (s, x) = m_Line.Locate(p.Place, p.Round);
                    p.Round = s;
                    // Barriers send it back.
                    var side = x < 0f ? -1 : 1;
                    var over = Mathf.Abs(x) + p.Reach - m_Line.Wall(s, side);
                    if (over > 0f && p.Place.y < m_Line.Height(s, x) + 1.4f)
                    {
                        var along = m_Line.Along(s);
                        var into = new Vector3(along.z, 0f, -along.x).normalized * side;
                        p.Place -= into * over;
                        p.Going -= into * Mathf.Max(0f, Vector3.Dot(p.Going, into)) * 1.35f;
                    }
                    var floor = m_Line.Height(s, x) + p.Reach;
                    if (p.Place.y < floor)
                    {
                        p.Place.y = floor;
                        var fell = -p.Going.y;
                        p.Going.y = fell > 0.8f ? fell * (p.Rolls ? 0.55f : 0.3f) : 0f;
                        var hold = Mathf.Exp(-seconds * (p.Rolls ? 0.35f : 3.2f));
                        (p.Going.x, p.Going.z) = (p.Going.x * hold, p.Going.z * hold);
                        if (p.Rolls)
                        {
                            // A loose wheel rolls on upright, the way it is going.
                            var flat = new Vector3(p.Going.x, 0f, p.Going.z);
                            var axle = Vector3.Cross(Vector3.up, flat).normalized;
                            if (flat.sqrMagnitude > 1f)
                            {
                                p.Turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(p.Turn * Vector3.right, axle), seconds * 5f) * p.Turn;
                                p.Spin = axle * (flat.magnitude / 0.36f);
                            }
                            else
                            {
                                // It falls over in the end.
                                p.Turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(p.Turn * Vector3.right, Vector3.up), seconds * 4f) * p.Turn;
                                (p.Spin, p.Reach) = (Vector3.zero, Mathf.MoveTowards(p.Reach, 0.17f, seconds * 0.5f));
                            }
                        }
                        else
                        {
                            p.Spin *= Mathf.Exp(-seconds * 6f);
                            // Flat things end up lying flat.
                            p.Turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(p.Turn * Vector3.up, p.Turn * Vector3.up is { y: < 0f } ? Vector3.down : Vector3.up), seconds * 5f) * p.Turn;
                        }
                    }
                    p.Turn = Quaternion.AngleAxis(p.Spin.magnitude * Mathf.Rad2Deg * seconds, p.Spin.sqrMagnitude > 1e-6f ? p.Spin.normalized : Vector3.up) * p.Turn;
                }
                p.At.SetLocalPositionAndRotation(p.Place - p.Turn * p.Middle, p.Turn);
            }
        }
    }
}
