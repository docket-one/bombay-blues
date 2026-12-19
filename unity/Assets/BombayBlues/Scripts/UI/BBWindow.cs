using UnityEngine;

namespace BombayBlues.UI
{
    // A window may contain several curved canvases. Move them as a rigid group,
    // keeping the centre at its original radius around the viewer.
    public sealed class BBWindow : MonoBehaviour
    {
        public System.Action<int> Page;
        public System.Action Confirm;
        public System.Action KeepOpen;
        public System.Action BeforeMove;
        public System.Func<Vector3> GroupCentre;
        public Vector3 Centre => GroupCentre != null ? GroupCentre() : transform.position;
        public bool Enlarged { get; private set; }
        Vector3 savedPosition, savedScale;
        Quaternion savedRotation;

        public void Move(Vector3 eye, Vector3 destination)
        {
            var centre = Centre;
            var from = centre - eye;
            if (from.sqrMagnitude < .01f || destination.sqrMagnitude < .01f) return;
            BeforeMove?.Invoke();
            var rotation = Quaternion.LookRotation(destination, Vector3.up) *
                           Quaternion.Inverse(Quaternion.LookRotation(from, Vector3.up));
            transform.SetPositionAndRotation(eye + rotation * (transform.position - eye), rotation * transform.rotation);
        }

        public void Toggle(Transform eyes)
        {
            if (Enlarged) { Restore(); return; }
            savedPosition = transform.position;
            savedRotation = transform.rotation;
            savedScale = transform.localScale;
            Enlarged = true;
            Move(eyes.position, eyes.forward);
            var pivot = Centre;
            transform.localScale *= 1.12f;
            transform.position = pivot + (transform.position - pivot) * 1.12f;
        }

        public void Restore()
        {
            if (!Enlarged) return;
            transform.SetPositionAndRotation(savedPosition, savedRotation);
            transform.localScale = savedScale;
            Enlarged = false;
        }

        void OnDisable() => Restore();
    }
}
