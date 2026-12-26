using System.Collections;
#if DEVELOPMENT_BUILD
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif
using BombayBlues.Input;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Hands;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using TMPro;
using UnityEngine;

namespace BombayBlues.Shell
{
    // Bombay Blues' shell: one state machine for what the user sees (plan M1, Bible V3).
    //   Intro      the logo in the penthouse, once Home has loaded under the fade;
    //   Countdown  "Look straight ahead" 3-2-1: at Go, forward becomes the zero frame (HeadPoseFusion
    //              recenters) and Home is placed there;
    //   Home       the penthouse with the launcher open ahead, the clock and the dock; closing the
    //              launcher leaves the room, the clock and the dock (idle);
    //   Experience something from the launcher is open; the launcher and clock step aside, the dock stays.
    // Recenter (palm hold, quick settings, Settings) re-runs a 1 s version and places Home at the new
    // forward. The hand is the cursor (BBHandCursor); when it isn't seen, a toast explains tap fallback.
    // Logs [Shell].
    [DefaultExecutionOrder(-55)]
    public class BBShell : MonoBehaviour
    {
        const float k_LogoDistance = 1.75f;
        const float k_IntroSeconds = 2.2f;

        [SerializeField] CoreServices m_Core;
        [SerializeField] BBHandCursor m_Cursor;
        [SerializeField] ViewerSetupController m_Viewer;

        enum State
        {
            Waiting,
            Intro,
            Countdown,
            Home,
            Experience,
        }

        State m_State;
        BBLauncher m_Launcher;
        BBClock m_Clock;
        BBDock m_Dock;
        BBRoomDesk desk;
        BBQuickSettings m_Quick;
        BBPalmMenu m_Palm;
        RectTransform m_Logo;
        RectTransform m_Countdown;
        TMP_Text m_CountdownNumber;
        TMP_Text m_CountdownLabel;
        bool m_HandsOn = true;
        bool m_YourRoom;
        uint m_LastArImage;
        float m_LastArTime;
        bool m_PadConnected;

        float menuStart = -1;
        float handLostAt = float.PositiveInfinity;
        const string HandLostNotice = "Hand not seen. Look at a control and tap.";
        ScreenSnap snap;
        BBCompanion companion;
        BBPhonePanel phonePanel;
        readonly BBPadFocus padFocus = new();
        Transform ActivePanel() => snap && snap.PanelOpen ? snap.PanelRoot :
            m_Quick && m_Quick.IsOpen ? m_Quick.PanelRoot : companion && companion.Open ? companion.Root : phonePanel ? phonePanel.Root : null;

