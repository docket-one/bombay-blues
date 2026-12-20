using BombayBlues.Auditorium;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BombayBlues.Platform;
using BombayBlues.UI;
using BombayBlues.World;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.Video;

namespace BombayBlues.Experiences
{
    // Cinema (Bible V3): your own videos on the auditorium screen in a private theatre.
    //   Library: your phone's videos, newest first, as thumbnail tiles (MediaLibrary: Gallery, Movies,
    //     Downloads), plus the bundled film. Access is asked the first time, with a reason card first.
    //   Playing: the lights go down; the screen's colour spills past its frame and lights the room (the
    //     screen's average colour drives the room's lamp). The controls (play/pause, 10 s back and ahead,
    //     the seek bar, time, size, 3D, library) sit under the screen and fade after 3 s; point at the
    //     screen or the bar, or pinch, to bring them back.
    //   Sizes: Large (70 degrees) and IMAX (100 degrees, taller); 3D: off, side-by-side, top-bottom, with
    //     each eye shown its own half through the rig's eye-only layers.
    //   Shapes: flat or gently curved in the hall, or 360 around the head.
    //     Guessed from the file name (curve, 360, sbs, tb), changeable from the controls.
    // Logs [Cinema].
    public class CinemaDemo : Demo, IPointerDownHandler
    {
        const float k_ControlsSeconds = 3f;
        const float k_LibraryDistance = .78f;
        const int k_PerPage = 6;

        [SerializeField] Shader m_ScreenShader;
        [SerializeField] Renderer m_Strips;
        [SerializeField] Renderer m_Plinth;
        [SerializeField] Transform m_Bezel;
        readonly float[] m_Samples = new float[256];
        MaterialPropertyBlock m_Led;
        AudioSource m_Sound;
        float m_Level;
        Color m_Light;
        [Tooltip("The theatre, hidden while a 360 video surrounds the viewer.")]
        [SerializeField] GameObject m_Room;
        [Tooltip("Films bundled in StreamingAssets/Cinema, with their credit line.")]
        [SerializeField] string[] m_Bundled = { "Sintel trailer.mp4|Sintel (trailer) - Blender Foundation, CC BY 3.0" };

        enum Format { Flat, SideBySide, TopBottom }
        enum Shape { Screen, Curve, Full360 }
        const float k_SphereRadius = 12f;

        CoreServices m_Core;
        VideoPlayer m_Player;
        RenderTexture m_Texture;
        Vector3 m_Center;
        float m_Yaw;
        int m_Seat = 1;
        Format m_Format;
        Shape m_Shape;
        float m_Aspect = 16f / 9f;
        float m_Brightness;
        float m_BrightnessTarget;
        Color m_Ambient;
        float m_NextAmbient;
        bool m_AmbientPending;

        GameObject m_ScreenRoot;
        MeshFilter m_Left;
        MeshFilter m_Right;
        MeshFilter m_Glow;
        Material m_LeftMaterial;
        Material m_RightMaterial;
        Material m_GlowMaterial;
        MeshCollider m_ScreenCollider;
        GameObject m_SphereRoot;
        MeshFilter m_SphereLeft;
        MeshFilter m_SphereRight;
        Mesh m_Full;

        RectTransform m_Library;
        RectTransform m_Grid;
        TMP_Text m_LibraryTitle;
        TMP_Text m_LibraryNote;
        BBButton m_Previous;
        BBButton m_Next;
        BBButton m_Allow;
        readonly List<PhoneVideo> m_Videos = new();
        readonly Dictionary<long, Texture2D> m_Thumbs = new();
        readonly List<(PhoneVideo video, RawImage image)> m_Tiles = new();
        int m_Page;

        RectTransform m_Controls;
        BBButton m_Play;
        BBSlider m_Seek;
        TMP_Text m_Time;
        TMP_Text m_NowPlaying;
        BBButton[] m_SeatButtons;
        BBButton[] m_FormatButtons;
        BBButton[] m_ShapeButtons;
        float m_ControlsUntil, m_NextSeekRefresh;
        int m_ShownSecond = -1, m_ShownDuration = -1;
        bool m_Seeking;
        bool m_Active;
        int m_Selected;
        StickConfirm stickConfirm;

        // A stick press may still become the global ScreenSnap chord.
        public struct StickConfirm
        {
            int pending;
            public bool Update(int index, bool pressed, bool released, bool held)
            {
                if (pressed) pending = index + 1;
                bool confirm = released && pending != 0 && pending == index + 1;
                if (released || !held) pending = 0;
                return confirm;
            }
        }
        TMP_Text m_State;
        TMP_Text m_LibraryStatus;
        readonly List<BBButton> m_Cards = new();
        readonly Dictionary<string, double> m_Resume = new();
        string m_CurrentPath;
        IVisualMedia m_Media;
        ImmersiveDepth m_Depth;
        BBButton m_Immersive, m_Back, m_Ahead;
        Texture2D m_Upload;
        bool m_Picking, m_External, m_Live, m_WantsDepth, m_ActiveDepth;
        float m_WaitSince;
        bool Eligible => m_Format == Format.Flat && m_Shape != Shape.Full360;
        bool Viewing => m_External || (m_Player != null && m_Player.isPrepared);

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            BBCanvas.InHall = true;
            m_Center = core.Head.position;
            m_Yaw = core.Head.eulerAngles.y;
            m_Active = true;

            m_Led = new MaterialPropertyBlock();
            m_Sound = gameObject.AddComponent<AudioSource>();
            m_Sound.playOnAwake = false;
            m_Seat = Mathf.Clamp(PlayerPrefs.GetInt("Cinema.Seat", 1), 0, 2);
            PlaceHall();
            var wall = m_Room.transform.Find("SharedHall/Hall_Walls");
            if (wall != null)
            {
                var finish = new MaterialPropertyBlock();
                finish.SetColor("_Color", new Color(.12f,.37f,.78f));
                wall.GetComponent<Renderer>().SetPropertyBlock(finish);
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Personal) PrepareLiveHall();
#endif
            BuildScreen();
            try { m_Media = VisualMedia.Create?.Invoke(); }
            catch (System.Exception) { Debug.LogWarning("[Cinema] Phone sources unavailable"); }
            BuildLibrary();
            BuildControls();
            m_Brightness = m_BrightnessTarget = 0.12f;
            ApplyBrightness();
            OpenLibrary();
#if DEVELOPMENT_BUILD && UNITY_ANDROID && !UNITY_EDITOR
            int movieSeconds = LaunchOptions.TakeMovieTrial();
            if (!Personal && Application.identifier == "com.bombayblues.vr.qa" && movieSeconds is 360 or 1800 or 10800)
            {
                movieTrial = true;
                m_Core.Gaze.BlockTrialInput(true);
                StartCoroutine(MovieTrial(movieSeconds));
            }
            else if (Application.identifier == "com.bombayblues.vr.qa" && LaunchOptions.GetInt("qaCurve", 0) == 1)
                StartCoroutine(ReviewCurve());
            else if (Application.identifier == "com.bombayblues.vr.qa" && (LaunchOptions.GetInt("qaTour", 0) == 1 || LaunchOptions.GetInt("qaCinemaReturn", 0) == 1))
                StartCoroutine(ReviewBundledPlayback());
#endif
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        // Exercise the same player and stereo materials as a user selection. Never open phone media.
        public void PlayBundledForReview()
        {
            foreach (var video in m_Videos)
                if (video.Id < 0) { Play(video); return; }
            Debug.LogError("[Cinema] Missing bundled movie");
        }

        // A square grid and circular target make accidental stretching easy to see.
        IEnumerator ReviewCurve()
        {
            yield return new WaitForSecondsRealtime(1);
            var chart = new Texture2D(1280,720,TextureFormat.RGBA32,false);
            var pixels = new Color32[1280*720];
            for (int y=0;y<720;y++)
                for (int x=0;x<1280;x++)
                {
                    int r=(x-640)*(x-640)+(y-360)*(y-360);
                    pixels[y*1280+x] = r>39000 && r<41000 ? new Color32(255,195,119,255) :
                        x%80<3 || y%80<3 ? new Color32(102,176,211,255) : new Color32(10,52,90,255);
                }
            chart.SetPixels32(pixels);
            chart.Apply();
            m_Texture = new RenderTexture(1280,720,0){useMipMap=true,autoGenerateMips=true};
            Graphics.Blit(chart,m_Texture);
            Destroy(chart);
            m_External = true;
            m_LeftMaterial.mainTexture = m_RightMaterial.mainTexture = m_GlowMaterial.mainTexture = m_Texture;
            m_GlowMaterial.SetFloat("_GlowMip",6);
            BBSound.MediaMenu = false;
            BBFade.Hide(m_Library.gameObject);
            m_BrightnessTarget = 1;
            SetShape((int)Shape.Curve);
            Debug.Log($"[Cinema] Curve chart {m_Left.sharedMesh.vertexCount} vertices aspect={m_Aspect}");
        }

