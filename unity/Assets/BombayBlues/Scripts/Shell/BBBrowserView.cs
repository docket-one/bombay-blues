using System;
using BombayBlues.UI;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BombayBlues.Shell
{
    // All navigation and typing controls are inside the same stereo gaze canvas.
    public sealed class BBBrowserView : MonoBehaviour
    {
        const string Search = "https://www.google.com/search?q=";
        const int Width=1024, Height=640;
        RectTransform panel, keyboard;
        RawImage page;
        Texture2D image;
        TMP_Text location, notice;
        string address="", input="";
        bool editingAddress, shift, symbols;
        float poll, feedback;
        Action close;
        readonly TMP_Text[] letters = new TMP_Text[40];
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject session;
#endif
        public static string Resolve(string value)
        {
            string text = value?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length>2048 || text.Contains("\\")) return null;
            if (!text.Contains("://") && !text.Contains(":") && (text.Contains(" ") || !text.Contains(".")))
                return Search + Uri.EscapeDataString(text);
            if (!text.Contains("://") && text.Contains(":")) return null;
            string full = text.Contains("://") ? text : "https://" + text;
            if (!Uri.TryCreate(full,UriKind.Absolute,out var uri) || uri.Scheme!=Uri.UriSchemeHttps ||
                !string.IsNullOrEmpty(uri.UserInfo) || string.IsNullOrEmpty(uri.Host) ||
                uri.HostNameType==UriHostNameType.Unknown) return null;
            return uri.AbsoluteUri;
        }

        public static Vector2 PagePoint(Rect rect,Vector2 local)
        {
            Vector2 p=Rect.PointToNormalized(rect,local);
            return new Vector2(Mathf.Clamp01(p.x),Mathf.Clamp01(1-p.y));
        }

        public void Initialize(Action onClose)
        {
            panel=(RectTransform)transform;
            close=onClose;
            var nav=Control(panel,"Address",0,217,480,()=>Keyboard(true));
            location=nav;
            location.overflowMode=TextOverflowModes.Ellipsis;
            location.richText=false;
            location.text="Search or enter address";
            BB.IconButton("Back",panel,"back",BBButton.Variant.Tonal,new Vector2(-343,217),()=>Command("back"));
            BB.IconButton("Forward",panel,"chevron-right",BBButton.Variant.Tonal,new Vector2(-278,217),()=>Command("forward"));
            BB.IconButton("Reload",panel,"restart",BBButton.Variant.Tonal,new Vector2(278,217),()=>Command("refresh"));
            BB.IconButton("Close",panel,"close",BBButton.Variant.Tonal,new Vector2(343,217),()=>close());
            var rect=BB.Group("Web page",panel,new Vector2(-53,-12),new Vector2(624,390));
            page=rect.gameObject.AddComponent<RawImage>();
            page.uvRect=new Rect(0,1,1,-1);
            page.color=new Color(.09f,.12f,.16f);
            rect.gameObject.AddComponent<BBWebTap>().Pressed=p=>Press(PagePoint(rect.rect,p));
            Control(panel,"Up",314,145,102,()=>Command("up"));
            Control(panel,"Down",314,83,102,()=>Command("down"));
            Control(panel,"+",314,21,102,()=>Command("+"));
            Control(panel,"−",314,-41,102,()=>Command("-"));
            Control(panel,"Type",314,-103,102,()=>Keyboard(false));
            Control(panel,"Home",314,-165,102,()=>Command("go","https://www.google.com/"));
            // Pinch the corner and pull to resize. Pinch any empty edge to move the window.
            var corner=BB.IconButton("Resize",panel,"screen-size",BBButton.Variant.Text,new Vector2(349,-227),
                ()=>GetComponent<BBWindow>().StepSize());
            corner.gameObject.AddComponent<BBResizeCorner>();
            notice=BB.Text("Status",panel,"Opening browser…",BBTheme.Type.Caption,
                new Vector2(-52,-232),new Vector2(624,38),BBTheme.OnSurfaceVariant);
            notice.richText=false;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity=unity.GetStatic<AndroidJavaObject>("currentActivity");
                session=new AndroidJavaObject("com.bombayblues.bridge.BBBrowser",activity);
                session.Call("start","https://www.google.com/");
            }
            catch(AndroidJavaException){ Fail(); }
#else
            notice.text="Live pages require Android System WebView";
#endif
        }

        TMP_Text Control(RectTransform parent,string label,float x,float y,float width, UnityEngine.Events.UnityAction action)
        {
            var b=BB.Button(label,parent,label,BBButton.Variant.Tonal,new Vector2(x,y),()=>action(),width:width);
            b.Label.rectTransform.sizeDelta=new Vector2(width-8,52);
            b.Label.textWrappingMode=TextWrappingModes.NoWrap;
            b.Label.fontSize=18;
            return b.Label;
        }

        void Keyboard(bool url)
        {
            editingAddress=url;
            input="";
            if (!keyboard)
            {
                keyboard=BB.Group("Keyboard",panel,new Vector2(-53,-12),new Vector2(624,390));
                BB.Surface("Keys",keyboard,Vector2.zero,keyboard.sizeDelta,BBTheme.SurfaceContainer,14,true);
                for (int i=0;i<40;i++)
                {
                    int k=i;
                    letters[i]=Control(keyboard,"Key "+i,-279+62*(i%10),152-62*(i/10),58,()=>Type(letters[k].text));
                }
                Control(keyboard,"Shift",-260,-97,96,()=>{shift=!shift;Keys();});
                Control(keyboard,"#+=",-157,-97,98,()=>{symbols=!symbols;Keys();});
                Control(keyboard,"Space",0,-97,198,()=>Type(" "));
                Control(keyboard,"Delete",206,-97,198,()=>Type("Delete"));
                Control(keyboard,"Cancel",-156,-159,300,HideKeys);
                Control(keyboard,"Enter",156,-159,300,()=>Type("Enter"));
            }
            keyboard.gameObject.SetActive(true);
            page.gameObject.SetActive(false);
            symbols=shift=false;
            Keys();
            location.text=url ? "Search or enter an HTTPS address" : "Typing in the selected web field";
        }

        void Keys()
        {
            const string normal="1234567890qwertyuiopasdfghjkl.zxcvbnm-/_";
            const string extra="!@#$%^&*()[]{}<>~|:;?+=,.'\"/\\_1234567890";
            for (int i=0;i<letters.Length;i++)
                letters[i].text=(symbols?extra:shift?normal.ToUpperInvariant():normal)[i].ToString();
        }

        void HideKeys()
        {
            if (keyboard) keyboard.gameObject.SetActive(false);
            page.gameObject.SetActive(true);
            input="";
            location.text=address;
        }

        void Type(string value)
        {
            if (!editingAddress)
            {
                Command("type",value);
                if (value=="Enter") HideKeys();
                return;
            }
            if (value=="Enter")
            {
                string resolved=Resolve(input);
                if (resolved==null) { location.text="Check the address and use HTTPS"; return; }
                Command("go",resolved);
                HideKeys();
                return;
            }
            if (value=="Delete") { if(input.Length>0) input=input.Substring(0,input.Length-1); }
            else if (input.Length<2048) input+=value;
            location.text=(input.Length>40 ? "…"+input.Substring(input.Length-40) : input)+"|";
        }

        void Press(Vector2 point)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { session?.Call("press",point.x,point.y); }
            catch(AndroidJavaException){ Fail(); }