        void OpenQuick()
        {
            if (m_Core.Gaze.TrialInputBlocked) return;
            phonePanel.Close();
            companion.Close();
            if (snap.PanelOpen) snap.Close();
            m_Quick.Open();
        }
        int shownBudget;
        bool m_InGame;
        void Update()
        {
            if (m_InGame != BBHandEvents.InGame)
            {
                m_InGame = BBHandEvents.InGame;
                if (m_State is State.Home or State.Experience) m_Dock.Show(!m_InGame);
            }
            int budget = CardboardXR.Stereo.PowerBudget.Current;
            if (budget != shownBudget && m_State is State.Home or State.Experience)
            {
                if (budget >= PowerBudget.Severe && budget > shownBudget)
                    BBToasts.Show("apps", budget >= PowerBudget.Critical ? "Phone very hot. Take a cooling break" : "Reducing load to protect your phone");
                shownBudget = budget;
            }
            if (m_State != State.Home && m_State != State.Experience)
                return;
            if (m_Core.Gaze.TrialInputBlocked) return;
            if (m_Viewer && m_Viewer.Scanning) { m_LastArTime = Time.unscaledTime; return; }
            if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                m_Core.Gaze.CancelPress();
                if (phonePanel && phonePanel.Root) phonePanel.Close();
                else GoHome();
                return;
            }
            var pad = UnityEngine.InputSystem.Gamepad.current;
            // Pairing alone must never disable tracking.
            if (!m_PadConnected && pad != null && !(pad.dpad.ReadValue().sqrMagnitude > .25f ||
                pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
                pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame ||
                pad.leftStickButton.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame))
                pad = null;
            if (m_PadConnected != (pad != null))
            {
                padFocus.Clear(m_Core.Gaze);
                m_PadConnected = pad != null;
                m_Core.ControllerActive = m_PadConnected;
                if (!m_PadConnected) m_Core.Gaze.RequireNewAim();
                menuStart = -1;
                m_Core.Gaze.CancelPress();
                if (m_Cursor) m_Cursor.enabled = !m_PadConnected;
                if (m_Palm) m_Palm.enabled = !m_PadConnected;
                m_Core.HandTracker.enabled = !m_PadConnected && m_HandsOn;
                BBToasts.Show("apps", m_PadConnected ? "Gamepad connected. Select for Home" : "Gamepad disconnected. Look and tap");
                Debug.Log($"[Shell] Gamepad connected: {m_PadConnected}");
            }
            if (pad != null)
            {
                if (m_Core.HandTracker.enabled) m_Core.HandTracker.enabled = false;
                if (pad.selectButton.wasPressedThisFrame) menuStart = Time.unscaledTime;
                if (menuStart >= 0 && pad.selectButton.isPressed && Time.unscaledTime - menuStart >= .9f)
                {
                    menuStart = -1;
                    OpenQuick();
                }
                if (menuStart >= 0 && pad.selectButton.wasReleasedThisFrame) { menuStart = -1; GoHome(); return; }
                if (pad.leftStickButton.isPressed && pad.rightShoulder.wasPressedThisFrame)
                {
                    m_Quick.Close();
                    snap.Open();
                }
                var modal = ActivePanel();
                if (modal) GazePointer.ConsumeSystemInput();
                else if (m_State != State.Home) padFocus.Clear(m_Core.Gaze);
                if (m_State == State.Home || modal)
                {
                    var direction = pad.dpad.left.wasPressedThisFrame ? Vector2.left :
                        pad.dpad.right.wasPressedThisFrame ? Vector2.right :
                        pad.dpad.up.wasPressedThisFrame ? Vector2.up :
                        pad.dpad.down.wasPressedThisFrame ? Vector2.down : Vector2.zero;
                    padFocus.Update(m_Core.Gaze, direction, modal);
                    if (m_Launcher.IsOpen && !m_Quick.IsOpen && !snap.PanelOpen && !pad.leftStickButton.isPressed)
                    {
                        if (pad.leftShoulder.wasPressedThisFrame) m_Launcher.TurnPage(-1);
                        if (pad.rightShoulder.wasPressedThisFrame) m_Launcher.TurnPage(1);
                    }
                }
                if (pad.buttonSouth.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame)
                {
                    if (GazePointer.IsInteractive(m_Core.Gaze.Target))
                    {
                        GazePointer.ConsumeSystemInput();
                        m_Core.Gaze.TryControllerClick();
                    }
                    padFocus.Clear(m_Core.Gaze);
                }
                if (m_State == State.Home || modal)
                {
                    if (pad.buttonEast.wasPressedThisFrame)
                    {
                        padFocus.Clear(m_Core.Gaze);
                        if (snap.PanelOpen) snap.Close();
                        else if (m_Quick.IsOpen) m_Quick.Close();
                        else if (companion.Open) companion.Close();
                        else if (phonePanel.Root) phonePanel.Close();
                        else if (!m_Launcher.TryBack()) GoHome();
                        return;
                    }
                    if (!modal && pad.startButton.wasPressedThisFrame) { Recenter(); return; }

                }
            }
            if (m_State != State.Home || !m_YourRoom)
                return;
            if (!Application.isFocused || m_Core.HandTracker.IsPaused)
            {
                m_LastArTime = Time.unscaledTime;
                return;
            }
            var count = m_Core.Passthrough.DrawnFrames;
            if (count != m_LastArImage)
            {
                m_LastArImage = count;
                m_LastArTime = Time.unscaledTime;
            }
            else if (Time.unscaledTime - m_LastArTime >= 6f)
            {
                Debug.LogWarning("[Shell] No new passthrough frames for six seconds. Restoring 3DoF");
                RestoreHomeCamera();
                ShowHome();
                BBToasts.Show("home", "Room camera unavailable. Back in the penthouse");
            }
        }

        void RestoreHomeCamera()
        {
            desk.Leave();
            m_YourRoom = false;
            m_Core.Apply(new CoreState(false, false, m_HandsOn));
        }
        bool m_Recentering;
        Vector3 m_ZeroCenter;
        float m_ZeroYaw;

        Transform Head => m_Core.Fusion.transform;

