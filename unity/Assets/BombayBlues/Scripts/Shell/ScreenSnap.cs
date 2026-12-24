using System;
using System.IO;
using System.Collections;
using System.Linq;
using System.Runtime.InteropServices;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Video;
using TMPro;

namespace BombayBlues.Shell
{
    // All rendered VR routes have a centre-camera output. Content restrictions
    // apply to the source, not the name of the app displaying it.
    public struct CapturePolicy
    {
        public bool SupportsSnapshot, SupportsVideoRecording, HasSharedVisualSource,
            HasValidMonoscopicOutput, HasEyeSpecificContent, AllowsMediaCapture,
            ContainsProtectedContent, ContainsSensitiveContent,
            SupportsCaptureAtCurrentPerformanceLevel;

        public bool AllowsAudioCapture => Allows(true);

        public bool Allows(bool video) => (video ? SupportsVideoRecording : SupportsSnapshot) &&
            (HasSharedVisualSource || HasValidMonoscopicOutput) && !HasEyeSpecificContent &&
            AllowsMediaCapture && !ContainsProtectedContent && !ContainsSensitiveContent &&
            SupportsCaptureAtCurrentPerformanceLevel;

        public static CapturePolicy Resolve(string id, bool passthrough, bool performance, bool protectedSource=false, bool sensitive=false)
        {
            bool allowed = !string.IsNullOrEmpty(id);
            return new CapturePolicy {
                SupportsSnapshot = allowed, SupportsVideoRecording = allowed,
                HasValidMonoscopicOutput = allowed, AllowsMediaCapture = allowed,
                HasEyeSpecificContent = false, ContainsProtectedContent = protectedSource,
                ContainsSensitiveContent = sensitive, SupportsCaptureAtCurrentPerformanceLevel = performance
            };
        }
    }

    public sealed class ScreenSnap : MonoBehaviour
    {
        // Tall is for Reels, Shorts and Status; wide for everything else. The same number of pixels, so the
        // same work for the phone.
        public const int LongSide = 1280, ShortSide = 720;
        public const float HorizontalFov = 110f, TallVerticalFov = 95f;
        public static float VerticalFov => Camera.HorizontalToVerticalFieldOfView(HorizontalFov, (float)LongSide/ShortSide);
        const string k_Tall = "snap.tall";
        bool tall = true;
        int W => tall ? ShortSide : LongSide;
        int H => tall ? LongSide : ShortSide;
        BBButton reel, wide;
        CoreServices core;
        Camera spectator;
        RenderTexture target;
        RectTransform panel, saved;
        BBButton device,full,stopButton;
        bool microphone, synthetic;
        int awaiting;
        string consentRoute;
        string savedFile;
        float savedUntil;
        TMP_Text badge;
        float thermalCheck,nextRefresh,stopYaw;
        RectTransform stopStrip;
        public static int SceneMask => ~((1 << StereoRig.CompositorLayer) |
            (1 << StereoRig.RightEyeOnlyLayer) | (1 << 29) | (1 << 30) | (1 << 5));
        int fps;
        BBButton prepare;
        bool armed;
        string stopReason;
        public static float NextFrame(float deadline,float now,int rate) =>
            deadline+(1f+Mathf.FloorToInt((now-deadline)*rate))/rate;
        public static int CaptureRate(int thermal,float averageFrameMs) =>
            thermal>=3 || averageFrameMs>55 ? 10 : averageFrameMs>42 ? 15 :
            thermal>=2 || averageFrameMs>31 ? 24 : 30;

        // Round to the nearest display opportunity instead of arriving a full
        // display frame late when the two clocks drift by a fraction of a ms.
        public static float CaptureClock(float now,float displaySeconds) =>
            now + Mathf.Min(.008f, .45f * displaySeconds);