#endif
        }
        void Command(string action,string value="")
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { session?.Call("command",action,value); }
            catch(AndroidJavaException){ Fail(); }
#endif
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        void Update()
        {
            float now=Time.unscaledTime;
            if (session==null || now<poll) return;
            bool typing=keyboard && keyboard.gameObject.activeSelf;
            poll=now+(typing ? .25f : CardboardXR.Stereo.PowerBudget.Current>=CardboardXR.Stereo.PowerBudget.Severe ? .2f : .066f);
            try
            {
                if(now>=feedback)
                {
                    feedback=now+.25f;
                    address=session.Call<string>("address");
                    if(!typing) location.text=string.IsNullOrEmpty(address) ? "Search or enter address" : address;
                    notice.text=session.Call<string>("status");
                    if(!typing && notice.text=="" && session.Call<bool>("editing"))
                        notice.text="Choose Type to enter text in this field";
                }
                using var data=session.Call<AndroidJavaObject>("latest");
                if(data==null || typing) return;
                var pixels=AndroidJNI.GetDirectByteBuffer(data.GetRawObject());
                if(pixels.Length!=Width*Height*4) { Fail(); return; }
                if(!image)
                {
                    image=new Texture2D(Width,Height,TextureFormat.RGBA32,false) {wrapMode=TextureWrapMode.Clamp};
                    page.texture=image;
                    page.color=Color.white;
                }
                image.LoadRawTextureData(pixels);
                image.Apply(false,false);
            }
            catch(AndroidJavaException){ Fail(); }
        }
        void Fail()
        {
            notice.text="Browser unavailable. Close and reopen to retry.";
            Release();
        }
#endif
        void OnApplicationPause(bool paused){ if(paused && isActiveAndEnabled) close?.Invoke(); }
        void OnDisable()=>Release();
        void Release()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if(session!=null)
            {
                try { session.Call("close"); } catch(AndroidJavaException) { }
                session.Dispose();
                session=null;
            }
#endif
            if (image) { Destroy(image); image=null; }
        }
    }

    public sealed class BBWebTap : MonoBehaviour, IPointerClickHandler
    {
        public Action<Vector2> Pressed;
        public void OnPointerClick(PointerEventData data) =>
            Pressed?.Invoke(transform.InverseTransformPoint(data.pointerCurrentRaycast.worldPosition));
    }
}