        void Start()
        {
            var head = Head;
            m_Launcher = gameObject.AddComponent<BBLauncher>();
            // A function, so the tiles ask HasCategory after the launcher has the catalog.
            m_Launcher.Initialize(m_Core.Demos, TopLevelTiles);
            m_Launcher.Recenter = () => Recenter();
            m_Launcher.ScanHeadset = ScanViewer;
            m_Launcher.ToggleHands = ToggleHands;
            m_Launcher.HandsOn = () => m_HandsOn;

            m_Clock = gameObject.AddComponent<BBClock>();
            m_Clock.Initialize();

            snap = gameObject.AddComponent<ScreenSnap>();
            m_Core.CaptureBusy = () => !snap || snap.Busy;
            snap.Initialize(m_Core);
            companion = gameObject.AddComponent<BBCompanion>();
            companion.Initialize();
            m_Launcher.BuildSide = parent => companion.Side(parent,Head);
            phonePanel = gameObject.AddComponent<BBPhonePanel>();
            m_Launcher.Shortcut = OpenApp;
            m_Quick = gameObject.AddComponent<BBQuickSettings>();
            m_Quick.OpenSide = people => {
                phonePanel.Close();
                float yaw = BBFollow.HeadingOf(Head,m_ZeroYaw);
                companion.Show(people,Head,yaw);
            };
            m_Quick.Initialize(head, GoHome, () => Recenter(), ToggleYourRoom, () => m_YourRoom, ToggleHands, () => m_HandsOn, OpenLessons, snap.Open);
            GazePointer.SystemPanel = ActivePanel;
            PinchRouter.OverlayOpen = () => ActivePanel() != null;

            m_Dock = gameObject.AddComponent<BBDock>();
            m_Dock.Initialize(head, new (string, System.Action)[]
            {
                ("home", GoHome),
                ("apps", ToggleLauncher),
                ("recenter", () => Recenter()),
                ("brightness", OpenQuick),
                ("volume", () => m_Quick.OpenSide(false)),
                ("profile", () => m_Quick.OpenSide(true)),
            });

            desk = gameObject.AddComponent<BBRoomDesk>();
            desk.Initialize(m_Core, m_Launcher, Recenter, OpenQuick, GoHome);
            m_Palm = gameObject.AddComponent<BBPalmMenu>();
            m_Palm.Initialize(m_Core.Fusion, m_Core.HandTracker, () =>
                {
                    var target = m_Core.Gaze.Target;
                    return target && (GazePointer.IsInteractive(target) || target.GetComponentInParent<BBWindow>());
                },
                () =>
                {
                    if (!m_YourRoom) { OpenQuick(); return; }
                    m_Quick.Close();
                    snap.Close();
                    desk.Summon();
                }, () => Recenter());

            gameObject.AddComponent<BBToasts>().Initialize(head);
            BuildLogo();
            BuildCountdown();

            m_Core.Demos.Loaded += OnLoaded;
            m_Core.Demos.LoadFailed += ReportLoadFailure;
            m_Core.Demos.Leaving += () => { m_Quick.Close(); desk.Leave(); };
            if (m_Cursor != null)
                m_Cursor.ActiveChanged += OnHandChanged;
        }

        void ReportLoadFailure(string reason) => BBToasts.Show("apps", reason);

        void OnDestroy()
        {
            if (m_Cursor) m_Cursor.ActiveChanged -= OnHandChanged;
            if (m_Core && m_Core.Demos)
            {
                m_Core.CaptureBusy = null;
                m_Core.Demos.Loaded -= OnLoaded;
                m_Core.Demos.LoadFailed -= ReportLoadFailure;
            }
            if (GazePointer.SystemPanel == ActivePanel)
            {
                if (m_Core) m_Core.ControllerActive = false;
                GazePointer.SystemPanel = null;
                PinchRouter.OverlayOpen = null;
            }
        }

        void OnLoaded(DemoCatalog.Entry entry)
        {
            if (companion) companion.Close();
            if (phonePanel) phonePanel.Close();
            padFocus.Clear(m_Core.Gaze);
            if (m_State == State.Waiting)
            {
                if (entry == null)
                {
                    StartCoroutine(IntroThenHome());
                    return;
                }
                // A direct launch still needs a valid reference for the dock and return Home.
                m_ZeroCenter = Head.position;
                m_ZeroYaw = BBFollow.HeadingOf(Head, 0f);
                m_Dock.PlaceAt(m_ZeroCenter, m_ZeroYaw);
                m_Clock.PlaceAt(m_ZeroCenter, m_ZeroYaw);
            }
            if (entry != null)
            {
                m_State = State.Experience;
                desk.Leave();
                m_YourRoom = false;
                m_Launcher.Close();
                m_Clock.Show(false);
                // The dock stays a glance down away in every experience: Home is always one action off.
                m_Dock.Show(true);
                Debug.Log($"[Shell] Experience: {entry.Title}");
            }
            else if (m_State == State.Experience)
            {
                m_State = State.Home;
                RestoreHomeCamera();
                ShowHome();
                Debug.Log("[Shell] Back home");
            }
        }