        public enum FrameSource { Wait, Scene, Fade }
        public static FrameSource SelectFrame(bool switching, float clock, float deadline,
            float sinceLast, int rate)
        {
            if (clock < deadline || sinceLast < .5f/rate) return FrameSource.Wait;
            return switching ? FrameSource.Fade : FrameSource.Scene;
        }

        int recoveryChecks, submittedFrames, encoderDrops, queueMisses;
        float lastCapture;

        public bool Busy => awaiting!=0 || pending || recording || finalizing;
        TMP_Text status;
        BBButton[] actions;
        bool changing = true, recording, finalizing;
        int queued, requestedSeconds;
        bool pending => queued > 0;
        int generation, frames;
        float until, next, start;
        string output;
        string Folder => Path.Combine(Application.persistentDataPath,"Captures");
        string Route => core.Demos.Current?.Id ?? "home";
        bool Eligible(bool video) => (!changing || recording) && Application.isFocused && SystemInfo.supportsAsyncGPUReadback &&
            CapturePolicy.Resolve(Route, core.State.Passthrough, SystemInfo.maxTextureSize >= LongSide).Allows(video);

        public void Initialize(CoreServices services)
        {
            core = services;
            core.Demos.Leaving += Block;
            core.Demos.Loaded += _ => {
                changing=false;
                if (recording) Debug.Log("[Snap] Now recording "+Route);
                if (armed && !CapturePolicy.Resolve(Route,core.State.Passthrough,true).AllowsAudioCapture)CancelRequest();
            };
            spectator = new GameObject("ScreenSnap centre eye").AddComponent<Camera>();
            spectator.transform.SetParent(core.Head,false);
            spectator.enabled = false;
            // The manual stereo rig renders each view as a normal independent camera.
            // Cinema's two coincident movie surfaces are on separate layers.
            // Render one movie surface from the centre, never the split-eye compositor.
            spectator.cullingMask = SceneMask;
            spectator.nearClipPlane = .05f;
            spectator.farClipPlane = 1000;
            // The shared capture camera keeps the same wide framing across VR routes.
            tall = PlayerPrefs.GetInt(k_Tall, 1) == 1;
            Frame();
            spectator.allowHDR = false;
            spectator.allowMSAA = false;
            // Panorama is opaque with ZWrite Off. Rendering a Unity skybox later would paint over it.
            spectator.clearFlags = CameraClearFlags.SolidColor;
            spectator.backgroundColor = new Color(.025f,.035f,.055f);
            Directory.CreateDirectory(Folder);
            Recover();
            if (SnapNative.HasAudio) SnapNative.Publish(Folder);
            panel = BB.Canvas("ScreenSnap",transform,new Vector2(590,532),1.3f,BBTheme.Surface,BBTheme.k_ShapeDialog);
            panel.gameObject.AddComponent<GazeCanvas>();
            panel.gameObject.AddComponent<BBWindow>();
            BB.Icon("Camera",panel,"photo",30,new Vector2(-246,129),Color.white);
            BB.Text("Title",panel,"ScreenSnap",BBTheme.Type.Headline,new Vector2(-105,129),new Vector2(230,40));
            BB.IconButton("Close",panel,"close",BBButton.Variant.Text,new Vector2(246,128),Close);
            status = BB.Text("Status",panel,"",BBTheme.Type.Caption,new Vector2(0,76),new Vector2(540,44));
            actions = new BBButton[4];
#if UNITY_ANDROID && !UNITY_EDITOR
            actions[0] = BB.Button("Snapshot",panel,"Take Snapshot",BBButton.Variant.Filled,new Vector2(0,14),()=>Begin(0),width:512);
#else
            actions[0] = BB.Button("Snapshot",panel,"Take Snapshot",BBButton.Variant.Filled,new Vector2(-124,14),()=>Begin(0),width:240);
            BB.Button("Captures",panel,"Captures",BBButton.Variant.Tonal,new Vector2(130,14),Gallery,width:216);
#endif
            int n = 0;
            foreach(int duration in new[]{30,60,120})
            {
                actions[++n] = BB.Button("Record",panel,"Record "+duration+"s",BBButton.Variant.Tonal,
                    new Vector2((n-2)*178,-61),()=>Begin(duration),width:168);
            }
            device=BB.Button("Device",panel,"Device only",BBButton.Variant.Tonal,new Vector2(-133,-129),
                ()=>{microphone=false;Refresh();},width:248);
            full=BB.Button("Full",panel,"Full system",BBButton.Variant.Tonal,new Vector2(133,-129),
                ()=>{microphone=true;Refresh();},width:248);
            stopButton=BB.Button("Stop",panel,"Stop recording",BBButton.Variant.Text,new Vector2(0,-129),Stop,width:233);
            reel=BB.Button("Reel",panel,"Reel, tall",BBButton.Variant.Tonal,new Vector2(-133,-197),()=>Shape(true),width:248);
            wide=BB.Button("Wide",panel,"Wide",BBButton.Variant.Tonal,new Vector2(133,-197),()=>Shape(false),width:248);
            prepare=BB.Button("Prepare",panel,"Prepare for VR",BBButton.Variant.Text,new Vector2(0,-257),
                Prepare,width:320);
            BB.Text("Audio limit",panel,"Records VR, including Your room when visible.",BBTheme.Type.Caption,
                new Vector2(0,186),new Vector2(550,35)).gameObject.SetActive(SnapNative.HasAudio);
            foreach(RectTransform part in panel)part.anchoredPosition+=new Vector2(0,34);
#if !UNITY_ANDROID || UNITY_EDITOR
            saved=BB.Canvas("Saved",transform,new Vector2(580,78),1.4f,BBTheme.Surface,BBTheme.k_ShapePanel);
            saved.gameObject.AddComponent<GazeCanvas>();
            BB.Button("View",saved,"View",BBButton.Variant.Filled,new Vector2(-178,0),()=>Browse(0),width:146);
            BB.Button("Share",saved,"Share",BBButton.Variant.Tonal,new Vector2(0,0),()=>{saved.gameObject.SetActive(false);SnapNative.Share(savedFile);},width:146);
            BB.Button("Dismiss",saved,"Dismiss",BBButton.Variant.Text,new Vector2(176,0),()=>saved.gameObject.SetActive(false),width:160);
            foreach(var t in saved.GetComponentsInChildren<Transform>(true))t.gameObject.layer=5;
            saved.gameObject.SetActive(false);
#endif
            var strip=BB.Canvas("Recording status",transform,new Vector2(268,52),1.45f,BBTheme.Surface,BBTheme.k_ShapeFull);
            stopStrip=strip;
            strip.gameObject.AddComponent<GazeCanvas>();
            badge=BB.Text("Elapsed",strip,"",BBTheme.Type.Caption,new Vector2(-52,0),new Vector2(156,46),new Color(1,.36f,.34f));
            BB.Button("Stop",strip,"Stop",BBButton.Variant.Text,new Vector2(77,0),Stop,width:100);
            foreach(var t in strip.GetComponentsInChildren<Transform>(true)) t.gameObject.layer=5;
            foreach(var t in panel.GetComponentsInChildren<Transform>(true)) t.gameObject.layer=5;
            strip.gameObject.SetActive(false);
            Close();
        }

