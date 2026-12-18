using UnityEngine;

namespace BombayBlues.Experiences
{
    // Projection surfaces for the theatre and full equirectangular video.
    public static class CinemaSphere
    {
        const int k_Rings = 48;
        const int k_Segments = 96;

        // The picture width is arc length, not chord length. Constant distance
        // per UV step horizontally and vertically preserves each eye's pixel aspect.
        public static Mesh Curve(float width, float height, float y, float z, float pad)
        {
            const int strips = 64;
            // Enlarge the apparent picture without stretching its texture. Bring
            // the centre forward too, keeping the bottom clear of the next row.
            const float angle = 60f * Mathf.Deg2Rad;
            z *= .84f;
            y = Mathf.Max(y*.84f, height*.5f + .30f);
            float radius = width / angle;
            var vertices = new Vector3[2*(strips+1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[6*strips];
            for (int i=0;i<=strips;i++)
            {
                float u = Mathf.Lerp(-pad,1+pad,i/(float)strips);
                float theta = (u-.5f)*angle;
                float x = radius*Mathf.Sin(theta);
                float depth = z-radius*(1-Mathf.Cos(theta));
                int k = 2*i;
                vertices[k] = new Vector3(x,y-height*(.5f+pad),depth);
                vertices[k+1] = new Vector3(x,y+height*(.5f+pad),depth);
                uv[k] = new Vector2(u,-pad);
                uv[k+1] = new Vector2(u,1+pad);
                if (i==strips) break;
                int t = 6*i;
                triangles[t] = k; triangles[t+1] = k+1; triangles[t+2] = k+3;
                triangles[t+3] = k; triangles[t+4] = k+3; triangles[t+5] = k+2;
            }
            return new Mesh { name="Cinema Curve", vertices=vertices, uv=uv, triangles=triangles };
        }

        public static Mesh Build(float radius)
        {
            const int segments = k_Segments;
            const float span = 2f * Mathf.PI;
            var vertices = new Vector3[(k_Rings + 1) * (segments + 1)];
            var uvs = new Vector2[vertices.Length];
            for (var ring = 0; ring <= k_Rings; ring++)
            {
                var latitude = -Mathf.PI / 2f + Mathf.PI * ring / k_Rings;
                for (var segment = 0; segment <= segments; segment++)
                {
                    var longitude = -span / 2f + span * segment / segments;
                    var index = ring * (segments + 1) + segment;
                    vertices[index] = new Vector3(Mathf.Cos(latitude) * Mathf.Sin(longitude), Mathf.Sin(latitude),
                        Mathf.Cos(latitude) * Mathf.Cos(longitude)) * radius;
                    uvs[index] = new Vector2(0.5f + longitude / span, 0.5f + latitude / Mathf.PI);
                }
            }

            // The seam repeats its column of vertices so the texture doesn't wrap backwards across a strip.
            var triangles = new int[k_Rings * segments * 6];
            var t = 0;
            for (var ring = 0; ring < k_Rings; ring++)
            {
                for (var segment = 0; segment < segments; segment++)
                {
                    var a = ring * (segments + 1) + segment;
                    var b = a + segments + 1;
                    triangles[t++] = a;
                    triangles[t++] = b;
                    triangles[t++] = a + 1;
                    triangles[t++] = a + 1;
                    triangles[t++] = b;
                    triangles[t++] = b + 1;
                }
            }

            var mesh = new Mesh
            {
                name = "Video 360",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32,
                vertices = vertices,
                uv = uvs,
                triangles = triangles,
            };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
