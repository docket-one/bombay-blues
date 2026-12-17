using UnityEngine;
using UnityEngine.Rendering;

namespace BombayBlues.Experiences
{
    // A real miniature, not a screen card: exterior faces, a roof, parapets and matching switchable window panes.
    public sealed class DioramaFacade : MonoBehaviour
    {
        readonly MeshRenderer[] panes = new MeshRenderer[9];
        MaterialPropertyBlock colorCache;
        MaterialPropertyBlock color => colorCache ??= new MaterialPropertyBlock();
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Color Warm = new Color32(240,163,78,255);
        static readonly Color Dark = new Color32(24,34,45,255);
        Material material;
        public void Build(Material solid)
        {
            material=solid;
            var stone=new Color32(104,80,63,255);
            var brass=new Color32(167,109,57,255);
            var roof=new Color32(75,45,42,255);
            var plinth=new Color32(41,37,43,255);
            Box("Raised plinth",new Vector3(0,-.04f,0),new Vector3(.76f,.09f,.44f),plinth);
            Box("Rendered residence",new Vector3(0,.29f,0),new Vector3(.59f,.58f,.30f),stone);
            Box("Cornice",new Vector3(0,.60f,-.017f),new Vector3(.63f,.044f,.35f),brass);
            Box("Terracotta roof",new Vector3(0,.64f,0),new Vector3(.61f,.07f,.36f),roof);
            Box("Water tank",new Vector3(.157f,.72f,.058f),new Vector3(.15f,.13f,.135f),Dark);
            Box("Tank crown",new Vector3(.157f,.792f,.058f),new Vector3(.17f,.024f,.15f),plinth);
            Box("Rear service door",new Vector3(.08f,.129f,.151f),new Vector3(.13f,.25f,.027f),Dark);
            for(int i=0;i<3;i++)
            {
                float y=.146f+i*.145f;
                Box("Side ventilation",new Vector3(-.301f,y,0),new Vector3(.028f,.077f,.091f),Dark);
                Box("Side ventilation",new Vector3(.301f,y,0),new Vector3(.028f,.077f,.091f),Dark);
                Box("Rear window",new Vector3(-.12f,y,.151f),new Vector3(.099f,.073f,.024f),Dark);
            }
            for(int i=0;i<panes.Length;i++)
            {
                Vector3 face = new Vector3((i%3-1)*.164f,.46f-(i/3)*.145f,-.153f);
                Box("Window frame",face,new Vector3(.126f,.099f,.034f),Dark);
                panes[i]=Box("Room " + (i+1),face+Vector3.back*.019f,new Vector3(.098f,.073f,.012f),Dark);
                Box("Window sash",face+Vector3.back*.026f,new Vector3(.011f,.073f,.010f),brass);
            }
        }
        public void Light(int i,bool lit)
        {
            if ((uint)i >= panes.Length || panes[i]==null) return;
            color.SetColor(BaseColor,lit?Warm:Dark);
            panes[i].SetPropertyBlock(color);
        }
        MeshRenderer Box(string name,Vector3 p,Vector3 size,Color tint)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name=name;
            go.transform.SetParent(transform,false);
            go.transform.localPosition=p;
            go.transform.localScale=size;
            if(go.TryGetComponent(out Collider hit)) {hit.enabled=false;Destroy(hit);}
            var r=go.GetComponent<MeshRenderer>();
            r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            color.SetColor(BaseColor,tint);
            r.SetPropertyBlock(color);
            return r;
        }
    }
}