        IEnumerator IntroThenHome()
        {
            m_State = State.Intro;
            BBPlace.Around(m_Logo, Head.position, BBFollow.HeadingOf(Head, 0f), 0f, k_LogoDistance);
            // Let the scene's fade-in start first, so the logo forms over the night sky.
            yield return new WaitForSecondsRealtime(0.3f);
            BBFade.Show(m_Logo.gameObject);
            BBSound.Play(BBSound.Event.CountdownGo, m_Logo.position);
            Debug.Log("[Shell] Intro");
            yield return new WaitForSecondsRealtime(k_IntroSeconds);
            BBFade.Hide(m_Logo.gameObject);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Countdown(3);
            m_State = State.Home;
#if DEVELOPMENT_BUILD
            if (Application.identifier == "com.bombayblues.vr.qa" && LaunchOptions.GetInt("qaCinemaReturn", 0) == 1)
            {
                var demos = m_Core.Demos;
                if (!StoreFiles.Ready("cinema"))
                {
                    Debug.LogError("[ReturnQA] Cinema unavailable");
                    yield break;
                }
                bool sustained = LaunchOptions.GetInt("qaSustained", 0) == 1;
                for (int run = 1; run <= (sustained ? 4 : 2); run++)
                {
                    m_Core.Gaze.RequireNewAim();
                    demos.Enter(demos.Catalog.IndexOf("cinema"));
                    yield return new WaitForSecondsRealtime(sustained ? 38 : 14);
                    if (demos.Current?.Id != "cinema" || snap.Busy)
                    {
                        Debug.LogError("[ReturnQA] Unexpected state");
                        yield break;
                    }
                    double exit = Time.realtimeSinceStartupAsDouble;
                    demos.ExitToLobby();
                    while (m_State != State.Home && Time.realtimeSinceStartupAsDouble-exit < 10) yield return null;
                    Debug.Log($"[ReturnQA] run={run} home={m_State == State.Home} exitMs={(Time.realtimeSinceStartupAsDouble-exit)*1000:F1} snapBusy={snap.Busy}");
                    if (m_State != State.Home) yield break;
                    yield return new WaitForSecondsRealtime(2);
                }
                Debug.Log("[ReturnQA] Complete");
                yield break;
            }
            if (Application.identifier == "com.bombayblues.vr.qa" && LaunchOptions.GetInt("qaRoom", 0) == 1)
            {
                SessionLog.KeepTag("[RoomQA]");
                m_Core.Gaze.RequireNewAim();
                ToggleYourRoom();
                yield return new WaitForSecondsRealtime(2f);
                if (desk.Active) desk.ToggleScan();
                Debug.Log($"[RoomQA] toolbar={desk.Active} scan={m_Core.Boundary.FullScan} handsPaused={m_Core.Boundary.PausesHands}");
                float end = Time.unscaledTime + 16f;
                int beforeDraw = BBRoomHand.RenderFrames, beforeHover = BBHandCursor.RoomHoverFrames;
                int peakHands = 0, peakUpward = 0;
                float travel = 0;
                bool horizontal = false;
                bool triedPin = false, located = false;
                while (Time.unscaledTime < end)
                {
                    peakHands = Mathf.Max(peakHands, m_Core.HandTracker.TrackedCount);
                    peakUpward = Mathf.Max(peakUpward,m_Core.Boundary.UpwardSurfaces);
                    travel = Mathf.Max(travel,m_Core.Boundary.ScanTravel);
                    horizontal |= m_Core.Boundary.HorizontalDetection;
                    if (!triedPin && m_Core.Boundary.TrackingRoom && desk.Active)
                    {
                        triedPin = true;
                        desk.TogglePin();
                    }
                    located |= desk.WindowLocated;
                    yield return null;
                }
                Debug.Log($"[RoomQA] horizontal={horizontal} travelCm={Mathf.RoundToInt(travel*100)} peakUpward={peakUpward}");
                Debug.Log($"[RoomQA] markerFrames={BBRoomHand.RenderFrames-beforeDraw} hoverFrames={BBHandCursor.RoomHoverFrames-beforeHover}");
                Debug.Log($"[RoomQA] attemptedPin={triedPin} located={located} needsLight={m_Core.Fusion.NeedsLight}");
                Debug.Log($"[RoomQA] detectorImages={m_Core.HandTracker.ArImageCount} cameraRelative={m_Core.HandTracker.CameraRelativeImages} peakHands={peakHands}");
                Debug.Log($"[RoomQA] active={m_Core.Passthrough.IsOn} frames={m_Core.Passthrough.DrawnFrames} baseline={m_Core.Rig.EyeSeparation} hands={m_Core.HandTracker.TrackedCount}");
                if (desk.Active && m_Core.Boundary.FullScan) desk.ToggleScan();
                Debug.Log($"[RoomQA] tracking={m_Core.Boundary.TrackingRoom} surfaces={m_Core.Boundary.SurfaceCount} scanEnded={!m_Core.Boundary.FullScan}");
                if (m_YourRoom) ToggleYourRoom();
                Debug.Log($"[RoomQA] restored baseline={m_Core.Rig.EyeSeparation}");
                yield break;
            }
            if (Application.identifier == "com.bombayblues.vr.qa" && LaunchOptions.GetInt("qaPad", 0) == 1)
            {
                yield return ReviewPad();
                yield break;
            }
            if (Application.identifier == "com.bombayblues.vr.qa" && LaunchOptions.GetInt("qaHomeSettings", 0) == 1)
            {
                yield return new WaitForSecondsRealtime(.8f);
                if (m_State == State.Home && m_Launcher.IsOpen) m_Launcher.OpenSettings();
            }
            if (Application.identifier == "com.bombayblues.vr.qa" && LaunchOptions.GetInt("qaSnap", 0) == 1)
                snap.Open();
            if (Application.identifier == "com.bombayblues.vr.qa" && LaunchOptions.GetInt("qaStore", 0) == 1)
                yield return ReviewStore();
            if (Application.identifier == "com.bombayblues.vr.qa" && LaunchOptions.GetInt("qaTour", 0) == 1)
                yield return Tour();
#endif
        }

