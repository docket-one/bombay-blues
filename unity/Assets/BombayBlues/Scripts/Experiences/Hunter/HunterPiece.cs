using UnityEngine;

namespace BombayBlues.Experiences
{
    // Something that came off somebody. A solid thing like any other: it falls, rolls, can be picked up and thrown.
    public sealed class HunterPiece : MonoBehaviour
    {
        HunterBody m_Of;
        int m_Cells;
        Transform[] m_Joints;
        SkinnedMeshRenderer m_Skin;
        MaterialPropertyBlock m_Block;
        Vector3 m_HeadAt;
        Quaternion m_HeadTurn;
        float m_Age, m_Drip, m_Wet = 1f;
        Vector3 m_End;
        bool m_Alone;
        Material[] m_Coats;

        void OnDestroy()
        {
            foreach (var coat in m_Coats)
                if (Application.isPlaying) Destroy(coat); else DestroyImmediate(coat);
        }

        public Rigidbody Solid { get; private set; }
        public int Cells => m_Cells;

        public void Begin(HunterBody of, int cells, Transform[] joints, SkinnedMeshRenderer skin, Vector3 a, Vector3 b, float thick, Vector3 headAt, Quaternion headTurn)
        {
            (m_Of, m_Cells, m_Joints, m_Skin, m_HeadAt, m_HeadTurn, m_Block, m_End) = (of, cells, joints, skin, headAt, headTurn, new MaterialPropertyBlock(), a);
            // Its own colours: whoever lost it may come back in others.
            skin.sharedMaterials = m_Coats = System.Array.ConvertAll(skin.sharedMaterials, coat => new Material(coat));
            var round = new GameObject("Solid").AddComponent<CapsuleCollider>();
            round.transform.SetParent(transform, false);
            round.transform.SetLocalPositionAndRotation((a + b) / 2f, Quaternion.FromToRotation(Vector3.up, b - a));
            (round.radius, round.height) = (thick, (b - a).magnitude + 2f * thick);
            Solid = gameObject.AddComponent<Rigidbody>();
            Solid.mass = 1.5f + 9f * thick / 0.13f;
            Solid.angularDamping = 1.2f;
            Solid.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Step(0f);
        }

        Transform m_Hand;
        Vector3 m_HeldAt;
        Quaternion m_HeldTurn;

        // Kept in a hand (one of a body's joints), as it lay when the hand closed.
        public void Take(Transform hand)
        {
            m_Hand = hand;
            Solid.isKinematic = true;
            (m_HeldAt, m_HeldTurn) = (Quaternion.Inverse(hand.rotation) * (transform.position - hand.position), Quaternion.Inverse(hand.rotation) * transform.rotation);
        }

        public void Drop(Vector3 speed, Vector3 spin)
        {
            m_Hand = null;
            Solid.isKinematic = false;
            (Solid.linearVelocity, Solid.angularVelocity) = (speed, spin);
        }

        void OnCollisionEnter(Collision hit)
        {
            if (hit.relativeVelocity.magnitude < 1.6f || m_Wet < 0.05f || HunterBlood.Now == null || hit.rigidbody != null)
                return;
            HunterBlood.Now.Smear(hit.GetContact(0).point + hit.GetContact(0).normal * 0.1f, -hit.GetContact(0).normal, 0.18f + 0.03f * hit.relativeVelocity.magnitude);
            m_Wet = Mathf.Max(0f, m_Wet - 0.12f);
        }

        // Until it is clear of where it came from it passes through; then it is a thing in the room.
        public void Step(float dt)
        {
            m_Age += dt;
            if (m_Hand != null)
                transform.SetPositionAndRotation(m_Hand.position + m_Hand.rotation * m_HeldAt, m_Hand.rotation * m_HeldTurn);
            if (m_Age > 0.25f && Solid != null && !Solid.isKinematic && gameObject.layer == 0)
                foreach (var part in GetComponentsInChildren<Transform>())
                    part.gameObject.layer = HunterMover.Layer;
            // Once somebody is whole again, what they lost has nothing more to do with them.
            m_Alone |= m_Age > 0.25f && m_Of.Cells == HunterBody.Whole;
            if ((m_Cells & HunterBody.Head) != 0 && !m_Alone)
            {
                m_Of.PoseHead(m_Joints, m_HeadAt, m_HeadTurn, 1f);
                m_Of.PoseSkin(m_Skin);
            }
            if (!m_Alone)
            {
                m_Of.Dress(m_Block, m_Cells);
                m_Skin.SetPropertyBlock(m_Block);
            }
            // It goes on dripping for a while.
            m_Wet = Mathf.Max(0f, m_Wet - dt * 0.22f);
            if (HunterBlood.Now != null && (m_Drip -= dt) < 0f && m_Wet > 0f && dt > 0f)
            {
                m_Drip = 0.05f + 0.12f * (1f - m_Wet);
                HunterBlood.Now.Drip(transform.TransformPoint(m_End), m_Hand != null ? Vector3.zero : Solid.linearVelocity * 0.4f, m_Of, m_Wet);
            }
        }
    }
}