        void Frame()
        {
            spectator.fieldOfView = tall ? TallVerticalFov : VerticalFov;
            spectator.aspect = (float)W/H;
        }

        // Each clip keeps the shape it was started with.
        void Shape(bool value)
        {
            if (Busy) return;
            tall = value;
            PlayerPrefs.SetInt(k_Tall, value ? 1 : 0);
            Frame();
            Refresh();
        }

        public void Open()
        {
            if (!panel) return;
            BBPlace.Around(panel,core.Head.position,BBFollow.HeadingOf(core.Head,0),-6,1.3f);
            panel.gameObject.SetActive(true);
#if !UNITY_ANDROID || UNITY_EDITOR
            saved.gameObject.SetActive(false);
            CloseGallery();
#endif
            Refresh();
        }

        void Refresh()
        {
            string space=(SnapNative.Free(Folder)/1e9).ToString("F1")+" GB free";
            if (SnapNative.HasAudio) space="Files · Bombay Blues · "+space;
            string source=!SnapNative.HasAudio?"Silent video":microphone?"Device audio + microphone":"Device audio · Mic off";
            prepare.gameObject.SetActive(SnapNative.HasAudio && !recording);
            prepare.Text=armed?"Cancel VR approval":"Prepare for VR";
            prepare.Interactable=!Busy && (armed || Eligible(true));
            if (armed) source="Ready · "+source;
            status.text = Eligible(false) ? source+"\n"+space : "ScreenSnap is unavailable for this feature";
            device.gameObject.SetActive(SnapNative.HasAudio && !recording);
            full.gameObject.SetActive(SnapNative.HasAudio && !recording);
            device.Selected=!microphone;
            full.Selected=microphone;
            device.Interactable=full.Interactable=Eligible(true) && !Busy && !armed;
            reel.Selected=tall;
            wide.Selected=!tall;
            reel.Interactable=wide.Interactable=!Busy;
            stopButton.gameObject.SetActive(recording);
            for (int i=0;i<4;i++) actions[i].Interactable = !Busy && Eligible(i!=0);
        }
        void Prepare()
        {
            if (armed) { CancelRequest(); Refresh(); return; }
            if (Busy || !Eligible(true)) return;
            consentRoute=Route;
            awaiting=-1;
            Refresh();
            try { SnapNative.Request(microphone); }
            catch(Exception ex){ CancelRequest(); Open(); Debug.LogWarning("[Snap] "+ex.Message); }
        }
        void CancelRequest()
        {
            if(awaiting!=0 || armed)SnapNative.Cancel();
            armed=false;
            awaiting=0;
            microphone=false;
        }
        public Transform PanelRoot => panel;
        public bool PanelOpen => panel && panel.gameObject.activeInHierarchy;

