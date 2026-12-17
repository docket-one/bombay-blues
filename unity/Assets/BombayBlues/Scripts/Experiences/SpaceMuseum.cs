using System;
using System.Collections.Generic;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace BombayBlues.Experiences
{
    public sealed class SpaceMuseum : Demo
    {
        public const string Id = "space-museum";
        CoreServices core;
        Transform gallery;
        RectTransform menu, card;
        TMP_Text title, detail, status, prompt;
        BBButton[] answers;
        readonly List<Material> materials = new();
        readonly List<Mesh> meshes = new();
        readonly GameObject[] models = new GameObject[3];
        MuseumTour tour;
        static readonly Color Navy = new(.035f,.055f,.105f);
        static readonly Color Slate = new(.095f,.14f,.22f);
        static readonly Color Blue = new(.31f,.76f,.97f);
        static readonly Color Gold = new(.96f,.66f,.24f);
        static readonly Color Ice = new(.79f,.91f,.98f);
        static readonly Color Rust = new(.81f,.36f,.23f);

        public override void OnDemoEnter(CoreServices services)
        {
            core = services;
            tour = new MuseumTour();
            gallery = new GameObject("Night Archive").transform;
            gallery.SetParent(transform, false);
            gallery.SetPositionAndRotation(core.Head.position, Quaternion.Euler(0f, core.Head.eulerAngles.y, 0f));
            BuildWorld();
            BuildInterface();
            ShowGallery();
        }

        public override void OnDemoExit(CoreServices services)
        {
            if (gallery) Destroy(gallery.gameObject);
            foreach (var material in materials) Destroy(material);
            foreach (var mesh in meshes) Destroy(mesh);
            materials.Clear();
            meshes.Clear();
        }

        void BuildInterface()
        {
            menu = Panel("Gallery menu", new Vector2(740,315), new Vector3(0f,-.38f,2.55f));
            Label(menu,"NIGHT ARCHIVE  /  COLLECTION 01",BBTheme.Type.Caption,110,28,BBTheme.AccentText);
            Label(menu,"Space Museum",BBTheme.Type.Title1,66,60,Ice);
            Label(menu,"Choose an exhibit. Aim and tap the viewer button to select.",BBTheme.Type.Body,14,42,Ice);
            for (int i=0; i<3; i++)
            {
                int index=i;
                BB.Button("Exhibit "+i,menu,MuseumTour.Exhibits[i].Short,BBButton.Variant.Tonal,
                    new Vector2((i-1)*220,-46),()=>Open(index),null,205);
            }
            BB.Button("Leave",menu,"Leave museum",BBButton.Variant.Text,new Vector2(0,-107),Leave,null,205);

            card = Panel("Exhibit card",new Vector2(750,410),new Vector3(0f,-.29f,2.60f));
            status = Label(card,"",BBTheme.Type.Caption,173,29,BBTheme.AccentText);
            title = Label(card,"",BBTheme.Type.Title1,131,50,Ice);
            detail = Label(card,"",BBTheme.Type.Body,72,72,Ice);
            prompt = Label(card,"",BBTheme.Type.Callout,0,56,Ice);
            answers=new BBButton[3];
            for(int i=0;i<3;i++)
            {
                int index=i;
                answers[i]=BB.Button("Answer "+i,card,"",BBButton.Variant.Tonal,
                    new Vector2((i-1)*223,-67),()=>Answer(index),null,210);
            }
            BB.Button("Back",card,"All exhibits",BBButton.Variant.Text,new Vector2(-226,-151),ShowGallery,null,205);
            BB.Button("New tour",card,"New tour",BBButton.Variant.Text,new Vector2(0,-151),ResetTour,null,205);
            BB.Button("Exit",card,"Leave museum",BBButton.Variant.Text,new Vector2(226,-151),Leave,null,205);
        }

        RectTransform Panel(string name,Vector2 size,Vector3 at)
        {
            var root=BB.Canvas(name,gallery,size,at.z,Navy,BBTheme.k_ShapePanel);
            root.localPosition=at; root.localRotation=Quaternion.identity;
            root.GetComponent<Canvas>().sortingOrder=14;
            root.gameObject.AddComponent<GazeCanvas>();
            return root;
        }

        static TMP_Text Label(RectTransform root,string value,BBTheme.Type style,float y,float height,Color color)
            => BB.Text("Label",root,value,style,new Vector2(0,y),new Vector2(root.sizeDelta.x-54,height),color);

        void ShowGallery()
        {
            menu.gameObject.SetActive(true);
            card.gameObject.SetActive(false);
            for(int i=0;i<models.Length;i++) { models[i].transform.localPosition=new Vector3((i-1)*1.82f,.78f,4.65f); models[i].SetActive(true); }
        }

        void Open(int i)
        {
            tour.Open(i);
            menu.gameObject.SetActive(false);
            card.gameObject.SetActive(true);
            for(int n=0;n<models.Length;n++) models[n].SetActive(n==i);
            models[i].transform.localPosition=new Vector3(0,.78f,4.65f);
            RefreshCard();
        }

        void RefreshCard()
        {
            var item=MuseumTour.Exhibits[tour.Selected];
            var question=tour.CurrentQuestion;
            bool complete=tour.Completed(tour.Selected);
            title.text=item.Title;
            detail.text=item.Detail;
            status.text=$"RESEARCH PASS  /  {tour.CompletedCount} OF 3 STAMPS";
            prompt.text=complete ? (tour.CompletedCount==3 ? "Collection complete. Start a new tour for fresh questions." : "Stamp earned. Explore the next exhibit.") : question.Prompt;
            for(int i=0;i<answers.Length;i++)
            {
                answers[i].Text=question.Choices[i];
                answers[i].gameObject.SetActive(!complete);
            }
        }

        void Answer(int i)
        {
            if(tour.Answer(i)) RefreshCard();
            else if(!tour.Completed(tour.Selected)) status.text="NOT QUITE  /  READ THE EXHIBIT AND TRY AGAIN";
        }

        void ResetTour()
        {
            tour.Reset();
            ShowGallery();
        }

        void Leave() => core.Demos.ExitToLobby();

        void BuildWorld()
        {
            // Authored full room: one opaque mesh per palette bucket, no point lights, transparency or moving camera.
            var parts=new Dictionary<Color,List<CombineInstance>>();
            var cube=PrimitiveMesh(PrimitiveType.Cube);
            var sphere=PrimitiveMesh(PrimitiveType.Sphere);
            var cylinder=PrimitiveMesh(PrimitiveType.Cylinder);
            Add(parts,cube,Navy,new Vector3(0,-1.40f,0),new Vector3(26,.28f,26));
            Add(parts,cylinder,Slate,new Vector3(0,-1.24f,1.40f),new Vector3(9,.065f,9));
            var stars = new System.Random(31);
            for(int i=0;i<32;i++)
            {
                float a=i*360f/32f;
                var q=Quaternion.Euler(0,a,0);
                var edge=q*Vector3.forward*11.3f;
                if(i%2==0)
                {
                    Add(parts,cube,Slate,edge+new Vector3(0,1.15f,0),new Vector3(.16f,5.1f,.24f),q);
                    Add(parts,cube,Blue,edge+new Vector3(0,-.72f,0),new Vector3(.19f,.035f,.18f),q);
                }
                Add(parts,cube,Slate,edge+new Vector3(0,3.75f,0),new Vector3(2.26f,.14f,.28f),q);
                Add(parts,cube,Slate,edge+new Vector3(0,-.86f,0),new Vector3(2.26f,.17f,.28f),q);
                for(int j=0;j<5;j++)
                {
                    var spot=Quaternion.Euler(-(12f+(float)stars.NextDouble()*52f), a+(float)stars.NextDouble()*11f,0)*Vector3.forward*34f;
                    float s=.035f+(float)stars.NextDouble()*.055f;
                    Add(parts,cube,j==0?Blue:Ice,spot,new Vector3(s,s,s));
                }
            }
            // Saturn-like decorative waypoint, deliberately not a scale model.
            Add(parts,sphere,Blue,new Vector3(-10,6,23),new Vector3(4.2f,4.2f,4.2f));
            Add(parts,cylinder,Slate,new Vector3(-10,6,23),new Vector3(6.5f,.025f,6.5f),Quaternion.Euler(24,0,-18));
            Add(parts,cylinder,Gold,new Vector3(0,-.95f,4.65f),new Vector3(3.3f,.035f,3.3f));
            Add(parts,cylinder,Navy,new Vector3(0,-.89f,4.65f),new Vector3(3.10f,.045f,3.10f));
            Bake("Meridian observatory",gallery,parts);

            for(int i=0;i<models.Length;i++)
            {
                var station=new GameObject(MuseumTour.Exhibits[i].Short);
                station.transform.SetParent(gallery,false);
                models[i]=station;
                parts=new Dictionary<Color,List<CombineInstance>>();
                Add(parts,cylinder,Slate,new Vector3(0,-1.22f,0),new Vector3(1.18f,.50f,1.18f));
                Add(parts,cylinder,Gold,new Vector3(0,-.73f,0),new Vector3(1.23f,.035f,1.23f));
                Add(parts,cylinder,Navy,new Vector3(0,-.68f,0),new Vector3(1.16f,.025f,1.16f));
                if(i==0)
                {
                    Add(parts,cube,Gold,new Vector3(0,-.05f,0),new Vector3(.82f,.52f,.72f));
                    Add(parts,cube,Ice,new Vector3(0,.40f,0),new Vector3(.61f,.42f,.57f));
                    Add(parts,cube,Navy,new Vector3(0,.45f,-.31f),new Vector3(.33f,.12f,.03f));
                    for(int leg=0;leg<4;leg++)
                    {
                        var q=Quaternion.Euler(0,45+leg*90,0);
                        Add(parts,cube,Gold,q*new Vector3(0,-.37f,.48f),new Vector3(.06f,.60f,.07f),q*Quaternion.Euler(-52,0,0));
                        Add(parts,cylinder,Ice,q*new Vector3(0,-.57f,.68f),new Vector3(.23f,.023f,.23f));
                    }
                }
                else if(i==1)
                {
                    for(int q=-2;q<=2;q++) for(int r=-2;r<=2;r++)
                    {
                        int distance=Math.Max(Math.Abs(q),Math.Max(Math.Abs(r),Math.Abs(q+r)));
                        if(distance>2 || distance==0)continue;
                        Add(parts,cylinder,(q+r)%2==0?Gold:Ice,new Vector3(.275f*(q+r*.5f),.11f+r*.24f,-.10f),
                            new Vector3(.23f,.025f,.23f),Quaternion.Euler(90,0,0));
                    }
                    Add(parts,cube,Blue,new Vector3(0,-.63f,.11f),new Vector3(1.55f,.04f,.63f),Quaternion.Euler(0,25,-6));
                    Add(parts,cube,Slate,new Vector3(0,-.58f,.11f),new Vector3(1.40f,.03f,.53f),Quaternion.Euler(0,25,-6));
                }
                else
                {
                    Add(parts,cube,Ice,new Vector3(0,-.03f,0),new Vector3(.72f,.28f,1.03f));
                    Add(parts,cube,Gold,new Vector3(.20f,.22f,-.35f),new Vector3(.09f,.48f,.10f));
                    Add(parts,cube,Ice,new Vector3(.20f,.47f,-.37f),new Vector3(.32f,.14f,.17f));
                    for(int side=-1;side<=1;side+=2) for(int w=-1;w<=1;w++)
                    {
                        var pos=new Vector3(side*.49f,-.29f,w*.44f);
                        Add(parts,cylinder,Slate,pos,new Vector3(.35f,.105f,.35f),Quaternion.Euler(0,0,90));
                        Add(parts,cylinder,Rust,pos+Vector3.right*side*.11f,new Vector3(.15f,.02f,.15f),Quaternion.Euler(0,0,90));
                    }
                }
                Bake("Sculpture",station.transform,parts);
            }
        }

        static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var template=GameObject.CreatePrimitive(type);
            template.SetActive(false);
            var mesh=template.GetComponent<MeshFilter>().sharedMesh;
            Destroy(template);
            return mesh;
        }

        static void Add(Dictionary<Color,List<CombineInstance>> parts,Mesh mesh,Color color,Vector3 pos,Vector3 scale,Quaternion? turn=null)
        {
            if(!parts.TryGetValue(color,out var list)) parts[color]=list=new List<CombineInstance>();
            list.Add(new CombineInstance{ mesh=mesh, transform=Matrix4x4.TRS(pos,turn??Quaternion.identity,scale) });
        }

        void Bake(string label,Transform parent,Dictionary<Color,List<CombineInstance>> parts)
        {
            var shader=Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            foreach(var bucket in parts)
            {
                var obj=new GameObject(label+" palette");
                obj.transform.SetParent(parent,false);
                var mesh=new Mesh();
                mesh.CombineMeshes(bucket.Value.ToArray());
                meshes.Add(mesh);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=obj.AddComponent<MeshRenderer>();
                var material=new Material(shader);
                material.color=bucket.Key;
                materials.Add(material);
                renderer.sharedMaterial=material;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
            }
        }
    }
}