        // "Look straight ahead", counting down from seconds; at Go, recenters and builds Home in front.
        IEnumerator Countdown(int seconds)
        {
            companion.Close();
            phonePanel.Close();
            m_State = State.Countdown;
            m_Recentering = true;
            m_Quick.Close();
            m_Launcher.Close();
            m_Clock.Show(false);
            m_Dock.Show(false);
            m_CountdownLabel.text = seconds > 1 ? "Look straight ahead" : "Recentering: look straight ahead";
            BBFade.Show(m_Countdown.gameObject);
            for (var n = seconds; n >= 1; n--)
            {
                m_CountdownNumber.text = n.ToString();
                BBSound.Play(BBSound.Event.CountdownTick, m_Countdown.position);
                yield return new WaitForSecondsRealtime(1f);
            }
            m_CountdownNumber.text = "Go";
            BBSound.Play(BBSound.Event.CountdownGo, m_Countdown.position);
            m_Core.Fusion.Recenter();
            // HeadPoseFusion applies a 6DoF recenter on its next pose.
            yield return null;
            yield return null;
            var yaw = BBFollow.HeadingOf(Head, 0f);
            m_ZeroCenter = Head.position;
            m_ZeroYaw = yaw;
            m_Clock.PlaceAt(m_ZeroCenter, yaw);
            m_Dock.PlaceAt(m_ZeroCenter, yaw);
            Debug.Log($"[Shell] Zero frame set at heading {yaw:F0}");
            yield return new WaitForSecondsRealtime(0.35f);
            BBFade.Hide(m_Countdown.gameObject);
            if (m_Core.Demos.Current == null)
            {
                m_State = State.Home;
                ShowHome();
            }
            else
            {
                m_State = State.Experience;
            }
            m_Recentering = false;
        }

        public void Recenter()
        {
            padFocus.Clear(m_Core.Gaze);
            if (m_Recentering || m_State == State.Intro || m_State == State.Waiting)
                return;
            StartCoroutine(Countdown(1));
        }

        // Home: the launcher open ahead at the zero frame, the clock and the dock.
        void ShowHome()
        {
            if (m_YourRoom)
            {
                desk.Unpin();
                desk.Summon();
                return;
            }
            m_Launcher.Open(m_ZeroCenter, m_ZeroYaw);
            m_Clock.Show(true);
            m_Dock.Show(true);
        }

        // The hand lessons (design.md 8, step 9), from Quick settings → Gestures.
        void OpenLessons()
        {
            var index = m_Core.Demos.Catalog.IndexOf("hand-lessons");
            if (!StoreFiles.Ready("hand-lessons"))
            {
                BBToasts.Show("apps", "Install Gestures from the Store");
                return;
            }
            if (index >= 0) m_Core.Demos.Enter(index);
        }

        void GoHome()
        {
            companion.Close();
            phonePanel.Close();
            padFocus.Clear(m_Core.Gaze);
            snap.Close();
            m_Quick.Close();
            if (m_Core.Demos.Current != null)
            {
                m_Core.Demos.ExitToLobby();
                return;
            }
            if (m_YourRoom) RestoreHomeCamera();
            ShowHome();
        }

        // The dock's launcher button: opens it where you're looking now, or closes it to the idle room.
        void ToggleLauncher()
        {
            if (m_State != State.Home)
            {
                GoHome();
                return;
            }
            if (m_Launcher.IsOpen)
                m_Launcher.Close();
            else
                m_Launcher.Open(Head.position, BBFollow.HeadingOf(Head, m_ZeroYaw));
        }

        void OpenApp(string name)
        {
            switch (name)
            {
                case "Browser": case "Files": case "Phone apps": case "YouTube":
                    phonePanel.Show(name,Head,()=>m_Launcher.Access("mirror"),()=>m_Launcher.Access("cinema"));
                    break;
                case "Cinema": case "Media": m_Launcher.Access("cinema"); break;
                case "Mirror": m_Launcher.Access("mirror"); break;
                case "Escapes": m_Launcher.OpenCategory("escape","Escapes"); break;
                case "Gestures": m_Launcher.Access("hand-lessons"); break;
                case "ScreenSnap": snap.Open(); break;
                case "Music": m_Quick.OpenSide(false); break;
                case "Friends": m_Quick.OpenSide(true); break;
            }
        }

        BBLauncher.Tile[] TopLevelTiles() => new BBLauncher.Tile[]
        {
            new() { Title = "Library", Open = () => m_Launcher.OpenCategory("+", "Library") },
            new() { Title = "Store", Open = () => m_Launcher.OpenCategory("*", "Store") },
            new() { Title = "Your room", Open = ToggleYourRoom },
            new() { Title = "Settings", Open = m_Launcher.OpenSettings }
        };

