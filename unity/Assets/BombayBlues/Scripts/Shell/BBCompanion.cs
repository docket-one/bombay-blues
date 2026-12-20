using BombayBlues.UI;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;

namespace BombayBlues.Shell
{
    // Owned by the persistent shell. One music source survives menu changes.
    public sealed class BBCompanion : MonoBehaviour
    {
        const string Preference = "BB.Score";
        const int Slots = 5;
        static readonly string[] Modes = { "Off", "Low", "Theme", "Phone" };
        AudioSource source;
        int mode;
        RectTransform panel;
        TMP_Text status, transcript;
        BBButton modeButton, compose;
        readonly BBButton[] slots = new BBButton[Slots];
        int selected = -1;
        float nextPoll;
        bool friends;
        bool paused, started;
        string last = "";
        public bool Open => panel && panel.gameObject.activeSelf;
        public Transform Root => panel;
        public bool Private => Open && friends;
        public static float Gain(int setting, bool menu, bool quiet, bool blocked)
        {
            if (!menu || blocked || setting is not (1 or 2)) return 0;
            return (setting == 1 ? .095f : .27f) * (quiet ? .42f : 1);
        }

        public void Initialize()
        {
            mode = Mathf.Clamp(PlayerPrefs.GetInt(Preference, 2), 0, 3);
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.volume = 0;
            source.loop = true;
            source.clip = Resources.Load<AudioClip>("BBSounds/marine-drive");
        }

        public void Mix(bool menu, bool quiet, bool blocked)
        {
            if (!source || !source.clip) return;
            bool silent = blocked || paused || !Application.isFocused || (Private && selected >= 0) || mode is 0 or 3;
            float target = Gain(mode, menu, quiet, silent);
            source.volume = silent ? 0 : Mathf.MoveTowards(source.volume, target,
                Time.unscaledDeltaTime * (target < source.volume ? 1.8f : .52f));
            if (source.volume > 0 && !source.isPlaying)
            {
                if (started) source.UnPause();
                else { source.Play(); started = true; }
            }
            if (source.volume == 0 && source.isPlaying) source.Pause();
        }

        void OnApplicationPause(bool value)
        {
            paused = value;
            if (!value) return;
            if (source) source.Pause();
            if (Private && selected >= 0) Close();
        }

        void OnDisable()
        {
            if (source) source.Pause();
            Close();
        }