        public void Close()
        {
            if (PanelOpen) GazePointer.ConsumeSystemInput();
            if (panel) panel.gameObject.SetActive(false);
#if !UNITY_ANDROID || UNITY_EDITOR
            if(saved)saved.gameObject.SetActive(false);
            CloseGallery();
#endif
        }
        void Block()
        {
            changing=true;
            if (recording)
            {
                // Only the scene is going away. The recorder, target and deadline
                // belong to the persistent core and must survive additive loads.
                Close();
                Debug.Log("[Snap] Continuing across scene change");
                return;
            }
            if(!armed)CancelRequest();
            Invalidate();
        }
        void Invalidate() { generation++; Stop(); Close(); }
        void OnApplicationPause(bool paused) { if (paused) { if(armed)CancelRequest(); Invalidate(); } }
        void OnApplicationFocus(bool focus)
        {
            if (!focus && !recording) Invalidate();
        }
        void OnDestroy() { CancelRequest(); Invalidate(); ReleaseTarget(); }
        void ReleaseTarget()
        {
            if (!target || pending) return;
            if (spectator) spectator.targetTexture=null;
            target.Release();
            Destroy(target);
            target=null;
        }

        public void Begin(int seconds)=>Begin(seconds,false);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        internal void TestVideo(int seconds)=>Begin(seconds,true);
#endif
        void Begin(int seconds,bool test)
        {
            if (Busy || !Eligible(seconds!=0) || seconds is not (0 or 30 or 60 or 120)) return;
            try
            {
                if (SnapNative.Free(Folder) < 32000000L + seconds*2600000L) { status.text="Not enough free storage"; return; }
                synthetic=test;
                if(seconds>0 && SnapNative.HasAudio && !test)
                {
                    if(!CapturePolicy.Resolve(Route,core.State.Passthrough,true).AllowsAudioCapture)return;
                    if (armed)
                    {
                        if (SnapNative.State!=2) { CancelRequest(); Open(); status.text="VR approval expired"; return; }
                        armed=false;
                        StartTake(seconds);
                        return;
                    }
                    consentRoute=Route;
                    awaiting=seconds;
                    Refresh();
                    SnapNative.Request(microphone);
                    return;
                }
                StartTake(seconds);
            }
            catch(Exception ex){CancelRequest();Debug.LogWarning("[Snap] "+ex.Message);}
        }

