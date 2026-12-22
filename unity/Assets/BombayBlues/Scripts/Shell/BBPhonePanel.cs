using System;
using BombayBlues.UI;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;

namespace BombayBlues.Shell
{
    public sealed class BBPhonePanel : MonoBehaviour
    {
        public RectTransform Root { get; private set; }
        readonly BBButton[] rows = new BBButton[4];
        BBButton prev, next, up;
        TMP_Text status;
        int revision;
        float poll;
        bool listing, nested;
        const string Bridge = "com.bombayblues.bridge.BBAccess";

        public void Close()
        {
            if (!Root) return;
            if (listing)
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using var bridge = new AndroidJavaClass(Bridge);
                bridge.CallStatic("reset");
#endif
            }
            listing = false;
            Root.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(Root.gameObject);
            else DestroyImmediate(Root.gameObject);
            Root = null;
        }

        void OnDisable() => Close();

        void Run(int code)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var bridge = new AndroidJavaClass(Bridge);
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var owner = player.GetStatic<AndroidJavaObject>("currentActivity");
                bridge.CallStatic("action",owner,code);
                if (listing)
                {
                    foreach (var item in rows) item.gameObject.SetActive(false);
                    revision=-1;
                }
                else status.text=bridge.CallStatic<string>("status");
                poll=0;
            }
            catch (AndroidJavaException) { status.text="Phone action unavailable"; }
#else
            status.text="Requires an Android phone";
#endif
        }

        BBButton Button(string label,float y,Action action,float x=0,float width=432)
        {
            var button=BB.Button(label,Root,label,BBButton.Variant.Tonal,new Vector2(x,y),()=>action(),width:width);
            button.Label.richText=false;
            button.Label.textWrappingMode=TextWrappingModes.NoWrap;
            button.Label.overflowMode=TextOverflowModes.Ellipsis;
            return button;
        }

        public void Show(string name, Transform head, Action mirror, Action media)
        {
            Close();
            if (name=="Browser")
            {
                Root=BB.Canvas(name,transform,new Vector2(766,514),1.65f,BBTheme.SurfaceContainer,BBTheme.k_ShapePanel);
                Root.gameObject.AddComponent<GazeCanvas>();
                Root.gameObject.AddComponent<BBWindow>();
                BBPlace.Around(Root,head.position,BBFollow.HeadingOf(head,0),-5,1.65f);
                Root.gameObject.AddComponent<BBBrowserView>().Initialize(Close);
                return;
            }
            Root=BB.Canvas(name,transform,new Vector2(480,530),1.65f,BBTheme.SurfaceContainer,BBTheme.k_ShapePanel);
            Root.gameObject.AddComponent<GazeCanvas>();
            Root.gameObject.AddComponent<BBWindow>();
            BBPlace.Around(Root,head.position,BBFollow.HeadingOf(head,0),-5,1.65f);
            BB.IconButton("Close",Root,"close",BBButton.Variant.Text,new Vector2(192,223),Close);
            BB.Text("Title",Root,name,BBTheme.Type.Headline,new Vector2(0,223),new Vector2(290,40));
            status=BB.Text("Status",Root,"",BBTheme.Type.Caption,new Vector2(0,-229),new Vector2(440,52),BBTheme.OnSurfaceVariant);
            bool files=name=="Files", apps=name=="Phone apps";
            if (!files && !apps)
            {
                BB.Text("Instructions",Root,"To watch in VR, choose My Phone in Mirror and share just your YouTube app"+
                    ". Android asks on the phone. Protected video may be blank.",BBTheme.Type.Callout,
                    new Vector2(0,94),new Vector2(412,156));
                Button("View with Mirror",-50,()=>{ Close(); mirror(); });
                Button("Open on phone",-124,()=>Run(11));
                status.text="Opening a link leaves VR. Return with Android Back.";
                return;
            }
            listing=true;
            nested=false;
            revision=-1;
            poll=0;
            if (files)
            {
                Button("Choose folder",156,()=>Run(13),-110,212);
                Button("Pick file",156,()=>Run(14),110,212);
            }
            else Button("View one app with Mirror",156,()=>{ Close(); mirror(); });
            for (int i=0;i<rows.Length;i++)
            {
                int row=i;
                rows[i]=Button("Item "+i,91-64*i,()=>Run(row));
                rows[i].gameObject.SetActive(false);
            }
            prev=BB.IconButton("Previous",Root,"chevron-left",BBButton.Variant.Tonal,new Vector2(-181,-168),()=>Run(16));
            next=BB.IconButton("Next",Root,"chevron-right",BBButton.Variant.Tonal,new Vector2(181,-168),()=>Run(17));
            up=Button("Media in VR",-168,()=>{ if (nested) Run(15); else { Close(); media(); } },0,278);
            up.gameObject.SetActive(files);
            prev.Interactable=next.Interactable=false;
            if (apps) Run(12);
        }

        void Update()
        {
            if (!Root || !listing || !Application.isFocused || Time.unscaledTime<poll) return;
            poll=Time.unscaledTime+.25f;
#if UNITY_ANDROID && !UNITY_EDITOR
            using var bridge=new AndroidJavaClass(Bridge);
            int current=bridge.CallStatic<int>("revision");
            if (revision==current) return;
            revision=current;
            int flags=bridge.CallStatic<int>("flags");
            for (int i=0;i<rows.Length;i++)
            {
                string label=bridge.CallStatic<string>("label",i);
                rows[i].Text=label;
                rows[i].gameObject.SetActive(!string.IsNullOrEmpty(label));
            }
            prev.Interactable=(flags&1)!=0;
            next.Interactable=(flags&2)!=0;
            nested=(flags&4)!=0;
            up.Text=nested?"Parent folder":"Media in VR";
            status.text=bridge.CallStatic<string>("status")+"\nFiles and apps open on the phone.";
#endif
        }
    }
}
