using BombayBlues.UI;
using TMPro;
using UnityEngine;

namespace BombayBlues.Shell
{
    // The toast lane (design.md 3.3): short notices top-centre of the current view, 12 degrees up at
    // 1.25 m, following the view lazily so a notice is never behind the user. One at a time; a new one
    // replaces the old. Arrives with the bubble sound. Logs [Toast].
    public class BBToasts : MonoBehaviour
    {
        const float k_Distance = 1.25f;
        const float k_Pitch = 12f;
        const float k_DeadZone = 20f;
        const float k_Seconds = 3.5f;
        static readonly Vector2 k_Size = new(400f, 56f);

        static BBToasts s_Instance;

        Transform m_Head;
        RectTransform m_Canvas;
        UnityEngine.UI.Image m_Icon;
        TextMeshProUGUI m_Text;
        float m_Yaw;
        bool m_Following;
        float m_Speed;
        float m_HideAt;

        public static void Show(string icon, string text)
        {
            if (s_Instance != null)
                s_Instance.ShowToast(icon, text);
        }

        public static void Dismiss(string text)
        {
            if (!s_Instance || !s_Instance.m_Text || s_Instance.m_Text.text != text) return;
            s_Instance.m_Text.text = "";
            BBFade.Hide(s_Instance.m_Canvas.gameObject);
        }

        public void Initialize(Transform head)
        {
            m_Head = head;
            s_Instance = this;
            m_Canvas = BB.Canvas("Toast", transform, k_Size, k_Distance, BBTheme.SecondaryContainer, BBTheme.k_ShapeFull);
            m_Icon = BB.Icon("Icon", m_Canvas, "bell", 22f, new Vector2(-k_Size.x / 2f + 32f, 0f), BBTheme.AccentText);
            m_Text = BB.Text("Text", m_Canvas, "", BBTheme.Type.Body, new Vector2(16f, 0f), new Vector2(k_Size.x - 88f, 40f),
                alignment: TextAlignmentOptions.Left);
            foreach(var part in m_Canvas.GetComponentsInChildren<Transform>(true)) part.gameObject.layer=5;
            m_Canvas.gameObject.SetActive(false);
        }

        void ShowToast(string icon, string text)
        {
            m_Icon.sprite = BBIcons.Get(icon);
            m_Text.text = text;
            m_Yaw = BBFollow.HeadingOf(m_Head, m_Yaw);
            m_Following = false;
            Place();
            BBFade.Show(m_Canvas.gameObject);
            BBSound.Play(BBSound.Event.Notification, m_Canvas.position);
            m_HideAt = Time.unscaledTime + k_Seconds;
            Debug.Log($"[Toast] {text}");
        }

        void LateUpdate()
        {
            if (m_Canvas == null || !BBFade.IsShown(m_Canvas.gameObject))
                return;
            if (Time.unscaledTime >= m_HideAt)
            {
                BBFade.Hide(m_Canvas.gameObject);
                return;
            }
            m_Yaw = BBFollow.Yaw(m_Yaw, BBFollow.HeadingOf(m_Head, m_Yaw), k_DeadZone, ref m_Following, ref m_Speed,
                Time.unscaledDeltaTime);
            Place();
        }

        void Place() => BBPlace.Around(m_Canvas, m_Head.position, m_Yaw, k_Pitch, k_Distance);
    }
}
