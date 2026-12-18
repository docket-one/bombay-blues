using UnityEngine;

namespace BombayBlues.Shell
{
    // Placing things around the user by angle and distance (design.md 3: place in metres and degrees).
    public static class BBPlace
    {
        // The next row is 1.10 m away. Scale the panel as well as the distance
        // to keep text at the same visual angle and retain front-to-back ordering.
        public static float HallDistance(float distance) => Mathf.Min(distance,.48f + .14f*distance);
        public static Vector3 Direction(float yawDegrees, float pitchDegrees) =>
            Quaternion.Euler(-pitchDegrees, yawDegrees, 0f) * Vector3.forward;

        // At distance from center along yaw and pitch, facing the center, upright.
        public static void Around(Transform target, Vector3 center, float yawDegrees, float pitchDegrees, float distance)
        {
            if (target.TryGetComponent<BombayBlues.UI.BBCanvas>(out var canvas))
            {
                if (BombayBlues.UI.BBCanvas.InHall) distance = HallDistance(distance);
                if (!Mathf.Approximately(distance,canvas.Distance)) canvas.SetDistance(distance);
            }
            var direction = Direction(yawDegrees, pitchDegrees);
            target.SetPositionAndRotation(center + direction * distance, Quaternion.LookRotation(direction, Vector3.up));
        }

        // The angle a width in metres takes up at a distance, in degrees.
        public static float Degrees(float meters, float distance) => 2f * Mathf.Atan2(meters / 2f, distance) * Mathf.Rad2Deg;
    }
}