        void StartTake(int seconds)
        {
            try
            {
                output=Path.Combine(Folder,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+"_"+Route+(seconds==0?".jpg":".mp4"));
                if(seconds>0 && !SnapNative.StartVideo(output+".partial",W,H,seconds,synthetic))
                {
                    SnapNative.Cancel();
                    microphone=false;
                    Open();
                    status.text="Recording unavailable. Check audio permissions.";
                    return;
                }
                recording=seconds!=0;
                Close();
                target = new RenderTexture(W,H,24,RenderTextureFormat.ARGB32);
                spectator.targetTexture=target;
                requestedSeconds=seconds;
                start = next = Time.unscaledTime;
                until=start+seconds;
                frames=failedFrames=0;
                stopReason=null;
                fps=30;
                recoveryChecks=submittedFrames=encoderDrops=queueMisses=0;
                lastCapture=float.NegativeInfinity;
                thermalCheck=Time.unscaledTime;
                averageMs=16.67f;
                if (!recording) StartCoroutine(Photo(generation));
                else
                {
                    stopYaw=BBFollow.HeadingOf(core.Head,0);
                    PositionStop();
                    stopStrip.gameObject.SetActive(true);
                }
            }
            catch(Exception ex){ Debug.LogWarning("[Snap] "+ex.Message);Stop();SnapNative.Cancel();ReleaseTarget(); }
        }

        IEnumerator Photo(int token)
        {
            queued++;
            yield return new WaitForEndOfFrame();
            queued--;
            if(token==generation && Eligible(false)) Read(false); else ReleaseTarget();
        }

        void PositionStop()
        {
            var heading=BBFollow.HeadingOf(core.Head,stopYaw);
            // Leave the control stationary within reach for gaze dwell.
            if(Mathf.Abs(Mathf.DeltaAngle(stopYaw,heading))>32f)stopYaw=heading;
            BBPlace.Around(stopStrip,core.Head.position,stopYaw,-18f,1.1f);
        }

