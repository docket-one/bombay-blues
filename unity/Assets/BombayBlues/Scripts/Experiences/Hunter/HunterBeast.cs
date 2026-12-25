using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // The thing in the flooded cellar: a stiff body, a jaw and a tail, moved by whoever directs it.
    public sealed class HunterBeast : MonoBehaviour
    {
        [SerializeField] Transform m_Jaw, m_Tail;
        [NonSerialized] public float Open, Swim = 1f;
        float m_Clock;

        public void Set(Transform jaw, Transform tail) => (m_Jaw, m_Tail) = (jaw, tail);
        public Vector3 Mouth => m_Jaw.position + transform.forward * 0.42f + transform.up * 0.12f;

        public void Step(float dt)
        {
            m_Clock += dt * (4f + 8f * Swim);
            m_Tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(m_Clock) * (12f + 16f * Swim), 0f);
            m_Jaw.localRotation = Quaternion.Slerp(m_Jaw.localRotation, Quaternion.Euler(Open * 48f, 0f, 0f), 1f - Mathf.Exp(-18f * dt));
        }
    }
}
