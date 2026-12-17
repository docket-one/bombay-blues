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
    // Cinema (Bible V3): your own videos on a curved, IMAX-size screen in a private theatre.
    //   Library: your phone's videos, newest first, as thumbnail tiles (MediaLibrary: Gallery, Movies,
    //     Downloads), plus the bundled film. Access is asked the first time, with a reason card first.
    //   Playing: the lights go down; the screen's colour spills past its frame and lights the room (the
    //     screen's average colour drives the room's lamp). The controls (play/pause, 10 s back and ahead,
    //     the seek bar, time, size, 3D, library) sit under the screen and fade after 3 s; point at the
    //     screen or the bar, or pinch, to bring them back.
    //   Sizes: Large (70 degrees) and IMAX (100 degrees, taller); 3D: off, side-by-side, top-bottom, with
    //     each eye shown its own half through the rig's eye-only layers.
    //   Shapes: the screen, or 180 / 360 around you (the theatre hides; a sphere centred on the head).
    //     Guessed from the file name (180, vr180, 360, sbs, tb), changeable from the controls.
    // Logs [Cinema].
    public class CinemaDemo : Demo, IPointerDownHandler
    {
        const float k_ScreenDistance = 7f;
        const float k_ControlsSeconds = 3f;
        const float k_LibraryDistance = 1.9f;
        const int k_PerPage = 6;
        static readonly (string name, float degrees)[] k_Sizes = { ("Large", 70f), ("IMAX", 100f) };

        [SerializeField] Shader m_ScreenShader;
        [SerializeField] BBLamps m_Lamps;
        [Tooltip("The theatre, hidden while a 180 or 360 video surrounds the viewer.")]
        [SerializeField] GameObject m_Room;
        [Tooltip("Films bundled in StreamingAssets/Cinema, with their credit line.")]
        [SerializeField] string[] m_Bundled = { "Sintel trailer.mp4|Sintel (trailer) · Blender Foundation, CC BY 3.0" };

        enum Format { Flat, SideBySide, TopBottom }
        enum Shape { Screen, Half180, Full360 }
        const float k_SphereRadius = 12f;

        CoreServices m_Core;
        VideoPlayer m_Player;
        RenderTexture m_Texture;
        Vector3 m_Center;
        float m_Yaw;
        int m_Size;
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
        Mesh m_Half;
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
        BBButton[] m_SizeButtons;
        BBButton[] m_FormatButtons;
        BBButton[] m_ShapeButtons;
        float m_ControlsUntil;
        bool m_Seeking;
        IVisualMedia m_Media;
        ImmersiveDepth m_Depth;
        BBButton m_Immersive, m_Back, m_Ahead;
        Texture2D m_Upload;
        bool m_Picking, m_External, m_Live, m_WantsDepth, m_ActiveDepth;
        float m_WaitSince;
        bool Eligible => m_Format == Format.Flat && m_Shape == Shape.Screen;
        bool Viewing => m_External || (m_Player != null && m_Player.isPrepared);

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Center = core.Head.position;
            m_Yaw = core.Head.eulerAngles.y;
            m_Player = gameObject.AddComponent<VideoPlayer>();
            m_Player.playOnAwake = false;
            m_Player.renderMode = VideoRenderMode.RenderTexture;
            m_Player.audioOutputMode = VideoAudioOutputMode.Direct;
            m_Player.isLooping = false;
            m_Player.prepareCompleted += OnPrepared;
            m_Player.errorReceived += (_, message) =>
            {
                Debug.LogWarning($"[Cinema] Couldn't play: {message}");
                ShowLibrary("That video couldn't play. Try another.");
            };
            m_Player.loopPointReached += _ => ShowLibrary(null);

            BuildScreen();
            try { m_Media = VisualMedia.Create?.Invoke(); }
            catch (System.Exception) { Debug.LogWarning("[Cinema] Phone sources unavailable"); }
            BuildLibrary();
            BuildControls();
            m_Brightness = m_BrightnessTarget = 0.12f;
            ApplyBrightness();
            OpenLibrary();
        }

        public override void OnDemoExit(CoreServices core)
        {
            StopAllCoroutines();
            ReleaseMedia();
            if (m_Player != null)
                m_Player.Stop();
            if (m_Texture != null)
                m_Texture.Release();
            foreach (var thumb in m_Thumbs.Values)
                Destroy(thumb);
            Destroy(m_Half);
            Destroy(m_Full);
            BBEnvironment.SetDim(0f, instant: true);
        }

        void OnDestroy() => ReleaseMedia();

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

        void OnApplicationPause(bool paused)
        {
            if (paused && m_External && m_Live) ShowLibrary("Sharing stopped");
        }

        void PickVisual(bool live)
        {
            if (m_Picking || m_Media == null) return;
            m_Live = live;
            m_Picking = true;
            m_WaitSince = Time.unscaledTime;
            m_LibraryNote.text = live ? "Choose one app on the phone, then return here." : "Choose a photo on the phone.";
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
                if (Time.unscaledTime - m_WaitSince > (m_Picking ? 120f : 12f))
                    ShowLibrary("No new frames. Try another source.");
                return;
            }
            m_WaitSince = Time.unscaledTime;
            bool first = !m_External;
            bool resize = m_Texture == null || m_Texture.width != m_Upload.width || m_Texture.height != m_Upload.height;
            if (resize)
            {
                m_Player.targetTexture = null;
                if (m_Texture != null) { m_Texture.Release(); Destroy(m_Texture); }
                m_Texture = new RenderTexture(m_Upload.width,m_Upload.height,0,RenderTextureFormat.ARGB32)
                    { useMipMap=true, autoGenerateMips=true, name="Phone visual" };
                m_Texture.Create();
            }
            Graphics.Blit(m_Upload,m_Texture,new Vector2(1,-1),new Vector2(0,1));
            if (!first && !resize) return;
            m_External = true;
            m_Picking = false;
            m_Shape = Shape.Screen;
            m_Format = Format.Flat;
            m_LeftMaterial.mainTexture = m_RightMaterial.mainTexture = m_GlowMaterial.mainTexture = m_Texture;
            m_GlowMaterial.SetFloat("_GlowMip",Mathf.Max(3f,Mathf.Log(Mathf.Max(m_Texture.width,m_Texture.height),2f)-4));
            m_NowPlaying.text = m_Live ? "Shared app" : "Photo";
            m_Time.text = m_Live ? "Live" : "";
            BBFade.Hide(m_Library.gameObject);
            SetTransport(false);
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

        void OpenLibrary()
        {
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
                : "To show your own videos here, Bombay Blues needs to see them. Lift the phone out, tap Allow, and put it back.");
            m_Allow.gameObject.SetActive(true);
        }

        void AskAccess()
        {
            MediaLibrary.Instance.RequestAccess(granted =>
            {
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
                var parts = bundled.Split('|');
                m_Videos.Add(new PhoneVideo
                {
                    Id = -1 - m_Videos.Count,
                    Title = parts.Length > 1 ? parts[1] : Path.GetFileNameWithoutExtension(parts[0]),
                    Path = Path.Combine(Application.streamingAssetsPath, "Cinema", parts[0]),
                });
            }
            var library = MediaLibrary.Instance;
            if (library.Access == MediaAccess.Granted)
            {
                var phone = library.Videos(120);
                m_Videos.AddRange(phone);
                library.PrepareThumbnails(phone);
            }
            Debug.Log($"[Cinema] {m_Videos.Count} videos");
        }

        void ShowLibrary(string note)
        {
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
            if (m_Player.isPlaying || m_Player.isPrepared)
                m_Player.Stop();
            ShowShape(false);
            m_BrightnessTarget = 0.12f;
            BBFade.Hide(m_Controls.gameObject);
            m_LibraryNote.text = note ?? "";
            m_Allow.gameObject.SetActive(!string.IsNullOrEmpty(note) && MediaLibrary.Instance.Access != MediaAccess.Granted);
            Place(m_Library, m_Yaw, -2f, k_LibraryDistance);
            BBFade.Show(m_Library.gameObject);
            FillPage();
        }

        void FillPage()
        {
            foreach (var (_, image) in m_Tiles)
                Destroy(image.transform.parent.gameObject);
            m_Tiles.Clear();
            var pages = Mathf.Max(1, Mathf.CeilToInt(m_Videos.Count / (float)k_PerPage));
            m_Page = Mathf.Clamp(m_Page, 0, pages - 1);
            m_LibraryTitle.text = m_Videos.Count > 1 ? $"Your videos · {m_Videos.Count}" : "Your videos";
            m_Previous.Interactable = m_Page > 0;
            m_Next.Interactable = m_Page < pages - 1;
            var tile = new Vector2(176f, 136f);
            for (var i = 0; i < k_PerPage; i++)
            {
                var index = m_Page * k_PerPage + i;
                if (index >= m_Videos.Count)
                    break;
                var video = m_Videos[index];
                var position = new Vector2((i % 3 - 1) * (tile.x + 14f), i < 3 ? 74f : -74f);
                var card = BB.Card(video.Title, m_Grid, position, tile, BBButton.Variant.Tonal, () => Play(video));
                var rect = (RectTransform)card.transform;
                var mask = BB.Surface("Thumb Mask", rect, new Vector2(0f, 18f), new Vector2(tile.x - 12f, 92f), Color.white, BBTheme.k_ShapeSmall);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                mask.transform.SetSiblingIndex(1);
                var image = new GameObject("Thumb", typeof(RectTransform)).AddComponent<RawImage>();
                image.transform.SetParent(mask.transform, false);
                image.rectTransform.sizeDelta = new Vector2(tile.x - 12f, 92f);
                image.raycastTarget = false;
                image.color = BBTheme.SurfaceContainerHighest;
                var title = BB.Text("Title", rect, video.Title, BBTheme.Type.Caption, new Vector2(0f, -42f), new Vector2(tile.x - 16f, 20f),
                    alignment: TextAlignmentOptions.Left);
                title.textWrappingMode = TextWrappingModes.NoWrap;
                if (video.Seconds > 0f)
                    BB.Text("Length", rect, Clock(video.Seconds), BBTheme.Type.Caption, new Vector2(48f, 30f), new Vector2(64f, 20f),
                        BBTheme.OnSurface, TextAlignmentOptions.Right);
                m_Tiles.Add((video, image));
            }
        }

        void Update()
        {
            try { PollVisual(); }
            catch (System.Exception) { ShowLibrary("Cannot display this source."); }
            TickImmersive();
            UpdateThumbnails();
            UpdateBrightness();
            UpdateControls();
            UpdateAmbient();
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
                    texture.LoadImage(File.ReadAllBytes(path), true);
                    m_Thumbs[video.Id] = texture;
                }
                image.texture = texture;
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

        void Play(PhoneVideo video)
        {
            if (m_Picking) return;
            SetTransport(true);
            Debug.Log("[Cinema] Preparing video");
            BBFade.Hide(m_Library.gameObject);
            m_NowPlaying.text = video.Title;
            (m_Shape, m_Format) = GuessFormat(video);
            m_Player.url = video.Path;
            m_Player.Prepare();
        }

        // The usual naming of 360, VR180 and 3D files; anything else plays flat on the screen, and the
        // controls can change it. A 180 video is side by side unless it says otherwise (VR180 cameras).
        static (Shape, Format) GuessFormat(PhoneVideo video)
        {
            var name = (video.Title + " " + Path.GetFileNameWithoutExtension(video.Path ?? "")).ToLowerInvariant();
            var tokens = new HashSet<string>(System.Text.RegularExpressions.Regex.Split(name, "[^a-z0-9]+"));
            var shape = tokens.Contains("180") || tokens.Contains("vr180") ? Shape.Half180
                : tokens.Contains("360") || tokens.Contains("vr360") ? Shape.Full360 : Shape.Screen;
            Format? format = null;
            if (tokens.Contains("tb") || tokens.Contains("ou") || tokens.Contains("3dv") || name.Contains("top bottom") || name.Contains("over under"))
                format = Format.TopBottom;
            else if (tokens.Contains("sbs") || tokens.Contains("lr") || tokens.Contains("3dh") || tokens.Contains("3d") || name.Contains("side by side"))
                format = Format.SideBySide;
            else if (tokens.Contains("2d") || tokens.Contains("mono"))
                format = Format.Flat;
            return (shape, format ?? (shape == Shape.Half180 ? Format.SideBySide : Format.Flat));
        }

        void OnPrepared(VideoPlayer player)
        {
            var width = (int)player.width;
            var height = (int)player.height;
            if (m_Texture == null || m_Texture.width != width || m_Texture.height != height)
            {
                if (m_Texture != null) { m_Texture.Release(); Destroy(m_Texture); }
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
            player.Play();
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

        // The screen lights the room: its average colour (the video's smallest mip, read back four times a
        // second) becomes the colour of a lamp at the screen.
        void UpdateAmbient()
        {
            if (m_Texture == null || !m_Player.isPlaying || m_AmbientPending || Time.unscaledTime < m_NextAmbient
                || !SystemInfo.supportsAsyncGPUReadback)
            {
                LightRoom();
                return;
            }
            m_NextAmbient = Time.unscaledTime + 0.25f;
            m_AmbientPending = true;
            AsyncGPUReadback.Request(m_Texture, m_Texture.mipmapCount - 1, TextureFormat.RGBA32, request =>
            {
                m_AmbientPending = false;
                if (request.hasError)
                    return;
                var data = request.GetData<Color32>();
                if (data.Length > 0)
                    m_Ambient = data[0];
            });
            LightRoom();
        }

        void LightRoom()
        {
            if (m_Lamps == null)
                return;
            var playing = m_Player != null && m_Player.isPlaying;
            var target = playing ? m_Ambient * 2.4f * m_Brightness : new Color(0.9f, 0.6f, 0.35f) * 0.5f;
            m_Lamps.SetColor(0, Color.Lerp(m_Lamps.ColorOf(0), target, Time.unscaledDeltaTime * 4f));
        }

        // ---- Controls ----

        public void OnPointerDown(PointerEventData eventData) => ShowControls();

        void ShowControls()
        {
            if (!Viewing) return;
            m_ControlsUntil = Time.unscaledTime + k_ControlsSeconds;
            if (!BBFade.IsShown(m_Controls.gameObject))
                BBFade.Show(m_Controls.gameObject);
        }

        void UpdateControls()
        {
            if (!Viewing || m_Controls == null)
                return;
            // Pointing at the bar keeps it up.
            var target = m_Core.Gaze.Target;
            if (target != null && target.transform.IsChildOf(m_Controls))
                m_ControlsUntil = Time.unscaledTime + k_ControlsSeconds;
            if (BBFade.IsShown(m_Controls.gameObject) && Time.unscaledTime > m_ControlsUntil && (m_External || m_Player.isPlaying))
                BBFade.Hide(m_Controls.gameObject);
            if (m_External) return;
            m_Play.Icon = m_Player.isPlaying ? "pause" : "play";
            var length = (float)m_Player.length;
            if (length > 0f && !m_Seeking)
                m_Seek.Value = (float)(m_Player.time / length);
            m_Time.text = $"{Clock((float)m_Player.time)} / {Clock(length)}";
        }

        void TogglePlay()
        {
            if (m_Player.isPlaying)
                m_Player.Pause();
            else
                m_Player.Play();
            ShowControls();
            Debug.Log($"[Cinema] {(m_Player.isPlaying ? "Play" : "Pause")}");
        }

        void Skip(float seconds)
        {
            m_Depth?.Reset();
            m_Player.time = System.Math.Clamp(m_Player.time + seconds, 0, m_Player.length);
            ShowControls();
        }

        void SetSize(int size)
        {
            m_Size = size;
            for (var i = 0; i < m_SizeButtons.Length; i++)
                m_SizeButtons[i].Selected = i == size;
            RebuildScreen();
            ShowControls();
            Debug.Log($"[Cinema] Size {k_Sizes[size].name}");
        }

        void SetShape(int shape)
        {
            m_Shape = (Shape)shape;
            ApplyFormat();
            ShowShape(m_Player.isPrepared);
            ShowControls();
            Debug.Log($"[Cinema] Shape {m_Shape}");
        }

        // The theatre and its screen, or the video all round (only while one plays).
        void ShowShape(bool playing)
        {
            var around = playing && m_Shape != Shape.Screen;
            m_ScreenRoot.SetActive(!around);
            m_SphereRoot.SetActive(around);
            if (m_Room != null)
                m_Room.SetActive(!around);
            if (around)
            {
                var mesh = m_Shape == Shape.Half180 ? m_Half : m_Full;
                m_SphereLeft.sharedMesh = mesh;
                m_SphereRight.sharedMesh = mesh;
            }
            if (m_SizeButtons != null)
                foreach (var button in m_SizeButtons)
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
            var size = new Vector2(620f, 184f);
            m_Controls = BB.Canvas("Controls", transform, size, 1.6f, BBTheme.SurfaceContainer, BBTheme.k_ShapePanel);
            m_Controls.gameObject.AddComponent<GazeCanvas>();
            m_NowPlaying = BB.Text("Now Playing", m_Controls, "", BBTheme.Type.Headline, new Vector2(-90f, 66f), new Vector2(400f, 26f),
                alignment: TextAlignmentOptions.Left);
            m_NowPlaying.textWrappingMode = TextWrappingModes.NoWrap;
            m_Time = BB.Text("Time", m_Controls, "", BBTheme.Type.Caption, new Vector2(220f, 66f), new Vector2(150f, 22f),
                BBTheme.OnSurfaceVariant, TextAlignmentOptions.Right);
            m_Seek = BB.Slider("Seek", m_Controls, new Vector2(0f, 32f), size.x - 48f);
            m_Seek.Clicked += value =>
            {
                m_Depth?.Reset();
                m_Seeking = true;
                m_Player.time = value * m_Player.length;
                m_Seeking = false;
                ShowControls();
            };
            // Row 1: transport, centred, with the library at the left. Row 2: size, shape, 3D.
            var y = -12f;
            BB.IconButton("Library", m_Controls, "cinema", BBButton.Variant.Text, new Vector2(-270f, y), () => ShowLibrary(null), 48f);
            m_Back = BB.IconButton("Back 10", m_Controls, "skip-back-10", BBButton.Variant.Text, new Vector2(-60f, y), () => Skip(-10f), 48f);
            m_Play = BB.IconButton("Play", m_Controls, "pause", BBButton.Variant.Filled, new Vector2(0f, y), TogglePlay, 52f);
            m_Ahead = BB.IconButton("Ahead 10", m_Controls, "skip-forward-10", BBButton.Variant.Text, new Vector2(60f, y), () => Skip(10f), 48f);
            m_Immersive = BB.Button("Immersive", m_Controls, "Immersive", BBButton.Variant.Tonal,
                new Vector2(204f,y), ToggleImmersive, width: 164f);
            m_Immersive.gameObject.SetActive(m_Media != null);
            y = -64f;
            m_SizeButtons = BB.Segments("Size", m_Controls, new[] { k_Sizes[0].name, k_Sizes[1].name }, new Vector2(-218f, y), 64f, SetSize);
            m_ShapeButtons = BB.Segments("Shape", m_Controls, new[] { "Screen", "180°", "360°" }, new Vector2(-12f, y), 62f, SetShape);
            m_FormatButtons = BB.Segments("Format", m_Controls, new[] { "2D", "3D SBS", "3D TB" }, new Vector2(196f, y), 62f, SetFormat);
            m_SizeButtons[0].Selected = true;
            m_ShapeButtons[0].Selected = true;
            m_FormatButtons[0].Selected = true;
            Place(m_Controls, m_Yaw, -24f, 1.6f);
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

            // 180 / 360: the same two eye materials on a sphere (or half) round the head; a pinch anywhere
            // on the whole sphere brings the controls.
            m_Half = CinemaSphere.Build(true, k_SphereRadius);
            m_Full = CinemaSphere.Build(false, k_SphereRadius);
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
            var degrees = k_Sizes[m_Size].degrees * Mathf.Min(1f, m_Aspect / 1.45f);
            var arc = degrees * Mathf.Deg2Rad * k_ScreenDistance;
            var height = arc / m_Aspect;
            // Centred a touch above eye level, as a theatre's screen is from the good seats.
            var middle = k_ScreenDistance * Mathf.Tan(4f * Mathf.Deg2Rad);
            Replace(m_Left, Curved(k_ScreenDistance, degrees, middle - height / 2f, middle + height / 2f, 0f));
            Replace(m_Right, Curved(k_ScreenDistance, degrees, middle - height / 2f, middle + height / 2f, 0f));
            // The glow band: 12% larger each way, a hair behind.
            const float inset = 0.12f;
            Replace(m_Glow, Curved(k_ScreenDistance + 0.05f, degrees * (1f + 2f * inset), middle - height * (0.5f + inset),
                middle + height * (0.5f + inset), inset));
            m_GlowMaterial.SetFloat("_Inset", inset);
            m_ScreenCollider.sharedMesh = m_Left.sharedMesh;
        }

        static void Replace(MeshFilter filter, Mesh mesh)
        {
            if (filter.sharedMesh != null)
                Destroy(filter.sharedMesh);
            filter.sharedMesh = mesh;
        }

        // A section of a cylinder round the viewer, facing in; uv 0..1 across the picture, extended by
        // uvPad either side for the glow band.
        static Mesh Curved(float radius, float degrees, float y0, float y1, float uvPad)
        {
            const int segments = 48;
            var vertices = new Vector3[(segments + 1) * 2];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[segments * 6];
            for (var i = 0; i <= segments; i++)
            {
                var t = i / (float)segments;
                var yaw = (t - 0.5f) * degrees * Mathf.Deg2Rad;
                var x = Mathf.Sin(yaw) * radius;
                var z = Mathf.Cos(yaw) * radius;
                vertices[i * 2] = new Vector3(x, y0, z);
                vertices[i * 2 + 1] = new Vector3(x, y1, z);
                var u = Mathf.Lerp(-uvPad, 1f + uvPad, t);
                uvs[i * 2] = new Vector2(u, -uvPad);
                uvs[i * 2 + 1] = new Vector2(u, 1f + uvPad);
                if (i == segments)
                    continue;
                var a = i * 2;
                var k = i * 6;
                triangles[k] = a;
                triangles[k + 1] = a + 1;
                triangles[k + 2] = a + 2;
                triangles[k + 3] = a + 1;
                triangles[k + 4] = a + 3;
                triangles[k + 5] = a + 2;
            }
            var mesh = new Mesh { name = "Curved Screen", vertices = vertices, uv = uvs, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---- Library panel ----

        void BuildLibrary()
        {
            var size = new Vector2(620f, 470f);
            m_Library = BB.Canvas("Library", transform, size, k_LibraryDistance, BBTheme.SurfaceContainer, BBTheme.k_ShapePanel);
            m_Library.gameObject.AddComponent<GazeCanvas>();
            m_LibraryTitle = BB.Text("Title", m_Library, "Your videos", BBTheme.Type.Title1, new Vector2(-70f, size.y / 2f - 40f),
                new Vector2(size.x - 200f, 40f), alignment: TextAlignmentOptions.Left);
            m_Previous = BB.IconButton("Previous", m_Library, "chevron-left", BBButton.Variant.Tonal,
                new Vector2(size.x / 2f - 92f, size.y / 2f - 40f), () => { m_Page--; FillPage(); }, 48f);
            m_Next = BB.IconButton("Next", m_Library, "chevron-right", BBButton.Variant.Tonal,
                new Vector2(size.x / 2f - 36f, size.y / 2f - 40f), () => { m_Page++; FillPage(); }, 48f);
            if (m_Media != null)
            {
                m_LibraryTitle.rectTransform.sizeDelta = new Vector2(184f,40f);
                m_LibraryTitle.rectTransform.anchoredPosition = new Vector2(-196f,195f);
                m_LibraryTitle.overflowMode = TextOverflowModes.Ellipsis;
                m_LibraryTitle.textWrappingMode = TextWrappingModes.NoWrap;
                BB.Button("Photo",m_Library,"Photo",BBButton.Variant.Tonal,new Vector2(-31f,195f),()=>PickVisual(false),width:118f);
                BB.Button("App",m_Library,"Share app",BBButton.Variant.Tonal,new Vector2(109f,195f),()=>PickVisual(true),width:146f);
            }
            m_Grid = BB.Group("Grid", m_Library, new Vector2(0f, -6f), new Vector2(size.x - 32f, 300f));
            m_LibraryNote = BB.Text("Note", m_Library, "", BBTheme.Type.Callout, new Vector2(-60f, -size.y / 2f + 40f),
                new Vector2(size.x - 200f, 48f), BBTheme.OnSurfaceVariant, TextAlignmentOptions.Left);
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