        float averageMs;
        void LateUpdate()
        {
            if (Time.unscaledTime>=nextRefresh)
            {
                nextRefresh=Time.unscaledTime+.5f;
                if (armed && SnapNative.State!=2)
                {
                    CancelRequest();
                    if (panel.gameObject.activeSelf) Refresh();
                    BBToasts.Show("apps","VR recording approval ended");
                }
                int exported=SnapNative.Published;
                if(exported!=0 && Application.isFocused)
                    BBToasts.Show("apps",exported>0?"Saved to phone · Bombay Blues":"Phone save failed · Retrying on next launch");
            }
#if !UNITY_ANDROID || UNITY_EDITOR
            if(saved && saved.gameObject.activeSelf && Time.unscaledTime>savedUntil)saved.gameObject.SetActive(false);
#endif
            if(awaiting!=0 && Application.isFocused)
            {
                int state=SnapNative.State;
                if(state==1)return;
                if(state!=2 || consentRoute!=Route || !Eligible(true))
                {
                    CancelRequest();
                    Open();
                    status.text="Audio sharing cancelled. Nothing recorded.";
                    return;
                }
                int seconds=awaiting;
                awaiting=0;
                if(seconds<0)
                {
                    armed=true;
                    Open();
                    BBToasts.Show("apps","Ready for one recording · Start within 5 minutes");
                    return;
                }
                StartTake(seconds);
                return;
            }
            if (finalizing)
            {
                int result=SnapNative.Result();
                if(result!=0)
                {
                    finalizing=false;
                    if(result>0 && frames>0) Save(result==2);
                    else BBToasts.Show("apps","Recording unavailable");
                    if(panel.gameObject.activeSelf)Refresh();
                }
            }
            if (!recording) return;
            if(SnapNative.HasAudio && !synthetic && SnapNative.State!=3){stopReason="Audio sharing ended";Stop();return;}
            badge.text = (microphone?"● MIC ":"● ")+Mathf.CeilToInt(until-Time.unscaledTime)+"s";
            if (Time.unscaledTime >= until) { Stop(); return; }
            PositionStop();
            if (!Application.isFocused) return;
            if (!Eligible(true)) {stopReason="Capture interrupted";Stop();return;}
            // Back off spectator renders before sacrificing a recording. The
            // headset and encoder have different cadence requirements.
            float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
            // Loading stalls are not evidence of a sustained rendering overload.
            if (!changing && dt < .09f) averageMs=Mathf.Lerp(averageMs,dt*1000,dt*1.4f);
            if (Time.unscaledTime>=thermalCheck)
            {
                thermalCheck=Time.unscaledTime+1;
                int thermal=SnapNative.Thermal;
                if (thermal>=4) {stopReason="Critical phone temperature";Stop();return;}
                int limit=CaptureRate(thermal,averageMs);
                if (limit<=fps) recoveryChecks=0;
                if (limit<fps || (limit>fps && ++recoveryChecks>=2))
                {
                    recoveryChecks=0;
                    fps=limit;
                    Debug.Log($"[Snap] Capture {fps} fps thermal={thermal} render={averageMs:F1}ms");
                }
            }
            if(panel.gameObject.activeSelf) status.text = "● Recording   "+Mathf.CeilToInt(until-Time.unscaledTime)+"s";
            // An asynchronous readback can span several display frames. Limit outstanding
            // transfers and skip deadlines instead of blocking head tracking.
            float now=Time.unscaledTime;
            float clock=CaptureClock(now,averageMs*.001f);
            var source = SelectFrame(changing, clock, next, now-lastCapture, fps);
            if(source == FrameSource.Wait)return;
            if(queued>=3){queueMisses++;return;}
            lastCapture=now;
            next=NextFrame(next,clock,fps);
            submittedFrames++;
            Read(true, source);
        }

        void Read(bool video, FrameSource source = FrameSource.Scene)
        {
            var token = generation;
            try
            {
                RenderFrame(source);
                SubmitFrame(ref queued, () => AsyncGPUReadback.Request(target, 0, TextureFormat.RGBA32,
                    request => OnFrame(request, video, token)));
            }
            catch (Exception ex)
            {
                FrameFailed(video, ex.GetType().Name);
                if (!recording) ReleaseTarget();
            }
        }

        // A rejected submission has no completion callback to return its slot.
        public static void SubmitFrame(ref int outstanding, Action submit)
        {
            outstanding++;
            try { submit(); }
            catch
            {
                outstanding--;
                throw;
            }
        }

        int failedFrames;

        void FrameFailed(bool video, string reason)
        {
            if (failedFrames++ == 0)
                Debug.LogWarning("[Snap] Frame unavailable " + reason);
            if (!video) BBToasts.Show("apps","Snapshot unavailable. Try again");
        }

