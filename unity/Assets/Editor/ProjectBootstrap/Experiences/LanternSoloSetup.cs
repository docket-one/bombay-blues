using BombayBlues.Experiences;
using CardboardXR.Demos;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    sealed class LanternSoloSetup : DemoSetup
    {
        public override string Name => "LanternSolo";
        public override int Order => 29;
        public override DemoCatalog.Entry Entry => new()
        {
            Id="lantern-solo",Title="Lantern",Category="arcade",Icon="arcade",
            Tagline="Horror escape",
            Description="The old pump house goes dark. Three solo shifts: collect fuses, hide from the watcher, prime the pump and find the outfall.",
            Tint=new Color(.32f,.43f,.35f),
            Art=EnsureArtwork(),
            Requirements=new DemoRequirements{SixDof=Need.Off,Passthrough=Need.Off,Hands=Need.Off}
        };

        // Render an authored miniature of the cast-iron gallery, not the generic Arcade tile.
        static Sprite EnsureArtwork()
        {
            string path=WorldBuilder.TilesFolder+"/lantern-solo.jpg";
            if(System.IO.File.Exists(path))return WorldBuilder.Tile("lantern-solo");
            const int w=512,h=320;
            var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
            var rows=new Color32[w*h];
            Color coal=new Color(.055f,.082f,.086f),green=new Color(.17f,.28f,.27f),warm=new Color(.92f,.58f,.27f);
            var rng=new System.Random(179);
            for(int q=0;q<h;q++) for(int p=0;p<w;p++)
            {
                float x=(p+.5f)/w*2f-1f,y=(q+.5f)/h*2f-1f;
                float arch=Mathf.Max(Mathf.Abs(x)*.92f,Mathf.Abs(y-.04f)*.94f);
                float vanishing=Mathf.Exp(-(x*x*3.1f+(y-.08f)*(y-.08f)*2.1f));
                var c=Color.Lerp(coal,green,.28f*vanishing);
                for(int ring=0;ring<5;ring++)
                {
                    float span=.13f+ring*.157f;
                    float edge=1f-Mathf.SmoothStep(0,1,Mathf.Abs(arch-span)/(.014f+ring*.004f));
                    c=Color.Lerp(c,green*(.59f+.07f*ring),edge*.7f);
                }
                float cone=Mathf.Clamp01(1f-Mathf.Abs(x-.40f*(y+.75f))/(.16f+.26f*(y+1f)));
                float light=cone*cone*Mathf.SmoothStep(0,1,(y+.9f)*1.2f)*Mathf.SmoothStep(0,1,(1.35f-y)/.72f);
                c=Color.Lerp(c,warm,light*.42f*vanishing);
                if(y<-.2f)
                {
                    float rib=Mathf.Abs(Mathf.Sin(x*(2.2f-y*9f)*Mathf.PI));
                    c=Color.Lerp(c,coal,.46f*(rib<.08f?1f:0f));
                }
                // Two overlapping flanged pressure mains at the near left.
                float pipe=Mathf.Abs(x+.58f-.11f*y);
                if(pipe<.11f && y<.68f)c=Color.Lerp(coal,green,Mathf.Sin((pipe+.10f)*11f)*.72f);
                if(pipe<.13f && Mathf.Abs(Mathf.Sin((y+.12f)*7.4f))<.10f)c=Color.Lerp(green,warm,.31f);
                // Small lit pump face at the center, behind the silhouette of its wheel.
                float dx=(x-.10f)*1.5f,dy=(y+.14f)*1.1f,r=Mathf.Sqrt(dx*dx+dy*dy);
                if(r<.19f && r>.132f)c=Color.Lerp(green,warm,.68f);
                if(r<.18f&&(Mathf.Abs(dx)<.012f||Mathf.Abs(dy)<.013f))c=Color.Lerp(green,warm,.49f);
                if(r<.031f)c=warm;
                c*=Mathf.Lerp(.96f,1.05f,(float)rng.NextDouble());
                c*=Mathf.Lerp(.98f,.48f,Mathf.Clamp01((arch-.70f)*1.4f));
                rows[p+q*w]=c;
            }
            tex.SetPixels32(rows);tex.Apply(false);
            System.IO.File.WriteAllBytes(path,tex.EncodeToJPG(92));
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            return WorldBuilder.Tile("lantern-solo");
        }


        public override void BuildScene(string folder)
        {
            var lit=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Wet ceramic and iron"};
            lit.SetFloat("_Smoothness",.38f);
            lit.SetFloat("_Metallic",.14f);
            StereoBuilder.SaveAsset(lit,folder+"/LanternWetCeramic.mat");
            var mark=new Material(DemoAssets.Unlit){name="Lantern safety markings"};
            StereoBuilder.SaveAsset(mark,folder+"/LanternMarks.mat");
            var demo=new GameObject("Lantern waterworks").AddComponent<LanternSolo>();
            var so=new SerializedObject(demo);
            so.FindProperty("m_Lit").objectReferenceValue=lit;
            so.FindProperty("m_Mark").objectReferenceValue=mark;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
