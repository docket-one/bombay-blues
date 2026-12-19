using System.Collections;
using BombayBlues.UI;
using BombayBlues.World;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BombayBlues.Experiences
{
    // One authored panorama, a quiet seat and optional explicit controls. This never changes head pose.
    public class EscapeDemo : Demo
    {
        const float CardDistance=2.2f, DockDistance=1.65f;
        [SerializeField] string m_Place;
        [SerializeField] string m_Where;
        [SerializeField] BBAmbience m_Ambience;
        [SerializeField] ParticleSystem m_Rain;
        [SerializeField] string[] m_Guide;
        RectTransform title,dock,options;
        TMP_Text status,viewCue;
        BBButton controls,audio,rain,pause,guide;
        CoreServices services;
        ScenicQuietState state;
        AudioSource source;
        bool opened,leaving,focused=true,suspended;

        public override void OnDemoEnter(CoreServices core)
        {
            services=core;
            var head=core.Head;
            var yaw=head.eulerAngles.y;
            state=new ScenicQuietState(m_Rain!=null,m_Guide?.Length??0);
            source=m_Ambience!=null?m_Ambience.GetComponent<AudioSource>():null;
            title=BB.Canvas("Place title",transform,new Vector2(505,126),CardDistance,BBTheme.Surface);
            BB.Text("Name",title,m_Place,BBTheme.Type.LargeTitle,new Vector2(0,18),new Vector2(490,54),BBTheme.OnSurface);
            BB.Text("Location",title,m_Where,BBTheme.Type.Callout,new Vector2(0,-30),new Vector2(460,30),BBTheme.AccentText);
            Place(title,head.position,yaw,11f,CardDistance);
            title.gameObject.SetActive(false);
            StartCoroutine(TitleCard());

            dock=BB.Canvas("Quiet dock",transform,new Vector2(270,62),DockDistance,BBTheme.Surface,BBTheme.k_ShapeFull);
            dock.gameObject.AddComponent<GazeCanvas>();
            dock.gameObject.layer=5;
            Place(dock,head.position,yaw,-16f,DockDistance);
            controls=BB.Button("Options",dock,"Options",BBButton.Variant.Text,new Vector2(-66,0),ToggleOptions,width:126);
            BB.Button("Home",dock,"Home",BBButton.Variant.Text,new Vector2(66,0),Leave,width:126);

            options=BB.Canvas("Quiet options",transform,new Vector2(490,248),DockDistance,BBTheme.Surface);
            options.gameObject.AddComponent<GazeCanvas>();
            Place(options,head.position,yaw,-4f,DockDistance);
            BB.Text("Place",options,m_Place,BBTheme.Type.Headline,new Vector2(0,93),new Vector2(444,36),BBTheme.AccentText);
            viewCue=BB.Text("Optional gaze cue",options,"",BBTheme.Type.Body,new Vector2(0,49),new Vector2(440,60));
            status=BB.Text("Controls reminder",options,"",BBTheme.Type.Caption,new Vector2(0,-103),new Vector2(440,28),BBTheme.OnSurfaceVariant);

            audio=BB.Button("Ambience",options,"",BBButton.Variant.Outlined,new Vector2(-115,-16),CycleSound,width:210);
            if(state.HasRain)rain=BB.Button("Rain motion",options,"",BBButton.Variant.Outlined,new Vector2(115,-16),CycleRain,width:210);
            pause=BB.Button("Quiet pause",options,"",BBButton.Variant.Outlined,new Vector2(-115,-69),TogglePause,width:210);
            guide=BB.Button("Guide",options,"Start guide",BBButton.Variant.Outlined,new Vector2(115,-69),AdvanceGuide,width:210);
            guide.Interactable=(m_Guide?.Length??0)>0;
            options.gameObject.SetActive(false);
            Apply();
            Debug.Log("[Escape] "+m_Place+" entered in 3DoF");
        }

        IEnumerator TitleCard()
        {
            yield return new WaitForSecondsRealtime(.6f);
            if(!opened&&!leaving)BBFade.Show(title.gameObject);
            yield return new WaitForSecondsRealtime(3.1f);
            if(title!=null&&title.gameObject.activeSelf)BBFade.Hide(title.gameObject);
        }

        void Update()
        {
            if(services==null||leaving||!focused||suspended)return;
            if (CardboardXR.Interaction.GazePointer.SystemInputActive) return;
            var pad=Gamepad.current;
            if(pad==null)return;
            if(pad.buttonEast.wasPressedThisFrame){Leave();return;}
            if(pad.buttonSouth.wasPressedThisFrame && !GazePointer.IsInteractive(services.Gaze.Target)){ToggleOptions();return;}
            if(!opened)return;
            if(pad.buttonWest.wasPressedThisFrame)CycleSound();
            if(pad.buttonNorth.wasPressedThisFrame)AdvanceGuide();
            if(pad.leftShoulder.wasPressedThisFrame)CycleRain();
            if(pad.startButton.wasPressedThisFrame)TogglePause();
        }

        void ToggleOptions()
        {
            if(services==null||leaving||!focused||suspended)return;
            opened=!opened;
            if(opened)
            {
                if(title.gameObject.activeSelf)BBFade.Hide(title.gameObject);
                BBFade.Show(options.gameObject);
            }
            else
            {
                state.CloseGuide();
                BBFade.Hide(options.gameObject);
            }
            controls.Text=opened?"Close":"Options";
            Apply();
        }

        void CycleSound(){if(!opened)return;state.CycleSound();Apply();}
        void CycleRain(){if(opened&&state.CycleRain())Apply();}
        void TogglePause(){if(!opened)return;state.TogglePause();Apply();}
        void AdvanceGuide(){if(!opened)return;state.StepGuide();Apply();}

        void Apply()
        {
            if(source!=null)source.volume=focused&&!suspended?state.Gain:0;
            if(m_Rain!=null)
            {
                float rate=focused&&!suspended?state.RainRate:0f;
                var emission=m_Rain.emission;
                emission.rateOverTimeMultiplier=rate;
                if(rate>0f){if(!m_Rain.isPlaying)m_Rain.Play(true);}
                else if(m_Rain.isPlaying||m_Rain.particleCount>0)m_Rain.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            audio.Text="Sound "+Level(state.Sound);
            if(rain!=null)rain.Text="Rain "+Level(state.Rain);
            pause.Text=state.Paused?"Resume":"Pause senses";
            guide.Text=state.GuideIndex<0?"Start guide":state.GuideIndex==m_Guide.Length-1?"End guide":"Next view";
            if(state.GuideIndex>=0)
                viewCue.text=(state.GuideIndex+1)+" / "+m_Guide.Length+"   "+m_Guide[state.GuideIndex];
            else
                viewCue.text=state.Paused?"Sound and moving rain are paused. You can still look around.":"Look wherever you like. The guide is optional.";
            status.text=state.HasRain?"Pad: A options · X sound · Y guide · LB rain · B Home":"Pad: A options · X sound · Y guide · B Home";
        }

        static string Level(int value)=>value==ScenicQuietState.Off?"off":value==ScenicQuietState.Gentle?"soft":"full";
        void OnApplicationFocus(bool value){focused=value;if(state!=null&&services!=null)Apply();}
        void OnApplicationPause(bool value){suspended=value;if(state!=null&&services!=null)Apply();}
        void Leave()
        {
            if(services==null||leaving)return;
            leaving=true;
            services.Demos.ExitToLobby();
        }

        public override void OnDemoExit(CoreServices core)
        {
            StopAllCoroutines();
            if(source!=null)source.volume=0;
            if(m_Rain!=null)m_Rain.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            services=null;
        }

        static void Place(Transform target,Vector3 center,float yaw,float pitch,float distance)
        {
            var forward=Quaternion.Euler(-pitch,yaw,0)*Vector3.forward;
            target.SetPositionAndRotation(center+forward*distance,Quaternion.LookRotation(forward,Vector3.up));
        }
    }
}
