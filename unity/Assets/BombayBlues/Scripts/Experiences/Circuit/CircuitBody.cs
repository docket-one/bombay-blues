using UnityEngine;

namespace BombayBlues.Experiences
{
    // One car you can see: its body, four wheels, steering wheel and, in yours, the arms that hold it.
    public sealed class CircuitBody : MonoBehaviour
    {
        // Where the steering wheel sits.
        public static readonly Vector3 Wheel = new(0f, 0.600f, -1.225f);
        // Your wrists, in the wheel's own space, and your elbows, which stay where they are (make_car.py prints both).
        static readonly Vector3 k_Wrist = new(0.2004f, -0.0273f, -0.1049f), k_Elbow = new(0.232f, 0.395f, -1.560f);

        public Transform[] Wheels = new Transform[4];
        public Transform Steering;
        public Transform[] Arms = new Transform[0];
        [System.NonSerialized] public Renderer[] Parts;

        // Forearms follow the hands on the wheel.
        public void Reach()
        {
            for (var i = 0; i < Arms.Length; i++)
            {
                var side = new Vector3(i == 0 ? -1f : 1f, 1f, 1f);
                var wrist = Steering.localPosition + Steering.localRotation * Vector3.Scale(k_Wrist, side);
                var along = wrist - Vector3.Scale(k_Elbow, side);
                Arms[i].localPosition = wrist;
                Arms[i].localRotation = Quaternion.LookRotation(along, Vector3.up);
                Arms[i].localScale = new Vector3(1f, 1f, along.magnitude / 0.3065f);
            }
        }
    }
}
