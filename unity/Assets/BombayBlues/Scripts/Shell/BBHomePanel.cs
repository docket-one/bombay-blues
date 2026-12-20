using System;
using System.Collections.Generic;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BombayBlues.Shell
{
    // A single raycast surface for the rail, featured title and three shortcuts.
    public static class BBHomePanel
    {
        public const float Width = 672f;
        const float Height = 368f;
        static readonly Color Ice = new(.63f,.88f,1f);
        static readonly Color Slate = new(.13f,.19f,.26f,.95f);

        public static RectTransform Build(Transform root, bool room, BBLauncher.Tile[] rail,
            IReadOnlyList<DemoCatalog.Entry> catalog, Func<string,bool> ready, string recent,
            Action<DemoCatalog.Entry> select)
        {
            var panel = BB.Canvas("Home", root, new Vector2(Width,Height), BBLauncher.k_Distance,
                new Color(.055f,.085f,.135f,room ? .79f : .96f), 26);
            panel.gameObject.AddComponent<GazeCanvas>();
            BB.Surface("Grip",panel,new Vector2(0,174),new Vector2(65,4),new Color(.72f,.81f,.9f,.68f),2);
            Text(panel,"Bombay Blues",new Vector2(-198,146),230,24,Color.white);
            Text(panel,room ? "Your Room" : "Monsoon Penthouse",new Vector2(183,146),258,18,Ice,true);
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
                BB.Icon("Symbol",rect,icon,18,new Vector2(-54,0),Ice);
                Text(rect,label,new Vector2(12,0),105,18,Color.white);
            }

            // One store lookup per entry, only when opening Home. Installed titles lead.
            var picks = new List<(DemoCatalog.Entry entry,bool installed)>();
            int installedCount = 0;
            foreach (var entry in catalog)
            {
                if (entry == null || string.IsNullOrEmpty(entry.Id)) continue;
                if (ready(entry.Id))
                {
                    picks.Insert(entry.Id == recent ? 0 : installedCount,(entry,true));
                    installedCount++;
                }
                else if (picks.Count < 4) picks.Add((entry,false));
                if (picks.Count > 4) picks.RemoveAt(4);
                if (installedCount == 4 && (string.IsNullOrEmpty(recent) || picks[0].entry.Id == recent)) break;
                installedCount = Mathf.Min(4, installedCount);
            }
            if (picks.Count == 0)
                Text(panel,"Open Store to browse experiences",new Vector2(88,0),426,22,Color.white);
            for (int i=0; i<picks.Count; i++)
            {
                var (entry,installed) = picks[i];
                bool hero = i==0;
                var size = hero ? new Vector2(468,161) : new Vector2(148,108);
                var at = hero ? new Vector2(82,39) : new Vector2(82+(i-2)*160,-107);
                var card = BB.Card(entry.Id,panel,at,size,BBButton.Variant.Text,()=>select(entry));
                var rect = (RectTransform)card.transform;
                var rim = BB.Surface("Focus",rect,Vector2.zero,size+Vector2.one*5,Ice,20);
                rim.transform.SetAsFirstSibling();
                rect.gameObject.AddComponent<BBHoverGlow>().Initialize(card.Button,rim);
                var mask = BB.Surface("Cover",rect,Vector2.zero,size,Color.white,18);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
                mask.transform.SetSiblingIndex(2);
                var parent = mask.rectTransform;
                BB.Surface("Base",parent,Vector2.zero,size,Slate,0);
                if (entry.Art)
                {
                    float aspect = entry.Art.rect.width / entry.Art.rect.height;
                    float w = Mathf.Max(size.x, (hero ? size.y : 74)*aspect);
                    var art = BB.Surface("Art",parent,new Vector2(0,hero ? 0 : 17),new Vector2(w,w/aspect),Color.white,0);
                    art.sprite=entry.Art;
                }
                if (hero)
                {
                    var shade = BB.Surface("Shadow",parent,Vector2.zero,size,new Color(.015f,.025f,.05f,.99f),0);
                    shade.sprite=BBShapes.FadeUp;
                    Text(rect,entry.Title,new Vector2(-48,-47),332,29,Color.white);
                    BB.Surface("Action",rect,new Vector2(165,-46),new Vector2(108,40),Ice,20);
                    var action = Text(rect,installed ? "Open" : "Details",new Vector2(165,-46),100,18,Slate);
                    action.alignment=TextAlignmentOptions.Center;
                }
                else
                {
                    BB.Surface("Footer",parent,new Vector2(0,-36),new Vector2(148,36),Slate,0);
                    var caption=Text(rect,entry.Title,new Vector2(0,-36),138,17,Color.white);
                    caption.alignment=TextAlignmentOptions.Center;
                    if (!installed)
                    {
                        BB.Surface("Badge",rect,new Vector2(50,31),new Vector2(28,28),Slate,14);
                        BB.Icon("Store",rect,"plus",16,new Vector2(50,31),Color.white);
                    }
                }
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
