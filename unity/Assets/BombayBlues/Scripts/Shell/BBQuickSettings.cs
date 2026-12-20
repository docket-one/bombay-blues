using BombayBlues.UI;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;

namespace BombayBlues.Shell
{
    // Quick settings (plan M1 31-35): an overlay at 1.25 m, nearer than the windows so it never cuts
    // through them, opened in front of the user by the palm menu or the dock. Home and Recenter first
    // (the home invariant: both always one deliberate action away), then the switches: hands, interface
    // sounds and Your room (see your room through the camera), Gestures (the hand lessons, design.md 8),
    // and the battery. Logs [Quick].
    public class BBQuickSettings : MonoBehaviour
    {
        const float k_Distance = BBTheme.k_OverlayDistance;
        const float k_Pitch = -8f;
        static readonly Vector2 k_Size = new(360f, 544f);
        public System.Action<bool> OpenSide;
        const float k_Padding = 16f;

        Transform m_Head;
        RectTransform m_Canvas;
        TMP_Text m_SoundsState;
        TMP_Text m_PeekState;
        TMP_Text m_HandsState;
        BBButton m_Motion;
        TMP_Text m_Status;
        System.Func<bool> m_PeekOn;
        System.Func<bool> m_HandsOn;

        public Transform PanelRoot => m_Canvas;
        public bool IsOpen => m_Canvas != null && BBFade.IsShown(m_Canvas.gameObject);

        public void Initialize(Transform head, System.Action home, System.Action recenter, System.Action togglePeek, System.Func<bool> peekOn,
            System.Action toggleHands, System.Func<bool> handsOn, System.Action gestures, System.Action capture)
        {
            m_Head = head;
            m_PeekOn = peekOn;
            m_HandsOn = handsOn;
            m_Canvas = BB.Canvas("Quick Settings", transform, k_Size, k_Distance, BBTheme.Surface, BBTheme.k_ShapeDialog);
            m_Canvas.gameObject.AddComponent<GazeCanvas>();
            m_Canvas.gameObject.AddComponent<BBWindow>();
            var top = k_Size.y / 2f - 32f;
            BB.Text("Title", m_Canvas, "Quick settings", BBTheme.Type.Headline, new Vector2(-k_Size.x / 2f + k_Padding + 80f, top),
                new Vector2(160f, 28f), alignment: TextAlignmentOptions.Left);
            BB.IconButton("Close", m_Canvas, "close", BBButton.Variant.Text, new Vector2(k_Size.x / 2f - k_Padding - 28f, top), Close);

            var y = top - 64f;
            BB.Button("Home", m_Canvas, "Home", BBButton.Variant.Filled, new Vector2(-84f, y), () => { Close(); home(); }, "home", 156f);
            BB.Button("Recenter", m_Canvas, "Recenter", BBButton.Variant.Tonal, new Vector2(84f, y), () => { Close(); recenter(); },
                "recenter", 156f);

            y -= 66f;
            m_HandsState = Switch("Hands", "hand", new Vector2(-112f, y), () => { toggleHands(); Refresh(); });
            m_SoundsState = Switch("Sounds", "volume", new Vector2(0f, y), () =>
            {
                BBSound.Enabled = !BBSound.Enabled;
                BBSound.Play(BBSound.Enabled ? BBSound.Event.ToggleOn : BBSound.Event.ToggleOff);
                Refresh();
            });
            m_PeekState = Switch("Your room", "room", new Vector2(112f, y), () => { togglePeek(); Refresh(); });

            y -= 104f;
            BB.Button("Gestures", m_Canvas, "Show me the gestures", BBButton.Variant.Tonal, new Vector2(0f, y), () => { Close(); gestures(); },
                "hand", 320f);

            m_Motion = BB.Button("Motion", m_Canvas, "Reduce motion", BBButton.Variant.Tonal, new Vector2(0f, y - 64f), () =>
            {
                BBFade.SetReducedMotion(!BBFade.ReduceMotion);
                Refresh();
            }, null, 320f);
            BB.Button("ScreenSnap", m_Canvas, "ScreenSnap", BBButton.Variant.Filled, new Vector2(0,y-128f),
                () => { Close(); capture(); }, width: 320f);
            BB.Button("Music", m_Canvas, "Music", BBButton.Variant.Tonal, new Vector2(-84,y-192),
                () => { Close(); OpenSide?.Invoke(false); }, width:156f);
            BB.Button("Friends", m_Canvas, "Friends", BBButton.Variant.Tonal, new Vector2(84,y-192),
                () => { Close(); OpenSide?.Invoke(true); }, width:156f);
            m_Status = BB.Text("Status", m_Canvas, "", BBTheme.Type.Caption, new Vector2(0f, -k_Size.y / 2f + 28f),
                new Vector2(k_Size.x - 2f * k_Padding, 22f), BBTheme.OnSurfaceVariant);
            m_Canvas.gameObject.SetActive(false);
        }

        // A switch tile: an icon button over its name and state.
        TMP_Text Switch(string label, string icon, Vector2 position, UnityEngine.Events.UnityAction toggle)
        {
            BB.IconButton(label, m_Canvas, icon, BBButton.Variant.Tonal, position + new Vector2(0f, 14f), toggle);
            BB.Text(label + " Label", m_Canvas, label, BBTheme.Type.Callout, position + new Vector2(0f, -28f), new Vector2(104f, 20f));
            return BB.Text(label + " State", m_Canvas, "", BBTheme.Type.Caption, position + new Vector2(0f, -48f), new Vector2(104f, 20f),
                BBTheme.OnSurfaceVariant);
        }

        public void Open()
        {
            BBPlace.Around(m_Canvas, m_Head.position, BBFollow.HeadingOf(m_Head, 0f), k_Pitch, k_Distance);
            Refresh();
            BBFade.Show(m_Canvas.gameObject);
            Debug.Log("[Quick] Opened");
        }

        public void Close()
        {
            if (!IsOpen)
                return;
            GazePointer.ConsumeSystemInput();
            BBFade.Hide(m_Canvas.gameObject);
            Debug.Log("[Quick] Closed");
        }

        void Refresh()
        {
            m_Motion.Text = BBFade.ReduceMotion ? "Reduce motion · On" : "Reduce motion · Off";
            m_SoundsState.text = BBSound.Enabled ? "On" : "Off";
            m_PeekState.text = m_PeekOn() ? "On" : "Off";
            m_HandsState.text = m_HandsOn() ? "On" : "Off";
            var level = SystemInfo.batteryLevel;
            var battery = level >= 0f ? $"Battery {Mathf.RoundToInt(level * 100f)}%" : "Battery unknown";
            m_Status.text = $"{battery}  ·  {System.DateTime.Now:HH:mm}";
        }
    }
}
