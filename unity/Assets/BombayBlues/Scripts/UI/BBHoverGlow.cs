using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BombayBlues.UI
{
    // A launcher tile's amber glow (design/tokens.json accent.glow): a rim just outside the tile that eases
    // in while the cursor is on it and out after, 150 ms each way (design.md 7.2: hover). Sits on the
    // button's root, which gets the pointer's enter and exit.
    public class BBHoverGlow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        const float k_Seconds = 0.15f;

        [SerializeField] Selectable m_Selectable;
        [SerializeField] Image m_Rim;

        Color m_Color;
        float m_Now;
        bool m_Hovered;

        public void Initialize(Selectable selectable, Image rim)
        {
            m_Selectable = selectable;
            m_Rim = rim;
            m_Color = rim.color;
            Apply();
        }

        public void OnPointerEnter(PointerEventData eventData) => m_Hovered = true;

        public void OnPointerExit(PointerEventData eventData) => m_Hovered = false;

        void OnDisable()
        {
            m_Hovered = false;
            m_Now = 0f;
            Apply();
        }

        void Update()
        {
            var target = m_Hovered && (m_Selectable == null || m_Selectable.interactable) ? 1f : 0f;
            if (Mathf.Approximately(m_Now, target))
                return;
            m_Now = Mathf.MoveTowards(m_Now, target, Time.unscaledDeltaTime / k_Seconds);
            Apply();
        }

        void Apply()
        {
            if (m_Rim != null)
                m_Rim.color = new Color(m_Color.r, m_Color.g, m_Color.b, m_Color.a * m_Now);
        }
    }
}
