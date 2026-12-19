using UnityEngine;
using UnityEngine.InputSystem;
using CardboardXR.Demos;
using BombayBlues.Input;
using BombayBlues.UI;
using TMPro;
namespace BombayBlues.Experiences
{
    public sealed class BayGames:Demo
    {
        public bool echo;
        public Shader unlit;
        readonly Transform[] balls=new Transform[5];
        readonly int[] sequence=new int[8];
        readonly Material[] colors=new Material[3];
        readonly Vector2[] layout={new(-.98f,-.11f),new(-.5f,.13f),new(0,.22f),new(.5f,.13f),new(.98f,-.11f)};
        Transform head,ring;
        TMP_Text label;
        BBHandCursor hand;
        float time,dwell,points;
        bool paused;
        string previousGuide;
        CoreServices services;

        void Pause(bool value)
        {
            if (paused == value || label == null) return;
            paused = value;
            if (paused)
            {
                previousGuide = label.text;
                label.text = "Paused   /   Tap or press Start to resume";
            }
            else label.text = previousGuide;
        }

        void OnApplicationPause(bool value)
        {
            if (value) Pause(true);
        }
        int level,index,last=-1,blocked=-1,shown=-1;
        enum Phase { Ready, Watch, Repeat, Follow, Result }
        Phase phase;
        public override void OnDemoEnter(CoreServices core)
        {
            services=core;
            head=core.Head;
            hand=FindAnyObjectByType<BBHandCursor>();
            transform.SetPositionAndRotation(head.position,Quaternion.Euler(0,head.eulerAngles.y,0));
            Color[] palette={new(.12f,.43f,.56f),new(1,.64f,.19f),new(.47f,1,.92f)};
            for(int i=0;i<3;i++) colors[i]=new Material(unlit){color=palette[i]};
            for(int i=0;i<balls.Length;i++)
            {
                var ball=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(ball.GetComponent<Collider>());
                ball.transform.SetParent(transform,false);
                balls[i]=ball.transform;
                balls[i].localPosition=new Vector3(layout[i].x,layout[i].y,2.6f);
                balls[i].localScale=Vector3.one*.23f;
                LightBall(i,0);
                ball.SetActive(echo || i==2);
            }
            var line=new GameObject("Aim").AddComponent<LineRenderer>();
            ring=line.transform;
            ring.SetParent(transform,false);
            line.sharedMaterial=colors[2];line.loop=true;line.useWorldSpace=false;
            line.positionCount=40;line.widthMultiplier=.009f;
            for(int i=0;i<40;i++)
            {
                float a=i*Mathf.PI/20;
                line.SetPosition(i,new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*(echo?.145f:.20f));
            }
            var hud=BB.Canvas("Bay score",transform,new Vector2(660,76),2.2f,BBTheme.SecondaryContainer,BBTheme.k_ShapeFull);
            hud.localPosition=new Vector3(0,.62f,2.2f);
            label=BB.Text("Guide",hud,"",BBTheme.Type.Headline,Vector2.zero,new Vector2(625,54));
            label.text=echo ? "Hold aim on centre to start   /   Repeat the lights" : "Hold aim on centre   /   Follow for 30s";
            phase=Phase.Ready;
        }
        void LightBall(int i,int c)=>balls[i].GetComponent<Renderer>().sharedMaterial=colors[c];
        void Begin()
        {
            points=time=dwell=0;level=3;index=0;shown=-1;
            for(int i=0;i<sequence.Length;i++)
            {
                int next=Random.Range(0,5);
                sequence[i]=i>0 && next==sequence[i-1]?(next+1)%5:next;
            }
            phase=echo?Phase.Watch:Phase.Follow;
            BBSound.Play(BBSound.Event.CountdownGo,balls[2].position);
        }
        void Finish(int score)
        {
            string key=echo?"bay.echo.best":"bay.orbit.best";
            int best=Mathf.Max(score,PlayerPrefs.GetInt(key,0));
            PlayerPrefs.SetInt(key,best);
            PlayerPrefs.Save();
            label.text=$"Score {score}   /   Best {best}   /   Centre to replay";
            phase=Phase.Result;time=dwell=0;blocked=2;last=2;
            balls[2].localPosition=new Vector3(0,.22f,2.6f);
            LightBall(2,1);
        }
        void Update()
        {
            if(head==null)return;
            if (CardboardXR.Interaction.GazePointer.SystemInputActive) return;
            var pad = Gamepad.current;
            if (pad?.buttonEast.wasPressedThisFrame == true) { services.Demos.ExitToLobby(); return; }
            if (pad?.startButton.wasPressedThisFrame == true ||
                (paused && Touchscreen.current?.primaryTouch.press.wasPressedThisFrame == true))
            {
                Pause(!paused);
                return;
            }
            if (paused) return;
            float dt=Mathf.Min(.06f,Time.deltaTime);time+=dt;
            var ray=new Ray(head.position,head.forward);
            if(hand!=null && hand.IsActive && hand.TryGetAim(hand.CursorHand,out var aim))ray=aim;
            var plane=new Plane(transform.forward,transform.position+transform.forward*2.6f);
            bool visible=plane.Raycast(ray,out var distance) && distance<5;
            ring.gameObject.SetActive(visible);
            Vector3 hit=visible?transform.InverseTransformPoint(ray.GetPoint(distance)):Vector3.one*20;
            ring.localPosition=hit-Vector3.forward*.015f;
            if(phase==Phase.Follow)
            {
                float t=time*(1+time*.008f);
                balls[2].localPosition=new Vector3(.89f*Mathf.Sin(1.18f*t),.31f*Mathf.Sin(1.96f*t+.7f),2.6f);
                bool inside=Vector3.Distance(hit,balls[2].localPosition)<.20f;
                LightBall(2,inside?2:1);
                if(inside)points+=dt;
                int second=Mathf.CeilToInt(30-time);
                if(shown!=second){shown=second;label.text=$"Follow the pearl    {second}s    {Mathf.RoundToInt(points*10)} pts";}
                if(time>=30)Finish(Mathf.Min(300,Mathf.RoundToInt(points*10)));
                return;
            }
            if(phase==Phase.Watch)
            {
                int step=(int)(time/.8f);
                int lit=step<level && time%.8f<.51f?sequence[step]:-1;
                if(shown!=lit && lit>=0)BBSound.Play(BBSound.Event.Select,balls[lit].position);
                shown=lit;
                for(int i=0;i<5;i++)LightBall(i,i==lit?1:0);
                label.text=$"Watch {level} lights";
                if(step>=level){phase=Phase.Repeat;label.text="Repeat in order";dwell=0;blocked=-1;}
                return;
            }
            int target=-1;
            for(int i=0;i<5;i++)
                if((phase==Phase.Repeat || i==2) && Vector3.Distance(hit,balls[i].localPosition)<.184f)target=i;
            if(target!=last){last=target;dwell=0;blocked=-1;}
            bool press=Gamepad.current?.buttonSouth.wasPressedThisFrame==true;
            if(target<0 || (phase==Phase.Result && time<1))return;
            if (target == blocked) return;
            dwell += dt;
            if(!press && dwell<.65f)return;
            blocked=target;dwell=0;
            if(phase!=Phase.Repeat){Begin();return;}
            if(sequence[index]!=target){Finish((int)points);return;}
            points+=10;
            BBSound.Play(BBSound.Event.Success,balls[target].position);
            label.text=$"Correct   {++index} / {level}";
            if(index<level)return;
            if(level==sequence.Length){Finish((int)points);return;}
            index=0;level++;time=0;phase=Phase.Watch;
        }
        public override void OnDemoExit(CoreServices core)
        {
            head=null;
            foreach(var mat in colors)if(mat!=null)Destroy(mat);
        }
    }
}