        IEnumerator ReviewBundledPlayback()
        {
            yield return new WaitForSecondsRealtime(4);
            PlayBundledForReview();
            var deadline = Time.realtimeSinceStartup + 12;
            while (Time.realtimeSinceStartup < deadline && (!Viewing || m_Player == null || m_Player.frame < 12))
                yield return null;
            if (!Viewing || m_Player == null || m_Player.frame < 12)
                Debug.LogError("[Tour] Entry failed video decode");
            else
            {
                Debug.Log($"[Cinema] Decoder {m_Player.width}x{m_Player.height} frame={m_Player.frame}");
                yield return new WaitForSecondsRealtime(4);
                if (m_Active && m_Player != null && m_Player.isPlaying) Debug.Log("[Tour] View cinema-film");
                if (LaunchOptions.GetInt("qaCinemaReturn", 0) == 1 && m_Player != null)
                {
                    bool sustained = LaunchOptions.GetInt("qaSustained", 0) == 1;
                    long frame = m_Player.frame;
                    for (int i = 0; i < (sustained ? 5 : 1); i++)
                    {
                        yield return new WaitForSecondsRealtime(sustained ? 5 : 2);
                        bool moved = m_Player != null && m_Player.isPlaying && m_Player.frame > frame;
                        Debug.Log($"[ReturnQA] advancing={moved}");
                        if (!moved) yield break;
                        frame = m_Player.frame;
                    }
                }
            }
        }
#endif

        public override void OnDemoExit(CoreServices core)
        {
#if DEVELOPMENT_BUILD && UNITY_ANDROID && !UNITY_EDITOR
            if (movieTrial) FinishTrial("left");
#endif
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Personal)
            {
                using var bridge = new AndroidJavaClass("com.bombayblues.bridge.BBVisual");
                bridge.CallStatic("clearHall");
            }
#endif
            StopAllCoroutines();
            PowerBudget.ReportQuietFilm(false);
            BBSound.MediaMenu = false;
            m_Active = false;
            BBCanvas.InHall = false;
            StopPlayer();
            ReleaseMedia();
            if (m_Texture != null)
            {
                m_Texture.Release();
                Destroy(m_Texture);
            }
            foreach (var thumb in m_Thumbs.Values)
                Destroy(thumb);
            Destroy(m_Full);
            BBEnvironment.SetDim(0f, instant: true);
        }

        void OnDestroy()
        {
            if (m_Active) BBCanvas.InHall = false;
            ReleaseMedia();
        }

        void ReleaseMedia()
        {
            m_Depth?.Dispose();
            m_Depth = null;
            m_Media?.Dispose();
            m_Media = null;
            if (m_Upload != null) Destroy(m_Upload);
            m_Upload = null;
            m_External = m_Picking = false;
        }

        bool movieTrial = false;
        bool movieClock = false;
#if DEVELOPMENT_BUILD && UNITY_ANDROID && !UNITY_EDITOR
        bool clockEnded;
#endif
        void OnApplicationPause(bool paused)
        {
#if DEVELOPMENT_BUILD && UNITY_ANDROID && !UNITY_EDITOR
            if (paused && movieTrial) FinishTrial("paused");
#endif
            if (paused && m_External && m_Live) ShowLibrary("Sharing stopped");
        }

#if UNITY_ANDROID && !UNITY_EDITOR
#if DEVELOPMENT_BUILD
        // QA only. Measure unplugged playback in-process so losing USB does not
        // terminate the test. Keep only numeric readings and fixed status labels.
        void FinishTrial(string reason)
        {
            if (!movieTrial) return;
            movieTrial = movieClock = false;
            if (m_Core && m_Core.Gaze) m_Core.Gaze.BlockTrialInput(false);
            Debug.Log("[MovieQA] end=" + reason);
            Application.Quit();
        }

