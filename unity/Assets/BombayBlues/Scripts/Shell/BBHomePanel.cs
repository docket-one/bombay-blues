using System;
using BombayBlues.UI;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;

namespace BombayBlues.Shell
{
    public static class BBHomePanel
    {
        public const float Width = 672f;
        const float Height = 368f;
        static readonly Color Ice = new(.63f,.88f,1f);
        static readonly (string label,string icon,int rgb)[] Apps = {
            ("Browser","search",0x3264d8), ("Files","memories",0xb17423), ("Media","photo",0xbb4386), ("YouTube","play",0xce3642),
            ("Phone apps","phone",0x1a947c), ("Cinema","cinema",0x7850be), ("Mirror","screen-size",0x2569a2), ("Escapes","escape",0x147e8a),
            ("Gestures","hand",0x6654b6), ("ScreenSnap","record",0xd45838), ("Music","volume",0x296cc1), ("Friends","profile",0x9d5497)
        };

        public static RectTransform Build(Transform root, bool room, BBLauncher.Tile[] rail, Action<string> select)
        {
            var panel = BB.Canvas("Home", root, new Vector2(Width,Height), BBLauncher.k_Distance,
                new Color(.055f,.085f,.135f,room ? .79f : .96f), 26);
            panel.gameObject.AddComponent<GazeCanvas>();
            BB.Surface("Grip",panel,new Vector2(0,174),new Vector2(65,4),new Color(.72f,.81f,.9f,.68f),2);
            Text(panel,"Bombay Blues",new Vector2(-198,146),230,23,Color.white);
            Text(panel,room ? "Your Room" : "Monsoon Penthouse",new Vector2(183,146),258,17,Ice,true);
            BB.Surface("Divider", panel, new Vector2(-166,-21),new Vector2(1,277),new Color(1,1,1,.13f),0);
            for (int i=0; i<rail.Length; i++)
            {
                var tile = rail[i];
                string label = room && tile.Title == "Your room" ? "Penthouse" : tile.Title;
                var icon = tile.Title switch { "Library"=>"apps", "Store"=>"plus", "Settings"=>"settings",
                    _ => room ? "home" : "room" };
                var button = BB.Card(label,panel,new Vector2(-251,87-68*i),new Vector2(146,58),
                    BBButton.Variant.Text,()=>tile.Open?.Invoke());
                var rect = (RectTransform)button.transform;
                BB.Icon("Symbol",rect,icon,16,new Vector2(-54,0),Ice);
                Text(rect,label,new Vector2(12,0),105,17,Color.white);
            }
            for (int i=0; i<Apps.Length; i++)
            {
                var (name,icon,rgb) = Apps[i];
                var pos = new Vector2(-94+118*(i%4),77-96*(i/4));
                var button = BB.Card(name,panel,pos,new Vector2(110,88),BBButton.Variant.Text,()=>select(name));
                var rect = (RectTransform)button.transform;
                var color = new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
                BB.Surface("Badge",rect,new Vector2(0,12),new Vector2(42,42),color,13);
                BB.Icon("Symbol",rect,icon,22,new Vector2(0,12),Color.white);
                Text(rect,name,new Vector2(0,-23),110,16,Color.white).alignment=TextAlignmentOptions.Center;
            }
            return panel;
        }

        static TMP_Text Text(RectTransform rect,string text,Vector2 pos,float width,float size,Color color,bool right=false)
        {
            var label=BB.Text("Caption",rect,text,BBTheme.Type.Headline,pos,new Vector2(width,size*1.46f),
                color,right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left);
            label.fontSize=size;
            label.textWrappingMode=TextWrappingModes.NoWrap;
            return label;
        }
    }
}