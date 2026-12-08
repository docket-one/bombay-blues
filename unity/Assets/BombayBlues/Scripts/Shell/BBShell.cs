using System.Collections;
using BombayBlues.Input;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using TMPro;
using UnityEngine;

namespace BombayBlues.Shell
{
    // Bombay Blues' shell: one state machine for what the user sees (plan M1).
    //   Intro      the logo over Bombay Night, once the home scene has loaded under the fade;
    //   Countdown  "Look straight ahead" 3-2-1: at Go, forward becomes the zero frame (HeadPoseFusion
    //              recenters) and Home builds in there;
    //   Home       the two world-locked windows and the dock;
    //   Experience something from the Library is open; Home and the dock step aside.
    // Recenter (palm hold, quick settings, Settings page) re-runs a 1 s version and rebuilds Home at
    // the new forward. The hand is the cursor (BBHandCursor); when it isn't seen, a toast says to look
    // and tap. Logs [Shell].
    public class BBShell : MonoBehaviour
    {
        const float k_LogoDistance = 1.75f;
        const float k_IntroSeconds = 2.2f;

        [SerializeField] CoreServices m_Core;
        [SerializeField] BBHandCursor m_Cursor;
        [SerializeField] PinchSensor m_Sensor;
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
        BBHome m_Home;
        BBDock m_Dock;
        BBQuickSettings m_Quick;
        BBPalmMenu m_Palm;
        RectTransform m_Logo;
        RectTransform m_Countdown;
        TMP_Text m_CountdownNumber;
        TMP_Text m_CountdownLabel;
        bool m_HandsOn = true;
        bool m_Recentering;

        Transform Head => m_Core.Fusion.transform;

        void Start()
        {
            var head = Head;
            m_Home = gameObject.AddComponent<BBHome>();
            m_Home.Initialize(m_Core.Demos);
            m_Home.RecenterRequested += () => Recenter();
            m_Home.HeadsetSetupRequested += () => { if (m_Viewer != null) m_Viewer.StartScan(); };

            m_Quick = gameObject.AddComponent<BBQuickSettings>();
            m_Quick.Initialize(head, GoHome, () => Recenter(), TogglePeek, () => m_Core.Passthrough.IsOn, ToggleHands, () => m_HandsOn);
            PinchRouter.OverlayOpen = () => m_Quick.IsOpen;

            m_Dock = gameObject.AddComponent<BBDock>();
            m_Dock.Initialize(head, new (string, System.Action)[]
            {
                ("home", GoHome),
                ("apps", () => m_Home.ShowPage(BBHome.Page.Library)),
                ("explore", () => m_Home.ShowPage(BBHome.Page.Explore)),
                ("tune", () => m_Quick.Open()),
            });

            m_Palm = gameObject.AddComponent<BBPalmMenu>();
            m_Palm.Initialize(m_Core.Fusion, m_Core.HandTracker, m_Sensor, () => m_Quick.Open(), () => Recenter());

            gameObject.AddComponent<BBToasts>().Initialize(head);
            BuildLogo();
            BuildCountdown();

            m_Core.Demos.Loaded += OnLoaded;
            m_Core.Demos.Leaving += () => m_Quick.Close();
            if (m_Cursor != null)
                m_Cursor.ActiveChanged += OnHandChanged;
        }

        void OnDestroy()
        {
            PinchRouter.OverlayOpen = null;
        }