        IEnumerator MovieTrial(int seconds)
        {
            SessionLog.KeepTag("[MovieQA]");
            if (m_Core.CaptureBusy?.Invoke() != false || LaunchOptions.GetInt("qaPower", 0) != 0)
            {
                FinishTrial("invalid");
                yield break;
            }
            using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var owner = unity.GetStatic<AndroidJavaObject>("currentActivity");
            using var battery = owner.Call<AndroidJavaObject>("getSystemService","batterymanager");
            using var power = owner.Call<AndroidJavaObject>("getSystemService","power");
            using var filter = new AndroidJavaObject("android.content.IntentFilter","android.intent.action.BATTERY_CHANGED");
            using var memory = new AndroidJavaClass("android.os.Debug");
            yield return new WaitForSecondsRealtime(2);
            movieClock = LaunchOptions.GetInt("qaMovieClock", 0) == 1;
            clockEnded = false;
            if (movieClock)
            {
                // Never take a file name or URI from the launching intent.
                var path = Path.Combine(Application.persistentDataPath, "BombayBlues-Cinema-3h.mp4");
                if (!File.Exists(path)) { FinishTrial("missing_clock"); yield break; }
                Play(new PhoneVideo { Id = -100, Title = "Cinema test clock", Path = path });
            }
            else PlayBundledForReview();
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (movieTrial && (!m_Player || (movieClock ? !m_Player.isPrepared : !m_Player.isPlaying || m_Player.frame < 12)))
            {
                if (Time.realtimeSinceStartupAsDouble > deadline) { FinishTrial("decoder"); yield break; }
                yield return null;
            }
            if (!movieTrial) yield break;
            if (movieClock && (System.Math.Abs(m_Player.length - 10800) > 0.1 ||
                               System.Math.Abs(m_Player.frameRate - 24) > 0.01))
            {
                FinishTrial("wrong_clock");
                yield break;
            }
            string source = movieClock ? " source=clock" : "";
            Debug.Log($"[MovieQA] ready={seconds} size={m_Player.width}x{m_Player.height}{source}");
            double ready = Time.realtimeSinceStartupAsDouble, start = -1, next = 0;
            int frameBase = 0;
            long previous = -1;
            double lastMove = ready;
            while (movieTrial)
            {
                double now = Time.realtimeSinceStartupAsDouble;
                if (!m_Player || !m_Active || m_Core.CaptureBusy?.Invoke() != false) { FinishTrial("interrupted"); yield break; }
                if (!clockEnded && m_Player.frame >= 0 && m_Player.frame != previous)
                {
                    lastMove = now;
                    previous = m_Player.frame;
                }
                string stop = null;
                try
                {
                    using var intent = owner.Call<AndroidJavaObject>("registerReceiver",null,filter);
                    int plugged = intent.Call<int>("getIntExtra","plugged",-1);
                    int temp = intent.Call<int>("getIntExtra","temperature",-1);
                    int heat = power.Call<int>("getCurrentThermalStatus");
                    int charge = battery.Call<int>("getIntProperty",1);
                    int percent = Mathf.RoundToInt(SystemInfo.batteryLevel*100);
                    if (heat >= 3) stop = "thermal";
                    else if (percent <= 15) stop = "battery";
                    else if ((!movieClock || start >= 0) && now - lastMove >= 6) stop = "stalled";
                    else if (plugged < 0 || charge <= 0) stop = "unavailable";
                    else if (start < 0 && now - ready > 90) stop = "wait_timeout";
                    else if (start < 0 && plugged == 0)
                    {
                        if (movieClock)
                        {
                            m_Player.Play();
                            lastMove = now;
                            previous = 0;
                        }
                        start = now;
                        frameBase = Time.frameCount;
                        Debug.Log("[MovieQA] unplugged");
                    }
                    else if (start >= 0 && plugged != 0) stop = "reconnected";
                    else if (clockEnded && (seconds != 10800 || now - start < seconds - 1)) stop = "early_end";
                    else if (movieClock && start >= 0 && !clockEnded &&
                             System.Math.Abs(previous / 24d - (now - start)) > 2) stop = "clock_drift";
                    else if (movieClock && now - start > seconds + 5) stop = "timeout";
                    if (start >= 0 && plugged == 0 && (now >= next || now-start >= seconds || stop != null))
                    {
                        next = now + 5;
                        int elapsed = (int)((now-start)*1000);
                        long pss = memory.CallStatic<long>("getPss");
                        int heap = (int)(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576);
                        Debug.Log($"[MovieQA] ms={elapsed} uah={charge} pct={percent} deciC={temp} heat={heat} budget={PowerBudget.Current} pss={pss} heap={heap} frames={Time.frameCount-frameBase} movie={previous}");
                        if (stop == null && elapsed >= seconds*1000 && (!movieClock || seconds < 10800 || clockEnded))
                            stop = "complete";
                    }
                }
                catch (System.Exception) { stop = "telemetry"; }
                if (stop != null) { FinishTrial(stop); yield break; }
                yield return new WaitForSecondsRealtime(1);
            }
        }

#endif
        // Reuse only the installed hall. No camera image, user media or UI is exported.
        // Little-endian, matching BBLiveHall. Positions are relative to the selected seat.
        void PrepareLiveHall()
        {
            try
            {
                using var bridge = new AndroidJavaClass("com.bombayblues.bridge.BBVisual");
                bridge.CallStatic("clearHall");
                using var data = new MemoryStream(8 * 1024 * 1024);
                using var writer = new BinaryWriter(data);
                var hall = m_Room.transform.Find("SharedHall");
                var parts = hall.GetComponentsInChildren<MeshFilter>(true);
                var eye = new Vector3(0, HallSpec.ViewerEyeY(m_Seat), HallSpec.ViewerEyeZ(m_Seat));
                writer.Write(0x48414C31);
                writer.Write(HallSpec.ViewerDistanceFromScreen(m_Seat));
                writer.Write(HallSpec.ScreenCentreY - HallSpec.EyeHeight);
                writer.Write(HallSpec.ScreenWidth * .5f);
                writer.Write(HallSpec.ScreenHeight * .5f);
                writer.Write(parts.Length);
                foreach (var part in parts)
                {
                    var mesh = part.sharedMesh;
                    var mat = part.GetComponent<Renderer>().sharedMaterial;
                    var light = part.name == "Hall_Stars" ? 1 :
                        part.name == "Hall_LiveLeds" || part.name == "Hall_Plinth" ? 2 : 0;
                    writer.Write(light);
                    writer.Write(light == 0 ? mat.GetFloat("_Smoothness") : 0f);
                    var tint = light == 0 ? mat.GetColor("_Color") : Color.white;
                    var tex = light == 0 ? mat.mainTexture as Texture2D : null;
                    writer.Write(tex ? tex.width : 0);
                    writer.Write(tex ? tex.height : 0);
                    if (tex)
                    {
                        var pixels = tex.GetPixelData<byte>(0);
                        if (tex.format != TextureFormat.RGBA32 || pixels.Length != tex.width * tex.height * 4)
                            throw new System.InvalidOperationException("Unexpected hall texture format");
                        writer.Write(pixels.ToArray());
                    }
                    var points = mesh.vertices;
                    var normals = mesh.normals;
                    var colors = mesh.colors32;
                    var uv = mesh.uv;
                    var offset = part.transform.localPosition - eye;
                    writer.Write(points.Length);
                    for (int i = 0; i < points.Length; ++i)
                    {
                        var v = points[i] + offset;
                        var n = normals.Length > i ? normals[i] : Vector3.up;
                        var u = uv.Length > i ? uv[i] : Vector2.zero;
                        Color32 c = (colors.Length > i ? (Color)colors[i] : Color.white) * tint;
                        writer.Write(v.x); writer.Write(v.y); writer.Write(v.z);
                        writer.Write(n.x); writer.Write(n.y); writer.Write(n.z);
                        writer.Write(u.x); writer.Write(u.y);
                        writer.Write(c.r); writer.Write(c.g); writer.Write(c.b); writer.Write(c.a);
                    }
                    var indices = mesh.triangles;
                    writer.Write(indices.Length);
                    foreach (var index in indices) writer.Write(index);
                }
                var bytes = new sbyte[data.Length];
                System.Buffer.BlockCopy(data.GetBuffer(), 0, bytes, 0, bytes.Length);
                bridge.CallStatic("prepareHall", bytes);
                Debug.Log($"[Mirror] Prepared {parts.Length} auditorium meshes, seat {m_Seat}, {bytes.Length} bytes");
            }
            catch (System.Exception ex) { Debug.LogError("[Mirror] Auditorium unavailable " + ex.Message); }
        }
#endif
        void PickVisual(bool live)
        {
            if (m_Picking || m_Media == null) return;
            m_Live = live;
            m_Picking = true;
            m_WaitSince = Time.unscaledTime;
            m_LibraryNote.text = live ? "Finish Android setup before mounting." : "Choose a photo on the phone.";
            try { m_Media.Pick(live); }
            catch (System.Exception) { ShowLibrary("Could not open the phone picker."); }
        }

        void PollVisual()
        {
            if (!m_Picking && !(m_External && m_Live)) return;
            var status = m_Media.Status;
            if (status != "waiting" && status != "active") { ShowLibrary(status); return; }
            if (!m_Media.Read(ref m_Upload))
            {
                if (m_Picking && Time.unscaledTime - m_WaitSince > 120f)
                    ShowLibrary("Source unavailable. Retry before mounting.");
                // An unchanged app can legitimately produce no frames. The foreground
                // service owns the inactivity cutoff and invalidates revoked grants.
                else if (m_External && m_Live && Time.unscaledTime - m_WaitSince > 5f)
                    m_Time.text = "No motion";
                return;
            }
            m_WaitSince = Time.unscaledTime;
            bool first = !m_External;
            bool resize = m_Texture == null || m_Texture.width != m_Upload.width || m_Texture.height != m_Upload.height;
            if (resize)
            {
                if (m_Player != null) m_Player.targetTexture = null;
                if (m_Texture != null) { m_Texture.Release(); Destroy(m_Texture); }
                m_Texture = new RenderTexture(m_Upload.width,m_Upload.height,0,RenderTextureFormat.ARGB32)
                    { useMipMap=true, autoGenerateMips=true, name="Phone visual" };
                m_Texture.Create();
            }
            Graphics.Blit(m_Upload,m_Texture,new Vector2(1,-1),new Vector2(0,1));
            if (!first && !resize)
            {
                if(m_Live && m_Time.text != "Live")m_Time.text="Live";
                return;
            }
            m_External = true;
            m_Picking = false;
            m_Shape = Shape.Screen;
            m_Format = Format.Flat;
            m_LeftMaterial.mainTexture = m_RightMaterial.mainTexture = m_GlowMaterial.mainTexture = m_Texture;
            m_GlowMaterial.SetFloat("_GlowMip",Mathf.Max(3f,Mathf.Log(Mathf.Max(m_Texture.width,m_Texture.height),2f)-4));
            m_NowPlaying.text = m_Live ? "My Phone" : "Photo";
            m_Time.text = m_Live ? "Live" : "";
            BBSound.MediaMenu = false;
            BBFade.Hide(m_Library.gameObject);
            SetTransport(false);
            m_State.text = "";
            ApplyFormat();
            ShowShape(true);
            m_BrightnessTarget = 1;
            ShowControls();
        }

        void SetTransport(bool video)
        {
            m_Play.gameObject.SetActive(video);
            m_Back.gameObject.SetActive(video);
            m_Ahead.gameObject.SetActive(video);
            m_Seek.gameObject.SetActive(video);
            foreach (var button in m_FormatButtons) button.gameObject.SetActive(video);
            foreach (var button in m_ShapeButtons) button.gameObject.SetActive(video);
        }

        void ToggleImmersive()
        {
            m_WantsDepth = !m_WantsDepth;
            m_Depth?.Reset();
            if (!m_WantsDepth) { m_Depth?.Dispose(); m_Depth = null; }
            TickImmersive();
            ShowControls();
        }

        void TickImmersive()
        {
            bool allowed = Eligible && Viewing && m_Media != null;
            bool active = allowed && m_WantsDepth;
            if (active)
            {
                m_Depth ??= new ImmersiveDepth(m_Media,m_LeftMaterial,m_RightMaterial);
                m_Depth.Tick(m_Texture,m_External ? !m_Live : !m_Player.isPlaying);
            }
            else if (m_ActiveDepth) m_Depth?.Reset();
            m_ActiveDepth = active;
            bool failed = m_Depth != null && m_Depth.Failed;
            if (m_Immersive.Interactable != (allowed && !failed)) m_Immersive.Interactable = allowed && !failed;
            if (m_Immersive.Selected != (active && !failed)) m_Immersive.Selected = active && !failed;
            string title = failed ? "Unavailable" : "Immersive";
            if (m_Immersive.Text != title) m_Immersive.Text = title;
        }

