using UnityEngine;

namespace BombayBlues.Shell
{
    // Placing things around the user by angle and distance (design.md 3: place in metres and degrees).
    public static class BBPlace
    {
        public static Vector3 Direction(float yawDegrees, float pitchDegrees) =>
            Quaternion.Euler(-pitchDegrees, yawDegrees, 0f) * Vector3.forward;

        // At distance from center along yaw and pitch, facing the center, upright.
        public static void Around(Transform target, Vector3 center, float yawDegrees, float pitchDegrees, float distance)
        {
            var direction = Direction(yawDegrees, pitchDegrees);
            target.SetPositionAndRotation(center + direction * distance, Quaternion.LookRotation(direction, Vector3.up));
        }

        // The angle a width in metres takes up at a distance, in degrees.
        public static float Degrees(float meters, float distance) => 2f * Mathf.Atan2(meters / 2f, distance) * Mathf.Rad2Deg;
    }
}
