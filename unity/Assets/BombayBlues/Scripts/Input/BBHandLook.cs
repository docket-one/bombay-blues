using CardboardXR.Hands;
using UnityEngine;

namespace BombayBlues.Input
{
    // Feeds the hand mesh's shader (BombayBlues/Hand) what it can't know: where the wrist is and which
    // way the fingers point, for the fade up the forearm, and how far into a pinch the fingers are, which
    // warms the rim. It also fades the whole hand in over k_FadeSeconds when it's first seen, so it
    // doesn't pop. Sits on each hand's root beside XR Hands' skeleton driver and mesh controller.
    public class BBHandLook : MonoBehaviour
    {
        const float k_FadeSeconds = 0.15f;

        static readonly int k_WristPos = Shader.PropertyToID("_WristPos");
        static readonly int k_WristDir = Shader.PropertyToID("_WristDir");
        static readonly int k_Pinch = Shader.PropertyToID("_Pinch");
        static readonly int k_Alpha = Shader.PropertyToID("_Alpha");

        [SerializeField] Renderer m_Renderer;
        [SerializeField] Transform m_Wrist;
        [SerializeField] Transform m_MiddleKnuckle;
        [SerializeField] HandSubsystemFeed m_Feed;
        [Tooltip("Which hand this mesh is: its rim warms with that hand's own pinch.")]
        [SerializeField] UnityEngine.XR.Hands.Handedness m_Side;

        MaterialPropertyBlock m_Block;
        float m_Shown;
        float m_Pinch;

        readonly BBHandVisibility visibility = new();

        void Awake()
        {
            var controller = GetComponent<UnityEngine.XR.Hands.XRHandMeshController>();
            if (controller) controller.hideMeshWhenTrackingIsLost = false;
        }

        void OnDisable()
        {
            visibility.Reset();
            if (m_Renderer) m_Renderer.enabled = false;
            m_Shown = 0;
        }

        void LateUpdate()
        {
            if (!m_Renderer) return;
            m_Renderer.forceRenderingOff = BBHandCursor.InPassthrough || BBHandEvents.InGame;
            float opacity = visibility.Update(Time.unscaledTime, m_Feed && m_Feed.HasPose(m_Side));
            if (opacity <= 0 || !Application.isFocused)
            {
                m_Renderer.enabled = false;
                m_Shown = 0;
                return;
            }
            if (!m_Renderer.enabled) return;
            m_Block ??= new MaterialPropertyBlock();
            m_Shown = Mathf.MoveTowards(m_Shown, 1f, Time.unscaledDeltaTime / k_FadeSeconds);
            var target = m_Feed != null ? m_Feed.PinchValueOn(m_Side) : 0f;
            m_Pinch = Mathf.MoveTowards(m_Pinch, target, Time.unscaledDeltaTime * 8f);
            m_Renderer.GetPropertyBlock(m_Block);
            m_Block.SetVector(k_WristPos, m_Wrist.position);
            m_Block.SetVector(k_WristDir, m_MiddleKnuckle.position - m_Wrist.position);
            m_Block.SetFloat(k_Pinch, m_Pinch);
            m_Block.SetFloat(k_Alpha, m_Shown * opacity);
            m_Renderer.SetPropertyBlock(m_Block);
        }
    }
}
