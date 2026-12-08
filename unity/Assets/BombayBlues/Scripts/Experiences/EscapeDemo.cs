using System.Collections;
using BombayBlues.UI;
using BombayBlues.World;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // Escape (Bible V3): stand somewhere else for a while. A place painted all around you (Codex's
    // panorama), its sound (BBAmbience: rain, surf, wind), and for the monsoon, rain falling around you.
    // On arrival the place's name and where it is rise in front of you and fade (a title card, 4 s).
    // Where it rains, a small glass control low ahead sets how hard: Off, Light or Heavy. Logs [Escape].
    public class EscapeDemo : Demo
    {
        const float k_CardDistance = 2.2f;
        const float k_CardSeconds = 4f;
        const float k_ControlDistance = 1.3f;
        const float k_ControlPitch = -32f;

        [SerializeField] string m_Place;
        [SerializeField] string m_Where;
        [SerializeField] BBAmbience m_Ambience;
        [SerializeField] ParticleSystem m_Rain;

        RectTransform m_Card;
        RectTransform m_Control;
        BBButton[] m_Levels;

        public override void OnDemoEnter(CoreServices core)
        {
            var head = core.Head;
            var yaw = head.eulerAngles.y;
            m_Card = BB.Canvas("Place", transform, new Vector2(520f, 120f), k_CardDistance);
            var title = BB.Text("Place", m_Card, m_Place, BBTheme.Type.LargeTitle, new Vector2(0f, 18f), new Vector2(520f, 56f));
            title.fontSize = 48f;
            BB.Text("Where", m_Card, m_Where, BBTheme.Type.Headline, new Vector2(0f, -34f), new Vector2(520f, 28f), BBTheme.OnSurfaceVariant);
            Place(m_Card, head.position, yaw, 4f, k_CardDistance);
            m_Card.gameObject.SetActive(false);
            StartCoroutine(TitleCard());

            if (m_Rain != null && m_Ambience != null)
            {
                m_Control = BB.Canvas("Rain Control", transform, new Vector2(340f, 72f), k_ControlDistance, BBTheme.SecondaryContainer,
                    BBTheme.k_ShapeFull);
                m_Control.gameObject.AddComponent<GazeCanvas>();
                BB.Icon("Rain", m_Control, "rain", 24f, new Vector2(-140f, 0f), BBTheme.AccentText);
                m_Levels = BB.Segments("Levels", m_Control, new[] { "Off", "Light", "Heavy" }, new Vector2(20f, 0f), 92f, SetRain);
                Place(m_Control, head.position, yaw, k_ControlPitch, k_ControlDistance);
                SetRain(2);
            }
            Debug.Log($"[Escape] {m_Place}");
        }

        public override void OnDemoExit(CoreServices core) => StopAllCoroutines();

        IEnumerator TitleCard()
        {
            yield return new WaitForSecondsRealtime(0.6f);
            BBFade.Show(m_Card.gameObject);
            yield return new WaitForSecondsRealtime(k_CardSeconds);
            BBFade.Hide(m_Card.gameObject);
        }

        void SetRain(int level)
        {
            var rain = level switch { 0 => 0f, 1 => 0.35f, _ => 0.85f };
            m_Ambience.Rain = rain;
            var emission = m_Rain.emission;
            emission.rateOverTimeMultiplier = level switch { 0 => 0f, 1 => 300f, _ => 1100f };
            for (var i = 0; i < m_Levels.Length; i++)
                m_Levels[i].Selected = i == level;
            Debug.Log($"[Escape] Rain {(level == 0 ? "off" : level == 1 ? "light" : "heavy")}");
        }

        static void Place(Transform target, Vector3 center, float yaw, float pitch, float distance)
        {
            var direction = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
            target.SetPositionAndRotation(center + direction * distance, Quaternion.LookRotation(direction, Vector3.up));
        }
    }
}