        static T Call<T>(string method, T fallback, bool activity, params object[] values)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var bridge = new AndroidJavaClass("com.bombayblues.bridge.BBCompanion");
                if (!activity) return bridge.CallStatic<T>(method);
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var owner = player.GetStatic<AndroidJavaObject>("currentActivity");
                object[] args = new object[values.Length+1];
                args[0] = owner;
                values.CopyTo(args,1);
                if (typeof(T) == typeof(int)) bridge.CallStatic(method,args);
                else return bridge.CallStatic<T>(method,args);
            }
            catch (AndroidJavaException) { BBToasts.Show("apps","Phone action unavailable"); }
#endif
            return fallback;
        }

        public void Close()
        {
            if (!panel) return;
            if (friends) Call("clear",0,true);
            panel.gameObject.SetActive(false);
            Destroy(panel.gameObject);
            panel = null;
            selected = -1;
        }

        TMP_Text Label(string value, float y, float height)
        {
            var label = BB.Text("Label",panel,value,BBTheme.Type.Callout,new Vector2(0,y),new Vector2(328,height));
            label.richText = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        BBButton Action(string title, float y, UnityEngine.Events.UnityAction click, float x = 0, float width = 316)
        {
            var b = BB.Button(title,panel,title,BBButton.Variant.Tonal,new Vector2(x,y),click,width:width);
            b.Label.richText = false;
            b.Label.overflowMode = TextOverflowModes.Ellipsis;
            return b;
        }

        public void Show(bool people, Transform head, float yaw, int slot = -1)
        {
            Close();
            friends = people;
            selected = slot;
            panel = BB.Canvas(people ? "Friends" : "Music",transform,new Vector2(360,520),2f,
                BBTheme.SurfaceContainer,BBTheme.k_ShapePanel);
            panel.gameObject.AddComponent<GazeCanvas>();
            BBPlace.Around(panel,head.position,yaw,-5,2f);
            BB.IconButton("Close",panel,"close",BBButton.Variant.Text,new Vector2(140,218),Close);
            Label(people ? "Friends" : "Music",218,40).fontSize = 26;
            status = Label("",people && slot<0 ? -258 : -224,54);
            nextPoll = 0;
            last = "";
            if (!people)
            {
                Label("Marine Drive  ·  Bombay Blues",155,48);
                modeButton = Action("Music · "+Modes[mode],94,()=> {
                    SetMode((mode+1)%Modes.Length);
                    status.text = mode == 3 ? "Controls the active media app" : "Music preference saved";
                });
                Label("Phone player",25,36);
                Label("Start Spotify or YouTube Music on your phone first.",-28,68);
                Action("Play / pause",-96,()=>Key(85));
                Action("Previous",-160,()=>Key(88),-81,154);
                Action("Next",-160,()=>Key(87),81,154);
                status.text = "Use with a background player";
                return;
            }
            if (slot < 0)
            {
                panel.sizeDelta = new Vector2(360,620);
                status.rectTransform.anchoredPosition = new Vector2(0,-286);
                Action("Add from phone",152,()=>Call("pick",0,true));
                for (int i = 0; i < Slots; i++)
                {
                    int index = i;
                    slots[i] = Action("Friend "+(i+1),88-i*64,()=>Show(true,head,yaw,index));
                    slots[i].gameObject.SetActive(false);
                }
                Label("Marine Drive", -173, 32);
                BBButton play = null;
                play = Action(mode is 1 or 2 ? "Pause" : "Play", -226, () => {
                    SetMode(mode is 1 or 2 ? 0 : 2);
                    play.Text = mode is 1 or 2 ? "Pause" : "Play";
                }, -81,154);
                Action("Music", -226, ()=>Show(false,head,yaw),81,154);
                RefreshList();
                status.text = "Saved on this phone only";
                return;
            }
            Label(Call("name","",true,slot),160,40);
            transcript = Label("Dictate a message. Review it in your phone’s texting app before sending.",71,130);
            Action("Dictate",-35,()=> {
                transcript.text = "";
                compose.Interactable = false;
                Call("listen",0,true);
            });
            compose = Action("Open Messages",-99,()=> {
                if (!Call("compose",false,true,slot)) status.text = "No messaging app available";
            });
            compose.Interactable = false;
            Action("Back",-163,()=>Show(true,head,yaw),-81,154);
            Action("Remove",-163,()=> { Call("remove",0,true,slot); Show(true,head,yaw); },81,154);
        }

        void SetMode(int value)
        {
            mode = value;
            PlayerPrefs.SetInt(Preference,value);
            PlayerPrefs.Save();
            if (modeButton) modeButton.Text = "Music · "+Modes[mode];
        }

        void Key(int code)
        {
            if (!Call("key",false,true,code)) { status.text = "Phone controls unavailable"; return; }
            if (mode != 3) SetMode(3);
            status.text = "Command sent to Android";
        }

        void RefreshList()
        {
            for (int i=0; i<Slots; i++)
            {
                var name = Call("name","",true,i);
                slots[i].Text = name;
                slots[i].gameObject.SetActive(!string.IsNullOrEmpty(name));
            }
        }

        void Update()
        {
            if (!Private || paused || Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime+.25f;
            var message = Call("status","Android required",false);
            if (message == last) return;
            last = message;
            status.text = message;
            if (selected < 0) RefreshList();
            else
            {
                var draft = Call("draft","",false);
                if (!string.IsNullOrEmpty(draft)) transcript.text = draft;
                compose.Interactable = !string.IsNullOrEmpty(draft);
            }
        }
    }
}
