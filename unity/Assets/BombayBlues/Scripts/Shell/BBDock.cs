using BombayBlues.UI;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;

namespace BombayBlues.Shell
{
    // The dock (design.md 3.3): a thin glass pill 26 degrees below eye level at 1.1 m, always there when
    // you glance down. It follows your heading lazily, only once you've looked more than k_DeadZone
    // away for a moment, so it never swims while you look around. Home · Launcher · Recenter · Quick
    // controls, music, friends, time and battery.
    public class BBDock : MonoBehaviour
    {
        const float k_Distance = 1.1f;
        const float k_Pitch = -26f;
        const float k_DeadZone = 30f;
        const float k_Button = 56f;
        const float k_Gap = 8f;
        const float k_Padding = 12f;
        const float k_StatusWidth = 112f;

        Transform m_Head;
        RectTransform m_Canvas;
        TextMeshProUGUI m_Clock;
        TextMeshProUGUI m_Battery;
        float m_Yaw;
        bool m_Following;
        float m_Speed;
        float m_NextStatus;

        public void Initialize(Transform head, (string icon, System.Action action)[] buttons)
        {
            m_Head = head;
            var width = k_Padding * 2f + buttons.Length * k_Button + (buttons.Length - 1) * k_Gap + k_Gap * 2f + k_StatusWidth;
            m_Canvas = BB.Canvas("Dock", transform, new Vector2(width, k_Button + k_Padding), k_Distance, new Color(.055f,.085f,.135f,.96f),
                BBTheme.k_ShapeFull);
            m_Canvas.gameObject.AddComponent<GazeCanvas>();
            var x = -width / 2f + k_Padding + k_Button / 2f;
            foreach (var (icon, action) in buttons)
            {
                var act = action;
                BB.IconButton(icon, m_Canvas, icon, BBButton.Variant.Text, new Vector2(x, 0f), () => act());
                x += k_Button + k_Gap;
            }
            var statusX = width / 2f - k_Padding - k_StatusWidth / 2f;
            BB.Surface("Divider", m_Canvas, new Vector2(statusX - k_StatusWidth / 2f - k_Gap, 0f), new Vector2(1f, 32f),
                BBTheme.OutlineVariant, 0f);
            m_Clock = BB.Text("Clock", m_Canvas, "", BBTheme.Type.Callout, new Vector2(statusX - 24f, 0f), new Vector2(60f, 24f));
            m_Battery = BB.Text("Battery", m_Canvas, "", BBTheme.Type.Caption, new Vector2(statusX + 32f, 0f), new Vector2(52f, 24f),
                BBTheme.OnSurfaceVariant);
            m_Clock.fontStyle = FontStyles.Normal;
            RefreshStatus();
            foreach(var item in m_Canvas.GetComponentsInChildren<Transform>(true)) item.gameObject.layer=5;
            m_Canvas.gameObject.SetActive(false);
        }

        public void PlaceAt(Vector3 center, float yaw)
        {
            m_Yaw = yaw;
            m_Following = false;
            BBPlace.Around(m_Canvas, center, m_Yaw, k_Pitch, k_Distance);
        }

        public void Show(bool shown) => BBFade.SetShown(m_Canvas.gameObject, shown);

        void LateUpdate()
        {
            if (m_Canvas == null || !m_Canvas.gameObject.activeSelf)
                return;
            m_Yaw = BBFollow.Yaw(m_Yaw, BBFollow.HeadingOf(m_Head, m_Yaw), k_DeadZone, ref m_Following, ref m_Speed,
                Time.unscaledDeltaTime);
            BBPlace.Around(m_Canvas, m_Head.position, m_Yaw, k_Pitch, k_Distance);
            if (Time.unscaledTime < m_NextStatus)
                return;
            m_NextStatus = Time.unscaledTime + 5f;
            RefreshStatus();
        }

        void RefreshStatus()
        {
            m_Clock.text = System.DateTime.Now.ToString("HH:mm");
            var level = SystemInfo.batteryLevel;
            m_Battery.text = level >= 0f ? $"{Mathf.RoundToInt(level * 100f)}%" : "";
        }
    }
}
