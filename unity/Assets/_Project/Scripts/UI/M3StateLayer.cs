using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CardboardXR.UI
{
    // Material's state layer: a wash of the content color over an interactive element, 8% while
    // hovered and 10% while pressed, eased in and out. Gaze is how this app hovers, so it's what says
    // "this can be clicked". Works with the gaze pointer's events as with any pointer's, and stays off
    // while the element can't be used. Goes on the element, with its overlay image as a child.
    public class M3StateLayer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        // Most of the way to a new opacity in this long, in seconds.
        const float k_EaseSeconds = 0.06f;

        [SerializeField] Image m_Layer;
        [SerializeField] Selectable m_Selectable;
        [SerializeField] Color m_Color = Color.white;
        [Tooltip("Rises toward the viewer while hovered (docs/design.md 3.4).")]
        [SerializeField] bool m_Lift = true;
        [Tooltip("Dips to 0.96 while pressed. Off for wide rows, which only change color.")]
        [SerializeField] bool m_PressScale = true;

        // Bombay Blues' hover and press motion (tokens space3d.hoverLiftDp, motion.scale.pressTo,
        // spring.snappy): followed with a critically damped spring, so a change of mind mid-way turns
        // around smoothly from where it is.
        const float k_LiftDp = 6f;
        const float k_PressedScale = 0.96f;
        const float k_SpringSeconds = 0.09f;

        float m_LiftNow;
        float m_LiftVelocity;
        float m_ScaleNow = 1f;
        float m_ScaleVelocity;
        Vector3 m_RestScale = Vector3.one;
        bool m_HasRest;

        bool m_Hovered;
        bool m_Pressed;
        float m_Opacity;

        public void Initialize(Image layer, Selectable selectable, Color color, bool lift, bool pressScale)
        {
            m_Lift = lift;
            m_PressScale = pressScale;
            Initialize(layer, selectable, color);
        }

        public void Initialize(Image layer, Selectable selectable, Color color)
        {
            m_Layer = layer;
            m_Selectable = selectable;
            SetColor(color);
        }

        public void SetColor(Color color)
        {
            m_Color = color;
            Draw();
        }

        public void OnPointerEnter(PointerEventData eventData) => m_Hovered = true;

        public void OnPointerExit(PointerEventData eventData)
        {
            m_Hovered = false;
            m_Pressed = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            m_Pressed = true;
            if (m_Selectable == null || m_Selectable.IsInteractable())
                BBSound.Play(BBSound.Event.Select, transform.position);
        }

        public void OnPointerUp(PointerEventData eventData) => m_Pressed = false;

        void OnDisable()
        {
            m_Hovered = m_Pressed = false;
            m_Opacity = 0f;
            Draw();
            m_LiftNow = m_LiftVelocity = m_ScaleVelocity = 0f;
            m_ScaleNow = 1f;
            Move();
        }

        // The opacity wanted now, by state.
        public static float Target(bool hovered, bool pressed, bool interactable) =>
            !interactable ? 0f : pressed ? M3Theme.k_PressedOpacity : hovered ? M3Theme.k_HoverOpacity : 0f;

        void Update()
        {
            var interactable = m_Selectable == null || m_Selectable.IsInteractable();
            var target = Target(m_Hovered, m_Pressed, interactable);
            UpdateMotion(interactable);
            if (Mathf.Approximately(m_Opacity, target))
                return;
            m_Opacity = Mathf.Lerp(m_Opacity, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 3f / k_EaseSeconds));
            if (Mathf.Abs(m_Opacity - target) < 0.002f)
                m_Opacity = target;
            Draw();
        }

        void UpdateMotion(bool interactable)
        {
            var liftTarget = m_Lift && interactable && m_Hovered ? k_LiftDp : 0f;
            var scaleTarget = m_PressScale && interactable && m_Pressed ? k_PressedScale : 1f;
            if (Mathf.Approximately(m_LiftNow, liftTarget) && Mathf.Approximately(m_ScaleNow, scaleTarget)
                && Mathf.Abs(m_LiftVelocity) < 1e-3f && Mathf.Abs(m_ScaleVelocity) < 1e-4f)
                return;
            var dt = Time.unscaledDeltaTime;
            m_LiftNow = Mathf.SmoothDamp(m_LiftNow, liftTarget, ref m_LiftVelocity, k_SpringSeconds, Mathf.Infinity, dt);
            m_ScaleNow = Mathf.SmoothDamp(m_ScaleNow, scaleTarget, ref m_ScaleVelocity, k_SpringSeconds * 0.7f, Mathf.Infinity, dt);
            Move();
        }

        // Lift is toward the viewer: a world canvas faces away from its camera, so that's -z.
        void Move()
        {
            if (!m_HasRest)
            {
                m_RestScale = transform.localScale;
                m_HasRest = true;
            }
            var position = transform.localPosition;
            position.z = -m_LiftNow;
            transform.localPosition = position;
            transform.localScale = m_RestScale * m_ScaleNow;
        }

        void Draw()
        {
            if (m_Layer != null)
                m_Layer.color = M3Theme.WithAlpha(m_Color, m_Opacity);
        }
    }
}
