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

        // Resizing keeps the centre where it is, so the corner follows the hand and the window stays
        // at its distance. Limits are relative to the size the window opened at.
        public const float MinScale = .65f, MaxScale = 1.6f;
        Vector3 openScale, pressScale, pressPosition, pressCentre;
        float pressReach;

        public float Scale => openScale.x > 0 ? transform.localScale.x / openScale.x : 1f;

        public void BeginResize(Vector3 grabbed)
        {
            if (openScale.x <= 0) openScale = Enlarged ? savedScale : transform.localScale;
            Enlarged = false;
            pressScale = transform.localScale;
            pressPosition = transform.position;
            pressCentre = Centre;
            pressReach = Vector3.Distance(grabbed, pressCentre);
        }

        public void Resize(Vector3 corner)
        {
            if (pressReach < .01f) return;
            ScaleTo(pressScale.x / openScale.x * Vector3.Distance(corner, pressCentre) / pressReach);
        }

        // Back to the size when the corner was grabbed: the hand was lost, so nothing is committed.
        public void CancelResize() => ScaleTo(pressScale.x / openScale.x);

        // The corner without a drag (look and tap, gamepad): the next of three sizes.
        public void StepSize()
        {
            BeginResize(Centre);
            float now = Scale;
            ScaleTo(now < .99f ? 1f : now < 1.29f ? 1.3f : .75f);
        }

        void ScaleTo(float scale)
        {
            scale = Mathf.Clamp(scale, MinScale, MaxScale);
            float change = scale * openScale.x / pressScale.x;
            transform.localScale = pressScale * change;
            transform.position = pressCentre + (pressPosition - pressCentre) * change;
        }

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