        // ---- Library ----

        bool Personal => StoreFiles.Active == "mirror";

        void OpenLibrary()
        {
            if (Personal) { ShowLibrary("Only this phone. Choose a single app."); return; }
            var library = MediaLibrary.Instance;
            if (library.Access == MediaAccess.Granted)
            {
                LoadVideos();
                ShowLibrary(null);
                return;
            }
            // The reason first, then the platform's own dialog (just-in-time permissions).
            LoadVideos();
            ShowLibrary(library.Access == MediaAccess.Denied
                ? "Bombay Blues can't see your videos. Allow it in the phone's settings, or watch the bundled film."
                : "To show local films, allow video access from your phone.", showPermission: library.Access != MediaAccess.Denied);
        }

        void AskAccess()
        {
            MediaLibrary.Instance.RequestAccess(granted =>
            {
                if (!m_Active || m_Player != null)
                    return;
                Debug.Log($"[Cinema] Video access {(granted ? "granted" : "refused")}");
                LoadVideos();
                ShowLibrary(granted ? null : "No access to your videos. The bundled film is still here.");
            });
        }

        void LoadVideos()
        {
            m_Videos.Clear();
            foreach (var bundled in m_Bundled)
            {
                if (!Application.isEditor && string.IsNullOrEmpty(StoreFiles.Video)) continue;
                var parts = bundled.Split('|');
                m_Videos.Add(new PhoneVideo
                {
                    Id = -1 - m_Videos.Count,
                    Title = parts.Length > 1 ? parts[1] : Path.GetFileNameWithoutExtension(parts[0]),
                    Path = Application.isEditor ? Path.GetFullPath(Path.Combine(Application.dataPath, "../StoreSource", parts[0])) : StoreFiles.Video,
                });
            }
            var library = MediaLibrary.Instance;
#if DEVELOPMENT_BUILD && UNITY_ANDROID && !UNITY_EDITOR
            if(Application.identifier=="com.bombayblues.vr.qa" && (LaunchOptions.GetInt("qaCross",0)==1 || LaunchOptions.GetInt("qaCinemaReturn",0)==1 || LaunchOptions.GetInt("qaMovieSeconds",0)>0)) return;
#endif
            if (library.Access == MediaAccess.Granted)
            {
                var phone = library.Videos(120);
                m_Videos.AddRange(phone);
                library.PrepareThumbnails(phone);
            }
            Debug.Log($"[Cinema] {m_Videos.Count} videos");
        }

        void ShowLibrary(string note, bool resumeLater = false, bool showPermission = false)
        {
            if (resumeLater && m_CurrentPath != null && m_Player != null && m_Player.isPrepared
                && m_Player.time > 3.0 && m_Player.time < m_Player.length - 1.0)
                m_Resume[m_CurrentPath] = m_Player.time;
            StopPlayer();
            m_Seeking = false;
            if (m_Picking || m_External)
            {
                m_Media?.Stop();
                if (m_Upload != null) Destroy(m_Upload);
                m_Upload = null;
                if (m_External && m_Texture != null)
                {
                    m_LeftMaterial.mainTexture = m_RightMaterial.mainTexture = m_GlowMaterial.mainTexture = null;
                    m_Texture.Release();
                    Destroy(m_Texture);
                    m_Texture = null;
                }
            }
            m_Picking = m_External = m_Live = false;
            m_Depth?.Reset();
            m_Depth?.Dispose();
            m_Depth = null;
            m_ActiveDepth = m_WantsDepth = false;
            ShowShape(false);
            m_BrightnessTarget = 0.12f;
            BBFade.Hide(m_Controls.gameObject);
            m_LibraryNote.text = note ?? "";
            m_Allow.gameObject.SetActive(showPermission);
            Place(m_Library, m_Yaw, 19f, k_LibraryDistance);
            BBSound.MediaMenu = !movieTrial && RoomTransport.Room == null;
            BBFade.Show(m_Library.gameObject);
            FillPage();
        }

        void FillPage()
        {
            foreach (var card in m_Cards)
            {
                card.gameObject.SetActive(false);
                Destroy(card.gameObject);
            }
            m_Tiles.Clear();
            m_Cards.Clear();
            var pages = Mathf.Max(1, Mathf.CeilToInt(m_Videos.Count / (float)k_PerPage));
            m_Page = Mathf.Clamp(m_Page, 0, pages - 1);
            if (Personal)
            {
                m_LibraryTitle.text = "Mirror";
                m_LibraryStatus.text = "PRIVATE VIEW";
                return;
            }
            m_LibraryTitle.text = "Cinema";
            m_LibraryStatus.text = pages == 1 ? (m_Videos.Count == 1 ? "1 FILM AVAILABLE" : $"{m_Videos.Count} FILMS AVAILABLE")
                : $"{m_Videos.Count} FILMS  /  PAGE {m_Page + 1} OF {pages}";
            m_Previous.Interactable = m_Page > 0;
            m_Next.Interactable = m_Page < pages - 1;
            var spotlight = m_Videos.Count == 1;
            var tile = spotlight ? new Vector2(520f, 230f) : new Vector2(176f, 136f);
            for (var i = 0; i < k_PerPage; i++)
            {
                var index = m_Page * k_PerPage + i;
                if (index >= m_Videos.Count)
                    break;
                var video = m_Videos[index];
                var position = spotlight ? new Vector2(0f, 14f)
                    : new Vector2((i % 3 - 1) * (tile.x + 14f), i < 3 ? 74f : -74f);
                var card = BB.Card(video.Title, m_Grid, position, tile, BBButton.Variant.Tonal, () => Play(video));
                m_Cards.Add(card);
                card.Selected = i == m_Selected;
                var rect = (RectTransform)card.transform;
                var posterHeight = spotlight ? 140f : 92f;
                var mask = BB.Surface("Thumb Mask", rect, new Vector2(0f, spotlight ? 31f : 18f),
                    new Vector2(tile.x - 12f, posterHeight), Color.white, BBTheme.k_ShapeSmall);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                mask.transform.SetSiblingIndex(1);
                var image = new GameObject("Thumb", typeof(RectTransform)).AddComponent<RawImage>();
                image.transform.SetParent(mask.transform, false);
                image.rectTransform.sizeDelta = new Vector2(tile.x - 12f, posterHeight);
                image.raycastTarget = false;
                image.color = new Color(0.20f, 0.14f, 0.20f);
                var resume = video.Path != null && m_Resume.TryGetValue(video.Path, out var offset) ? offset : 0.0;
                if (spotlight)
                {
                    BB.Text("Poster label", mask.rectTransform, video.Id < 0 ? "BUNDLED FILM" : "LOCAL VIDEO",
                        BBTheme.Type.Caption, new Vector2(0f, 27f), new Vector2(tile.x - 42f, 23f), BBTheme.AccentText);
                    BB.Icon("Play poster", mask.rectTransform, "play", 49f, new Vector2(0f, -9f), BBTheme.OnSurface);
                    BB.Text("Title", rect, video.Title, BBTheme.Type.Body, new Vector2(0f, -58f),
                        new Vector2(tile.x - 40f, 44f), BBTheme.OnSurface, TextAlignmentOptions.Center);
                    BB.Text("Action", rect, resume > 0.0 ? "Resume film" : "Play film", BBTheme.Type.Caption,
                        new Vector2(0f, -93f), new Vector2(tile.x - 40f, 22f), BBTheme.OnSurface);
                }
                else
                {
                    BB.Text("Poster label", mask.rectTransform, video.Id < 0 ? "BUNDLED" : "LOCAL VIDEO",
                        BBTheme.Type.Caption, Vector2.zero, new Vector2(tile.x - 20f, 24f));
                    var title = BB.Text("Title", rect, video.Title, BBTheme.Type.Caption, new Vector2(0f, -42f),
                        new Vector2(tile.x - 16f, 20f), alignment: TextAlignmentOptions.Left);
                    title.textWrappingMode = TextWrappingModes.NoWrap;
                }
                if (video.Seconds > 0f || resume > 0.0)
                    BB.Text("Length", rect, resume > 0.0 ? "RESUME " + Clock((float)resume) : Clock(video.Seconds), BBTheme.Type.Caption, new Vector2(36f, 30f), new Vector2(96f, 20f),
                        BBTheme.OnSurface, TextAlignmentOptions.Right);
                m_Tiles.Add((video, image));
            }
        }

