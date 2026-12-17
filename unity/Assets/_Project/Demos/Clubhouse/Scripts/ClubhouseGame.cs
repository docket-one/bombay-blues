using System;
using System.Collections.Generic;
using BombayBlues.UI;
using CardboardXR.Demos;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CardboardXR.Clubhouse
{
    public sealed class ClubhouseGame : Demo
    {
        enum View { Menu, Quiz, QuizFeedback, TableReady, Show, Recall, Result }
        View view;
        CoreServices core;
        Transform stage, shared, salon, terrace;
        readonly List<Material> materials=new List<Material>();
        readonly Transform[] pads=new Transform[4];
        readonly TMP_Text[] padText=new TMP_Text[4];
        readonly Material[] padMats=new Material[4];
        readonly string[] symbols={"RING","WAVE","STAR","ARCH"};
        readonly Color[] accents={BBTheme.AccentText,BBTheme.GameTeal,BBTheme.GameCoral,BBTheme.OnSurfaceVariant};
        TMP_Text title, main, sub, backCaption;
        TableRound table;
        QuizRound quiz;
        uint seed;
        int mode;
        float showStart;
        const float Cue=.82f;
        bool exiting;

        public override void OnDemoEnter(CoreServices services)
        {
            core=services;
            var head=core.Head;
            stage=new GameObject("Clubhouse stationary seat").transform;
            stage.SetParent(transform,false); stage.position=head.position;
            var forward=Vector3.ProjectOnPlane(head.forward,Vector3.up);
            if(forward.sqrMagnitude>.01f)stage.rotation=Quaternion.LookRotation(forward,Vector3.up);
            var today=DateTime.Today;
            seed=(uint)(today.Year*1000+today.DayOfYear);
            Build();
            Menu();
        }
        public override void OnDemoExit(CoreServices services)
        {
            core=null;
            if(stage!=null)Destroy(stage.gameObject);
            foreach(var m in materials)Destroy(m);
            materials.Clear();
        }
        void OnApplicationPause(bool pause)
        {
            if(pause && view==View.Show)PresentTable();
        }
        void Update()
        {
            if(core==null||exiting)return;
            var gamepad=Gamepad.current; var key=Keyboard.current;
            if((gamepad?.selectButton.wasPressedThisFrame??false)||(key?.escapeKey.wasPressedThisFrame??false))
            {
                if(view==View.Menu)Exit(); else Menu();
                return;
            }
            bool touch=(Touchscreen.current?.primaryTouch.press.wasPressedThisFrame??false)||(Mouse.current?.leftButton.wasPressedThisFrame??false);
            if(touch && BackInGaze())
            {
                if(view==View.Menu)Exit(); else Menu();
                return;
            }
            if(view==View.Show)
            {
                float t=Time.unscaledTime-showStart;
                if(t>=table.Length*Cue)
                {
                    view=View.Recall; main.text="YOUR TURN"; sub.text="Repeat the sequence. Back returns to the lounge.";
                    PaintPads(symbols);
                }
                else
                {
                    int step=(int)(t/Cue);
                    string cue=t%Cue<.58f?symbols[table.At(step)]:"...";
                    main.text="REMEMBER    "+(step+1)+" / "+table.Length+"\n"+cue;
                    Colorize(t%Cue<.58f?table.At(step):-1);
                }
                return;
            }
            int pad=(gamepad?.buttonWest.wasPressedThisFrame??false)||(key?.digit1Key.wasPressedThisFrame??false)?0:
                (gamepad?.buttonSouth.wasPressedThisFrame??false)||(key?.digit2Key.wasPressedThisFrame??false)?1:
                (gamepad?.buttonEast.wasPressedThisFrame??false)||(key?.digit3Key.wasPressedThisFrame??false)?2:
                (gamepad?.buttonNorth.wasPressedThisFrame??false)||(key?.digit4Key.wasPressedThisFrame??false)?3:
                touch?Focus():-1;
            Colorize(Focus());
            if(pad>=0)Press(pad);
        }
        bool BackInGaze()
        {
            var head=core.Head;
            return Vector3.Dot(head.forward,(backCaption.transform.position-head.position).normalized)>.994f;
        }
        int Focus()
        {
            int hit=-1; float best=.987f;
            for(int i=0;i<4;i++)
            {
                if(!pads[i].gameObject.activeSelf)continue;
                var point=(pads[i].position-core.Head.position).normalized;
                float dot=Vector3.Dot(core.Head.forward,point);
                if(dot>best){best=dot;hit=i;}
            }
            return hit;
        }
        void Colorize(int id)
        { for(int i=0;i<4;i++)padMats[i].color=i==id?Color.Lerp(BBTheme.SurfaceContainerHigh,accents[i],.53f):BBTheme.SurfaceContainerHigh; }
        void PaintPads(params string[] labels)
        {for(int i=0;i<4;i++){pads[i].gameObject.SetActive(i<labels.Length);padText[i].gameObject.SetActive(i<labels.Length);padText[i].text=i<labels.Length?labels[i]:"";}}
        void Menu()
        {
            backCaption.text="CORE LOBBY";
            view=View.Menu; salon.gameObject.SetActive(true);terrace.gameObject.SetActive(false);
            title.text="Clubhouse";
            main.text="Pick a table";
            sub.text="Daily solo challenges. Look and tap, or use the face buttons.";
            PaintPads("BOMBAY\nQUIZ","MEMORY\nTABLE","DEEP\nTABLE","EXIT");
        }
        void OpenActivity(int next)
        {
            mode=next; backCaption.text="LOUNGE";
            salon.gameObject.SetActive(next==0);terrace.gameObject.SetActive(next!=0);
            if(next==0){quiz=new QuizRound(seed); PresentQuiz();}
            else{table=new TableRound(seed,next==2);PresentTable();}
        }
        void PresentQuiz()
        {
            title.text="Bombay Salon";
            view=View.Quiz;
            main.text=quiz.Question;
            sub.text="QUESTION "+quiz.Number+" / 5     |     "+quiz.Score+" CORRECT";
            PaintPads(quiz.Option(0),quiz.Option(1),quiz.Option(2),quiz.Option(3));
        }
        void PresentTable()
        {
            title.text=mode==1?"Memory Table":"Deep Table";
            view=View.TableReady; main.text=table.Length+" TILES. ONE SEQUENCE.";
            sub.text="Watch the large words, then choose the same tiles in order.\nNo time limit for your answer.";
            PaintPads("WATCH","LOUNGE");
        }
        void ShowResult(int score,int max)
        {
            view=View.Result;
            string key="clubhouse.best."+mode;
            int best=Mathf.Max(score,PlayerPrefs.GetInt(key,0));
            PlayerPrefs.SetInt(key,best); PlayerPrefs.Save();
            main.text=score+" / "+max+"   |   BEST "+best;
            sub.text="Best is stored on this device. Replays use today's same challenge.";
            PaintPads("REPLAY","LOUNGE");
        }
        void Exit()
        {
            exiting=true;core.Demos.ExitToLobby();
        }
        void Press(int pad)
        {
            if(!pads[pad].gameObject.activeSelf)return;
            switch(view)
            {
                case View.Menu: if(pad==3)Exit();else OpenActivity(pad); break;
                case View.TableReady:
                    if(pad==1){Menu();break;}
                    view=View.Show;showStart=Time.unscaledTime;sub.text="Watch the center. You answer only after the sequence.";PaintPads(symbols);break;
                case View.Recall:
                    bool ok=table.Submit(pad);
                    if(table.Finished)ShowResult(table.Score,table.Length);
                    else {main.text=ok?"CORRECT   |   "+table.Progress+" / "+table.Length:"TRY AGAIN";}
                    break;
                case View.Quiz:
                    string correct=quiz.Option(quiz.Correct);
                    bool hit=quiz.Answer(pad);
                    view=View.QuizFeedback;
                    main.text=hit?"CORRECT\n"+correct:"ANSWER\n"+correct;
                    sub.text=quiz.Score+" CORRECT";
                    PaintPads(quiz.Finished?"RESULT":"NEXT","LOUNGE");
                    break;
                case View.QuizFeedback:
                    if(pad==1)Menu();else if(quiz.Finished)ShowResult(quiz.Score,5);else PresentQuiz();
                    break;
                case View.Result: if(pad==0)OpenActivity(mode);else Menu();break;
            }
        }
        Material Mat(Color color)
        {
            var m=new Material(Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Color")){color=color};
            materials.Add(m);return m;
        }
        Transform Group(string name){var g=new GameObject(name).transform;g.SetParent(stage,false);return g;}
        Transform Box(Transform parent,string name,Vector3 p,Vector3 s,Material mat)
        {
            var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=name;o.transform.SetParent(parent,false);
            o.transform.localPosition=p;o.transform.localScale=s;o.GetComponent<Collider>().enabled=false;
            o.GetComponent<Renderer>().sharedMaterial=mat;return o.transform;
        }
        TMP_Text Label(string name, Vector3 pos, Vector2 meters, BBTheme.Type style, Color color,
            float maxSize, string value = "")
        {
            float scale = BBTheme.DpToMeters(1f, pos.z);
            var bounds = meters / scale;
            var canvas = BB.Canvas(name + " canvas", stage, bounds, pos.z);
            canvas.localPosition = pos;
            var label = BB.Text(name, canvas, value, style, Vector2.zero, bounds, color);
            label.enableAutoSizing = true;
            label.fontSizeMin = 16f;
            label.fontSizeMax = maxSize;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }
        void Build()
        {
            shared=Group("Brass-lined lounge architecture");salon=Group("Quiz library");terrace=Group("Memory terrace");
            var oak=Mat(new Color(.21f,.13f,.09f));var brass=Mat(BBTheme.AccentText);
            var glass=Mat(BBTheme.Surface);var navy=Mat(BBTheme.SkyNavy);var sea=Mat(BBTheme.Sea);
            var green=Mat(new Color(.10f,.24f,.19f));var parchment=Mat(BBTheme.PrimaryContainer);
            Box(shared,"Stone floor",new Vector3(0,-1.18f,0),new Vector3(17,.12f,17),navy);
            Box(shared,"Ceiling canopy",new Vector3(0,2.64f,0),new Vector3(16,.1f,16),glass);
            for(int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/6;var d=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                var wall=Box(shared,"Inlaid wall",d*6.7f+Vector3.up*.7f,new Vector3(3.53f,3.70f,.08f),i%2==0?navy:sea);
                wall.localRotation=Quaternion.Euler(0,i*30,0);
                var rim=Box(shared,"Ceiling lamp edge",d*6.61f+Vector3.up*2.38f,new Vector3(2.65f,.035f,.022f),brass);rim.localRotation=wall.localRotation;
                var shelf=Box(salon,"Walnut archive shelf",d*5.92f+Vector3.up*.37f,new Vector3(2.52f,2.93f,.23f),oak);shelf.localRotation=wall.localRotation;
                var seat=Box(terrace,"Fenestrated banquette",d*5.39f+Vector3.up*(-.52f),new Vector3(2.52f,.66f,.64f),green);seat.localRotation=wall.localRotation;
                var rail=Box(terrace,"Terrace brass sill",d*5.71f+Vector3.up*.31f,new Vector3(2.52f,.08f,.32f),brass);rail.localRotation=wall.localRotation;
                if(i%3==1)
                {
                    var alcove=Box(terrace,"Blue-hour window",d*6.3f+Vector3.up*.98f,new Vector3(2.48f,1.2f,.09f),sea);alcove.localRotation=wall.localRotation;
                    for(int j=0;j<5;j++)
                    {
                        Vector3 right=Quaternion.Euler(0,i*30,0)*Vector3.right;
                        float h=.18f+.11f*((i+j*7)%5);
                        var tower=Box(terrace,"Marine Drive skyline",d*6.22f+right*(j*.38f-.78f)+Vector3.up*(.41f+h*.5f),new Vector3(.26f,h,.05f),j%3==0?parchment:navy);tower.localRotation=wall.localRotation;
                    }
                }
                else
                {
                    for(int j=0;j<3;j++)
                    {
                        var book=Box(salon,"Inset atlas cabinet",d*5.77f+Vector3.up*(j*.53f-.15f),new Vector3(2.05f,.39f,.11f),j%2==0?parchment:glass);book.localRotation=wall.localRotation;
                    }
                }
            }
            Box(shared,"Reading board",new Vector3(0,.69f,3.08f),new Vector3(3.42f,1.23f,.07f),glass);
            Box(shared,"Brass board lip",new Vector3(0,.06f,3.01f),new Vector3(3.42f,.025f,.025f),brass);
            Box(salon,"Walnut service console",new Vector3(0,-.58f,2.6f),new Vector3(3.3f,.68f,.43f),oak);
            Box(terrace,"Green felt table",new Vector3(0,-.56f,2.6f),new Vector3(3.3f,.62f,.6f),green);
            backCaption=Label("Persistent gaze exit", new Vector3(-1.1f,-.75f,2.66f), new Vector2(.75f,.20f), BBTheme.Type.Headline, BBTheme.AccentText, 23f);
            title=Label("Room", new Vector3(0,1.06f,3.01f), new Vector2(2.9f,.24f), BBTheme.Type.LargeTitle, BBTheme.AccentText, 37f);
            main=Label("Activity", new Vector3(0,.72f,3.01f), new Vector2(2.9f,.40f), BBTheme.Type.Title2, BBTheme.OnSurface, 31f);
            sub=Label("Instructions", new Vector3(0,.28f,3.01f), new Vector2(2.9f,.25f), BBTheme.Type.Body, BBTheme.OnSurfaceVariant, 22f);
            for(int i=0;i<4;i++)
            {
                float x=(i-1.5f)*.82f;
                padMats[i]=Mat(BBTheme.SurfaceContainerHigh);
                pads[i]=Box(shared,"Choice #"+(i+1),new Vector3(x,-.18f,2.37f),new Vector3(.77f,.36f,.10f),padMats[i]);
                padText[i]=Label("Choice label #"+(i+1), new Vector3(x,-.18f,2.30f), new Vector2(.68f,.27f), BBTheme.Type.Headline, BBTheme.OnSurface, 23f);
            }
        }
    }
}
