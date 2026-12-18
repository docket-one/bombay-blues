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
    // Unknown routes and external sources are denied even when a panel remains open.
    public struct CapturePolicy
    {
        public bool SupportsSnapshot, SupportsVideoRecording, HasSharedVisualSource,
            HasValidMonoscopicOutput, HasEyeSpecificContent, AllowsMediaCapture,
            AllowsAudioCapture, ContainsProtectedContent, ContainsSensitiveContent,
            SupportsCaptureAtCurrentPerformanceLevel;

        public bool Allows(bool video) => (video ? SupportsVideoRecording : SupportsSnapshot) &&
            (HasSharedVisualSource || HasValidMonoscopicOutput) && !HasEyeSpecificContent &&
            AllowsMediaCapture && !ContainsProtectedContent && !ContainsSensitiveContent &&
            SupportsCaptureAtCurrentPerformanceLevel;

        public static CapturePolicy Resolve(string id, bool passthrough, bool performance)
        {
            bool allowed = id is "home" or "escape-himalaya" or "escape-monsoon" or "escape-beach";
            return new CapturePolicy {
                SupportsSnapshot = allowed, SupportsVideoRecording = allowed,
                HasValidMonoscopicOutput = allowed, AllowsMediaCapture = allowed,
                HasEyeSpecificContent = !allowed, ContainsProtectedContent = !allowed,
                ContainsSensitiveContent = passthrough, SupportsCaptureAtCurrentPerformanceLevel = performance
            };
        }
    }

    public sealed class ScreenSnap : MonoBehaviour
    {
        const int W = 1280, H = 720;
        CoreServices core;
        Camera spectator;
        RenderTexture target;
        RectTransform panel;
        TMP_Text badge;
        float slow;
        public bool Busy => pending || recording || finalizing;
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
        bool Eligible(bool video) => !changing && Application.isFocused && SystemInfo.supportsAsyncGPUReadback &&
            CapturePolicy.Resolve(Route, core.State.Passthrough, SystemInfo.maxTextureSize >= W).Allows(video);

        public void Initialize(CoreServices services)
        {
            core = services;
            core.Demos.Leaving += Block;
            core.Demos.Loaded += _ => changing = false;
            spectator = new GameObject("ScreenSnap centre eye").AddComponent<Camera>();
            spectator.transform.SetParent(core.Head,false);
            spectator.enabled = false;
            // The manual stereo rig renders each view as a normal independent camera.
            spectator.cullingMask = ~((1 << StereoRig.CompositorLayer) | (1 << StereoRig.LeftEyeOnlyLayer) |
                (1 << StereoRig.RightEyeOnlyLayer) | (1 << 29) | (1 << 30) | (1 << 5));
            spectator.nearClipPlane = .05f;
            spectator.farClipPlane = 1000;
            spectator.fieldOfView = 65;
            spectator.aspect = (float)W/H;
            spectator.allowHDR = false;
            spectator.allowMSAA = false;
            // Panorama is opaque with ZWrite Off. Rendering a Unity skybox later would paint over it.
            spectator.clearFlags = CameraClearFlags.SolidColor;
            spectator.backgroundColor = new Color(.025f,.035f,.055f);
            Directory.CreateDirectory(Folder);
            panel = BB.Canvas("ScreenSnap",transform,new Vector2(590,342),1.3f,BBTheme.Surface,BBTheme.k_ShapeDialog);
            panel.gameObject.AddComponent<GazeCanvas>();
            BB.Text("Title",panel,"ScreenSnap",BBTheme.Type.Headline,new Vector2(-144,129),new Vector2(250,40));
            BB.IconButton("Close",panel,"close",BBButton.Variant.Text,new Vector2(246,128),Close);
            status = BB.Text("Status",panel,"",BBTheme.Type.Caption,new Vector2(0,76),new Vector2(540,44));
            actions = new BBButton[4];
            actions[0] = BB.Button("Snapshot",panel,"Take Snapshot",BBButton.Variant.Filled,new Vector2(-124,14),()=>Begin(0),width:240);
            BB.Button("Captures",panel,"Captures",BBButton.Variant.Tonal,new Vector2(130,14),Gallery,width:216);
            int n = 0;
            foreach(int duration in new[]{30,60,120})
            {
                actions[++n] = BB.Button("Record",panel,"Record "+duration+"s",BBButton.Variant.Tonal,
                    new Vector2((n-2)*178,-61),()=>Begin(duration),width:168);
            }
            BB.Button("Stop",panel,"Stop recording",BBButton.Variant.Text,new Vector2(0,-129),Stop,width:242);
            var strip=BB.Canvas("Recording status",transform,new Vector2(215,52),1.45f,BBTheme.Surface,BBTheme.k_ShapeFull);
            strip.gameObject.AddComponent<GazeCanvas>();
            badge=BB.Text("Elapsed",strip,"",BBTheme.Type.Caption,new Vector2(-47,0),new Vector2(105,46),new Color(1,.36f,.34f));
            BB.Button("Stop",strip,"Stop",BBButton.Variant.Text,new Vector2(47,0),Stop,width:100);
            foreach(var t in strip.GetComponentsInChildren<Transform>(true)) t.gameObject.layer=5;
            foreach(var t in panel.GetComponentsInChildren<Transform>(true)) t.gameObject.layer=5;
            strip.gameObject.SetActive(false);
            Close();
        }

        public void Open()
        {
            if (!panel) return;
            BBPlace.Around(panel,core.Head.position,BBFollow.HeadingOf(core.Head,0),-6,1.3f);
            panel.gameObject.SetActive(true);
            status.text = Eligible(false) ? "ScreenSnap is available for this feature\nPrivate · Sound off"
                : "ScreenSnap is unavailable for this feature";
            for (int i=0;i<4;i++) actions[i].Interactable = !pending && !recording && !finalizing && Eligible(i!=0);
        }
        public void Close() { if (panel) panel.gameObject.SetActive(false); CloseGallery(); }
        void Block() { changing=true; Invalidate(); }
        void Invalidate() { generation++; Stop(); Close(); }
        void OnApplicationPause(bool paused) { if (paused) Invalidate(); }
        void OnApplicationFocus(bool focus) { if (!focus) Invalidate(); }
        void OnDestroy() { Invalidate(); ReleaseTarget(); }
        void ReleaseTarget()
        {
            if (!target || pending) return;
            if (spectator) spectator.targetTexture=null;
            target.Release();
            Destroy(target);
            target=null;
        }

        public void Begin(int seconds)
        {
            if (pending || recording || finalizing || !Eligible(seconds!=0) || seconds is not (0 or 30 or 60 or 120)) return;
            try
            {
                if (SnapNative.Free(Folder) < 32000000L + seconds*900000L) { status.text="Not enough free storage"; return; }
                output=Path.Combine(Folder,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+"_"+Route+(seconds==0?".jpg":".mp4"));
                if(seconds>0 && !SnapNative.Start(output+".partial",W,H)) {status.text="Video encoder unavailable";return;}
                Close();
                target = new RenderTexture(W,H,24,RenderTextureFormat.ARGB32);
                spectator.targetTexture=target;
                requestedSeconds=seconds;
                start = next = Time.unscaledTime;
                until=start+seconds;
                frames=0;
                slow=0;
                recording=seconds!=0;
                if (!recording) StartCoroutine(Photo(generation));
                else
                {
                    var strip=(RectTransform)badge.transform.parent;
                    BBPlace.Around(strip,core.Head.position,BBFollow.HeadingOf(core.Head,0),-22f,1.45f);
                    strip.gameObject.SetActive(true);
                }
            }
            catch(Exception ex){ Debug.LogWarning("[Snap] "+ex.Message);Stop();ReleaseTarget(); }
        }

        IEnumerator Photo(int token)
        {
            queued++;
            yield return new WaitForEndOfFrame();
            queued--;
            if(token==generation && Eligible(false)) Read(false); else ReleaseTarget();
        }

        void LateUpdate()
        {
            if (finalizing)
            {
                int result=SnapNative.Result();
                if(result!=0)
                {
                    finalizing=false;
                    if(result==1 && frames>0) Save();
                    else BBToasts.Show("apps","Recording unavailable");
                }
            }
            if (!recording) return;
            badge.text = "● "+Mathf.CeilToInt(until-Time.unscaledTime)+"s";
            slow = Mathf.Max(0,slow + (Time.unscaledDeltaTime > 1f/40 ? 1 : -1) * Time.unscaledDeltaTime);
            if (slow>3 || !Eligible(true) || Time.unscaledTime >= until) { Stop(); return; }
            if(panel.gameObject.activeSelf) status.text = "● Recording   "+Mathf.CeilToInt(until-Time.unscaledTime)+"s";
            // An asynchronous readback can span several display frames. Limit outstanding
            // transfers and skip deadlines instead of blocking head tracking.
            if(queued >= 3 || Time.unscaledTime<next)return;
            next += (1 + Mathf.FloorToInt((Time.unscaledTime-next)*30f))/30f;
            Read(true);
        }

        void Read(bool video)
        {
            var token=generation;
            // The reticle belongs to the headset. Exclude it only during the
            // centre-camera pass, even if rendering throws or the readback fails.
            var dot = core.Gaze != null ? core.Gaze.Reticle : null;
            int layer = dot != null ? dot.gameObject.layer : 0;
            try
            {
                if (dot != null) dot.gameObject.layer = 5;
                spectator.Render();
            }
            finally { if (dot != null) dot.gameObject.layer = layer; }
            queued++;
            AsyncGPUReadback.Request(target,0,TextureFormat.RGBA32,request=>{
                queued--;
                try
                {
                    if (!this || request.hasError || token!=generation || !Eligible(video) || (video && !recording))return;
                    var data=request.GetData<byte>();
                    if(video)
                    {
                        if(SnapNative.Frame(data) && ++frames==1)
                        {
                            // The encoder session begins with its first image, after warm-up.
                            start=Time.unscaledTime;
                            until=start+requestedSeconds;
                            next=start+1f/30;
                        }
                    }
                    else
                    {
                        using var jpeg=ImageConversion.EncodeNativeArrayToJPG(data, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm,W,H,0,92);
                        File.WriteAllBytes(output+".partial",jpeg.ToArray());
                        Save();
                    }
                }
                catch(Exception ex){Debug.LogWarning("[Snap] "+ex.Message);Stop();}
                finally { if(!recording)ReleaseTarget(); }
            });
        }

        void Stop()
        {
            if(!recording)return;
            recording=false;
            if(badge)badge.transform.parent.gameObject.SetActive(false);
            generation++;
            SnapNative.Stop(Time.unscaledTime>=until && frames>0 ? requestedSeconds : 0);
            finalizing=true;
            ReleaseTarget();
        }

        void Save()
        {
            try
            {
                File.Move(output+".partial",output);
                Debug.Log("[Snap] Saved "+Path.GetFileName(output)+" frames="+frames);
                BBToasts.Show("apps",output.EndsWith(".jpg")?"Snapshot saved":"Recording saved");
            }
            catch(IOException ex){Debug.LogWarning("[Snap] "+ex.Message);}
        }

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
            if(recording || finalizing || pending)return;
            CloseGallery();
            var files=Directory.GetFiles(Folder).Where(f=>f.EndsWith(".jpg")||f.EndsWith(".mp4")).OrderByDescending(f=>f).ToArray();
            if(files.Length==0){Open();status.text="No captures yet";return;}
            panel.gameObject.SetActive(false);
            index=Mathf.Clamp(index,0,files.Length-1);
            var file=files[index];
            gallery=BB.Canvas("Captures",transform,new Vector2(750,530),1.4f,BBTheme.Surface,BBTheme.k_ShapePanel);
            gallery.gameObject.AddComponent<GazeCanvas>();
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
            BB.Text("File",gallery,Path.GetFileName(file)+"   "+(new FileInfo(file).Length/1e6).ToString("F1")+" MB",BBTheme.Type.Caption,new Vector2(0,230),new Vector2(676,38));
            BB.Button("Previous",gallery,"Newer",BBButton.Variant.Text,new Vector2(-285,-219),()=>Browse(index-1),width:120);
            BB.Button("Next",gallery,"Older",BBButton.Variant.Text,new Vector2(-148,-219),()=>Browse(index+1),width:120);
            BB.Button("Share",gallery,"Share",BBButton.Variant.Tonal,new Vector2(-15,-219),()=>SnapNative.Share(file),width:122);
            bool confirm=false;
            BBButton delete=null;
            delete=BB.Button("Delete",gallery,"Delete",BBButton.Variant.Tonal,new Vector2(126,-219),()=>{
                if(!confirm){confirm=true;delete.Text="Confirm";return;}
                CloseGallery();File.Delete(file);Browse(index);
            },width:138);
            BB.Button("Close",gallery,"Close",BBButton.Variant.Text,new Vector2(282,-219),Close,width:122);
        }
    }
}