        void RenderFrame(FrameSource source)
        {
            // The reticle belongs to the headset. Exclude it only during the
            // centre-camera pass, even if rendering throws or the readback fails.
            var dot = core.Gaze != null ? core.Gaze.Reticle : null;
            int layer = dot != null ? dot.gameObject.layer : 0;
            // DemoManager raises Leaving after its fade reaches black. Keep the
            // encoder clock running without rendering a partially unloaded scene.
            if (source == FrameSource.Fade)
            {
                var previous = RenderTexture.active;
                try
                {
                    RenderTexture.active = target;
                    GL.Clear(false, true, Color.black);
                }
                finally { RenderTexture.active = previous; }
            }
            else
            {
                try
                {
                    if (dot != null) dot.gameObject.layer = 5;
                    spectator.Render();
                }
                finally { if (dot != null) dot.gameObject.layer = layer; }
            }
        }

        void OnFrame(AsyncGPUReadbackRequest request, bool video, int token)
        {
            queued--;
            try
            {
                if (!this || token!=generation || !Eligible(video) || (video && !recording))return;
                if (request.hasError) { FrameFailed(video,"readback"); return; }
                var data=request.GetData<byte>();
                if(video)
                {
                    if(!SnapNative.Frame(data)){encoderDrops++;return;}
                    if(++frames==1)
                    {
                        // The encoder session begins with its first image, after warm-up.
                        start=Time.unscaledTime;
                        until=start+requestedSeconds;
                        next=Mathf.Max(next,start);
                    }
                }
                else
                {
                    using var jpeg=ImageConversion.EncodeNativeArrayToJPG(data, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm,(uint)W,(uint)H,0,92);
                    File.WriteAllBytes(output+".partial",jpeg.ToArray());
                    Save();
                }
            }
            catch(Exception ex)
            {
                FrameFailed(video,ex.GetType().Name);
                if (video) { stopReason="Video encoder unavailable"; Stop(); }
            }
            finally { if(!recording)ReleaseTarget(); }
        }

        void Stop()
        {
            if(!recording)return;
            recording=false;
            if(badge)badge.transform.parent.gameObject.SetActive(false);
            generation++;
            microphone=false;
            Debug.Log($"[Snap] Rendered {submittedFrames}, accepted {frames}, encoder drops {encoderDrops}, full queue ticks {queueMisses}, frame errors {failedFrames}");
            SnapNative.Stop(Time.unscaledTime>=until && frames>0 ? requestedSeconds : 0);
            finalizing=true;
            ReleaseTarget();
        }

        void Save(bool silent=false)
        {
            try
            {
                File.Move(output+".partial",output);
                SnapNative.Publish(output);
                if(output.EndsWith(".mp4") && stopReason!=null)
                    Debug.LogWarning("[Snap] Stopped early: "+stopReason);
                Debug.Log("[Snap] Saved "+Path.GetFileName(output)+" frames="+frames);
                if(!Application.isFocused || changing)return;
#if UNITY_ANDROID && !UNITY_EDITOR
                if(output.EndsWith(".mp4") && (stopReason!=null || silent))
                    BBToasts.Show("apps",stopReason!=null?stopReason+" · Saving short clip":"Saving video without sound");
#else
                BBToasts.Show("apps",output.EndsWith(".jpg")?"Snapshot saved":stopReason!=null?stopReason+" · Short clip saved":silent?"Video saved without audio":"Recording saved");
                savedFile=output;savedUntil=Time.unscaledTime+6;
                if(!panel.gameObject.activeSelf){
                    BBPlace.Around(saved,core.Head.position,BBFollow.HeadingOf(core.Head,0),-18,1.4f);
                    saved.gameObject.SetActive(true);
                }
#endif
            }
            catch(IOException ex){Debug.LogWarning("[Snap] "+ex.Message);}
        }