        // Your room: Home in passthrough, the penthouse giving way to the camera's view, which needs
        // ARCore's 6DoF; off again puts the penthouse back in 3DoF.
        void ScanViewer()
        {
            if (!m_Viewer || m_Viewer.Scanning) return;
            StartCoroutine(ViewerCamera());
        }

        IEnumerator ViewerCamera()
        {
            // Prevent a dwell click on the hidden Headset button from restarting a scan.
            bool gaze = m_Core.Gaze.enabled;
            m_Core.Gaze.CancelPress();
            m_Core.Gaze.enabled = false;
            var hands = m_Core.HandTracker;
            IHandCameraDevice direct = null;
            Unity.Collections.NativeArray<byte> pixels = default;
            try
            {
                bool shared = Application.platform == RuntimePlatform.Android && !m_Core.State.SixDof;
                m_Viewer.StartScan(shared);
                if (shared && hands.enabled) hands.ViewerFrame += m_Viewer.PhoneFrame;
                long last = 0;
                while (m_Viewer && m_Viewer.Scanning)
                {
                    if (shared && !hands.enabled && Application.isFocused)
                    {
                        direct ??= HandCameraDevices.Create(new Vector2Int(640,480),30);
                        direct.Tick();
                        if (direct.Error != null)
                        {
                            m_Viewer.CancelScan();
                            BBToasts.Show("home","Camera unavailable. Check camera permission and try again.");
                            yield break;
                        }
                        if (direct.TryTakeFrame(ref pixels,last,out int w,out int h,out var stamp,out _,out int rotation))
                        {
                            last = stamp;
                            m_Viewer.PhoneFrame(pixels,w,h,rotation == 180);
                        }
                    }
                    yield return null;
                }
            }
            finally
            {
                if (hands && m_Viewer) hands.ViewerFrame -= m_Viewer.PhoneFrame;
                direct?.Dispose();
                if (pixels.IsCreated) pixels.Dispose();
                if (m_Core && m_Core.Gaze) m_Core.Gaze.enabled = gaze;
                m_LastArTime = Time.unscaledTime;
            }
        }

        void ToggleYourRoom()
        {
            if (m_State != State.Home)
            {
                BBToasts.Show("home", "Open Your room from Home");
                return;
            }
            m_LastArImage = m_Core.Passthrough.DrawnFrames;
            m_LastArTime = Time.unscaledTime;
            if (m_YourRoom)
            {
                RestoreHomeCamera();
                ShowHome();
                return;
            }
            m_YourRoom = true;
            m_Core.Apply(new CoreState(m_YourRoom, m_YourRoom, m_HandsOn));
            m_Quick.Close();
            m_Clock.Show(false);
            m_Dock.Show(false);
            desk.Enter();
            Debug.Log($"[Shell] Your room {(m_YourRoom ? "on" : "off")}");
        }

        // Hands off frees the camera: no hand cursor or 6DoF, and the display goes back to 120 Hz
        // (Android holds 60 Hz while the camera runs). Clicking is then look and hold.
        void ToggleHands()
        {
            m_HandsOn = !m_HandsOn;
            m_LastArTime = Time.unscaledTime;
            var state = m_Core.State;
            m_Core.Apply(new CoreState(state.SixDof, state.Passthrough, m_HandsOn));
            BBToasts.Show(m_HandsOn ? "hand" : "eye",
                m_HandsOn ? "Hands on: point and pinch" : "Hands off: look and hold to click");
            Debug.Log($"[Shell] Hands {(m_HandsOn ? "on" : "off")}");
        }

        void OnHandChanged(bool handIsCursor)
        {
            handLostAt = !handIsCursor && m_HandsOn && m_State == State.Home && !m_PadConnected
                ? Time.unscaledTime : float.PositiveInfinity;
            if (handIsCursor) BBToasts.Dismiss(HandLostNotice);
        }

        void UpdateHandNotice()
        {
            if (!m_HandsOn || m_PadConnected || m_State != State.Home || !Application.isFocused ||
                !m_Cursor || m_Cursor.IsActive)
            {
                handLostAt = float.PositiveInfinity;
                BBToasts.Dismiss(HandLostNotice);
                return;
            }
            if (Time.unscaledTime - handLostAt < .5f) return;
            handLostAt = float.PositiveInfinity;
            BBToasts.Show("hand", HandLostNotice);
        }

        // The wordmark in the display face and the line under it.
        void BuildLogo()
        {
            m_Logo = BB.Canvas("Logo", transform, new Vector2(520f, 160f), k_LogoDistance);
            var name = BB.Text("Name", m_Logo, "Bombay Blues", BBTheme.Type.LargeTitle, new Vector2(0f, 24f), new Vector2(520f, 72f));
            name.fontSize = 60f;
            BB.Text("Line", m_Logo, "Your phone, all around you", BBTheme.Type.Body, new Vector2(0f, -36f), new Vector2(520f, 28f),
                BBTheme.AccentText);
            m_Logo.gameObject.SetActive(false);
        }