        void OnLoaded(DemoCatalog.Entry entry)
        {
            if (m_State == State.Waiting)
            {
                if (entry == null)
                    StartCoroutine(IntroThenHome());
                return;
            }
            if (entry != null)
            {
                m_State = State.Experience;
                m_Home.Hide();
                m_Dock.Show(false);
                Debug.Log($"[Shell] Experience: {entry.Title}");
            }
            else if (m_State == State.Experience)
            {
                m_State = State.Home;
                m_Home.Show(reveal: true);
                m_Dock.Show(true);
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
        }

        // "Look straight ahead", counting down from seconds; at Go, recenters and builds Home in front.
        IEnumerator Countdown(int seconds)
        {
            m_State = State.Countdown;
            m_Recentering = true;
            m_Quick.Close();
            m_Home.Hide();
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
            BBHandCursor.ZeroYaw = yaw;
            m_Home.PlaceAt(Head.position, yaw);
            m_Dock.PlaceAt(Head.position, yaw);
            Debug.Log($"[Shell] Zero frame set at heading {yaw:F0}");
            yield return new WaitForSecondsRealtime(0.35f);
            BBFade.Hide(m_Countdown.gameObject);
            if (m_Core.Demos.Current == null)
            {
                m_Home.Show(reveal: true);
                m_Dock.Show(true);
                m_State = State.Home;
            }
            else
            {
                m_State = State.Experience;
            }
            m_Recentering = false;
        }

        public void Recenter()
        {
            if (m_Recentering || m_State == State.Intro || m_State == State.Waiting)
                return;
            StartCoroutine(Countdown(1));
        }

        void GoHome()
        {
            m_Quick.Close();
            if (m_Core.Demos.Current != null)
            {
                m_Core.Demos.ExitToLobby();
                return;
            }
            m_Home.ShowPage(BBHome.Page.Library);
            m_Home.Show(reveal: false);
        }

        void TogglePeek() => m_Core.Passthrough.Toggle();

        // Hands off frees the camera: no hand cursor or 6DoF, and the display goes back to 120 Hz
        // (Android holds 60 Hz while the camera runs). Clicking is then look and tap.
        void ToggleHands()
        {
            m_HandsOn = !m_HandsOn;
            m_Core.PinchInput.SetOn(m_HandsOn);
            m_Core.Apply(new CoreState(m_HandsOn, false, m_HandsOn));
            BBToasts.Show(m_HandsOn ? "back_hand" : "touch_app",
                m_HandsOn ? "Hands on: point and pinch" : "Hands off: look and tap to click, at 120 Hz");
            Debug.Log($"[Shell] Hands {(m_HandsOn ? "on" : "off")}");
        }

        void OnHandChanged(bool handIsCursor)
        {
            if (!handIsCursor && m_HandsOn && m_State == State.Home)
                BBToasts.Show("back_hand", "Hand not seen: raise it in front of you, or look and tap");
        }

        // The wordmark and line, until Codex's logo replaces the type (design/brand).
        void BuildLogo()
        {
            m_Logo = BB.Canvas("Logo", transform, new Vector2(520f, 160f), k_LogoDistance);
            var name = BB.Text("Name", m_Logo, "Bombay Blues", BBTheme.Type.HeadlineSmall, new Vector2(0f, 24f), new Vector2(520f, 72f));
            name.fontSize = 52f;
            name.characterSpacing = -2f;
            BB.Text("Line", m_Logo, "Your phone, all around you", BBTheme.Type.BodyLarge, new Vector2(0f, -36f), new Vector2(520f, 28f),
                BBTheme.AccentText);
            m_Logo.gameObject.SetActive(false);
        }

        void BuildCountdown()
        {
            m_Countdown = BB.Canvas("Countdown", transform, new Vector2(360f, 220f), k_LogoDistance);
            m_CountdownLabel = BB.Text("Label", m_Countdown, "Look straight ahead", BBTheme.Type.TitleLarge, new Vector2(0f, 64f),
                new Vector2(360f, 32f));
            m_CountdownNumber = BB.Text("Number", m_Countdown, "3", BBTheme.Type.HeadlineSmall, new Vector2(0f, -24f), new Vector2(200f, 120f));
            m_CountdownNumber.fontSize = 96f;
            m_Countdown.gameObject.SetActive(false);
        }

        // The countdown stays straight ahead of the eyes, wherever they look, until Go.
        void LateUpdate()
        {
            if (m_Countdown != null && m_Countdown.gameObject.activeSelf && m_State == State.Countdown)
                BBPlace.Around(m_Countdown, Head.position, BBFollow.HeadingOf(Head, 0f), -Mathf.DeltaAngle(0f, Head.eulerAngles.x), k_LogoDistance);
        }
    }
}