        void Update()
        {
            if (!m_Active)
                return;
#if DEVELOPMENT_BUILD && UNITY_ANDROID && !UNITY_EDITOR
            if (movieTrial && UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                FinishTrial("cancelled");
                return;
            }
#endif
            if (!movieTrial) ReadController();
            if (!m_Active)
                return;
            try { PollVisual(); }
            catch (System.Exception) { ShowLibrary("Cannot display this source."); }
            TickImmersive();
            if (m_Library && m_Library.gameObject.activeInHierarchy) UpdateThumbnails();
            UpdateBrightness();
            UpdateControls();
            UpdateAmbient();
            PowerBudget.ReportQuietFilm(!m_External && m_Player && m_Player.isPlaying &&
                m_Player.frameRate > 0 && m_Player.frameRate <= 30.01f &&
                (m_Shape == Shape.Screen || m_Shape == Shape.Curve) &&
                !BBFade.IsShown(m_Controls.gameObject) && m_Core.CaptureBusy?.Invoke() == false &&
                (!m_Core.HandTracker || m_Core.HandTracker.TrackedCount == 0));
        }

        void UpdateThumbnails()
        {
            foreach (var (video, image) in m_Tiles)
            {
                if (image.texture != null || video.Id < 0)
                    continue;
                if (!m_Thumbs.TryGetValue(video.Id, out var texture))
                {
                    var path = MediaLibrary.Instance.Thumbnail(video);
                    if (path == null)
                        continue;
                    texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    try
                    {
                        if (!texture.LoadImage(File.ReadAllBytes(path), true))
                        {
                            Destroy(texture);
                            m_Thumbs[video.Id] = null;
                            continue;
                        }
                    }
                    catch (IOException)
                    {
                        Destroy(texture);
                        m_Thumbs[video.Id] = null;
                        continue;
                    }
                    m_Thumbs[video.Id] = texture;
                }
                if (texture == null)
                    continue;
                image.texture = texture;
                var play = image.transform.parent.Find("Play poster");
                if (play != null)
                    play.gameObject.SetActive(false);
                var poster = image.transform.parent.Find("Poster label");
                if (poster != null)
                    poster.gameObject.SetActive(false);
                image.color = Color.white;
                var aspect = texture.width / (float)texture.height;
                var size = image.rectTransform.sizeDelta;
                // Fill the frame, cropping the longer side.
                var frame = size.x / size.y;
                image.uvRect = aspect > frame
                    ? new Rect((1f - frame / aspect) / 2f, 0f, frame / aspect, 1f)
                    : new Rect(0f, (1f - aspect / frame) / 2f, 1f, aspect / frame);
            }
        }

        // ---- Playing ----

        MirrorSession mirror;
        string movieTitle;
        void StopPlayer()
        {
            mirror?.Leave();
            var player = m_Player;
            m_Player = null;
            m_CurrentPath = null;
            if (player == null)
                return;
            player.prepareCompleted -= OnPrepared;
            player.errorReceived -= OnPlaybackError;
            player.loopPointReached -= OnPlaybackEnded;
            player.Stop();
            player.targetTexture = null;
            Destroy(player);
        }

        void Play(PhoneVideo video)
        {
            if (!m_Active || m_Player != null || string.IsNullOrWhiteSpace(video.Path))
                return;
            if (m_Picking) return;
            SetTransport(true);
            Debug.Log("[Cinema] Preparing video");
            BBSound.MediaMenu = false;
            BBFade.Hide(m_Library.gameObject);
            movieTitle = video.Title;
            m_NowPlaying.text = movieTitle;
            if (mirror == null && RoomTransport.Room != null)
                mirror = gameObject.AddComponent<MirrorSession>();
            m_State.text = "OPENING";
            m_ShownSecond = m_ShownDuration = -1;
            m_Time.text = "--:-- / --:--";
            m_Seek.Value = 0f;
            m_Play.Interactable = false;
            if (!movieTrial) BBFade.Show(m_Controls.gameObject);
            (m_Shape, m_Format) = GuessFormat(video);
            m_Player = gameObject.AddComponent<VideoPlayer>();
            m_Player.playOnAwake = false;
            m_Player.renderMode = VideoRenderMode.RenderTexture;
            m_Player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            m_Player.controlledAudioTrackCount = 1;
            m_Player.SetTargetAudioSource(0, m_Sound);
            m_Player.isLooping = movieTrial && !movieClock;
            m_Player.prepareCompleted += OnPrepared;
            m_Player.errorReceived += OnPlaybackError;
            m_Player.loopPointReached += OnPlaybackEnded;
            m_CurrentPath = video.Path;
            m_Player.url = video.Path;
            m_Player.Prepare();
        }

        void OnPlaybackError(VideoPlayer player, string message)
        {
            if (m_Active && player == m_Player)
                ShowLibrary("This video couldn't play. Choose another file.");
        }

        void OnPlaybackEnded(VideoPlayer player)
        {
#if DEVELOPMENT_BUILD && UNITY_ANDROID && !UNITY_EDITOR
            if (movieTrial && movieClock && player == m_Player)
            {
                clockEnded = true;
                return;
            }
#endif
            if (movieTrial && player == m_Player && player.isLooping) return;
            if (m_Active && player == m_Player)
            {
                if (m_CurrentPath != null)
                    m_Resume.Remove(m_CurrentPath);
                ShowLibrary("Film finished. Pick another or head Home.");
            }
        }

        // Shape and stereo packing are independent. Curving never splits a mono frame.
        static (Shape, Format) GuessFormat(PhoneVideo video)
        {
            var name = (video.Title + " " + Path.GetFileNameWithoutExtension(video.Path ?? "")).ToLowerInvariant();
            var tokens = new HashSet<string>(System.Text.RegularExpressions.Regex.Split(name, "[^a-z0-9]+"));
            var shape = tokens.Contains("360") || tokens.Contains("vr360") ? Shape.Full360
                : tokens.Contains("curve") || tokens.Contains("curved") ? Shape.Curve : Shape.Screen;
            Format? format = null;
            if (tokens.Contains("tb") || tokens.Contains("ou") || tokens.Contains("3dv") || name.Contains("top bottom") || name.Contains("over under"))
                format = Format.TopBottom;
            else if (tokens.Contains("sbs") || tokens.Contains("lr") || tokens.Contains("3dh") || tokens.Contains("3d") || name.Contains("side by side"))
                format = Format.SideBySide;
            else if (tokens.Contains("2d") || tokens.Contains("mono"))
                format = Format.Flat;
            return (shape, format ?? Format.Flat);
        }

        void OnPrepared(VideoPlayer player)
        {
            if (!m_Active || player != m_Player)
                return;
            var width = (int)player.width;
            var height = (int)player.height;
            if (width <= 0 || height <= 0 || width > SystemInfo.maxTextureSize || height > SystemInfo.maxTextureSize)
            {
                ShowLibrary("This video size isn't supported on this device.");
                return;
            }
            if (m_Texture == null || m_Texture.width != width || m_Texture.height != height)
            {
                if (m_Texture != null)
                {
                    m_Texture.Release();
                    Destroy(m_Texture);
                }
                m_Texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
                {
                    useMipMap = true,
                    autoGenerateMips = true,
                    name = "Cinema",
                };
                m_Texture.Create();
            }
            player.targetTexture = m_Texture;
            m_LeftMaterial.SetTexture("_MainTex", m_Texture);
            m_RightMaterial.SetTexture("_MainTex", m_Texture);
            m_GlowMaterial.SetTexture("_MainTex", m_Texture);
            m_GlowMaterial.SetFloat("_GlowMip", Mathf.Max(3f, Mathf.Log(Mathf.Max(width, height), 2f) - 4f));
            ApplyFormat();
            ShowShape(true);
            if (!movieClock) player.Play();
            if (m_CurrentPath != null && m_Resume.TryGetValue(m_CurrentPath, out var resume))
                Seek(resume);
            m_Play.Interactable = true;
            m_BrightnessTarget = 1f;
            ShowControls();
            BBSound.Play(BBSound.Event.Success, m_Controls.position);
        }

