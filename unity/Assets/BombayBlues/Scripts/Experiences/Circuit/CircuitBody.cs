using UnityEngine;

namespace BombayBlues.Experiences
{
    // One car you can see: its body, wings, side pods, four wheels, steering wheel and, in yours, the arms that hold it.
    // Far away a single simple shape stands in for all of it.
    public sealed class CircuitBody : MonoBehaviour
    {
        // Where the steering wheel sits.
        public static readonly Vector3 Wheel = new(0f, 0.600f, -1.225f);
        // Your wrists, in the wheel's own space, and your elbows, which stay where they are (make_car.py prints both).
        static readonly Vector3 k_Wrist = new(0.2004f, -0.0273f, -0.1049f), k_Elbow = new(0.232f, 0.395f, -1.560f);
        // Where the wings hang from the car.
        static readonly Vector3 k_Nose = new(0f, 0.17f, 1.0f), k_Tail = new(0f, 0.42f, -3.75f);

        public Transform[] Wheels = new Transform[4];
        public Transform Steering, Whole, FrontWing, RearWing;
        [Tooltip("Left, right.")]
        public Transform[] Pods = new Transform[2];
        public Transform[] Arms = new Transform[0];
        [Tooltip("One simple shape for when it is far off.")]
        public MeshRenderer Far;
        [System.NonSerialized] public Renderer[] Rest;
        [System.NonSerialized] public MeshFilter[] Loose;       // in the order of CircuitPart
        [System.NonSerialized] public Renderer[] Rims;

        public void Begin()
        {
            Loose = System.Array.ConvertAll(new[] { FrontWing, RearWing, Pods[0], Pods[1], Wheels[0], Wheels[1], Wheels[2], Wheels[3] }, t => t.GetComponent<MeshFilter>());
            Rims = System.Array.ConvertAll(Wheels, t => t.GetComponent<Renderer>());
            var rest = new System.Collections.Generic.List<Renderer>(Whole.GetComponentsInChildren<Renderer>(true));
            foreach (var part in Loose)
                rest.Remove(part.GetComponent<Renderer>());
            Rest = rest.ToArray();
        }

        // Bent wings hang, each to the side it was hit on, and shake; lost parts are gone.
        public void Bend(CircuitCar car, float time)
        {
            for (var i = 0; i < Loose.Length; i++)
                if (Loose[i].gameObject.activeSelf != car.Has((CircuitPart)i))
                    Loose[i].gameObject.SetActive(car.Has((CircuitPart)i));
            // The fin goes with its wheel.
            for (var i = 0; i < 2; i++)
                Wheels[i].parent.GetChild(1).gameObject.SetActive(car.Has(CircuitPart.WheelFrontLeft + i));
            void Hang(Transform wing, Vector3 at, float whole, float side, float dip)
            {
                var off = 1f - whole;
                var flutter = off * Mathf.Sin(time * 47f + at.z) * Mathf.Clamp01(car.Speed / 60f) * 1.2f;
                var turn = off <= 0.01f ? Quaternion.identity : Quaternion.Euler(dip * off + flutter, side * 7f * off, side * 13f * off);
                wing.SetLocalPositionAndRotation(at - turn * at + Vector3.down * (0.02f * off), turn);
            }
            Hang(FrontWing, k_Nose, car.FrontWing, car.Wheels[0].Arm + car.Radiator[0] < car.Wheels[1].Arm + car.Radiator[1] ? 1f : -1f, 7f);
            Hang(RearWing, k_Tail, car.RearWing, car.Wheels[2].Arm < car.Wheels[3].Arm ? 1f : -1f, -16f);
            for (var i = 0; i < 2; i++)
                Pods[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? 1f : -1f) * 5f * (1f - car.Radiator[i]));
        }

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
