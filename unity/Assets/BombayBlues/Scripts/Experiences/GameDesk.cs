using CardboardXR.Demos;
using UnityEngine;
#if UNITY_STANDALONE || UNITY_EDITOR
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace BombayBlues.Experiences
{
    // A game that can also be tried on a PC.
    public interface IDeskGame
    {
        // A menu is up: the pointer shows, and your head stays where you turned it.
        bool Choosing { get; }
        // Whether the game reads the keyboard itself. If not, the keys are handed to it as a controller.
        bool OwnKeys { get; }
        // W and S are an accelerator and a brake, and the arrows go up and down, rather than the two sticks.
        bool Drives { get; }
        // It turns you itself, all the way round, so your head is only where you turned it.
        bool Turns => false;
    }

    // A game on a PC, to try it without a phone: one flat picture, the mouse for your head, keyboard or controller to
    // play. Built by ProjectBootstrap.DeskBuild. Never part of the phone app.
    public sealed class GameDesk : MonoBehaviour
    {
#if UNITY_STANDALONE || UNITY_EDITOR
        [SerializeField] Demo m_Game;
        [SerializeField] CoreServices m_Core;
        [SerializeField] Transform m_Head, m_Dot;
        IDeskGame m_Desk;
        Gamepad m_Keys;
        float m_Yaw, m_Pitch;

        void Start()
        {
            Application.targetFrameRate = 60;
            Shader.SetGlobalFloat("_BBEnvDim", 0f);
            m_Desk = (IDeskGame)m_Game;
            if (!m_Desk.OwnKeys && Gamepad.current == null)
            {
                m_Keys = InputSystem.AddDevice<Gamepad>("Keyboard");
                // A keyboard is all or nothing, so a new player starts on the forgiving way to fly.
                if (!PlayerPrefs.HasKey("bb.drone.style"))
                    PlayerPrefs.SetInt("bb.drone.style", (int)DroneRace.Style.Easy);
            }
            m_Game.OnDemoEnter(m_Core);
        }

        void OnDestroy()
        {
            if (m_Keys != null)
                InputSystem.RemoveDevice(m_Keys);
        }

        void OnApplicationFocus(bool focused) => Cursor.lockState = focused ? CursorLockMode.Locked : CursorLockMode.None;

        // The keys as a controller's sticks and triggers, eased as a thumb would move them.
        void Type(Keyboard keys)
        {
            Vector2 Stick(Vector2 was, KeyControl up, KeyControl down, KeyControl left, KeyControl right)
            {
                float Axis(KeyControl less, KeyControl more) => (more.isPressed ? 1f : 0f) - (less.isPressed ? 1f : 0f);
                return Vector2.MoveTowards(was, Vector2.ClampMagnitude(new Vector2(Axis(left, right), Axis(down, up)), 1f), Time.deltaTime * 5f);
            }
            var drives = m_Desk.Drives;
            m_Left = drives ? Stick(m_Left, keys.upArrowKey, keys.downArrowKey, keys.aKey, keys.dKey) : Stick(m_Left, keys.wKey, keys.sKey, keys.aKey, keys.dKey);
            m_Right = drives ? Stick(m_Right, keys.f13Key, keys.f13Key, keys.qKey, keys.eKey) : Stick(m_Right, keys.upArrowKey, keys.downArrowKey, keys.leftArrowKey, keys.rightArrowKey);
            m_Gas = Mathf.MoveTowards(m_Gas, drives && keys.wKey.isPressed ? 1f : 0f, Time.deltaTime * 4f);
            var state = new GamepadState { leftStick = m_Left, rightStick = m_Right, rightTrigger = m_Gas, leftTrigger = drives && keys.sKey.isPressed ? 1f : 0f };
            void Button(KeyControl key, GamepadButton button)
            {
                if (key.isPressed)
                    state = state.WithButton(button);
            }
            Button(keys.enterKey, GamepadButton.South);
            Button(keys.leftShiftKey, GamepadButton.South);
            Button(keys.spaceKey, GamepadButton.West);
            Button(keys.rKey, GamepadButton.North);
            Button(keys.escapeKey, GamepadButton.Start);
            Button(keys.pageUpKey, GamepadButton.DpadUp);
            Button(keys.pageDownKey, GamepadButton.DpadDown);
            InputSystem.QueueStateEvent(m_Keys, state);
        }

        Vector2 m_Left, m_Right;
        float m_Gas;

        void Update()
        {
            if (m_Keys != null && Keyboard.current != null)
                Type(Keyboard.current);
            var mouse = Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                var moved = mouse.delta.ReadValue() * 0.07f;
                m_Yaw = m_Desk.Turns ? Mathf.Repeat(m_Yaw + moved.x, 360f) : Mathf.Clamp(m_Yaw + moved.x, -110f, 110f);
                m_Pitch = Mathf.Clamp(m_Pitch - moved.y, -70f, 70f);
            }
            // On a desk your head comes back to the middle by itself, as a neck does, while you play.
            if (!m_Desk.Choosing && !m_Desk.Turns)
            {
                var ease = 1f - Mathf.Exp(-0.8f * Time.deltaTime);
                (m_Yaw, m_Pitch) = (Mathf.Lerp(m_Yaw, 0f, ease), Mathf.Lerp(m_Pitch, 4f, ease));
            }
            m_Head.localRotation = Quaternion.Euler(m_Pitch, m_Yaw, 0f);
            m_Dot.gameObject.SetActive(m_Desk.Choosing);
        }
#endif
    }
}