        void ApplyFormat()
        {
            m_Depth?.Reset();
            var width = m_Texture != null ? m_Texture.width : 16f;
            var height = m_Texture != null ? m_Texture.height : 9f;
            switch (m_Format)
            {
                case Format.SideBySide:
                    m_Aspect = width / 2f / height;
                    m_LeftMaterial.SetVector("_UVRect", new Vector4(0f, 0f, 0.5f, 1f));
                    m_RightMaterial.SetVector("_UVRect", new Vector4(0.5f, 0f, 0.5f, 1f));
                    break;
                case Format.TopBottom:
                    m_Aspect = width / (height / 2f);
                    m_LeftMaterial.SetVector("_UVRect", new Vector4(0f, 0.5f, 1f, 0.5f));
                    m_RightMaterial.SetVector("_UVRect", new Vector4(0f, 0f, 1f, 0.5f));
                    break;
                default:
                    m_Aspect = width / height;
                    m_LeftMaterial.SetVector("_UVRect", new Vector4(0f, 0f, 1f, 1f));
                    m_RightMaterial.SetVector("_UVRect", new Vector4(0f, 0f, 1f, 1f));
                    break;
            }
            m_GlowMaterial.SetVector("_UVRect", m_LeftMaterial.GetVector("_UVRect"));
            RebuildScreen();
            if (m_ShapeButtons != null)
                for (var i = 0; i < m_ShapeButtons.Length; i++)
                    m_ShapeButtons[i].Selected = i == (int)m_Shape;
            if (m_FormatButtons != null)
                for (var i = 0; i < m_FormatButtons.Length; i++)
                    m_FormatButtons[i].Selected = i == (int)m_Format;
        }

        // Lights down while a film plays (the room's dim, and the screen up); up again in the library.
        void UpdateBrightness()
        {
            if (Mathf.Approximately(m_Brightness, m_BrightnessTarget))
                return;
            m_Brightness = Mathf.MoveTowards(m_Brightness, m_BrightnessTarget, Time.unscaledDeltaTime / 1.2f);
            ApplyBrightness();
        }

        void ApplyBrightness()
        {
            m_LeftMaterial.SetFloat("_Brightness", m_Brightness);
            m_RightMaterial.SetFloat("_Brightness", m_Brightness);
            m_GlowMaterial.SetFloat("_Brightness", m_Brightness);
            // The house lights: full in the library, almost out during the film.
            BBEnvironment.SetDim(Mathf.Lerp(0f, 0.75f, Mathf.InverseLerp(0.12f, 1f, m_Brightness)), instant: true);
        }

        // Sample the smallest mip at 4 Hz, or 2 Hz when warm. LightRoom still interpolates every frame.
        void UpdateAmbient()
        {
            if (m_Texture == null || m_Player == null || !m_Player.isPlaying || m_AmbientPending || Time.unscaledTime < m_NextAmbient
                || !SystemInfo.supportsAsyncGPUReadback)
            {
                LightRoom();
                return;
            }
            m_NextAmbient = Time.unscaledTime + (PowerBudget.Current >= PowerBudget.Moderate ? .5f : .25f);
            m_AmbientPending = true;
            AsyncGPUReadback.Request(m_Texture, m_Texture.mipmapCount - 1, TextureFormat.RGBA32, request =>
            {
                m_AmbientPending = false;
                if (!m_Active || request.hasError)
                    return;
                var data = request.GetData<Color32>();
                if (data.Length > 0)
                    m_Ambient = data[0];
            });
            LightRoom();
        }

        void LightRoom()
        {
            bool playing = m_Player != null && m_Player.isPlaying;
            float energy = 0;
            if (playing)
            {
                m_Sound.GetOutputData(m_Samples, 0);
                foreach (float sample in m_Samples) energy += sample * sample;
            }
            float rms = Mathf.Clamp01(4 * Mathf.Sqrt(energy / m_Samples.Length));
            m_Level = Mathf.Lerp(m_Level, rms, Time.unscaledDeltaTime * (rms > m_Level ? 12 : 3));
            m_Led.SetFloat("_Intensity", playing ? .55f + m_Level : 1.55f);
            m_Strips.SetPropertyBlock(m_Led);
            m_Plinth.SetPropertyBlock(m_Led);
            // Cap screen spill even during a bright scene, while paused and in the library.
            var target = new Color(.12f,.19f,.29f);
            if (playing)
                target += new Color(.12f,.16f,.20f,0f) * Mathf.Clamp01(m_Ambient.grayscale*m_Brightness);
            m_Light = Color.Lerp(m_Light, target, Time.unscaledDeltaTime * 4);
            Shader.SetGlobalColor("_HallLight", m_Light);
        }

        // ---- Controls ----

        public void OnPointerDown(PointerEventData eventData) => ShowControls();

        void ShowControls()
        {
            if (movieTrial || !Viewing) return;
            m_ControlsUntil = Time.unscaledTime + k_ControlsSeconds;
            if (!BBFade.IsShown(m_Controls.gameObject))
                BBFade.Show(m_Controls.gameObject);
        }

        void UpdateControls()
        {
            if (!Viewing || m_Controls == null || !BBFade.IsShown(m_Controls.gameObject))
                return;
            // Pointing at the bar keeps it up.
            var target = m_Core.Gaze.Target;
            if (target != null && target.transform.IsChildOf(m_Controls))
                m_ControlsUntil = Time.unscaledTime + k_ControlsSeconds;
            if (Time.unscaledTime > m_ControlsUntil && (m_External || m_Player.isPlaying))
                BBFade.Hide(m_Controls.gameObject);
            if (m_External) return;
            m_Play.Icon = m_Player.isPlaying ? "pause" : "play";
            if (mirror != null)
            {
                var title = mirror.Status == "Solo" ? "R3 Join  /  " : mirror.Status + "  R3 Leave  /  ";
                if (!m_NowPlaying.text.StartsWith(title)) m_NowPlaying.text = title + movieTitle;
            }
            m_State.text = m_Player.isPlaying ? "PLAYING" : "PAUSED";
            if (Time.unscaledTime < m_NextSeekRefresh) return;
            m_NextSeekRefresh = Time.unscaledTime + .1f;
            var length = (float)m_Player.length;
            var position = (float)m_Player.time;
            if (length > 0f && !m_Seeking)
                m_Seek.Value = position / length;
            if (m_ShownSecond == (int)position && m_ShownDuration == (int)length) return;
            m_ShownSecond = (int)position;
            m_ShownDuration = (int)length;
            m_Time.text = $"{Clock(position)} / {Clock(length)}";
        }

        void TogglePlay()
        {
            if (movieTrial) return;
            if (mirror?.Status == "Following") return;
            if (m_Player == null || !m_Player.isPrepared)
                return;
            if (m_Player.isPlaying)
                m_Player.Pause();
            else
                m_Player.Play();
            ShowControls();
            Debug.Log($"[Cinema] {(m_Player.isPlaying ? "Play" : "Pause")}");
        }

        void Skip(float seconds)
        {
            if (m_Player != null)
                Seek(m_Player.time + seconds);
        }

        void Seek(double time)
        {
            if (movieTrial) return;
            if (mirror?.Status == "Following") return;
            if (m_Player == null || !m_Player.isPrepared || !m_Player.canSetTime
                || double.IsNaN(time) || double.IsInfinity(time) || !(m_Player.length > 0.0)
                || double.IsInfinity(m_Player.length))
                return;
            m_Depth?.Reset();
            m_Player.time = System.Math.Clamp(time, 0.0, System.Math.Max(0.0, m_Player.length - 0.1));
            ShowControls();
        }

        void GoHome()
        {
            StopPlayer();
            m_Core.Demos.ExitToLobby();
        }

