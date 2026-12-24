using System.Collections.Generic;
using System.IO;
using BombayBlues.Input;
using BombayBlues.Platform;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Video;

namespace BombayBlues.Experiences
{
    // The Dome: a seat in a great hall whose inside is one screen. It plays a show drawn live to its music, or
    // any video on the phone, spread over the whole dome as it plays (DomeVideo). The head is never moved:
    // changing seat fades to dark and puts the hall round you again.
    public sealed class DomeShow : Demo
    {
        enum Mode { Lobby, Library, Show, Film }

        const string k_Film = "BB_DOME_FILM", k_SeatKey = "bb.dome.seat", k_CalmKey = "bb.dome.calm", k_VolumeKey = "bb.dome.volume";
        const int k_Rows = 5, k_Scenes = 4;
        const float k_Fade = 4f, k_Silent = 240f, k_Finale = 14f;
        static readonly int s_Scene = Shader.PropertyToID("_DomeScene"), s_Beat = Shader.PropertyToID("_DomeBeat"), s_Window = Shader.PropertyToID("_DomeWindow"),
            s_Light = Shader.PropertyToID("_DomeLight"), s_Touch = Shader.PropertyToID("_DomeTouch"), s_Touched = Shader.PropertyToID("_DomeTouched"),
            s_Burst = Shader.PropertyToID("_DomeBurst"), s_Map = Shader.PropertyToID("_DomeMap"), s_Pinch = Shader.PropertyToID("_DomePinch"), s_Level = Shader.PropertyToID("_DomeLevel"), s_Shine = Shader.PropertyToID("_DomeShine"),
            s_FilmPart = Shader.PropertyToID("_FilmPart"), s_FilmFit = Shader.PropertyToID("_FilmFit"), s_FilmTop = Shader.PropertyToID("_FilmTop");
        static readonly string[] s_SceneNames = { "Dawn", "Rangoli", "Lanterns", "Stars" };

        [SerializeField] Transform m_Hall;
        [SerializeField] DomeSound m_Sound;
        [SerializeField] Material m_Screen;
        [SerializeField] AudioClip m_Music;
        [SerializeField] string m_Credit;

        CoreServices m_Core;
        Mode m_Mode;
        int m_Seat = 1, m_Volume = 7, m_Page;
        bool m_Calm, m_Paused;
        float m_Clock, m_Level, m_Open, m_SincePinch = 99f, m_ControlsFor, m_Dark = 1f;
        System.Action m_InDark;
        Color m_Light;
        Vector3 m_Pointed = Vector3.forward;
        float m_PointedFor;
        Vector4 m_Sent;
        // The screen unrolled small, which lights the hall and shows in the stage floor.
        RenderTexture m_Map;
        float m_BurstAge = 99f, m_BurstPower, m_Lasers, m_Air = 0.8f;
        bool m_BurstFromPinch;

        RectTransform m_Menu, m_Library, m_Controls;
        TMP_Text m_Title, m_Detail, m_VolumeText, m_CreditText, m_LibraryNote, m_Now;
        BBButton m_SeatButton, m_CalmButton, m_Allow, m_Earlier, m_Later, m_PauseButton, m_ControlSeat, m_LayoutButton;
        readonly BBButton[] m_Rows = new BBButton[k_Rows];
        readonly List<PhoneVideo> m_Videos = new();

        IVisualMedia m_Phone;
        bool m_Sharing;
        BBButton m_Share;
        VideoPlayer m_Player;
        PhoneVideo m_Video;
        RenderTexture m_Picture, m_Small;
        DomeVideo.Layout m_Layout;
        Rect m_Part = new(0f, 0f, 1f, 1f), m_Crop = new(0f, 0f, 1f, 1f);
        DomeVideo.Bars m_Bars;
        bool m_Reading;
        float m_NextLook;
        Color m_FilmLight;

        float Length => m_Music != null ? m_Music.length : k_Silent;

        // ---- Arriving and leaving ----

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Seat = Mathf.Clamp(PlayerPrefs.GetInt(k_SeatKey, 1), 0, DomeHall.SeatNames.Length - 1);
            m_Calm = PlayerPrefs.GetInt(k_CalmKey, 0) == 1;
            m_Volume = Mathf.Clamp(PlayerPrefs.GetInt(k_VolumeKey, 7), 0, 10);
            transform.SetPositionAndRotation(core.Head.position, Quaternion.Euler(0f, core.Head.eulerAngles.y, 0f));
            Sit();
            try { m_Phone = VisualMedia.Create?.Invoke(); }
            catch (System.Exception) { Debug.LogWarning("[Dome] Phone sources unavailable"); }
            BuildTarget();
            BuildMenu();
            BuildLibrary();
            BuildControls();
            Show(Mode.Lobby);
        }

        public override void OnDemoExit(CoreServices core)
        {
            StopFilm();
            m_Sound.Source.Stop();
            Shader.DisableKeyword(k_Film);
            m_Phone?.Hall(null);
            m_Phone?.Dispose();
            m_Phone = null;
            m_Sharing = false;
            m_Core = null;
        }