        void BuildCountdown()
        {
            m_Countdown = BB.Canvas("Countdown", transform, new Vector2(360f, 220f), k_LogoDistance);
            m_CountdownLabel = BB.Text("Label", m_Countdown, "Look straight ahead", BBTheme.Type.Title2, new Vector2(0f, 64f),
                new Vector2(360f, 32f));
            m_CountdownNumber = BB.Text("Number", m_Countdown, "3", BBTheme.Type.LargeTitle, new Vector2(0f, -24f), new Vector2(200f, 120f));
            m_CountdownNumber.fontSize = 96f;
            m_Countdown.gameObject.SetActive(false);
        }

        // The countdown stays straight ahead of the eyes, wherever they look, until Go.
#if DEVELOPMENT_BUILD
        // Explicit device smoke tour. Only visit loaded scenes, never approve permissions or play media.
        // QA-only input follows the normal Input System update loop, including held frames.
        IEnumerator ReviewPad()
        {
            if (Gamepad.current != null || !StoreFiles.Ready("cinema"))
            {
                Debug.LogWarning("[PadQA] Requires installed Cinema and no physical gamepad");
                yield break;
            }
            var demos = m_Core.Demos;
            var pad = InputSystem.AddDevice<Gamepad>();
            IEnumerator Send(GamepadState state, float seconds = .15f)
            {
                InputSystem.QueueStateEvent(pad, state);
                yield return null;
                yield return new WaitForSecondsRealtime(seconds);
            }
            var back = new GamepadState().WithButton(GamepadButton.East);
            var select = new GamepadState().WithButton(GamepadButton.Select);
            var stick = new GamepadState().WithButton(GamepadButton.LeftStick);
            try
            {
                yield return Send(default);
                if (m_PadConnected) { Debug.LogError("[PadQA] Idle pad stole input"); yield break; }
                yield return Send(stick);
                if (!m_PadConnected) { Debug.LogError("[PadQA] Detection failed"); yield break; }
                demos.Enter(demos.Catalog.IndexOf("cinema"));
                float deadline = Time.realtimeSinceStartup + 20;
                while (m_State != State.Experience && Time.realtimeSinceStartup < deadline) yield return null;
                yield return new WaitForSecondsRealtime(2);
                if (demos.Current?.Id != "cinema") { Debug.LogError("[PadQA] Cinema entry failed"); yield break; }
                yield return Send(select, 1.25f);
                yield return Send(default, .45f);
                if (!m_Quick.IsOpen) { Debug.LogError("[PadQA] Long Select failed"); yield break; }
                yield return Send(back);
                yield return Send(default, .35f);
                if (ActivePanel() || demos.Current?.Id != "cinema") { Debug.LogError("[PadQA] Quick Back failed"); yield break; }
                Debug.Log("[PadQA] Quick Back stayed in Cinema");
                yield return Send(stick, .35f);
                yield return Send(stick.WithButton(GamepadButton.RightShoulder));
                yield return Send(default, .45f);
                if (!snap.PanelOpen) { Debug.LogError("[PadQA] ScreenSnap shortcut failed"); yield break; }
                yield return Send(back);
                yield return Send(default, .45f);
                if (ActivePanel() || demos.Current?.Id != "cinema") { Debug.LogError("[PadQA] ScreenSnap Back failed"); yield break; }
                Debug.Log("[PadQA] ScreenSnap Back stayed in Cinema");
                yield return Send(select);
                yield return Send(default, 2);
                if (m_State != State.Home || demos.Current != null) { Debug.LogError("[PadQA] Short Select failed"); yield break; }
            }
            finally { InputSystem.RemoveDevice(pad); }
            yield return new WaitForSecondsRealtime(.4f);
            if (m_PadConnected || !m_Core.HandTracker.enabled) Debug.LogError("[PadQA] Disconnect failed");
            else Debug.Log("[PadQA] Returned Home and disconnected");
            yield return new WaitForSecondsRealtime(6);
            if (m_State != State.Home) Debug.LogError("[PadQA] Idle Home failed");
            else Debug.Log("[PadQA] Idle Home checked");
        }