        void ReadController()
        {
#if ENABLE_INPUT_SYSTEM
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (CardboardXR.Interaction.GazePointer.SystemInputActive || pad == null || !Application.isFocused ||
                (pad.buttonSouth.wasPressedThisFrame && GazePointer.IsInteractive(m_Core.Gaze.Target)))
            {
                stickConfirm = default;
                return;
            }
            if (m_External || m_Picking || m_Player != null) stickConfirm = default;
            if (m_External || m_Picking)
            {
                if (pad.buttonEast.wasPressedThisFrame) ShowLibrary(null);
                else if (pad.startButton.wasPressedThisFrame) ShowControls();
                return;
            }
            if (m_Player != null)
            {
                if (pad.buttonEast.wasPressedThisFrame) { ShowLibrary(null, resumeLater: true); return; }
                if (mirror != null && pad.rightStickButton.wasPressedThisFrame && m_Player.isPrepared)
                {
                    if (mirror.Status == "Solo") mirror.Join(m_Player, RoomTransport.Room);
                    else mirror.Leave();
                    ShowControls();
                    return;
                }
                if (pad.startButton.wasPressedThisFrame) { ShowControls(); return; }
                if (pad.leftShoulder.wasPressedThisFrame) Skip(-10);
                if (pad.rightShoulder.wasPressedThisFrame) Skip(10);
                // Leave A to the shared pointer on HUD buttons; off the HUD it is a transport shortcut.
                var target = m_Core.Gaze.Target;
                if (pad.buttonSouth.wasPressedThisFrame && (target == null || !target.transform.IsChildOf(m_Controls)))
                    TogglePlay();
                return;
            }
            if (pad.buttonEast.wasPressedThisFrame) { GoHome(); return; }
            var delta = pad.dpad.left.wasPressedThisFrame ? -1 : pad.dpad.right.wasPressedThisFrame ? 1
                : pad.dpad.up.wasPressedThisFrame ? -3 : pad.dpad.down.wasPressedThisFrame ? 3 : 0;
            if (delta != 0 && m_Videos.Count != 0)
            {
                var next = Mathf.Clamp(m_Page * k_PerPage + m_Selected + delta, 0, m_Videos.Count - 1);
                var page = next / k_PerPage;
                m_Selected = next % k_PerPage;
                if (page != m_Page) { m_Page = page; FillPage(); }
                else for (var i = 0; i < m_Cards.Count; i++) m_Cards[i].Selected = i == m_Selected;
            }
            // Confirm only on release if the same tile is still selected and no overlay intervened.
            var index = m_Page * k_PerPage + m_Selected;
            var pointed = m_Core.Gaze.Target;
            var stick = pad.leftStickButton;
            bool confirm = stickConfirm.Update(index, stick.wasPressedThisFrame, stick.wasReleasedThisFrame, stick.isPressed);
            if ((confirm || (pad.buttonSouth.wasPressedThisFrame
                && (pointed == null || !pointed.transform.IsChildOf(m_Library)))) && index < m_Videos.Count)
                Play(m_Videos[index]);
#endif
        }

        void PlaceHall()
        {
            var heading = Quaternion.Euler(0, m_Yaw, 0);
            var eye = new Vector3(0, HallSpec.ViewerEyeY(m_Seat), HallSpec.ViewerEyeZ(m_Seat));
            m_Room.transform.SetPositionAndRotation(m_Center - heading * eye, heading);
            var tread = Vector3.up * HallSpec.RowTreadY(HallSpec.ViewerRows[m_Seat]);
            m_Bezel.localPosition = m_Plinth.transform.localPosition = tread;
        }

        void SetSeat(int seat)
        {
            m_Seat = seat;
            PlayerPrefs.SetInt("Cinema.Seat", seat);
            PlaceHall();
            for (var i = 0; i < m_SeatButtons.Length; i++)
                m_SeatButtons[i].Selected = i == seat;
            RebuildScreen();
            ShowControls();
            Debug.Log($"[Cinema] Seat {HallSpec.PositionName(seat)}");
        }

        void SetShape(int shape)
        {
            m_Shape = (Shape)shape;
            ApplyFormat();
            ShowShape(m_Player != null && m_Player.isPrepared);
            ShowControls();
            Debug.Log($"[Cinema] Shape {m_Shape}");
        }

        // The theatre and its screen, or the video all round (only while one plays).
        void ShowShape(bool playing)
        {
            var around = playing && m_Shape == Shape.Full360;
            m_ScreenRoot.SetActive(!around);
            m_SphereRoot.SetActive(around);
            if (m_Room != null)
                m_Room.SetActive(!around);
            if (around)
            {
                var mesh = m_Full;
                m_SphereLeft.sharedMesh = mesh;
                m_SphereRight.sharedMesh = mesh;
            }
            if (m_SeatButtons != null)
                foreach (var button in m_SeatButtons)
                    button.Interactable = !around;
        }

        // The sphere stays centred on the head: only turning looks around, so it never reads as a ball.
        void LateUpdate()
        {
            if (m_SphereRoot != null && m_SphereRoot.activeSelf)
                m_SphereRoot.transform.SetPositionAndRotation(m_Core.Head.position, Quaternion.Euler(0f, m_Yaw, 0f));
        }

        void SetFormat(int format)
        {
            m_Format = (Format)format;
            ApplyFormat();
            ShowControls();
            Debug.Log($"[Cinema] Format {m_Format}");
        }

        void BuildControls()
        {
            var size = new Vector2(620f, 206f);
            m_Controls = BB.Canvas("Controls", transform, size, .73f, new Color(0.08f, 0.06f, 0.105f, 0.98f), BBTheme.k_ShapePanel);
            m_Controls.gameObject.AddComponent<GazeCanvas>();
            var window = m_Controls.gameObject.AddComponent<BBWindow>();
            window.KeepOpen = ShowControls;
            window.Confirm = () => { if (!m_External && m_Player != null && !m_Player.isPlaying) TogglePlay(); };
            window.Page = step => { if (!m_External) Skip(step * 10f); };
            m_NowPlaying = BB.Text("Now Playing", m_Controls, "", BBTheme.Type.Headline, new Vector2(-100f, 83f), new Vector2(365f, 25f),
                alignment: TextAlignmentOptions.Left);
            m_NowPlaying.textWrappingMode = TextWrappingModes.NoWrap;
            m_Time = BB.Text("Time", m_Controls, "", BBTheme.Type.Caption, new Vector2(220f, 83f), new Vector2(150f, 22f),
                BBTheme.OnSurfaceVariant, TextAlignmentOptions.Right);
            m_State = BB.Text("Playback status", m_Controls, "", BBTheme.Type.Caption,
                new Vector2(-215f, 58f), new Vector2(140f, 19f), BBTheme.OnSurfaceVariant, TextAlignmentOptions.Left);
            m_NowPlaying.overflowMode = TextOverflowModes.Ellipsis;
            m_Seek = BB.Slider("Seek", m_Controls, new Vector2(0f, 32f), size.x - 48f);
            m_Seek.Clicked += value =>
            {
                m_Depth?.Reset();
                m_Seeking = true;
                if (m_Player != null)
                    Seek(value * m_Player.length);
                m_Seeking = false;
                ShowControls();
            };
            BB.Button("Cinema Home", m_Controls, "Home", BBButton.Variant.Tonal, new Vector2(-166f, -12f), GoHome, "home", 110f);
            // Row 1: transport and navigation. Row 2: display and stereo controls.
            var y = -12f;
            BB.IconButton("Library", m_Controls, "cinema", BBButton.Variant.Text, new Vector2(-270f, y), () => ShowLibrary(null, resumeLater: true), 48f);
            m_Back = BB.IconButton("Back 10", m_Controls, "skip-back-10", BBButton.Variant.Text, new Vector2(-60f, y), () => Skip(-10f), 48f);
            m_Play = BB.IconButton("Play", m_Controls, "pause", BBButton.Variant.Filled, new Vector2(0f, y), TogglePlay, 52f);
            m_Ahead = BB.IconButton("Ahead 10", m_Controls, "skip-forward-10", BBButton.Variant.Text, new Vector2(60f, y), () => Skip(10f), 48f);
            m_Immersive = BB.Button("Immersive", m_Controls, "Immersive", BBButton.Variant.Tonal,
                new Vector2(204f,y), ToggleImmersive, width: 164f);
            m_Immersive.gameObject.SetActive(m_Media != null);
            y = -64f;
            m_SeatButtons = BB.Segments("Seat", m_Controls, new[] { "Front", "Middle", "Back" }, new Vector2(-207f, y), 61f, SetSeat);
            m_ShapeButtons = BB.Segments("Shape", m_Controls, new[] { "Screen", "Curve", "360°" }, new Vector2(-4f, y), 61f, SetShape);
            m_FormatButtons = BB.Segments("Format", m_Controls, new[] { "2D", "3D SBS", "3D TB" }, new Vector2(196f, y), 62f, SetFormat);
            m_SeatButtons[m_Seat].Selected = true;
            m_ShapeButtons[0].Selected = true;
            m_FormatButtons[0].Selected = true;
            Place(m_Controls, m_Yaw, 10f, .73f);
            m_Controls.gameObject.SetActive(false);
        }

        // ---- The screen ----

