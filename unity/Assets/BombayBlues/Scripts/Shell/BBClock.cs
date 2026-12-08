using BombayBlues.UI;
using TMPro;
using UnityEngine;

namespace BombayBlues.Shell
{
    // The clock (Bible V3 BB-01, design.md 3.3): the time in the display face and the date under it, on
    // thin glass up and to the right of forward (28 degrees right, 14 up, 2.6 m), world-locked at the zero
    // frame like a clock on the penthouse wall. Weather is left out: it needs a network service, and a
    // made-up forecast would break design.md 1.1 (no fake features).
    public class BBClock : MonoBehaviour
    {
        const float k_Distance = 2.6f;
        const float k_Yaw = 28f;
        const float k_Pitch = 14f;
        static readonly Vector2 k_Size = new(240f, 116f);

        RectTransform m_Canvas;
        TMP_Text m_Time;
        TMP_Text m_Date;
        int m_Minute = -1;

        public void Initialize()
        {
            m_Canvas = BB.Canvas("Clock", transform, k_Size, k_Distance, BBTheme.SecondaryContainer, BBTheme.k_ShapeLarge);
            m_Time = BB.Text("Time", m_Canvas, "", BBTheme.Type.LargeTitle, new Vector2(0f, 14f), new Vector2(k_Size.x - 24f, 64f));
            m_Time.fontSize = 56f;
            m_Date = BB.Text("Date", m_Canvas, "", BBTheme.Type.Callout, new Vector2(0f, -36f), new Vector2(k_Size.x - 24f, 22f),
                BBTheme.OnSurfaceVariant);
            m_Canvas.gameObject.SetActive(false);
        }

        public void PlaceAt(Vector3 center, float yaw) => BBPlace.Around(m_Canvas, center, yaw + k_Yaw, k_Pitch, k_Distance);

        public void Show(bool shown) => BBFade.SetShown(m_Canvas.gameObject, shown);

        void Update()
        {
            var now = System.DateTime.Now;
            if (now.Minute == m_Minute || m_Canvas == null)
                return;
            m_Minute = now.Minute;
            m_Time.text = now.ToString("HH:mm");
            m_Date.text = now.ToString("dddd, d MMMM");
        }
    }
}
