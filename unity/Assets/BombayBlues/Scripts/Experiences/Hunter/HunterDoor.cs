using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // Two leaves in a doorway. Anybody can shut them; a monster has to break them, and then one falls.
    public sealed class HunterDoor : MonoBehaviour
    {
        // Each leaf stands on its foot, in the middle; its hinge is its parent.
        public Transform[] Leaves;
        const float k_Open = 100f;
        [NonSerialized] public bool Shut, Broken;
        // Three blows break it.
        [NonSerialized] public int Blows;
        float m_Angle = k_Open;
        Transform[] m_Hinges;
        Vector3[] m_Rest;
        readonly float[] m_Fall = { -1f, -1f };
        readonly Quaternion[] m_From = new Quaternion[2];
        Vector3 m_Axle;

        void Know()
        {
            if (m_Hinges != null)
                return;
            m_Hinges = Array.ConvertAll(Leaves, leaf => leaf.parent);
            m_Rest = Array.ConvertAll(Leaves, leaf => leaf.localPosition);
        }

        public Vector3 Middle => transform.position + Vector3.up * 1.4f;

        public void Mend()
        {
            Know();
            (Shut, Broken, Blows, m_Angle, m_Fall[0], m_Fall[1]) = (false, false, 0, k_Open, -1f, -1f);
            for (var i = 0; i < Leaves.Length; i++)
            {
                Leaves[i].SetParent(m_Hinges[i], false);
                Leaves[i].SetLocalPositionAndRotation(m_Rest[i], Quaternion.identity);
            }
            Turn();
        }

        public void Toggle()
        {
            if (!Broken)
                Shut = !Shut;
        }

        // Falls away from whoever broke it. `spare` comes down by somebody else's hand (HunterDeaths); -1 for none.
        public void Break(Vector3 from, int spare)
        {
            Know();
            (Broken, Shut, m_Angle) = (true, false, 0f);
            var away = Vector3.Project(transform.position - from, transform.forward).normalized;
            if (away.sqrMagnitude < 0.5f)
                away = transform.forward;
            m_Axle = Vector3.Cross(Vector3.up, away);
            for (var i = 0; i < Leaves.Length; i++)
            {
                m_Hinges[i].localRotation = Quaternion.identity;
                Leaves[i].SetParent(transform, true);
                m_From[i] = Leaves[i].rotation;
                m_Fall[i] = i == spare ? -1f : 0f;
                Leaves[i].GetComponent<Collider>().enabled = false;
            }
        }

        void Turn()
        {
            for (var i = 0; i < Leaves.Length; i++)
            {
                m_Hinges[i].localRotation = Quaternion.Euler(0f, (i == 0 ? -1f : 1f) * m_Angle, 0f);
                Leaves[i].GetComponent<Collider>().enabled = Shut && m_Angle < 25f;
            }
        }

        public void Step(float dt)
        {
            if (!Broken)
            {
                var goal = Shut ? 0f : k_Open;
                if (m_Angle == goal)
                    return;
                m_Angle = Mathf.MoveTowards(m_Angle, goal, dt * 340f);
                Turn();
                return;
            }
            for (var i = 0; i < Leaves.Length; i++)
            {
                if (m_Fall[i] < 0f || m_Fall[i] >= 1f)
                    continue;
                m_Fall[i] = Mathf.Min(1f, m_Fall[i] + dt / (0.55f + 0.12f * i));
                Leaves[i].rotation = Quaternion.AngleAxis(88f * m_Fall[i] * m_Fall[i] * m_Fall[i], m_Axle) * m_From[i];
            }
        }
    }
}
