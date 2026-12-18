using CardboardXR.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace BombayBlues.Shell
{
    // Navigate the same visible controls as gaze, including curved tile layouts.
    public sealed class BBPadFocus
    {
        Selectable focus;
        Vector3 heading;
        bool ownsRay;

        public void Clear(GazePointer gaze)
        {
            if (ownsRay && gaze) gaze.RayOverride = null;
            ownsRay = false;
            focus = null;
        }

        public static float Score(Vector2 offset, Vector2 direction)
        {
            float along = Vector2.Dot(offset, direction);
            float across = Mathf.Abs(offset.x * direction.y - offset.y * direction.x);
            return along <= .005f || across > along * 1.8f ? float.PositiveInfinity : along + 2.5f * across;
        }

        static bool Visible(GazePointer gaze, Selectable button, Transform modal, out Ray ray)
        {
            ray = default;
            if (!button || !button.isActiveAndEnabled || !button.IsInteractable() ||
                (modal && !button.transform.IsChildOf(modal)) ||
                !(button.transform is RectTransform rect) || !button.GetComponentInParent<GazeCanvas>()) return false;
            var eyes = gaze.transform;
            ray = new Ray(eyes.position, rect.TransformPoint(rect.rect.center) - eyes.position);
            return Vector3.Dot(eyes.forward,ray.direction) > .55f &&
                gaze.Peek(ray,out var hit,out _) && hit && hit.GetComponentInParent<Selectable>() == button;
        }

        public void Update(GazePointer gaze, Vector2 direction, Transform modal)
        {
            var eyes = gaze.transform;
            if (ownsRay && (!Visible(gaze,focus,modal,out _) || Vector3.Angle(heading,eyes.forward) > 12f))
            {
                Clear(gaze);
                gaze.UpdateGaze();
            }
            if (direction != Vector2.zero)
            {
                var current = gaze.Target ? gaze.Target.GetComponentInParent<Selectable>() : null;
                var origin = eyes.InverseTransformDirection(gaze.RayOverride?.direction ?? eyes.forward);
                float best = float.PositiveInfinity;
                Selectable next = null;
                foreach (var button in Selectable.allSelectablesArray)
                {
                    if (button == current || !Visible(gaze,button,modal,out var ray)) continue;
                    var v = eyes.InverseTransformDirection(ray.direction);
                    float score = Score(new Vector2(v.x/v.z-origin.x/origin.z,v.y/v.z-origin.y/origin.z),direction);
                    if (score >= best) continue;
                    next = button;
                    best = score;
                }
                if (next)
                {
                    focus = next;
                    heading = eyes.forward;
                    ownsRay = true;
                }
            }
            if (!ownsRay || !Visible(gaze,focus,modal,out var selected)) return;
            gaze.RayOverride = selected;
            gaze.UpdateGaze();
        }
    }
}
