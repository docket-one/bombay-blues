using UnityEngine;
using UnityEngine.Rendering;

namespace BombayBlues.Experiences
{
    // Rubber left on the road by sliding tyres. Every mark stays until 6,000 newer pieces have been laid, so a corner
    // everyone drifts through turns black over a race. One mesh, one draw. Lies in the circuit's space.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class CircuitMarks : MonoBehaviour
    {
        const int k_Pieces = 6000, k_Tyres = 128;
        const float k_Step = 0.35f, k_Half = 0.17f;

        struct Vertex
        {
            public Vector3 Point;
            public Vector2 Across, Kind;
        }

        readonly Vertex[] m_Vertices = new Vertex[k_Pieces * 4];
        readonly Vector3[] m_Last = new Vector3[k_Tyres], m_LastSide = new Vector3[k_Tyres];
        readonly float[] m_LastLevel = new float[k_Tyres];
        Mesh m_Mesh;
        int m_Next, m_From = int.MaxValue, m_To = -1;

        public int Laid { get; private set; }

        public void Begin()
        {
            m_Mesh = new Mesh { name = "Marks", indexFormat = IndexFormat.UInt32 };
            m_Mesh.MarkDynamic();
            m_Mesh.SetVertexBufferParams(k_Pieces * 4, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2));
            var triangles = new int[k_Pieces * 6];
            for (var i = 0; i < k_Pieces; i++)
                (triangles[i * 6], triangles[i * 6 + 1], triangles[i * 6 + 2], triangles[i * 6 + 3], triangles[i * 6 + 4], triangles[i * 6 + 5]) = (i * 4, i * 4 + 1, i * 4 + 2, i * 4, i * 4 + 2, i * 4 + 3);
            m_Mesh.SetVertexBufferData(m_Vertices, 0, 0, m_Vertices.Length);
            m_Mesh.SetTriangles(triangles, 0, false);
            m_Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 8000f);
            GetComponent<MeshFilter>().sharedMesh = m_Mesh;
        }

        // A clean road.
        public void Clear()
        {
            System.Array.Clear(m_Vertices, 0, m_Vertices.Length);
            System.Array.Clear(m_LastLevel, 0, m_LastLevel.Length);
            (m_Next, m_From, m_To, Laid) = (0, 0, m_Vertices.Length, 0);
        }

        // Call every frame for each sliding tyre with where it touches the road. level: 0 nothing, 1 black.
        public void Lay(int tyre, Vector3 at, Vector3 rolling, float level)
        {
            var gone = at - m_Last[tyre];
            var far = gone.magnitude;
            if (level > 0.02f && m_LastLevel[tyre] > 0.02f && far < k_Step)
                return;
            // A tyre going sideways drags a wider mark.
            var along = far > 0.01f ? gone / far : rolling;
            var side = new Vector3(along.z, 0f, -along.x) * (k_Half * (1f + Mathf.Abs(Vector3.Cross(along, rolling).y)));
            if (level > 0.02f && m_LastLevel[tyre] > 0.02f && far < 8f)
            {
                var first = m_Next * 4;
                void Put(int i, Vector3 point, float x, float strength) => m_Vertices[first + i] = new Vertex { Point = point, Across = new Vector2(x, 0f), Kind = new Vector2(strength, 5f) };
                Put(0, m_Last[tyre] - m_LastSide[tyre], -1f, m_LastLevel[tyre]);
                Put(1, at - side, -1f, level);
                Put(2, at + side, 1f, level);
                Put(3, m_Last[tyre] + m_LastSide[tyre], 1f, m_LastLevel[tyre]);
                (m_From, m_To) = (Mathf.Min(m_From, first), Mathf.Max(m_To, first + 4));
                m_Next = (m_Next + 1) % k_Pieces;
                Laid++;
            }
            (m_Last[tyre], m_LastSide[tyre], m_LastLevel[tyre]) = (at, side, level);
        }

        public void Show()
        {
            if (m_To < 0)
                return;
            m_Mesh.SetVertexBufferData(m_Vertices, m_From, m_From, m_To - m_From, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            (m_From, m_To) = (int.MaxValue, -1);
        }

        void OnDestroy()
        {
            if (m_Mesh != null)
                Destroy(m_Mesh);
        }
    }
}
