using UnityEngine;
using UnityEngine.UI;

namespace BombayBlues.UI
{
    // Clip the shared artwork to rounded corners with geometry. No individual
    // mask materials, stencil passes or per-icon texture copies.
    public sealed class BBAppArtwork : RawImage
    {
        public void SetTile(Texture2D sheet, int index)
        {
            texture = sheet;
            raycastTarget = false;
            const float margin = .032f; // inset to keep neighbouring mip colours out
            uvRect = new Rect((index % 4 + margin)/4f, (2 - index / 4 + margin)/3f,
                (1 - 2*margin)/4f, (1 - 2*margin)/3f);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var area = rectTransform.rect;
            var uv = uvRect;
            const float radius = .24f;
            const int steps = 6;
            mesh.AddVert(area.center, color, uv.center);
            for (int corner = 0; corner < 4; corner++)
            {
                var centre = new Vector2(corner == 0 || corner == 3 ? 1-radius : radius,
                    corner < 2 ? 1-radius : radius);
                for (int j = 0; j <= steps; j++)
                {
                    float a = (corner + j/(float)steps) * Mathf.PI * .5f;
                    var p = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a))*radius;
                    mesh.AddVert(Rect.NormalizedToPoint(area,p),color,Rect.NormalizedToPoint(uv,p));
                    int n = mesh.currentVertCount - 1;
                    if (n > 1) mesh.AddTriangle(0,n,n-1);
                }
            }
            mesh.AddTriangle(0,1,mesh.currentVertCount-1);
        }
    }
}
