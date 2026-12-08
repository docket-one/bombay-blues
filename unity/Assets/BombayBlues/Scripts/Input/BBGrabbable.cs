using System;
using UnityEngine;

namespace BombayBlues.Input
{
    // Something a hand can pick up (design.md 6, props): grabbed by a grip (middle, ring and little fingers
    // curled) near it, or by a pinch on a small one; it follows the hand and, let go, keeps the hand's
    // velocity. A prop (SnapToGrip) sits in the hand's grip pose (BBGestures.GripPose: +Z along the hand,
    // +Y toward the index side), and curling the index while holding it is its trigger. Needs a collider
    // (on it or a child); a Rigidbody, if any, is kinematic while held and thrown on release.
    public class BBGrabbable : MonoBehaviour
    {
        [Tooltip("Sits in the hand's grip pose (a prop: blaster, sword), rather than where it was taken.")]
        [SerializeField] bool m_SnapToGrip;
        [Tooltip("The prop's pose in the grip pose's space.")]
        [SerializeField] Vector3 m_GripPosition;
        [SerializeField] Vector3 m_GripEuler;
        [Tooltip("A pinch within this many meters takes it too (small things); 0: only a grip does.")]
        [SerializeField] float m_PinchRadius;

        Rigidbody m_Body;

        public bool SnapToGrip => m_SnapToGrip;
        public Pose GripOffset => new(m_GripPosition, Quaternion.Euler(m_GripEuler));
        public float PinchRadius => m_PinchRadius;
        public Rigidbody Body => m_Body;

        // Which hand holds it (HandTracker.Hands' index), or -1.
        public int Hand { get; internal set; } = -1;
        public bool IsHeld => Hand >= 0;

        // Taken by a hand; let go with a velocity (m/s, world); the trigger pulled while held.
        public event Action<int> Grabbed;
        public event Action<int, Vector3> Released;
        public event Action<int> Triggered;

        void Awake() => m_Body = GetComponent<Rigidbody>();

        public void Configure(bool snapToGrip, Vector3 gripPosition, Vector3 gripEuler, float pinchRadius)
        {
            m_SnapToGrip = snapToGrip;
            m_GripPosition = gripPosition;
            m_GripEuler = gripEuler;
            m_PinchRadius = pinchRadius;
        }

        internal void RaiseGrabbed(int hand) => Grabbed?.Invoke(hand);
        internal void RaiseReleased(int hand, Vector3 velocity) => Released?.Invoke(hand, velocity);
        internal void RaiseTriggered(int hand) => Triggered?.Invoke(hand);
    }
}
