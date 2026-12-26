using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // A fire shutter over a doorway, and its lever.
    public sealed class HunterShutter : MonoBehaviour
    {
        public Transform Curtain, Lever;
        public Collider Solid;
        // How high its foot hangs when it is up.
        public float High = 2.45f;
        const float k_Down = 10f;
        // Seconds it stays down.
        float m_Left;
        // Somebody else moves it: see HunterDeaths.
        [NonSerialized] public bool Lent;

        public bool Up => m_Left <= 0f && Curtain.localPosition.y > High - 0.05f;
        public bool Falling { get; private set; }

        public void Raise()
        {
            (m_Left, Lent) = (0f, false);
            Curtain.localPosition = Vector3.up * High;
            Solid.enabled = false;
            Roll();
        }

        // What is up is rolled away in the box over the door: it doesn't stand in the room above.
        void Roll() => Curtain.localScale = new Vector3(1f, Mathf.Min(1f, (3.4f - Curtain.localPosition.y) / 2.72f), 1f);

        public void Drop() => m_Left = k_Down;

        public void Step(float dt)
        {
            if (!Lent)
            {
                m_Left -= dt;
                var high = Curtain.localPosition.y;
                high = m_Left > 0f ? Mathf.Max(0f, high - 8.5f * dt) : Mathf.Min(High, high + 1.1f * dt);
                Falling = m_Left > 0f && high > 0f;
                Curtain.localPosition = Vector3.up * high;
            }
            Roll();
            Solid.enabled = !Lent && Curtain.localPosition.y < 0.9f;
        }
    }
}