        IEnumerator ReviewStore()
        {
            var demos=m_Core.Demos;
            // Check the full itinerary before starting the clock. A missing
            // Cinema receipt must never turn a cross-scene trial into Beach only.
            bool cross = LaunchOptions.GetInt("qaCross",0)==1;
            if (cross && !StoreFiles.Ready("cinema"))
            {
                if (LaunchOptions.GetInt("qaInstallCinema",0)==1)
                {
                    Debug.Log("[StoreQA] Requesting Cinema from signed catalogue");
                    StoreFiles.Request("cinema","install");
                    float limit = Time.unscaledTime + 90;
                    while (!StoreFiles.Ready("cinema") && Time.unscaledTime < limit)
                    {
                        yield return new WaitForSecondsRealtime(.5f);
                        var status = StoreFiles.Request("cinema");
                        if (status.state == "failed" || status.state == "incompatible") break;
                    }
                }
                if (!StoreFiles.Ready("cinema"))
                {
                    Debug.LogError("[StoreQA] Install failed cinema. Run --cross online first.");
                    yield break;
                }
            }
            foreach(string id in new[]{"escape-beach","mirror"})
            {
                var state=StoreFiles.Request(id);
                Debug.Log($"[StoreQA] {id} {state.state} {state.message}");
                if(!state.Installed)
                {
                    StoreFiles.Request(id,"install");
                    float deadline=Time.unscaledTime+90;
                    while(!StoreFiles.Ready(id) && Time.unscaledTime<deadline)
                        yield return new WaitForSecondsRealtime(.5f);
                }
                if(!StoreFiles.Ready(id)) {Debug.LogError("[StoreQA] Install failed "+id);yield break;}
                demos.Enter(demos.Catalog.IndexOf(id));
                yield return new WaitForSecondsRealtime(5);
                if(demos.Current?.Id!=id){Debug.LogError("[StoreQA] Entry failed "+id);yield break;}
                if(id=="mirror")
                {
                    Debug.Log("[StoreQA] Mirror ready for manual consent");
                    yield break;
                }
                bool pan = LaunchOptions.GetInt("qaPan",0)==1;
                try
                {
                    if (pan)
                    {
                        Debug.Log("[StoreQA] Off-headset camera sweep, physical tracking disabled for Beach capture");
                        GyroHeadTracker.QaPanStart = Time.unscaledTime;
                        yield return new WaitForSecondsRealtime(.5f);
                    }
                    snap.Begin(0);
                    yield return new WaitForSecondsRealtime(2);
                    int duration = LaunchOptions.GetInt("qaDuration",30);
                    snap.TestVideo(duration == 120 || duration == 60 ? duration : 30);
                    yield return new WaitForSecondsRealtime(1);
                    if (cross)
                    {
                        yield return new WaitForSecondsRealtime(4);
                        demos.ExitToLobby();
                        yield return new WaitForSecondsRealtime(4);
                        demos.Enter(demos.Catalog.IndexOf("cinema"));
                        yield return new WaitForSecondsRealtime(12);
                        demos.ExitToLobby();
                    }
                    while(snap.Busy)yield return null;
                }
                finally { if (pan) GyroHeadTracker.QaPanStart = null; }
                demos.ExitToLobby();
                yield return new WaitForSecondsRealtime(4);
            }
        }

        IEnumerator Tour()
        {
            yield return new WaitForSecondsRealtime(5f);
            var demos = m_Core.Demos;
            foreach (var entry in demos.Catalog.Demos)
            {
                demos.Enter(entry);
                var deadline = Time.realtimeSinceStartup + 25f;
                while (m_State != State.Experience && Time.realtimeSinceStartup < deadline) yield return null;
                if (m_State != State.Experience || demos.Current != entry)
                {
                    Debug.LogError($"[Tour] Entry failed {entry.Id}");
                    yield break;
                }
                yield return new WaitForSecondsRealtime(2f);
                Debug.Log($"[Tour] View {entry.Id}");
                yield return new WaitForSecondsRealtime(entry.Id == "cinema" ? 21f : 5f);
                if (demos.Current != null) demos.ExitToLobby();
                deadline = Time.realtimeSinceStartup + 25f;
                while (m_State != State.Home && Time.realtimeSinceStartup < deadline) yield return null;
                if (m_State != State.Home)
                {
                    Debug.LogError($"[Tour] Home failed {entry.Id}");
                    yield break;
                }
                yield return new WaitForSecondsRealtime(1.5f);
            }
            Debug.Log("[Tour] Complete");
        }
#endif

        void LateUpdate()
        {
            UpdateHandNotice();
            if (companion && m_Core && m_Core.Demos)
            {
                var id = m_Core.Demos.Current?.Id;
                bool home = m_State is State.Intro or State.Home or State.Countdown && id == null;
                bool menu = home || id == "hand-lessons" || BBSound.MediaMenu;
                companion.Mix(menu && !phonePanel.Root, m_YourRoom || m_Quick.IsOpen || !home || snap.PanelOpen,
                    m_Core.Gaze.TrialInputBlocked || snap.Busy || (!menu && id != null));
            }
            if (m_Core && m_Core.Gaze)
                m_Core.Gaze.Dwell((m_State == State.Home || m_State == State.Experience) &&
                    Application.isFocused && !m_HandsOn && !m_PadConnected && (!m_Cursor || !m_Cursor.IsActive));
            if (m_Countdown != null && m_Countdown.gameObject.activeSelf && m_State == State.Countdown)
                BBPlace.Around(m_Countdown, Head.position, BBFollow.HeadingOf(Head, 0f), -Mathf.DeltaAngle(0f, Head.eulerAngles.x), k_LogoDistance);
        }
    }
}
