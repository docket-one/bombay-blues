using System;
using System.Collections;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace BombayBlues.Experiences
{
    public sealed class LanternSolo : Demo
    {
        static readonly Color Slate=new(.20f,.26f,.28f), Tile=new(.28f,.40f,.37f), Verdigris=new(.22f,.48f,.42f);
        static readonly Color Rust=new(.47f,.31f,.22f), Lamp=new(.95f,.67f,.34f), Bone=new(.78f,.82f,.68f);
        static readonly int BaseColor=Shader.PropertyToID("_BaseColor");
        static readonly string[] ShiftNames={"First Watch","High Water","Last Watch"};
        static readonly string[] Compass={"N","E","S","W"};
        static readonly int[] Step={4,1,-4,-1};
        [SerializeField] Material m_Lit, m_Mark;
        MaterialPropertyBlock materialBlockCache;
        MaterialPropertyBlock materialBlock => materialBlockCache ??= new MaterialPropertyBlock();
        readonly BBButton[] doors=new BBButton[4];
        readonly TMP_Text[] routePlaques=new TMP_Text[4];
        readonly GameObject[] windows=new GameObject[4];
        CoreServices core;
        LanternShift shift;
        Transform architecture, fixtures, threat, fuse, wheel;
        MeshRenderer torchBadge;
        Quaternion axes;
        RectTransform panel;
        ScreenFade blink;
        Light torch, motive;
        AudioSource tone;
        AudioClip clip;
        TMP_Text heading, briefing, feedback;
        BBButton main, lamp, hide, pause, next, home;
        int selection, chapter, built=-1, lastAlert=-1, lastPaint=-1;
        bool inTransit, paused, focused=true, suspended, running, leaving;
        float pickupLeft;
        string status="";

        public override void OnDemoEnter(CoreServices services)
        {
            core=services;
            axes=Quaternion.Euler(0,services.Head.eulerAngles.y,0);
            shift=new LanternShift(0);
            var source=core.Head.Find("Screen Fade");
            if(source!=null && source.TryGetComponent(out ScreenFade fade))
            {
                blink=Instantiate(fade,core.Head,false);
                blink.name="Lantern comfort blink";
                blink.Alpha=0;
                foreach(var c in blink.GetComponentsInChildren<Collider>()) c.enabled=false;
            }
            if(m_Lit!=null && m_Mark!=null)
            {
                BuildArchitecture();
                BuildLights();
                BuildSound();
            }
            BuildPanel();
            if(architecture!=null) EnteredRoom();
            Paint();
        }

        void BuildArchitecture()
        {
            architecture=new GameObject("Waterworks cast shell").transform;
            architecture.SetParent(transform,false);
            architecture.SetPositionAndRotation(core.Head.position-Vector3.up*1.25f,axes);
            const float r=3.35f;
            Box(architecture,"Water-stained terrazzo",new Vector3(0,-.14f,0),new Vector3(6.8f,.25f,6.8f),Slate);
            Box(architecture,"Concrete soffit",new Vector3(0,3.05f,0),new Vector3(6.8f,.25f,6.8f),new Color(.18f,.21f,.21f));
            for(int side=0;side<4;side++)
            {
                var bay=new GameObject("Vault wall "+Compass[side]).transform;
                bay.SetParent(architecture,false);
                bay.localRotation=Quaternion.Euler(0,90*side,0);
                Box(bay,"Stone pier left",new Vector3(-2.20f,1.46f,r),new Vector3(2.30f,2.95f,.22f),Slate);
                Box(bay,"Stone pier right",new Vector3(2.20f,1.46f,r),new Vector3(2.30f,2.95f,.22f),Slate);
                Box(bay,"Lintel",new Vector3(0,2.65f,r),new Vector3(2.15f,.65f,.25f),Slate);
                for(int x=-2;x<=2;x++) if(x!=0)
                {
                    float q=x*1.28f;
                    Box(bay,"Green ceramic",new Vector3(q,.58f,r-.13f),new Vector3(1.19f,.98f,.035f),Tile);
                    Box(bay,"Ceramic joint",new Vector3(q,1.11f,r-.14f),new Vector3(1.20f,.045f,.045f),Verdigris);
                }
                for(int h=0;h<3;h++)
                {
                    float x=h==0?-2.56f:h==1?1.20f:2.56f;
                    Box(bay,"Flanged column",new Vector3(x,1.52f,r-.40f),new Vector3(.20f,2.89f,.25f),Rust);
                    Box(bay,"Pilaster collar",new Vector3(x,1.08f,r-.40f),new Vector3(.32f,.12f,.34f),Verdigris);
                }
                for(int row=0;row<3;row++)
                {
                    float y=1.31f+row*.28f;
                    foreach(float x in new[]{-2.17f,2.17f})
                        Box(bay,"Sandstone mortar line",new Vector3(x,y,r-.119f),
                            new Vector3(1.93f,.025f,.015f),new Color(.14f,.20f,.20f));
                }
                for(int slat=0;slat<7;slat++)
                    Box(bay,"Maintenance cabinet louver",new Vector3(-1.78f,.42f+slat*.25f,r-.145f),
                        new Vector3(.76f,.032f,.028f),new Color(.18f,.25f,.24f));
                Tube(bay,"High service main",new Vector3(0,2.35f,r-.39f),
                    new Vector3(.13f,3.01f,.13f),Quaternion.Euler(0,0,90),Verdigris);
                for(int i=0;i<5;i++)
                    Box(bay,"Train of drain bars",new Vector3((i-2)*.18f,.010f,2.17f),new Vector3(.09f,.018f,.72f),Rust);
                windows[side]=Box(bay,"Cast iron shutter",new Vector3(0,1.21f,r+.13f),
                    new Vector3(2.07f,2.41f,.16f),new Color(.08f,.13f,.15f)).gameObject;
                Box(bay,"Apron",new Vector3(0,.02f,r-.01f),new Vector3(2.2f,.05f,.44f),Rust);
                var plaque=BB.Canvas("Enamel wayfinding panel",bay,new Vector2(320,52),3.1f,BBTheme.SurfaceContainerHigh,9f);
                plaque.localPosition=new Vector3(0,2.07f,r-.137f);
                routePlaques[side]=BB.Text("Painted destination",plaque,"",BBTheme.Type.Headline,Vector2.zero,
                    new Vector2(310,48),BBTheme.OnSurface);
                Box(bay,"Fluorescent lintel light",new Vector3(0,2.38f,r-.20f),new Vector3(.58f,.043f,.042f),
                    side==0?Lamp:Verdigris,true);
            }
            for(int x=-2;x<=2;x++)
                Box(architecture,"Soffit rib",new Vector3(x*1.37f,2.78f,0),new Vector3(.15f,.25f,6.62f),new Color(.26f,.27f,.24f));
            fixtures=new GameObject("Shift chamber props").transform;
            fixtures.SetParent(architecture,false);
            threat=new GameObject("Watcher silhouette").transform;
            threat.SetParent(architecture,false);
            threat.localPosition=new Vector3(-1.36f,0,2.84f);
            var robe=new Color(.09f,.13f,.15f);
            Tube(threat,"Long coat",new Vector3(0,.85f,0),new Vector3(.35f,.68f,.28f),Quaternion.identity,robe);
            var head=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Decorate(head,threat,"Pale hood",new Vector3(0,1.80f,0),new Vector3(.27f,.39f,.25f),Bone,false);
            Box(threat,"Folded shoulders",new Vector3(0,1.35f,.01f),new Vector3(.57f,.37f,.36f),robe);
            threat.gameObject.SetActive(false);
        }

        void BuildLights()
        {
            var source=new GameObject("Hand lamp / head direction");
            source.transform.SetParent(core.Head,false);
            torch=source.AddComponent<Light>();
            torch.type=LightType.Spot; torch.color=new Color(.96f,.82f,.59f);
            torch.spotAngle=61f; torch.innerSpotAngle=46f; torch.range=12f;
            torch.intensity=3.4f; torch.shadows=LightShadows.None;
            var fixture=new GameObject("Low green safety light");
            fixture.transform.SetParent(architecture,false);
            fixture.transform.localPosition=new Vector3(0,2.55f,.55f);
            motive=fixture.AddComponent<Light>();
            motive.type=LightType.Point; motive.color=new Color(.53f,.78f,.68f);
            motive.range=7.6f; motive.intensity=2.25f; motive.shadows=LightShadows.None;
        }

        void BuildSound()
        {
            const int hz=16000;
            var samples=new float[hz*2];
            for(int i=0;i<samples.Length;i++)
            {
                float t=(float)i/hz;
                samples[i]=(Mathf.Sin(t*2*Mathf.PI*42f)*.46f+Mathf.Sin(t*2*Mathf.PI*63f)*.09f)*
                    (.80f+.20f*Mathf.Cos(t*Mathf.PI));
            }
            clip=AudioClip.Create("Original closed-loop waterworks hum",samples.Length,1,hz,false);
            clip.SetData(samples,0);
            tone=architecture.gameObject.AddComponent<AudioSource>();
            tone.clip=clip;tone.loop=true;tone.playOnAwake=false;tone.spatialBlend=0;tone.volume=.024f;
        }

        void BuildPanel()
        {
            panel=BB.Canvas("Lantern duty card",transform,new Vector2(616,354),1.8f,BBTheme.Surface);
            panel.SetPositionAndRotation(core.Head.position+axes*new Vector3(0,-.25f,1.80f),axes);
            panel.gameObject.AddComponent<GazeCanvas>();
            heading=BB.Text("Shift record",panel,"",BBTheme.Type.Title1,new Vector2(0,145),new Vector2(584,38),BBTheme.AccentText);
            briefing=BB.Text("Objective",panel,"",BBTheme.Type.Body,new Vector2(0,108),new Vector2(578,44),BBTheme.OnSurface);
            feedback=BB.Text("Cue",panel,"",BBTheme.Type.Callout,new Vector2(0,68),new Vector2(576,33),BBTheme.OnSurfaceVariant);
            for(int i=0;i<doors.Length;i++)
            {
                int direction=i;
                doors[i]=BB.Button("Adjacent corridor "+Compass[i],panel,Compass[i],BBButton.Variant.Outlined,
                    new Vector2((i%2==0?-141f:141f),i<2?21f:-39f),()=>ChooseDirection(direction),width:256);
            }
            main=BB.Button("Work",panel,"Begin",BBButton.Variant.Filled,new Vector2(-174,-101),Act,width:172);
            lamp=BB.Button("Lamp",panel,"Lamp",BBButton.Variant.Outlined,new Vector2(0,-101),SwitchLamp,width:150);
            hide=BB.Button("Locker",panel,"Hide",BBButton.Variant.Outlined,new Vector2(174,-101),SwitchHide,width:172);
            pause=BB.Button("Pause",panel,"Pause",BBButton.Variant.Text,new Vector2(-161,-153),TogglePause,width:144);
            next=BB.Button("Next shift",panel,"Next shift",BBButton.Variant.Text,new Vector2(0,-153),NextShift,width:151);
            home=BB.Button("Home",panel,"Home",BBButton.Variant.Text,new Vector2(160,-153),Leave,"home",144);
        }

        void EnteredRoom()
        {
            if(built==shift.Room)return;
            built=shift.Room;lastPaint=-1;
            foreach(Transform t in fixtures) {t.gameObject.SetActive(false);Destroy(t.gameObject);}
            fuse=null;wheel=null;torchBadge=null;
            // Every chamber has the same municipal structural system, not the same dressing.
            int room=shift.Room;
            if(room==LanternShift.Pump)
            {
                Box(fixtures,"Split pump bed",new Vector3(.69f,.19f,2.35f),new Vector3(2.09f,.37f,.72f),Rust);
                for(int i=0;i<3;i++) Tube(fixtures,"Cast pump barrel",new Vector3((i-1)*.46f+.68f,.72f,2.39f),
                    new Vector3(.29f,.46f,.29f),Quaternion.Euler(0,0,90),Verdigris);
                wheel=Tube(fixtures,"Isolator flywheel",new Vector3(.73f,1.20f,2.09f),new Vector3(.26f,.055f,.26f),
                    Quaternion.Euler(90,0,0),Lamp);
                Box(fixtures,"Mains indicator",new Vector3(.73f,1.47f,2.11f),new Vector3(.32f,.08f,.045f),Lamp,true);
            }
            else if(shift.CanHide)
            {
                for(int i=0;i<3;i++)
                {
                    float z=(i-1)*.56f-.7f;
                    Box(fixtures,"Pressed tin locker",new Vector3(-2.35f,1.04f,z),new Vector3(.45f,2.05f,.49f),Verdigris);
                    Box(fixtures,"Brass locker pull",new Vector3(-2.08f,1.26f,z),new Vector3(.054f,.16f,.09f),Lamp);
                    for(int v=0;v<3;v++) Box(fixtures,"Vent slot",new Vector3(-2.117f,1.65f+v*.071f,z),
                        new Vector3(.02f,.032f,.29f),Slate);
                }
            }
            else if(room==2||room==3||room==6||room==8||room==10)
            {
                for(int i=0;i<2;i++)
                {
                    float x=i==0?-2.22f:2.22f;
                    var toneColor=room==3||room==8?Verdigris:Rust;
                    Tube(fixtures,"Standing pressure vessel",new Vector3(x,1.18f,1.12f),new Vector3(.56f,1.18f,.58f),Quaternion.identity,toneColor);
                    Tube(fixtures,"Thick iron lid",new Vector3(x,2.28f,1.12f),new Vector3(.62f,.08f,.62f),Quaternion.identity,Slate);
                    Box(fixtures,"Wet drip tray",new Vector3(x,.10f,1.12f),new Vector3(1.42f,.21f,1.64f),Tile);
                }
            }
            else
            {
                float x=room%2==0?2.23f:-2.23f;
                Box(fixtures,"Municipal duty shelf",new Vector3(x,.93f,1.76f),new Vector3(.96f,.085f,1.02f),Rust);
                for(int i=0;i<3;i++) Box(fixtures,"Leather bound log",new Vector3(x,.99f+i*.095f,1.64f),
                    new Vector3(.56f,.083f,.38f),i%2==0?Verdigris:Slate);
                Box(fixtures,"Narrow brass equipment plate",new Vector3(x,1.58f,2.41f),new Vector3(.68f,.23f,.065f),Rust);
            }
            fuse=Box(fixtures,"Amber ceramic fuse body",new Vector3(1.37f,.98f,2.49f),new Vector3(.23f,.12f,.44f),Lamp,true);
            for(int i=-1;i<=1;i+=2)
                Box(fuse,"Brass contact",new Vector3(0,0,i*.44f),new Vector3(.95f,.91f,.22f),Rust);
            var badge=Box(fixtures,"Fuse bench",new Vector3(1.38f,.45f,2.48f),new Vector3(.67f,.88f,.58f),Slate);
            torchBadge=badge.GetComponent<MeshRenderer>();
            PaintRoom();
        }

        Transform Box(Transform parent,string name,Vector3 center,Vector3 size,Color color,bool unlit=false)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            return Decorate(go,parent,name,center,size,color,unlit);
        }

        Transform Tube(Transform parent,string name,Vector3 center,Vector3 size,Quaternion rotation,Color color)
        {
            var tube=Decorate(GameObject.CreatePrimitive(PrimitiveType.Cylinder),parent,name,center,size,color,false);
            tube.localRotation=rotation;return tube;
        }

        Transform Decorate(GameObject go,Transform parent,string name,Vector3 center,Vector3 size,Color color,bool unlit)
        {
            go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=center;go.transform.localScale=size;
            if(go.TryGetComponent(out Collider hit)){hit.enabled=false;Destroy(hit);}
            var mesh=go.GetComponent<MeshRenderer>();mesh.sharedMaterial=unlit?m_Mark:m_Lit;
            mesh.shadowCastingMode=ShadowCastingMode.Off;mesh.receiveShadows=false;
            Colorize(mesh,color);
            return go.transform;
        }

        void Colorize(MeshRenderer mesh,Color color)
        { materialBlock.Clear();materialBlock.SetColor(BaseColor,color);mesh.SetPropertyBlock(materialBlock); }

        int Destination(int dir)
        {
            int candidate=shift.Room+Step[dir];
            if((uint)candidate>=LanternShift.Rooms)return -1;
            if(dir==1||dir==3)
                if(candidate/4!=shift.Room/4)return -1;
            return shift.CanEnter(candidate)?candidate:-1;
        }

        void ChooseDirection(int dir)
        {
            if(!CanAct()||pickupLeft>0||!running||paused||Destination(dir)<0)return;
            StartCoroutine(BlinkTo(Destination(dir),-1));
        }

        IEnumerator BlinkTo(int room,int restart)
        {
            inTransit=true;
            yield return blink.FadeTo(1,.095f);
            if(restart>=0)
            {
                chapter=restart;shift=new LanternShift(chapter);running=true;paused=false;built=-1;lastAlert=-1;
                status="Search the marked chambers. Start with your lamp on.";
                if(tone!=null&&!tone.isPlaying)tone.Play();
            }
            else if(shift.Enter(room)) status="";
            pickupLeft=0;EnteredRoom();Paint();
            yield return blink.FadeTo(0,.14f);
            inTransit=false;
        }

        bool CanAct()=>core!=null && blink!=null && architecture!=null && !leaving && !inTransit && focused && !suspended;

        void Act()
        {
            if(!CanAct())return;
            if(!running||shift.Terminal){StartCoroutine(BlinkTo(-1,chapter));return;}
            if(paused){TogglePause();return;}
            if(pickupLeft>0||shift.Stage==LanternShift.Objective.Priming)return;
            if(shift.LocateFuse)
            {
                pickupLeft=LanternShift.FuseSeconds;
                status="Removing the fuse...";
            }
            else if(shift.Use()) status="Hold position. The pump is waking.";
        }

        void NextShift()
        {
            if(CanAct() && shift.Stage==LanternShift.Objective.Escaped)
                StartCoroutine(BlinkTo(-1,(chapter+1)%LanternShift.Shifts));
        }

        void SwitchLamp()
        {
            if(CanAct()&&running&&!paused&&pickupLeft<=0&&shift.ToggleTorch())
            {status=shift.Torch?"Lamp on.":"Lamp dark. Route lights stay visible.";Paint();}
        }

        void SwitchHide()
        {
            if(CanAct()&&running&&!paused&&pickupLeft<=0&&shift.ToggleHide())
            {status=shift.Hidden?"Locker shut. Wait for the footsteps to pass.":"Out of the locker.";Paint();}
        }

        void TogglePause()
        {
            if(!CanAct()||!running||shift.Terminal)return;
            paused=!paused;
            status=paused?"Paused. The shift and creature are frozen.":"";
            if(tone!=null){if(paused)tone.Pause();else tone.UnPause();}
            Paint();
        }

        void Update()
        {
            if(!CanAct())return;
            if (CardboardXR.Interaction.GazePointer.SystemInputActive) return;
            Gamepad pad=Gamepad.current; Keyboard keyboard=Keyboard.current;
            if((pad!=null&&pad.buttonEast.wasPressedThisFrame)||(keyboard!=null&&keyboard.escapeKey.wasPressedThisFrame))
            {Leave();return;}
            if((pad!=null&&pad.startButton.wasPressedThisFrame)||(keyboard!=null&&keyboard.pKey.wasPressedThisFrame))
            {TogglePause();return;}
            if(pad!=null&&pad.buttonNorth.wasPressedThisFrame)SwitchLamp();
            if(pad!=null&&pad.leftShoulder.wasPressedThisFrame)SwitchHide();
            bool primary=pad!=null&&pad.buttonWest.wasPressedThisFrame;
            if(primary || keyboard!=null&&keyboard.spaceKey.wasPressedThisFrame) Act();
            if(inTransit)return;
            if(!paused)
            {
                Vector2 movement=pad!=null?pad.dpad.ReadValue():Vector2.zero;
                if(pad!=null&&movement.sqrMagnitude<.16f)movement=pad.leftStick.ReadValue();
                if(keyboard!=null&&movement.sqrMagnitude<.30f)
                    movement=new Vector2((keyboard.rightArrowKey.isPressed?1:0)-(keyboard.leftArrowKey.isPressed?1:0),
                        (keyboard.upArrowKey.isPressed?1:0)-(keyboard.downArrowKey.isPressed?1:0));
                if(movement.sqrMagnitude>.36f)
                    selection=Mathf.Abs(movement.y)>Mathf.Abs(movement.x)?(movement.y>0?0:2):(movement.x>0?1:3);
            }
            if((pad!=null&&pad.buttonSouth.wasPressedThisFrame)||(keyboard!=null&&keyboard.enterKey.wasPressedThisFrame))
            {
                if(!running||shift.Terminal||paused)Act(); else ChooseDirection(selection);
                if(inTransit)return;
            }
            if(running&&!paused&&!shift.Terminal)
            {
                float dt=Mathf.Min(Time.unscaledDeltaTime,.15f);
                if(pickupLeft>0)
                {
                    pickupLeft=Math.Max(0,pickupLeft-dt);
                    if(pickupLeft<=0 && shift.Use())status=shift.Fuses+"/3 fuses lifted. The waterworks heard you.";
                }
                var recent=shift.Stage;
                shift.Tick(dt);
                if(recent==LanternShift.Objective.Priming&&shift.Stage==LanternShift.Objective.Escape)
                    status="Mains restored. The outfall gate is open from the main pump.";
                if(shift.Terminal&&tone!=null)tone.Stop();
                if(wheel!=null&&shift.Stage==LanternShift.Objective.Priming)wheel.Rotate(Vector3.forward,dt*66,Space.Self);
            }
            Paint();
        }

        static void SetText(TMP_Text target,string value) { if(target.text!=value)target.text=value; }
        static void SetButton(BBButton button,bool enabled) { if(button.Interactable!=enabled)button.Interactable=enabled; }

        void PaintRoom()
        {
            if(architecture==null)return;
            int key=shift.Room | (int)shift.Stage<<4 | (shift.ThreatHere?1<<8:0) | (shift.LocateFuse?1<<9:0) |
                (shift.Torch?1<<10:0) | (running?1<<11:0);
            if(lastPaint==key)return;lastPaint=key;
            if(threat!=null)threat.gameObject.SetActive(running&&shift.ThreatHere);
            if(fuse!=null)fuse.gameObject.SetActive(running&&shift.LocateFuse);
            if(torch!=null)torch.enabled=!shift.Terminal&&shift.Torch;
            bool powered=shift.Stage==LanternShift.Objective.Escape||shift.Stage==LanternShift.Objective.Escaped;
            if(motive!=null)
            {
                motive.color=powered?new Color(.94f,.70f,.44f):new Color(.53f,.78f,.68f);
                motive.intensity=powered?4.3f:2.25f;
            }
            for(int i=0;i<4;i++)
            {
                int candidate=shift.Room+Step[i];
                bool linked=LanternShift.Adjacent(shift.Room,candidate)&&(candidate!=LanternShift.Exit||powered);
                var leaf=windows[i].GetComponent<MeshRenderer>();
                Colorize(leaf,linked?new Color(.13f,.26f,.25f):new Color(.075f,.11f,.12f));
                if(routePlaques[i]!=null) SetText(routePlaques[i],linked?LanternShift.Name(candidate):candidate==LanternShift.Exit&&shift.Room==LanternShift.Pump?"OUTFALL - LOCKED":"SERVICE BULKHEAD");
            }
            if(torchBadge!=null)Colorize(torchBadge,shift.LocateFuse?Verdigris:Slate);
        }

        void Paint()
        {
            if(heading==null)return;
            if(blink==null||architecture==null)
            {
                SetText(heading,"LANTERN — setup unavailable");
                SetText(briefing,"Required room materials or comfort fade are missing.");
                SetButton(main,false); for(int i=0;i<4;i++)SetButton(doors[i],false);
                SetButton(lamp,false);SetButton(hide,false);SetButton(pause,false);SetButton(next,false);
                return;
            }
            PaintRoom();
            string stage=shift.Stage switch
            {
                LanternShift.Objective.Fuses=>"Locate three fuses · "+shift.Fuses+" / 3",
                LanternShift.Objective.Pump=>"Fuses collected. Reach and prime the Main Pump.",
                LanternShift.Objective.Priming=>"Priming the pump · "+shift.PrimingLeft.ToString("0.0")+" s",
                LanternShift.Objective.Escape=>"Follow the open corridor from Main Pump to Outfall.",
                LanternShift.Objective.Escaped=>"You escaped. Replay or choose the next shift.",
                _=>"The watcher found you. Replay this shift."
            };
            SetText(heading,"LANTERN   /   "+ShiftNames[chapter]+"   /   "+LanternShift.Name(shift.Room));
            SetText(briefing,paused?"PAUSED · No movement or threat.":!running?"Three fuses. Prime the pump. Reach the outfall.":stage);
            string clue=shift.ThreatHere?"THE WATCHER IS HERE · MOVE OR HIDE":shift.ThreatNear&&!shift.Hidden?"Footsteps close by.":"";
            SetText(feedback, !running?"Pad: D-pad + A to move. X work / Y lamp / LB hide.":
                clue.Length>0?clue:status.Length>0?status:
                shift.CanHide?"A locker is available here.":shift.LocateFuse?"A fuse is visible on the bench.":"Follow a corridor or look around.");
            int alert=shift.ThreatHere?2:shift.ThreatNear?1:0;
            if(alert!=lastAlert){lastAlert=alert;if(tone!=null)tone.volume=alert==2?.053f:alert==1?.036f:.024f;}
            for(int i=0;i<4;i++)
            {
                int dest=Destination(i);
                doors[i].Text=Compass[i]+"  "+(dest<0?"—":LanternShift.Name(dest));
                if(doors[i].Selected!=(i==selection&&dest>=0))doors[i].Selected=i==selection&&dest>=0;
                SetButton(doors[i],running&&!paused&&dest>=0&&pickupLeft<=0);
            }
            main.Text=!running?"Begin shift":shift.Terminal?"Replay shift":paused?"Resume":shift.LocateFuse?"Take fuse":
                shift.Stage==LanternShift.Objective.Pump&&shift.Room==LanternShift.Pump?"Prime pump":"Work";
            SetButton(main,!running||shift.Terminal||paused||pickupLeft<=0&&(shift.LocateFuse||
                shift.Stage==LanternShift.Objective.Pump&&shift.Room==LanternShift.Pump));
            lamp.Text=shift.Torch?"Lamp on":"Lamp off";hide.Text=shift.Hidden?"Emerge":"Hide";
            pause.Text=paused?"Resume":"Pause";
            SetButton(lamp,running&&!paused&&!shift.Terminal&&!shift.Hidden);
            SetButton(hide,running&&!paused&&!shift.Terminal&&shift.CanHide&&shift.Stage!=LanternShift.Objective.Priming);
            SetButton(pause,running&&!shift.Terminal);
            SetButton(next,shift.Stage==LanternShift.Objective.Escaped);
        }

        void Leave()
        {
            if(core==null||leaving)return;
            leaving=true;core.Demos.ExitToLobby();
        }

        void OnApplicationFocus(bool value)=>focused=value;
        void OnApplicationPause(bool value)=>suspended=value;
        public override void OnDemoExit(CoreServices services)=>Cleanup();
        void OnDestroy()=>Cleanup();
        void Cleanup()
        {
            StopAllCoroutines();
            if(blink!=null){blink.Alpha=0;Destroy(blink.gameObject);blink=null;}
            if(torch!=null){Destroy(torch.gameObject);torch=null;}
            if(tone!=null){tone.Stop();tone.clip=null;tone=null;}
            if(clip!=null){Destroy(clip);clip=null;}
            core=null;
        }
    }
}
