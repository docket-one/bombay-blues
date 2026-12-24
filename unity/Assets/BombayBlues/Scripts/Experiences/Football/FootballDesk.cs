#if UNITY_STANDALONE || UNITY_EDITOR
using CardboardXR.Demos;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BombayBlues.Experiences
{
    // GFC on a PC, to try it without a phone: one flat picture, the mouse for your head, keyboard or controller to play.
    // Built by ProjectBootstrap.FootballDeskBuild. Never part of the phone app.
    public sealed class FootballDesk : MonoBehaviour
    {
        [SerializeField] FootballGame m_Game;
        [SerializeField] CoreServices m_Core;
        [SerializeField] Transform m_Head, m_Dot;
        float m_Yaw, m_Pitch;

        void Start()
        {
            Application.targetFrameRate = 60;
            Shader.SetGlobalFloat("_BBEnvDim", 0f);
            m_Game.OnDemoEnter(m_Core);
        }

        void OnApplicationFocus(bool focused) => Cursor.lockState = focused ? CursorLockMode.Locked : CursorLockMode.None;

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                var moved = mouse.delta.ReadValue() * 0.07f;
                m_Yaw = Mathf.Clamp(m_Yaw + moved.x, -110f, 110f);
                m_Pitch = Mathf.Clamp(m_Pitch - moved.y, -70f, 70f);
            }
            // On a desk your head comes back to the middle by itself, as a neck does, while you play.
            if (!m_Game.Choosing)
            {
                var ease = 1f - Mathf.Exp(-0.8f * Time.deltaTime);
                (m_Yaw, m_Pitch) = (Mathf.Lerp(m_Yaw, 0f, ease), Mathf.Lerp(m_Pitch, 4f, ease));
            }
            m_Head.rotation = Quaternion.Euler(m_Pitch, m_Yaw, 0f);
            m_Dot.gameObject.SetActive(m_Game.Choosing);
        }
    }
}
#endif
