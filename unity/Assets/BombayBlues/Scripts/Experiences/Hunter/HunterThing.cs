using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // Something that lies about and can be picked up.
    public sealed class HunterThing : MonoBehaviour
    {
        public enum Sort { Toy, Medicine, Dynamite, Piece }
        public Sort Kind;
        public Rigidbody Solid;
        // Dynamite: seconds until it goes off; below nought it isn't lit.
        [NonSerialized] public float Fuse = -1f;
        // Where it last lay in anybody's reach, and for how long it hasn't.
        [NonSerialized] public Vector3 Good;
        [NonSerialized] public float Lost;
        // Where it was put at the start of the night, and for how long somebody has stood by it and not got it.
        [NonSerialized] public Vector3 First;
        [NonSerialized] public float Missed;
        Vector3 m_At;
        Quaternion m_Turn;
        bool m_Known;

        public void Home()
        {
            if (!m_Known)
                (m_At, m_Turn, m_Known) = (transform.position, transform.rotation, true);
            gameObject.SetActive(Kind != Sort.Piece);
            Fuse = -1f;
            Put(m_At, m_Turn);
        }

        public void Put(Vector3 at, Quaternion turn)
        {
            gameObject.layer = HunterMover.Layer;
            transform.SetPositionAndRotation(at, turn);
            Solid.isKinematic = false;
            (Good, Lost, Missed) = (at, 0f, 0f);
            (Solid.position, Solid.rotation, Solid.linearVelocity, Solid.angularVelocity) = (at, turn, Vector3.zero, Vector3.zero);
        }
    }
}
