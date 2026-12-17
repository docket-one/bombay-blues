using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BombayBlues.Auditorium
{
    /// <summary>
    /// Accumulates triangles into one mesh so that a whole hall element is one draw call.
    /// Vertex colour carries a per-face tint, and the hall surface shader multiplies it into the
    /// material's albedo. UVs are projected from world space along the dominant axis of the
    /// face normal, so a tiling texture keeps its real size on a 22 m wall and on a 6 cm slat.
    /// </summary>
    public class MeshKit
    {
        /// <summary>Metres covered by one tile of the material's texture.</summary>
        public float UvScale = 1f;

        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Color>   _c = new List<Color>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int>     _t = new List<int>();

        public int VertexCount { get { return _v.Count; } }
        public int TriangleCount { get { return _t.Count / 3; } }

        static Vector2 PlanarUv(Vector3 wp, Vector3 n, float s)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ay >= ax && ay >= az) return new Vector2(wp.x, wp.z) * s;
            if (ax >= az) return new Vector2(wp.z, wp.y) * s;
            return new Vector2(wp.x, wp.y) * s;
        }

        /// <summary>Quad with automatic normals and world-projected UVs.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            Vector3 n = Vector3.Cross(b - a, d - a);
            if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(c - a, d - b);
            Quad(a, b, c, d, col, n.normalized);
        }

        /// <summary>Quad whose normal is forced to point along hint, with world-projected UVs.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, Vector3 hint)
        {
            Vector3 n = Vector3.Cross(b - a, d - a);
            if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(c - a, d - b);
            n.Normalize();
            if (hint.sqrMagnitude > 1e-6f && Vector3.Dot(n, hint) < 0f) n = -n;

            float s = 1f / Mathf.Max(UvScale, 0.0001f);
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (int k = 0; k < 4; k++) _n.Add(n);
            for (int k = 0; k < 4; k++) _c.Add(col);
            _uv.Add(PlanarUv(a, n, s));
            _uv.Add(PlanarUv(b, n, s));
            _uv.Add(PlanarUv(c, n, s));
            _uv.Add(PlanarUv(d, n, s));
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
        }

        /// <summary>Quad with explicit UVs, for the screen and anything that is not tiled.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, Vector3 normal, Vector2 uvMin, Vector2 uvMax)
        {
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (int k = 0; k < 4; k++) { _n.Add(normal); _c.Add(col); }
            _uv.Add(new Vector2(uvMin.x, uvMin.y));
            _uv.Add(new Vector2(uvMax.x, uvMin.y));
            _uv.Add(new Vector2(uvMax.x, uvMax.y));
            _uv.Add(new Vector2(uvMin.x, uvMax.y));
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
        }

        /// <summary>Quad with explicit per-vertex UVs, used by the halo band.</summary>
        public void QuadUv(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, Vector3 normal,
                           Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (int k = 0; k < 4; k++) { _n.Add(normal); _c.Add(col); }
            _uv.Add(ua); _uv.Add(ub); _uv.Add(uc); _uv.Add(ud);
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
        }

        /// <summary>Axis-aligned box in the space of trs. Six quads, outward normals.</summary>
        public void Box(Matrix4x4 trs, Vector3 size, Color col)
        {
            Vector3 h = size * 0.5f;
            Vector3 p000 = new Vector3(-h.x, -h.y, -h.z);
            Vector3 p100 = new Vector3( h.x, -h.y, -h.z);
            Vector3 p110 = new Vector3( h.x,  h.y, -h.z);
            Vector3 p010 = new Vector3(-h.x,  h.y, -h.z);
            Vector3 p001 = new Vector3(-h.x, -h.y,  h.z);
            Vector3 p101 = new Vector3( h.x, -h.y,  h.z);
            Vector3 p111 = new Vector3( h.x,  h.y,  h.z);
            Vector3 p011 = new Vector3(-h.x,  h.y,  h.z);

            Face(trs, p001, p101, p111, p011, Vector3.forward, col);
            Face(trs, p101, p100, p110, p111, Vector3.right, col);
            Face(trs, p000, p001, p011, p010, Vector3.left, col);
            Face(trs, p011, p111, p110, p010, Vector3.up, col);
            Face(trs, p000, p100, p101, p001, Vector3.down, col);
            Face(trs, p100, p000, p010, p110, Vector3.back, col);
        }

        static Vector3 Mix(int a, float va, int b, float vb, int c, float vc)
        {
            Vector3 p = Vector3.zero;
            p[a] = va; p[b] = vb; p[c] = vc;
            return p;
        }

        /// <summary>
        /// A box with every edge and corner chamfered: six flat faces, twelve bevel strips and
        /// eight corner triangles, 44 triangles. This is the recliner primitive. It is not a
        /// smooth blob, but with a leather normal map on it a 6 cm chamfer reads as an
        /// upholstered edge at any distance you can sit from it, for a fifth of the triangles of a
        /// subdivided rounded box.
        /// </summary>
        public void RoundedBox(Matrix4x4 trs, Vector3 size, float radius, Color col)
        {
            Vector3 h = size * 0.5f;
            float r = Mathf.Min(radius, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.49f);
            if (r <= 0.0005f) { Box(trs, size, col); return; }

            Vector3 c = new Vector3(Mathf.Max(h.x - r, 0f), Mathf.Max(h.y - r, 0f), Mathf.Max(h.z - r, 0f));
            Vector3[] axis = { Vector3.right, Vector3.up, Vector3.forward };

            // Six flat faces, inset by r on the two axes they span.
            for (int a = 0; a < 3; a++)
            {
                int a1 = (a + 1) % 3;
                int a2 = (a + 2) % 3;

                for (int sa = -1; sa <= 1; sa += 2)
                {
                    Vector3 f0 = Mix(a, sa * h[a], a1, -c[a1], a2, -c[a2]);
                    Vector3 f1 = Mix(a, sa * h[a], a1,  c[a1], a2, -c[a2]);
                    Vector3 f2 = Mix(a, sa * h[a], a1,  c[a1], a2,  c[a2]);
                    Vector3 f3 = Mix(a, sa * h[a], a1, -c[a1], a2,  c[a2]);
                    Face(trs, f0, f1, f2, f3, axis[a] * sa, col);
                }
            }

            // Twelve bevels: each edge once, from the face-a edge to the face-b edge.
            for (int a = 0; a < 3; a++)
            {
                for (int b = a + 1; b < 3; b++)
                {
                    int t = 3 - a - b;

                    for (int sa = -1; sa <= 1; sa += 2)
                    {
                        for (int sb = -1; sb <= 1; sb += 2)
                        {
                            Vector3 a0 = Mix(a, sa * h[a], b, sb * c[b], t, -c[t]);
                            Vector3 a1 = Mix(a, sa * h[a], b, sb * c[b], t,  c[t]);
                            Vector3 b0 = Mix(a, sa * c[a], b, sb * h[b], t, -c[t]);
                            Vector3 b1 = Mix(a, sa * c[a], b, sb * h[b], t,  c[t]);
                            Vector3 nrm = (axis[a] * sa + axis[b] * sb).normalized;
                            Face(trs, a0, a1, b1, b0, nrm, col);
                        }
                    }
                }
            }

            // Eight corners: one triangle joining the three bevels that meet there.
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 pa = Mix(0, sx * h.x, 1, sy * c.y, 2, sz * c.z);
                        Vector3 pb = Mix(0, sx * c.x, 1, sy * h.y, 2, sz * c.z);
                        Vector3 pc = Mix(0, sx * c.x, 1, sy * c.y, 2, sz * h.z);
                        Vector3 nrm = new Vector3(sx, sy, sz).normalized;
                        Face3(trs, pa, pb, pc, nrm, col);
                    }
                }
            }
        }

        /// <summary>Flat n-gon in the space of trs, facing +z.</summary>
        public void Disc(Matrix4x4 trs, float radius, int segments, Color col)
        {
            for (int i = 0; i < segments; i++)
            {
                float a0 = (float)i / segments * Mathf.PI * 2f;
                float a1 = (float)(i + 1) / segments * Mathf.PI * 2f;
                Vector3 p1 = new Vector3(Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius, 0f);
                Vector3 p2 = new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, 0f);
                Face(trs, Vector3.zero, p1, p2, p2, Vector3.forward, col);
            }
        }

        /// <summary>Upright cylinder in the space of trs. Used for the drinks on the consoles.</summary>
        public void Cylinder(Matrix4x4 trs, float radius, float height, int segments, Color side, Color top)
        {
            float h = height * 0.5f;
            for (int i = 0; i < segments; i++)
            {
                float a0 = (float)i / segments * Mathf.PI * 2f;
                float a1 = (float)(i + 1) / segments * Mathf.PI * 2f;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * radius, -h, Mathf.Sin(a0) * radius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * radius, -h, Mathf.Sin(a1) * radius);
                Vector3 t0 = new Vector3(b0.x, h, b0.z);
                Vector3 t1 = new Vector3(b1.x, h, b1.z);
                Vector3 mid = (b0 + b1) * 0.5f;
                Face(trs, b0, b1, t1, t0, new Vector3(mid.x, 0f, mid.z), side);
                Face(trs, new Vector3(0f, h, 0f), t0, t1, t1, Vector3.up, top);
            }
        }

        void Face(Matrix4x4 trs, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 localNormal, Color col)
        {
            Vector3 wa = trs.MultiplyPoint3x4(a);
            Vector3 wb = trs.MultiplyPoint3x4(b);
            Vector3 wc = trs.MultiplyPoint3x4(c);
            Vector3 wd = trs.MultiplyPoint3x4(d);
            Vector3 n = trs.MultiplyVector(localNormal).normalized;

            float s = 1f / Mathf.Max(UvScale, 0.0001f);
            int i = _v.Count;
            _v.Add(wa); _v.Add(wb); _v.Add(wc); _v.Add(wd);
            for (int k = 0; k < 4; k++) _n.Add(n);
            for (int k = 0; k < 4; k++) _c.Add(col);
            _uv.Add(PlanarUv(wa, n, s));
            _uv.Add(PlanarUv(wb, n, s));
            _uv.Add(PlanarUv(wc, n, s));
            _uv.Add(PlanarUv(wd, n, s));
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
        }

        void Face3(Matrix4x4 trs, Vector3 a, Vector3 b, Vector3 c, Vector3 localNormal, Color col)
        {
            Vector3 wa = trs.MultiplyPoint3x4(a);
            Vector3 wb = trs.MultiplyPoint3x4(b);
            Vector3 wc = trs.MultiplyPoint3x4(c);
            Vector3 n = trs.MultiplyVector(localNormal).normalized;

            float s = 1f / Mathf.Max(UvScale, 0.0001f);
            int i = _v.Count;
            _v.Add(wa); _v.Add(wb); _v.Add(wc);
            for (int k = 0; k < 3; k++) _n.Add(n);
            for (int k = 0; k < 3; k++) _c.Add(col);
            _uv.Add(PlanarUv(wa, n, s));
            _uv.Add(PlanarUv(wb, n, s));
            _uv.Add(PlanarUv(wc, n, s));
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
        }

        public Mesh ToMesh(string name)
        {
            Mesh m = new Mesh();
            m.name = name;
            if (_v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(_v);
            m.SetNormals(_n);
            m.SetColors(_c);
            m.SetUVs(0, _uv);
            // Face hints also determine winding, otherwise back-face culling
            // removes half the seat cushions and bevels in the supplied meshes.
            for (int i = 0; i < _t.Count; i += 3)
            {
                int a = _t[i], b = _t[i+1], c = _t[i+2];
                if (Vector3.Dot(Vector3.Cross(_v[b]-_v[a], _v[c]-_v[a]), _n[a]) < 0)
                {
                    _t[i+1] = c;
                    _t[i+2] = b;
                }
            }
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Builds a GameObject with the mesh on it. No shadow casting: the room has no shadow
        /// casting light, and a shadow pass on 252 seats would be the most expensive thing in the
        /// frame for a shadow nobody can see in a dark room.
        /// </summary>
        public GameObject Build(string name, Material mat, Transform parent)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = ToMesh(name);
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return go;
        }
    }
}