        void OnDestroy()
        {
            if (m_Map != null)
            {
                m_Map.Release();
                if (Application.isPlaying) Destroy(m_Map); else DestroyImmediate(m_Map);
            }
            Release(ref m_Picture);
            Release(ref m_Small);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && m_Core != null && m_Mode is Mode.Show or Mode.Film && !m_Paused)
                TogglePause();
        }

        // The hall is moved so that your seat is where you are.
        void Sit() => m_Hall.localPosition = -DomeHall.Eye(m_Seat);

        // For pictures: a seat, a scene and how far into it.
        public void Pose(int seat, int scene, float at, float window = 1f, float level = 1f)
        {
            m_Seat = seat;
            m_Level = level;
            m_Open = window;
            Sit();
            m_Light = Lit(scene, at);
            Shader.DisableKeyword(k_Film);
            Shader.SetGlobalVector(s_Scene, new Vector4(scene, scene, 0f, at));
            var finale = scene == 3 && at > 70f;
            (m_BurstAge, m_BurstPower, m_BurstFromPinch) = window is > 0f and < 1f || finale ? (1.3f, 1f, false) : (99f, 0f, false);
            m_Lasers = scene == 1 || finale ? 0.9f : 0f;
            m_Air = window > 0f ? 0.8f : 0.1f;
            Send(new Vector3(0.5f, 0.5f, 0.4f), scene == 2 ? 1f : 0f, 0.8f);
        }

        // For pictures: a still laid on the dome as a film would be.
        public void PoseFilm(int seat, Texture still, DomeVideo.Layout layout)
        {
            Pose(seat, 0, 0f);
            m_Layout = layout;
            m_Part = m_Crop = new Rect(0f, 0f, 1f, 1f);
            m_Light = new Color(0.42f, 0.44f, 0.5f);
            Shader.EnableKeyword(k_Film);
            m_Screen.SetTexture("_Film", still);
            Fit(still.width, still.height);
            Send(new Vector3(0.4f, 0.4f, 0.4f), 0f, 0.5f);
        }

        void Show(Mode mode)
        {
            m_Mode = mode;
            Visible(m_Menu, mode == Mode.Lobby);
            Visible(m_Library, mode == Mode.Library);
            Visible(m_Controls, false);
            m_ControlsFor = 0f;
            if (mode == Mode.Lobby)
                Describe();
            if (mode == Mode.Library)
                FillLibrary();
        }

        static void Visible(RectTransform panel, bool shown)
        {
            if (panel.gameObject.activeSelf != shown)
                panel.gameObject.SetActive(shown);
        }

        // Anything that would jump happens while it is dark.
        void Dark(System.Action then) => m_InDark = then;

        // ---- The show ----

        void StartShow() => Dark(() =>
        {
            StopFilm();
            m_Clock = 0f;
            m_Paused = false;
            m_Open = 0f;
            m_BurstAge = 99f;
            m_Sound.Source.clip = m_Music;
            m_Sound.Source.loop = false;
            m_Sound.Source.time = 0f;
            if (m_Music != null)
                m_Sound.Source.Play();
            Show(Mode.Show);
        });

        void Leave() => Dark(() =>
        {
            StopFilm();
            m_Sound.Source.Stop();
            m_Paused = false;
            Show(Mode.Lobby);
        });

        void TogglePause()
        {
            m_Paused = !m_Paused;
            if (m_Mode == Mode.Film && m_Player != null)
            {
                if (m_Paused) m_Player.Pause(); else m_Player.Play();
            }
            else if (m_Paused)
                m_Sound.Source.Pause();
            else
                m_Sound.Source.UnPause();
            Controls();
        }

        // Ten seconds in a film; a scene in the show.
        void Skip(int way)
        {
            if (m_Mode == Mode.Film && m_Player != null && m_Player.canSetTime)
                m_Player.time = System.Math.Clamp(m_Player.time + way * 10.0, 0.0, System.Math.Max(0.0, m_Player.length - 1.0));
            else if (m_Mode == Mode.Show)
            {
                var each = Length / k_Scenes;
                var to = Mathf.Clamp(Mathf.FloorToInt(m_Clock / each) + way, 0, k_Scenes - 1) * each;
                Dark(() =>
                {
                    m_Clock = to;
                    if (m_Music != null)
                        m_Sound.Source.time = Mathf.Min(to, m_Music.length - 0.1f);
                });
            }
            Controls();
        }

        // Which scene, which next, how far into the change, and seconds into the scene.
        static Vector4 At(float clock, float length)
        {
            var each = length / k_Scenes;
            var scene = Mathf.Clamp(Mathf.FloorToInt(clock / each), 0, k_Scenes - 1);
            var into = clock - scene * each;
            var change = scene == k_Scenes - 1 ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(each - k_Fade, each, into));
            return new Vector4(scene, Mathf.Min(scene + 1, k_Scenes - 1), change, into);
        }

        // What each scene throws into the hall.
        static Color Lit(int scene, float t) => scene switch
        {
            0 => Color.Lerp(new Color(0.06f, 0.045f, 0.12f), new Color(0.85f, 0.46f, 0.28f), Mathf.SmoothStep(0f, 1f, t / 46f)),
            1 => Color.Lerp(Color.HSVToRGB(Mathf.Repeat(0.03f + t * 0.006f, 1f), 0.55f, 0.55f), new Color(0.5f, 0.4f, 0.3f), 0.35f) * Mathf.Clamp01(0.15f + t * 0.1f),
            2 => new Color(0.42f, 0.21f, 0.09f) * Mathf.Lerp(0.6f, 1.2f, t / 50f),
            _ => Color.Lerp(new Color(0.16f, 0.12f, 0.34f), new Color(0.60f, 0.38f, 0.26f), Mathf.SmoothStep(0f, 1f, (t - 22f) / 36f)),
        };

        // ---- Every frame ----

        void Update()
        {
            if (m_Core == null)
                return;
            var dt = Mathf.Min(Time.deltaTime, 0.1f);
            Buttons(Gamepad.current);
            if (m_Core == null)
                return;
            PollShare();
            Point(dt);
            // Dark, change, light again.
            m_Dark = Mathf.MoveTowards(m_Dark, m_InDark != null ? 0f : 1f, dt * 2.6f);
            if (m_Dark <= 0f && m_InDark != null)
            {
                var then = m_InDark;
                m_InDark = null;
                then();
            }

            var playing = m_Mode is Mode.Show or Mode.Film && !m_Paused;
            var hush = GazePointer.SystemInputActive ? 0.25f : 1f;
            var forward = Quaternion.Inverse(transform.rotation) * m_Core.Head.forward;
            m_Sound.Follow(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, m_Seat, Mathf.Pow(m_Volume / 10f, 1.4f) * hush * m_Dark, dt);
            var beat = m_Sound.Levels;
            var shine = 0f;
            var rising = 0f;
            Vector4 scene;
            if (m_Mode == Mode.Show)
            {
                var was = m_Clock;
                if (playing)
                    // The music is the clock, so pictures can't drift from it.
                    m_Clock = m_Music != null && m_Sound.Source.isPlaying ? m_Sound.Source.time : m_Clock + dt;
                scene = At(m_Clock, Length);
                // Sparks fly as the picture opens, as each scene gives way to the next, and through the finale.
                var left = Length - m_Clock;
                var changes = At(was, Length).z < 0.3f && scene.z >= 0.3f;
                if (playing && (was < 9.6f && m_Clock >= 9.6f || changes || left < k_Finale && Mathf.Floor(left / 3.5f) != Mathf.Floor((Length - was) / 3.5f)))
                    Burst(left < k_Finale ? 0.8f : 1f, false);
                var lasers = scene.x is > 0.5f and < 1.5f ? Mathf.InverseLerp(14f, 24f, scene.w) * 0.85f : scene.x > 2.5f ? Mathf.InverseLerp(44f, 54f, scene.w) * 0.6f + (left < k_Finale ? 0.4f : 0f) : 0f;
                m_Lasers = lasers * (1f - scene.z);
                m_Air = Mathf.Clamp01((m_Clock - 10f) / 8f) * (scene.x < 0.5f ? 0.7f : 1f);
                // A small picture in the dark first; then it opens.
                m_Open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9f, 15f, m_Clock));
                m_Light = Color.Lerp(Lit((int)scene.x, scene.w), Lit((int)scene.y, 0f), scene.z) * Mathf.Lerp(0.08f, 1f, m_Open);
                shine = scene.x < 0.5f ? Mathf.Clamp01((m_Clock - 30f) / 12f) * 0.6f : scene.x > 1.5f && scene.x < 2.5f ? 0.25f : 0.9f;
                rising = scene.x > 1.5f && scene.x < 2.5f ? Mathf.Clamp01(scene.w / 14f) * (1f - scene.z) : 0f;
                if (m_Clock >= Length - 0.15f)
                {
                    Leave();
                    m_Clock = 0f;
                }
            }
            else if (m_Mode == Mode.Film)
            {
                scene = new Vector4(0f, 0f, 0f, Time.time % 3600f);
                m_Open = 1f;
                Watch();
                m_Lasers = 0f;
                m_Air = 0.25f;
                m_Light = Color.Lerp(m_Light, m_FilmLight, 1f - Mathf.Exp(-dt * 4f));
                shine = m_Layout is DomeVideo.Layout.Half or DomeVideo.Layout.Full ? 0f : 0.35f;
            }
            else
            {
                // Before a show: stars and gas, dim, behind the menu.
                m_Clock += dt;
                scene = new Vector4(3f, 3f, 0f, 14f + 3f * Mathf.Sin(m_Clock * 0.05f));
                m_Open = 1f;
                m_Lasers = 0f;
                m_Air = 0.8f;
                m_Light = Lit(3, 0f) * 0.8f;
            }
            var bright = m_Mode is Mode.Lobby or Mode.Library ? 0.5f : m_Paused ? 0.55f : 1f;
            m_Level = Mathf.MoveTowards(m_Level, bright, dt * 0.8f);
            if (m_Calm)
            {
                scene.w = 24f + scene.w * 0.5f;
                beat *= 0.25f;
                shine *= 0.4f;
            }
            if (!m_Paused)
                m_BurstAge += dt;
            m_Sent = scene;
            Shader.SetGlobalVector(s_Scene, scene);
            Send(beat, rising, shine);

            if (m_ControlsFor > 0f && !m_Paused)
            {
                m_ControlsFor -= dt;
                if (m_ControlsFor <= 0f)
                    Visible(m_Controls, false);
            }
            if (m_Controls.gameObject.activeSelf)
                Describe();
        }

        void Send(Vector3 beat, float rising, float shine)
        {
            Shader.SetGlobalVector(s_Beat, new Vector4(beat.x, beat.y, beat.z, m_Calm ? 0f : beat.x));
            // From a window 34 by 19 degrees to all of it.
            Shader.SetGlobalVector(s_Window, new Vector4(Mathf.Lerp(0.30f, 3.6f, m_Open), Mathf.Lerp(0.17f, 1.8f, m_Open * m_Open), Mathf.Lerp(0.16f, 0.3f, m_Open), Mathf.Lerp(0.006f, 0.25f, m_Open)));
            Shader.SetGlobalVector(s_Light, m_Light);
            Shader.SetGlobalFloat(s_Level, m_Level * (m_Core != null ? m_Dark : 1f));
            Shader.SetGlobalVector(s_Shine, new Vector4(shine * m_Level, rising * m_Level, m_Lasers * m_Level * (m_Calm ? 0.25f : 1f), m_Air * m_Level * (m_Calm ? 0.5f : 1f)));
            Shader.SetGlobalVector(s_Burst, new Vector4(m_BurstAge, m_BurstPower * m_Level * (m_Calm ? 0.35f : 1f), m_BurstFromPinch ? 1f : 0f, 0f));
            Shader.SetGlobalVector(s_Touch, new Vector4(m_Pointed.x, m_Pointed.y, m_Pointed.z, m_PointedFor));
            Shader.SetGlobalVector(s_Touched, new Vector4(m_SincePinch, 0f, 0f, 0f));
            DrawMap();
        }

        // The hall is lit by what is really on the screen, show or film: its second pass draws that unrolled.
        void DrawMap()
        {
            if (m_Map == null)
                m_Map = new RenderTexture(256, 128, 0, RenderTextureFormat.ARGBHalf) { name = "Dome light", useMipMap = true, autoGenerateMips = true, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
            var active = RenderTexture.active;
            Graphics.Blit(null, m_Map, m_Screen, 1);
            RenderTexture.active = active;
            Shader.SetGlobalTexture(s_Map, m_Map);
        }

        void Burst(float power, bool fromPinch) => (m_BurstAge, m_BurstPower, m_BurstFromPinch) = (0f, power, fromPinch);

        // A raised hand lights the screen where it points.
        void Point(float dt)
        {
            m_SincePinch += dt;
            var ray = m_Core.Gaze.RayOverride;
            var on = ray.HasValue && m_Mode is Mode.Show or Mode.Film && !m_Controls.gameObject.activeSelf;
            if (on)
                m_Pointed = Toward(ray.Value);
            m_PointedFor = Mathf.MoveTowards(m_PointedFor, on ? m_Mode == Mode.Film ? 0.35f : 1f : 0f, dt * 2f);
        }

        // From the sweet spot, as the pictures are drawn, to where this ray meets the screen.
        Vector3 Toward(Ray ray) => (DomeHall.Hit(m_Hall.InverseTransformPoint(ray.origin), m_Hall.InverseTransformDirection(ray.direction)) - DomeHall.Sweet).normalized;

        // A pinch, tap or click on nothing: a ring runs out across the screen, and the controls come up.
        internal void Pressed()
        {
            if (m_Mode is not (Mode.Show or Mode.Film))
                return;
            var ray = m_Core.Gaze.RayOverride ?? new Ray(m_Core.Head.position, m_Core.Head.forward);
            Shader.SetGlobalVector(s_Pinch, Toward(ray));
            m_SincePinch = 0f;
            Burst(m_Mode == Mode.Film ? 0.4f : 0.8f, true);
            Controls();
        }

        void Buttons(Gamepad pad)
        {
            if (pad == null || GazePointer.SystemInputActive)
                return;
            if (pad.dpad.up.wasPressedThisFrame)
                TurnVolume(1);
            else if (pad.dpad.down.wasPressedThisFrame)
                TurnVolume(-1);
            if (pad.buttonWest.wasPressedThisFrame)
                NextSeat();
            var aimed = GazePointer.IsInteractive(m_Core.Gaze.Target) && m_Core.Gaze.Target.GetComponent<DomeTapTarget>() == null;
            switch (m_Mode)
            {
                case Mode.Lobby:
                    if (pad.buttonSouth.wasPressedThisFrame && !aimed)
                        StartShow();
                    else if (pad.buttonNorth.wasPressedThisFrame)
                        OpenLibrary();
                    else if (pad.buttonEast.wasPressedThisFrame)
                        m_Core.Demos.ExitToLobby();
                    break;
                case Mode.Library:
                    if (pad.buttonEast.wasPressedThisFrame)
                        Show(Mode.Lobby);
                    else if (pad.buttonNorth.wasPressedThisFrame)
                        Share();
                    else if (pad.leftShoulder.wasPressedThisFrame)
                        Turn(-1);
                    else if (pad.rightShoulder.wasPressedThisFrame)
                        Turn(1);
                    break;
                default:
                    if (pad.buttonSouth.wasPressedThisFrame && !aimed || pad.startButton.wasPressedThisFrame)
                        TogglePause();
                    else if (pad.buttonEast.wasPressedThisFrame)
                        Leave();
                    else if (pad.buttonNorth.wasPressedThisFrame && m_Mode == Mode.Film)
                        NextLayout();
                    else if (pad.leftShoulder.wasPressedThisFrame)
                        Skip(-1);
                    else if (pad.rightShoulder.wasPressedThisFrame)
                        Skip(1);
                    break;
            }
        }

        // ---- YouTube and other apps ----

        // The phone shows one app you choose on the dome, using Android's own screen sharing. That app must stay in
        // front to keep playing, so the phone draws the hall itself (BBLiveDome) and Unity waits behind.
        void Share()
        {
            if (m_Phone == null || m_Sharing)
                return;
            try
            {
                m_Phone.Hall(Packed());
                m_Phone.Pick(true);
                m_Sharing = true;
                m_LibraryNote.text = "Finish on the phone, before you put it in the headset.";
            }
            catch (System.Exception problem)
            {
                Debug.LogWarning("[Dome] " + problem.Message);
                m_LibraryNote.text = "Couldn't open sharing on this phone.";
            }
        }

        void PollShare()
        {
            if (!m_Sharing)
                return;
            var status = m_Phone.Status;
            if (status is "waiting" or "active")
                return;
            m_Sharing = false;
            m_Phone.Hall(null);
            if (m_Mode == Mode.Library)
                FillLibrary(string.IsNullOrEmpty(status) ? null : status + ".");
        }

        // The hall without its screen and floating lights, from your seat.
        public byte[] Packed()
        {
            var eye = DomeHall.Eye(m_Seat);
            var parts = new List<MeshFilter>();
            foreach (var part in m_Hall.GetComponentsInChildren<MeshFilter>(true))
                if (part.GetComponent<Renderer>().sharedMaterial.shader.name == "BombayBlues/Dome Hall")
                    parts.Add(part);
            Vector3 middle = DomeHall.Centre - eye, sweet = DomeHall.Sweet - eye;
            return LiveHall.Pack(LiveHall.Dome, new[] { middle.x, middle.y, middle.z, sweet.x, sweet.y, sweet.z, DomeHall.Radius }, parts.Count, writer =>
            {
                foreach (var part in parts)
                    LiveHall.Part(writer, part.sharedMesh, part.transform.localPosition - eye, 0, 0f, Color.white, null, part.sharedMesh.uv2);
            });
        }

        // ---- Your videos ----

        void OpenLibrary()
        {
            m_Page = 0;
            LoadVideos();
            Show(Mode.Library);
        }

        void LoadVideos()
        {
            m_Videos.Clear();
            if (MediaLibrary.Instance.Access == MediaAccess.Granted)
                m_Videos.AddRange(MediaLibrary.Instance.Videos(120));
        }

        void Turn(int by)
        {
            m_Page = Mathf.Clamp(m_Page + by, 0, Mathf.Max(0, (m_Videos.Count - 1) / k_Rows));
            FillLibrary();
        }

        void FillLibrary(string note = null)
        {
            for (var i = 0; i < k_Rows; i++)
            {
                var at = m_Page * k_Rows + i;
                m_Rows[i].gameObject.SetActive(at < m_Videos.Count);
                if (at < m_Videos.Count)
                    m_Rows[i].Text = m_Videos[at].Title;
            }
            m_Earlier.Interactable = m_Page > 0;
            m_Later.Interactable = (m_Page + 1) * k_Rows < m_Videos.Count;
            var access = MediaLibrary.Instance.Access;
            m_Allow.gameObject.SetActive(access == MediaAccess.NotAsked);
            m_LibraryNote.text = note ?? (access == MediaAccess.Denied ? "The Dome can't see your videos. Allow it in the phone's settings."
                : access == MediaAccess.NotAsked ? "Allow access to play videos saved on this phone."
                : m_Videos.Count == 0 ? "No videos on this phone yet. Save one to it and it will show here."
                : "Pick one. It fills the dome as it plays, and the file isn't changed.");
        }

        void Ask() => MediaLibrary.Instance.RequestAccess(_ =>
        {
            if (m_Core == null || m_Mode != Mode.Library)
                return;
            LoadVideos();
            FillLibrary();
        });

        public void Watch(PhoneVideo video) => Dark(() =>
        {
            StopFilm();
            m_Sound.Source.Stop();
            m_Sound.Source.clip = null;
            m_Video = video;
            m_Paused = false;
            m_Player = gameObject.AddComponent<VideoPlayer>();
            m_Player.playOnAwake = false;
            m_Player.renderMode = VideoRenderMode.RenderTexture;
            m_Player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            m_Player.controlledAudioTrackCount = 1;
            m_Player.SetTargetAudioSource(0, m_Sound.Source);
            m_Player.prepareCompleted += Ready;
            m_Player.errorReceived += (_, message) => Failed("This video couldn't play. Choose another.");
            m_Player.loopPointReached += _ => Leave();
            m_Player.url = video.Path;
            m_Player.Prepare();
            m_LibraryNote.text = "Opening…";
        });

        void Failed(string why)
        {
            StopFilm();
            Show(Mode.Library);
            FillLibrary(why);
        }

        void Ready(VideoPlayer player)
        {
            if (m_Core == null || player != m_Player)
                return;
            int wide = (int)player.width, high = (int)player.height;
            if (wide <= 0 || high <= 0 || wide > SystemInfo.maxTextureSize || high > SystemInfo.maxTextureSize)
            {
                Failed("This video's size isn't supported on this phone.");
                return;
            }
            Release(ref m_Picture);
            // Its smaller copies are what the soft edges and the hall's light are made from.
            m_Picture = new RenderTexture(wide, high, 0, RenderTextureFormat.ARGB32) { useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = "Dome film" };
            m_Picture.Create();
            player.targetTexture = m_Picture;
            m_Screen.SetTexture("_Film", m_Picture);
            (m_Layout, m_Part) = DomeVideo.Guess(m_Video.Title + " " + Path.GetFileNameWithoutExtension(m_Video.Path ?? ""), wide, high);
            m_Crop = new Rect(0f, 0f, 1f, 1f);
            m_Bars = new DomeVideo.Bars(64, 64);
            m_FilmLight = Color.black;
            Fit(wide, high);
            Shader.EnableKeyword(k_Film);
            player.Play();
            m_Level = 0f;
            Show(Mode.Film);
        }

        void Fit(float wide, float high)
        {
            // Half and full spheres keep their black; bars are only cut from flat films.
            var crop = m_Layout is DomeVideo.Layout.Half or DomeVideo.Layout.Full ? new Rect(0f, 0f, 1f, 1f) : m_Crop;
            var part = new Rect(m_Part.x + crop.x * m_Part.width, m_Part.y + crop.y * m_Part.height, m_Part.width * crop.width, m_Part.height * crop.height);
            var fit = DomeVideo.For(m_Layout, part.width * wide / (part.height * high));
            m_Screen.SetVector(s_FilmPart, new Vector4(part.x, part.y, part.width, part.height));
            m_Screen.SetVector(s_FilmFit, new Vector4(fit.HalfWide * Mathf.Deg2Rad, fit.HalfHigh * Mathf.Deg2Rad, fit.Up * Mathf.Deg2Rad, fit.Spread));
            m_Screen.SetFloat(s_FilmTop, Mathf.Max(3f, Mathf.Log(Mathf.Max(wide, high), 2f) - 3.4f));
        }

        // Twice a second a 64 by 64 copy is read back: its colour lights the hall, its black edges are cut.
        void Watch()
        {
            if (m_Picture == null || m_Reading || m_Paused || Time.unscaledTime < m_NextLook || !SystemInfo.supportsAsyncGPUReadback)
                return;
            m_NextLook = Time.unscaledTime + 0.5f;
            m_Small ??= new RenderTexture(64, 64, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(m_Picture, m_Small, new Vector2(m_Part.width, m_Part.height), new Vector2(m_Part.x, m_Part.y));
            m_Reading = true;
            var bars = m_Bars;
            AsyncGPUReadback.Request(m_Small, 0, TextureFormat.RGBA32, read =>
            {
                m_Reading = false;
                if (m_Core == null || read.hasError || m_Mode != Mode.Film || bars != m_Bars || m_Picture == null)
                    return;
                var pixels = read.GetData<Color32>().ToArray();
                Vector3 sum = default;
                foreach (var p in pixels)
                    sum += new Vector3(p.r, p.g, p.b);
                sum /= pixels.Length * 255f;
                m_FilmLight = new Color(sum.x, sum.y, sum.z).linear * 2.2f;
                bars.Look(pixels);
                // After three seconds' worth, and never while it would be seen to jump back and forth.
                if (bars.Looks < 6 || bars.Looks > 40)
                    return;
                var crop = bars.Picture();
                if (Mathf.Abs(crop.height - m_Crop.height) > 0.01f || Mathf.Abs(crop.width - m_Crop.width) > 0.01f)
                {
                    m_Crop = crop;
                    Fit(m_Picture.width, m_Picture.height);
                }
            });
        }

        void StopFilm()
        {
            Shader.DisableKeyword(k_Film);
            m_Bars = null;
            if (m_Player == null)
                return;
            m_Player.Stop();
            Destroy(m_Player);
            m_Player = null;
        }

        static void Release(ref RenderTexture texture)
        {
            if (texture == null)
                return;
            texture.Release();
            Destroy(texture);
            texture = null;
        }

        // ---- Choices ----

        void NextSeat() => Dark(() =>
        {
            m_Seat = (m_Seat + 1) % DomeHall.SeatNames.Length;
            PlayerPrefs.SetInt(k_SeatKey, m_Seat);
            Sit();
            Describe();
        });

        void NextLayout()
        {
            m_Layout = (DomeVideo.Layout)(((int)m_Layout + 1) % DomeVideo.Names.Length);
            if (m_Picture != null)
                Fit(m_Picture.width, m_Picture.height);
            Controls();
        }

        void ToggleCalm()
        {
            m_Calm = !m_Calm;
            PlayerPrefs.SetInt(k_CalmKey, m_Calm ? 1 : 0);
            Describe();
        }

        void TurnVolume(int by)
        {
            m_Volume = Mathf.Clamp(m_Volume + by, 0, 10);
            PlayerPrefs.SetInt(k_VolumeKey, m_Volume);
            if (m_Mode is Mode.Show or Mode.Film)
                Controls();
            else
                Describe();
        }

        void Controls()
        {
            m_ControlsFor = 4f;
            Visible(m_Controls, true);
            Describe();
        }

        void Describe()
        {
            var seat = "Seat: " + DomeHall.SeatNames[m_Seat];
            m_SeatButton.Text = m_ControlSeat.Text = seat;
            m_CalmButton.Text = m_Calm ? "Calm: On" : "Calm: Off";
            m_VolumeText.text = m_Volume == 0 ? "Sound off" : $"Sound {m_Volume}";
            m_PauseButton.Text = m_Paused ? "Play" : "Pause";
            m_LayoutButton.gameObject.SetActive(m_Mode == Mode.Film);
            m_LayoutButton.Text = "Shape: " + DomeVideo.Names[(int)m_Layout];
            if (m_Mode == Mode.Film && m_Player != null)
                m_Now.text = $"{m_Video.Title}\n{Clock((float)m_Player.time)} of {Clock((float)m_Player.length)}   Sound {m_Volume}";
            else if (m_Mode == Mode.Show)
                m_Now.text = $"{s_SceneNames[(int)At(m_Clock, Length).x]}\n{Clock(m_Clock)} of {Clock(Length)}   Sound {m_Volume}";
        }

        static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

        // ---- Panels ----

        // Everything not covered by a panel can be pinched. It sits well inside the pointer's reach.
        void BuildTarget()
        {
            var target = new GameObject("Tap target");
            target.transform.SetParent(transform, false);
            var ball = new Mesh { name = "Tap target" };
            var points = new List<Vector3>();
            var sides = new List<int>();
            const int round = 16, rows = 8;
            for (var y = 0; y <= rows; y++)
                for (var x = 0; x <= round; x++)
                    points.Add(Quaternion.Euler(y * 180f / rows - 90f, x * 360f / round, 0f) * Vector3.forward * 14f);
            for (var y = 0; y < rows; y++)
                for (var x = 0; x < round; x++)
                {
                    int a = y * (round + 1) + x, b = a + 1, c = a + round + 1, d = c + 1;
                    // Both ways round, so it is hit from inside whichever way a face is wound.
                    sides.AddRange(new[] { a, b, c, b, d, c, c, b, a, c, d, b });
                }
            ball.SetVertices(points);
            ball.SetTriangles(sides, 0);
            target.AddComponent<MeshCollider>().sharedMesh = ball;
            target.AddComponent<DomeTapTarget>().Show = this;
        }

        RectTransform Panel(string name, Vector2 size, float up, float distance)
        {
            // Solid: the show behind is bright and moving, and streaks through the glass spoil the words.
            var solid = BBTheme.Surface;
            solid.a = 1f;
            var panel = BB.Canvas(name, transform, size, distance, solid);
            panel.gameObject.AddComponent<GazeCanvas>();
            panel.localPosition = Quaternion.Euler(-up, 0f, 0f) * Vector3.forward * distance;
            panel.localRotation = Quaternion.Euler(-up, 0f, 0f);
            return panel;
        }

        void BuildMenu()
        {
            m_Menu = Panel("Dome menu", new Vector2(640f, 330f), -2f, 2.1f);
            m_Title = BB.Text("Title", m_Menu, "The Dome", BBTheme.Type.Title1, new Vector2(0f, 122f), new Vector2(590f, 44f), BBTheme.OnSurface);
            m_Detail = BB.Text("Detail", m_Menu, "A show drawn all round you, your own videos, or YouTube.\nPoint at the show and it answers.", BBTheme.Type.Body, new Vector2(0f, 70f), new Vector2(590f, 60f), BBTheme.OnSurfaceVariant);
            BB.Button("Show", m_Menu, "Start the show", BBButton.Variant.Filled, new Vector2(-202f, 4f), StartShow, width: 186f);
            BB.Button("Videos", m_Menu, "Videos, YouTube", BBButton.Variant.Outlined, new Vector2(0f, 4f), OpenLibrary, width: 186f);
            BB.Button("Home", m_Menu, "Home", BBButton.Variant.Outlined, new Vector2(202f, 4f), () => m_Core.Demos.ExitToLobby(), width: 186f);
            m_SeatButton = BB.Button("Seat", m_Menu, "", BBButton.Variant.Outlined, new Vector2(-202f, -64f), NextSeat, width: 186f);
            m_CalmButton = BB.Button("Calm", m_Menu, "", BBButton.Variant.Outlined, new Vector2(0f, -64f), ToggleCalm, width: 186f);
            BB.Button("Quieter", m_Menu, "-", BBButton.Variant.Outlined, new Vector2(137f, -64f), () => TurnVolume(-1), width: 56f);
            m_VolumeText = BB.Text("Volume", m_Menu, "", BBTheme.Type.Callout, new Vector2(202f, -64f), new Vector2(74f, 30f), BBTheme.OnSurface);
            BB.Button("Louder", m_Menu, "+", BBButton.Variant.Outlined, new Vector2(267f, -64f), () => TurnVolume(1), width: 56f);
            m_CreditText = BB.Text("Music", m_Menu, m_Music != null && !string.IsNullOrEmpty(m_Credit) ? "Music: " + m_Credit : "", BBTheme.Type.Callout, new Vector2(0f, -124f), new Vector2(600f, 40f), BBTheme.OnSurfaceVariant);
        }

        void BuildLibrary()
        {
            m_Library = Panel("Dome videos", new Vector2(640f, 530f), -2f, 2.1f);
            m_Share = BB.Button("Share", m_Library, "YouTube and other apps", BBButton.Variant.Filled, new Vector2(0f, -174f), Share, width: 590f);
            m_Share.Interactable = m_Phone != null;
            BB.Text("Title", m_Library, "Your videos", BBTheme.Type.Title1, new Vector2(0f, 226f), new Vector2(590f, 44f), BBTheme.OnSurface);
            m_LibraryNote = BB.Text("Note", m_Library, "", BBTheme.Type.Body, new Vector2(0f, 184f), new Vector2(590f, 40f), BBTheme.OnSurfaceVariant);
            for (var i = 0; i < k_Rows; i++)
            {
                var row = i;
                m_Rows[i] = BB.Button($"Video {i + 1}", m_Library, "", BBButton.Variant.Tonal, new Vector2(0f, 134f - i * 56f), () => Watch(m_Videos[m_Page * k_Rows + row]), width: 590f);
            }
            m_Allow = BB.Button("Allow", m_Library, "Allow access", BBButton.Variant.Outlined, new Vector2(0f, 20f), Ask, width: 220f);
            m_Earlier = BB.Button("Earlier", m_Library, "Back a page", BBButton.Variant.Outlined, new Vector2(-202f, -232f), () => Turn(-1), width: 186f);
            BB.Button("Done", m_Library, "Close", BBButton.Variant.Outlined, new Vector2(0f, -232f), () => Show(Mode.Lobby), width: 186f);
            m_Later = BB.Button("Later", m_Library, "Next page", BBButton.Variant.Outlined, new Vector2(202f, -232f), () => Turn(1), width: 186f);
        }

        // Low, over the row in front, so it doesn't cover the picture.
        void BuildControls()
        {
            m_Controls = Panel("Dome controls", new Vector2(820f, 150f), -20f, 2f);
            m_Now = BB.Text("Now", m_Controls, "", BBTheme.Type.Callout, new Vector2(0f, 40f), new Vector2(760f, 50f), BBTheme.OnSurface);
            m_PauseButton = BB.Button("Pause", m_Controls, "Pause", BBButton.Variant.Filled, new Vector2(-330f, -30f), TogglePause, width: 120f);
            BB.IconButton("Back", m_Controls, "chevron-left", BBButton.Variant.Outlined, new Vector2(-232f, -30f), () => Skip(-1));
            BB.IconButton("On", m_Controls, "chevron-right", BBButton.Variant.Outlined, new Vector2(-168f, -30f), () => Skip(1));
            m_ControlSeat = BB.Button("Seat", m_Controls, "", BBButton.Variant.Outlined, new Vector2(-46f, -30f), NextSeat, width: 172f);
            m_LayoutButton = BB.Button("Shape", m_Controls, "", BBButton.Variant.Outlined, new Vector2(136f, -30f), NextLayout, width: 176f);
            BB.Button("Leave", m_Controls, "End", BBButton.Variant.Outlined, new Vector2(330f, -30f), Leave, width: 120f);
        }
    }

    // Passes a pinch on the hall itself to the show.
    public sealed class DomeTapTarget : MonoBehaviour, IPointerDownHandler
    {
        public DomeShow Show { get; set; }
        public void OnPointerDown(PointerEventData data) => Show.Pressed();
    }
}