        void Recover()
        {
            if(!SnapNative.HasAudio)return;
            foreach(var file in Directory.GetFiles(Folder,"*.mp4.partial"))
            {
                string final=file.Substring(0,file.Length-8);
                if(File.Exists(final) || SnapNative.Inspect(file)<=0)continue;
                try{File.Move(file,final);Debug.Log("[Snap] Recovered "+Path.GetFileName(final));}
                catch(IOException ex){Debug.LogWarning("[Snap] "+ex.Message);}
            }
        }

#if !UNITY_ANDROID || UNITY_EDITOR
        RectTransform gallery;
        Texture2D preview;
        VideoPlayer player;
        RenderTexture playback;
        void CloseGallery()
        {
            if(player){player.Stop();Destroy(player);}
            if(preview)Destroy(preview);
            if(playback){playback.Release();Destroy(playback);}
            if(gallery){gallery.gameObject.SetActive(false);Destroy(gallery.gameObject);}
        }
        void Gallery() => Browse(0);
        void Browse(int index)
        {
            if(Busy)return;
            saved.gameObject.SetActive(false);
            CloseGallery();
            var files=Directory.GetFiles(Folder).Where(f=>f.EndsWith(".jpg")||f.EndsWith(".mp4")).OrderByDescending(f=>f).ToArray();
            if(files.Length==0){Open();status.text="No captures yet";return;}
            panel.gameObject.SetActive(false);
            index=Mathf.Clamp(index,0,files.Length-1);
            var file=files[index];
            gallery=BB.Canvas("Captures",transform,new Vector2(750,530),1.4f,BBTheme.Surface,BBTheme.k_ShapePanel);
            gallery.gameObject.AddComponent<GazeCanvas>();
            gallery.gameObject.AddComponent<BBWindow>();
            BBPlace.Around(gallery,core.Head.position,BBFollow.HeadingOf(core.Head,0),-4,1.4f);
            var view=BB.Group("Media",gallery,new Vector2(0,10),new Vector2(672,378)).gameObject.AddComponent<UnityEngine.UI.RawImage>();
            view.raycastTarget=false;
            if(file.EndsWith(".jpg"))
            {
                preview=new Texture2D(2,2);
                preview.LoadImage(File.ReadAllBytes(file));
                view.texture=preview;
            }
            else
            {
                player=gallery.gameObject.AddComponent<VideoPlayer>();
                player.url=file;
                player.isLooping=true;
                playback=new RenderTexture(W,H,0);
                view.texture=player.targetTexture=playback;
                player.Play();
            }
            long meta=file.EndsWith(".mp4")?SnapNative.Inspect(file):0;
            long seconds=meta/2/1000;
            string details=meta==0 ? (file.EndsWith(".jpg")?"Photo":"Video") :
                $"{seconds/60}:{seconds%60:00} · "+((meta&1)!=0?"Sound":"Silent");
            var info=new FileInfo(file);
            string title=Path.GetFileNameWithoutExtension(file).Split('_').Last().Replace("escape-","").Replace("-"," ");
            BB.Text("File",gallery,title+"  ·  "+info.LastWriteTime.ToString("dd MMM yyyy  HH:mm")+"  ·  "+details+
                "  ·  "+(info.Length/1e6).ToString("F1")+" MB",BBTheme.Type.Caption,new Vector2(0,230),new Vector2(692,38));
            BB.Button("Previous",gallery,"Newer",BBButton.Variant.Text,new Vector2(-285,-219),()=>Browse(index-1),width:120);
            BB.Button("Next",gallery,"Older",BBButton.Variant.Text,new Vector2(-148,-219),()=>Browse(index+1),width:120);
            BB.Button("Share",gallery,"Share",BBButton.Variant.Tonal,new Vector2(-15,-219),()=>SnapNative.Share(file),width:122);
            bool confirm=false;
            BBButton delete=null;
            delete=BB.Button("Delete",gallery,"Delete",BBButton.Variant.Tonal,new Vector2(126,-219),()=>{
                if(!confirm){confirm=true;delete.Text="In app?";return;}
                CloseGallery();File.Delete(file);Browse(index);
            },width:138);
            BB.Button("Close",gallery,"Close",BBButton.Variant.Text,new Vector2(282,-219),Close,width:122);
        }
#endif
    }
}
