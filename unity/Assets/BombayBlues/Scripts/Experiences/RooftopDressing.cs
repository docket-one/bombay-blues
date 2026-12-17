using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BombayBlues.Experiences
{
    // Scene dressing only: batched, unlit, opaque, no collider, light, reflection, or raycast cost.
    // Amber and teal landing controls remain visually and physically separate from décor.
    static class RooftopDressing
    {
        static readonly int BaseColor=Shader.PropertyToID("_BaseColor");
        static readonly Color32 Terracotta = new Color32(97,53,47,255);
        static readonly Color32 Cement = new Color32(49,53,67,255);
        static readonly Color32 Puddle = new Color32(71,76,99,255);
        static readonly Color32 Steel = new Color32(40,55,61,255);
        static readonly Color32 Tank = new Color32(26,31,42,255);
        static readonly Color32 Window = new Color32(218,144,65,255);
        static readonly Color32 Curtain = new Color32(136,80,83,255);
        static readonly Color32 Cloth = new Color32(155,139,107,255);
        static readonly int[] BoxTriangles={0,2,1,0,3,2,4,5,6,4,6,7,0,1,5,0,5,4,
            2,3,7,2,7,6,0,4,7,0,7,3,1,2,6,1,6,5};

        sealed class Batch
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<int> Triangles = new List<int>();
        }

        public static void Build(Transform parent, Material solid, float gap, bool seek)
        {
            var byColor=new Dictionary<Color32,Batch>();
            void Box(Color32 color, Vector3 p, Vector3 size, Quaternion q)
            {
                if(!byColor.TryGetValue(color,out var batch)) byColor.Add(color,batch=new Batch());
                int first=batch.Vertices.Count;
                Vector3 h=size*.5f;
                Vector3[] v={
                    new Vector3(-h.x,-h.y,-h.z),new Vector3(h.x,-h.y,-h.z),
                    new Vector3(h.x,h.y,-h.z),new Vector3(-h.x,h.y,-h.z),
                    new Vector3(-h.x,-h.y,h.z),new Vector3(h.x,-h.y,h.z),
                    new Vector3(h.x,h.y,h.z),new Vector3(-h.x,h.y,h.z)
                };
                for(int a=0;a<v.Length;a++)batch.Vertices.Add(p+q*v[a]);
                foreach(int i in BoxTriangles)batch.Triangles.Add(first+i);
            }
            void A(Color32 color,float x,float y,float z,float w,float h,float d) =>
                Box(color,new Vector3(x,y,z),new Vector3(w,h,d),Quaternion.identity);

            for(int i=0;i<9;i++)
            {
                float x=(i%3-1)*gap,z=(i/3-1)*gap;
                // Wet patches stay quiet behind the distinct raised jump marker.
                A(Puddle,x-.59f,.007f,z-.74f,.58f,.007f,.18f);
                A(Puddle,x+.62f,.007f,z+.69f,.28f,.007f,.16f);
                A(Terracotta,x,-.14f,z+1.083f,2.21f,.07f,.11f);
                A(Terracotta,x,-.14f,z-1.083f,2.21f,.07f,.11f);
                A(Cement,x+1.05f,-.93f,z,.08f,1.2f,2.02f);
                A(Cement,x-1.05f,-.93f,z,.08f,1.2f,2.02f);

                for(int n=-1;n<=1;n++)
                {
                    var warm=(n+i)%3!=0?Window:Steel;
                    float u=n*.58f;
                    for(int row=0;row<2;row++)
                    {
                        float y=-.62f-row*.75f;
                        A(Steel,x+u,y,z-1.087f,.39f,.46f,.04f);
                        A(warm,x+u,y,z-1.11f,.28f,.33f,.024f);
                        A(Steel,x+u,y,z-1.126f,.029f,.33f,.012f);
                        A(Steel,x+1.105f,y,z+u,.042f,.46f,.38f);
                        A(warm,x+1.132f,y,z+u,.022f,.32f,.27f);
                        A(Steel,x-1.105f,y,z+u,.042f,.46f,.38f);
                        A(warm,x-1.132f,y,z+u,.022f,.32f,.27f);
                    }
                }
            }

            // The play roofs are above a connected street and block, not floating on the harbour.
            // Keep the new facades outside the play grid and below its horizon.
            Color32 asphalt=new Color32(27,33,44,255), limestone=new Color32(94,91,93,255);
            Color32 sill=new Color32(118,110,108,255), duskBrick=new Color32(73,57,66,255);
            Color32 shadow=new Color32(36,40,53,255), warmGlass=new Color32(179,126,75,255);
            Color32 wayfinding=seek?new Color32(122,101,168,255):new Color32(66,124,126,255);
            A(asphalt,0,-5.22f,0,21.6f,.28f,20f);
            A(shadow,0,-5.05f,5.3f,17f,.15f,1.38f);
            A(shadow,0,-5.05f,-5.3f,17f,.15f,1.38f);
            for(int j=-5;j<=5;j++)
            {
                A(sill,j*1.24f,-5.02f,5.30f,.52f,.008f,.035f);
                A(sill,j*1.24f,-5.02f,-5.30f,.52f,.008f,.035f);
            }
            for(int side=-1;side<=1;side+=2)
            {
                for(int j=-2;j<=2;j++)
                {
                    float bx=side*(6.8f+.18f*((j+2)%3)), bz=j*3.10f;
                    float h=2.45f+.29f*((j+2+(side>0?1:0))%3);
                    A((j&1)==0?limestone:duskBrick,bx,-5.12f+h*.5f,bz,2.36f,h,2.71f);
                    A(shadow,bx,-5.12f+h+.04f,bz,2.47f,.13f,2.80f);
                    for(int floor=0;floor<3;floor++)
                    {
                        float y=-4.71f+floor*.63f;
                        A(sill,bx,y-.29f,bz,2.42f,.055f,2.73f);
                        for(int win=-1;win<=1;win++)
                        {
                            var glow=(j+win+floor)%3==0?warmGlass:shadow;
                            A(glow,bx-side*1.185f,y,bz+win*.63f,.031f,.28f,.33f);
                            A(shadow,bx-side*1.205f,y,bz+win*.63f,.02f,.28f,.035f);
                        }
                    }
                }
            }
            for(int i=0;i<9;i++)
            {
                float x=(i%3-1)*gap, z=(i/3-1)*gap;
                // Raised sill, edge paint, service doors and rails repeat with plausible block structure.
                A(wayfinding,x,.019f,z-.91f,.86f,.016f,.033f);
                A(sill,x,.047f,z+1.04f,2.08f,.028f,.08f);
                A(shadow,x+.71f,.05f,z-.61f,.25f,.035f,.25f);
                for(int n=-1;n<=1;n++)
                    A(Steel,x+.71f+n*.054f,.071f,z-.61f,.019f,.012f,.19f);
                A(duskBrick,x,-1.92f,z-1.09f,2.10f,.09f,.07f);
                A(sill,x,-2.54f,z-1.09f,2.10f,.055f,.075f);
                A(sill,x,-3.25f,z-1.09f,2.10f,.055f,.075f);
                A(sill,x,-4.05f,z-1.09f,2.10f,.055f,.075f);
                for(int n=-1;n<=1;n++)
                    for(int floor=0;floor<3;floor++)
                    {
                        float y=-2.22f-floor*.76f;
                        A(Steel,x+n*.59f,y,z-1.092f,.39f,.46f,.038f);
                        A((i+floor+n)%4==0?warmGlass:shadow,x+n*.59f,y,z-1.118f,.27f,.31f,.016f);
                    }
            }

            // Far north roof: an amber stairwell window is the landmark, not a UI arrow.
            float edge=gap+1.10f;
            A(Cement,-.40f,.79f,edge+.62f,1.55f,1.58f,1.25f);
            A(Terracotta,-.40f,1.60f,edge+.62f,1.66f,.13f,1.40f);
            A(Tank,-.42f,.60f,edge-.025f,.72f,1.21f,.05f);
            A(Window,-.42f,.61f,edge-.061f,.52f,.96f,.021f);
            A(Steel,-.42f,.61f,edge-.08f,.04f,.96f,.022f);
            A(Window,-.95f,1.18f,edge-.06f,.15f,.13f,.06f);

            // Opposite side: tanks and their chunky wrap ribs, then three panels of washing.
            float tz=-edge-.46f;
            foreach(float tx in new[]{-.94f,.40f})
            {
                for(int n=0;n<10;n++)
                {
                    var q=Quaternion.Euler(0,n*36f,0);
                    var p=q*new Vector3(0,0,.48f)+new Vector3(tx,.73f,tz);
                    Box(Tank,p,new Vector3(.33f,1.36f,.11f),q);
                    Box(Steel,p+Vector3.up*.40f,new Vector3(.35f,.08f,.13f),q);
                    Box(Steel,p-Vector3.up*.21f,new Vector3(.35f,.08f,.13f),q);
                    Box(Steel,p+Vector3.up*.64f,new Vector3(.34f,.11f,.14f),q);
                }
                A(Tank,tx,1.42f,tz,.71f,.12f,.75f);
            }
            A(Steel,-1.53f,1.19f,-edge+.08f,.05f,2.38f,.05f);
            A(Steel,1.53f,1.19f,-edge+.08f,.05f,2.38f,.05f);
            A(Steel,0,1.82f,-edge+.08f,3.06f,.022f,.025f);
            A(Cloth,-.78f,1.51f,-edge+.08f,.48f,.64f,.028f);
            A(Curtain,-.12f,1.56f,-edge+.08f,.46f,.53f,.028f);
            A(Cloth,.58f,1.49f,-edge+.08f,.53f,.67f,.028f);

            // Side perimeters: rails and practical ventilation boxes provide legible silhouettes.
            foreach(float side in new[]{-1f,1f})
            {
                float x=side*(edge+.22f);
                A(Terracotta,x,.21f,0f,.10f,.42f,2.19f);
                A(Steel,x,.38f,0f,.15f,.045f,2.20f);
                A(Cement,x,.62f,.61f,.46f,.83f,.78f);
                for(int i=0;i<4;i++)
                    A(Tank,x-side*.238f,.45f+i*.12f,.61f,.036f,.053f,.57f);
            }

            foreach(var swatch in byColor)
            {
                var go = new GameObject("Batched roof details");
                go.transform.SetParent(parent,false);
                var mesh=new Mesh {name="Batched roof details"};
                mesh.SetVertices(swatch.Value.Vertices);
                mesh.SetTriangles(swatch.Value.Triangles,0);
                mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=solid;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                var block=new MaterialPropertyBlock();
                block.SetColor(BaseColor,swatch.Key);
                renderer.SetPropertyBlock(block);
                go.AddComponent<OwnedRoofMesh>().Mesh=mesh;
            }
        }

        sealed class OwnedRoofMesh : MonoBehaviour
        {
            public Mesh Mesh;
            void OnDestroy() { if(Mesh!=null) Destroy(Mesh); }
        }
    }
}