        void BuildScreen()
        {
            m_ScreenRoot = new GameObject("Screen");
            m_ScreenRoot.transform.SetParent(transform, false);
            m_ScreenRoot.transform.SetPositionAndRotation(m_Center, Quaternion.Euler(0f, m_Yaw, 0f));
            m_LeftMaterial = ScreenMaterial(false);
            m_RightMaterial = ScreenMaterial(false);
            m_GlowMaterial = ScreenMaterial(true);
            m_Left = ScreenPart("Left Eye", m_LeftMaterial, StereoRig.LeftEyeOnlyLayer);
            m_Right = ScreenPart("Right Eye", m_RightMaterial, StereoRig.RightEyeOnlyLayer);
            m_Glow = ScreenPart("Glow", m_GlowMaterial, 0);
            // Pointing at the screen and pinching brings the controls back.
            m_ScreenCollider = m_Left.gameObject.AddComponent<MeshCollider>();
            m_Left.gameObject.AddComponent<CinemaScreenTarget>().Initialize(this);
            RebuildScreen();

            // Only full equirectangular video leaves the auditorium.
            m_Full = CinemaSphere.Build(k_SphereRadius);
            m_SphereRoot = new GameObject("Around");
            m_SphereRoot.transform.SetParent(transform, false);
            m_SphereLeft = SpherePart("Left Eye", m_LeftMaterial, StereoRig.LeftEyeOnlyLayer);
            m_SphereRight = SpherePart("Right Eye", m_RightMaterial, StereoRig.RightEyeOnlyLayer);
            var click = new GameObject("Click Surface");
            click.transform.SetParent(m_SphereRoot.transform, false);
            click.AddComponent<MeshCollider>().sharedMesh = m_Full;
            click.AddComponent<CinemaScreenTarget>().Initialize(this);
            m_SphereRoot.SetActive(false);
        }

        Material ScreenMaterial(bool glow)
        {
            var material = new Material(m_ScreenShader) { name = glow ? "Screen Glow" : "Screen" };
            if (glow)
            {
                material.SetFloat("_Glow", 1f);
                material.SetFloat("_SrcBlend", (float)BlendMode.One);
                material.SetFloat("_DstBlend", (float)BlendMode.One);
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            return material;
        }

        MeshFilter SpherePart(string name, Material material, int layer)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(m_SphereRoot.transform, false);
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return filter;
        }

        MeshFilter ScreenPart(string name, Material material, int layer)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(m_ScreenRoot.transform, false);
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return filter;
        }

        void RebuildScreen()
        {
            float maxWidth = HallSpec.ScreenWidth;
            float width = Mathf.Min(maxWidth, HallSpec.ScreenHeight * m_Aspect);
            float height = width / m_Aspect;
            if (m_Shape == Shape.Screen && Mathf.Abs(m_Aspect - HallSpec.ScreenAspect) < .0001f) width = maxWidth;
            float middle = HallSpec.ScreenCentreY - HallSpec.EyeHeight;
            Replace(m_Left, Picture(width, height, middle, 0));
            Replace(m_Right, Picture(width, height, middle, 0));
            Replace(m_Glow, Picture(width, height, middle, .12f));
            m_GlowMaterial.SetFloat("_Inset", .12f);
            m_ScreenCollider.sharedMesh = m_Left.sharedMesh;
        }

        static void Replace(MeshFilter filter, Mesh mesh)
        {
            if (filter.sharedMesh != null)
                Destroy(filter.sharedMesh);
            filter.sharedMesh = mesh;
        }

        Mesh Picture(float width, float height, float y, float pad)
        {
            float x = width * (.5f + pad), h = height * (.5f + pad);
            float z = HallSpec.ViewerDistanceFromScreen(m_Seat) + (pad > 0 ? .005f : 0);
            if (m_Shape == Shape.Curve)
                return CinemaSphere.Curve(width, height, y, z, pad);
            return new Mesh {
                name = "Auditorium screen",
                vertices = new Vector3[] { new(-x,y-h,z), new(-x,y+h,z), new(x,y+h,z), new(x,y-h,z) },
                uv = new Vector2[] { new(-pad,-pad), new(-pad,1+pad), new(1+pad,1+pad), new(1+pad,-pad) },
                triangles = new[] { 0,1,2,0,2,3 }
            };
        }

        // ---- Library panel ----

        void BuildLibrary()
        {
            var size = new Vector2(620f, 470f);
            m_Library = BB.Canvas("Library", transform, size, k_LibraryDistance, BBTheme.SurfaceContainer, BBTheme.k_ShapePanel);
            m_Library.gameObject.AddComponent<GazeCanvas>();
            m_Library.gameObject.AddComponent<BBWindow>().Page = step =>
            {
                var arrow = step > 0 ? m_Next : m_Previous;
                if (arrow.gameObject.activeInHierarchy && arrow.Interactable) { m_Page += step; FillPage(); }
            };
            m_LibraryTitle = BB.Text("Title", m_Library, "Your videos", BBTheme.Type.Title1, new Vector2(-70f, size.y / 2f - 40f),
                new Vector2(size.x - 200f, 40f), alignment: TextAlignmentOptions.Left);
            m_Previous = BB.IconButton("Previous", m_Library, "chevron-left", BBButton.Variant.Tonal,
                new Vector2(size.x / 2f - 92f, size.y / 2f - 40f), () => { m_Page--; FillPage(); }, 48f);
            m_Next = BB.IconButton("Next", m_Library, "chevron-right", BBButton.Variant.Tonal,
                new Vector2(size.x / 2f - 36f, size.y / 2f - 40f), () => { m_Page++; FillPage(); }, 48f);
            m_LibraryStatus = BB.Text("Local films", m_Library, "LOCAL FILMS", BBTheme.Type.Caption,
                new Vector2(-165f, 160f), new Vector2(252f, 20f), BBTheme.OnSurfaceVariant, TextAlignmentOptions.Left);
            BB.Button("Library Home", m_Library, "Home", BBButton.Variant.Tonal, new Vector2(-228f, -194f), GoHome, null, 110f);
            if (m_Media != null)
            {
                m_LibraryTitle.rectTransform.sizeDelta = new Vector2(184f,40f);
                m_LibraryTitle.rectTransform.anchoredPosition = new Vector2(-196f,195f);
                m_LibraryTitle.overflowMode = TextOverflowModes.Ellipsis;
                m_LibraryTitle.textWrappingMode = TextWrappingModes.NoWrap;
                BB.Button("Photo",m_Library,"Photo",BBButton.Variant.Tonal,new Vector2(-31f,195f),()=>PickVisual(false),width:118f);
                if (Personal)
                {
                    m_Previous.gameObject.SetActive(false);
                    m_Next.gameObject.SetActive(false);
                    BB.Button("App",m_Library,"My Phone",BBButton.Variant.Filled,new Vector2(0,70),()=>PickVisual(true),width:270f);
                    BB.Text("Privacy",m_Library,"Choose one app before mounting your phone.\nProtected video may appear black.",BBTheme.Type.Callout,new Vector2(0,0),new Vector2(540,72));
                    BB.Text("Together",m_Library,"Mirror Together  ·  Screen broadcast unavailable",BBTheme.Type.Caption,new Vector2(0,-85),new Vector2(570,50));
                }
            }
            m_Grid = BB.Group("Grid", m_Library, new Vector2(0f, -6f), new Vector2(size.x - 32f, 300f));
            m_LibraryNote = BB.Text("Note", m_Library, "", BBTheme.Type.Callout, new Vector2(-12f, -size.y / 2f + 40f),
                new Vector2(274f, 48f), BBTheme.OnSurfaceVariant, TextAlignmentOptions.Left);
            m_Allow = BB.Button("Allow", m_Library, "Allow", BBButton.Variant.Filled, new Vector2(size.x / 2f - 90f, -size.y / 2f + 40f),
                AskAccess, "check", 140f);
            m_Allow.gameObject.SetActive(false);
            m_Library.gameObject.SetActive(false);
        }

        void Place(Transform target, float yaw, float pitch, float distance)
        {
            var direction = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
            target.SetPositionAndRotation(m_Center + direction * distance, Quaternion.LookRotation(direction, Vector3.up));
        }

        static string Clock(float seconds)
        {
            var s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
        }
    }

    // The screen's own collider forwards a press to Cinema, so pinching on the picture brings the controls.
    public class CinemaScreenTarget : MonoBehaviour, IPointerDownHandler
    {
        CinemaDemo m_Cinema;

        public void Initialize(CinemaDemo cinema) => m_Cinema = cinema;

        public void OnPointerDown(PointerEventData eventData) => m_Cinema.OnPointerDown(eventData);
    }
}
