using UnityEngine;

namespace BombayBlues.Experiences
{
    // The surface a 180 or 360 video is drawn on: a sphere, or its front half, around the viewer,
    // seen from the inside. Equirectangular: across is longitude and up is latitude, with straight
    // ahead in the middle of the frame; uv runs 0..1 over the span, so the screen shader's _UVRect
    // picks each eye's half of a 3D frame exactly as on the flat screen.
    // (Ported from CardboardXR's 360 Video demo, which Cinema replaces.)
    public static class CinemaSphere
    {
        const int k_Rings = 48;
        const int k_Segments = 96;

        public static Mesh Build(bool half, float radius)
        {
            var segments = half ? k_Segments / 2 : k_Segments;
            var span = half ? Mathf.PI : 2f * Mathf.PI;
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
                name = half ? "Video 180" : "Video 360",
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
