using UnityEngine;

namespace BombayBlues.UI
{
    // Lazy follow for things that stay with the user without swimming: the dock and toasts
    // (design.md 3.3). They hold still while the head is within a dead zone, then spring after it
    // (motion.spring.follow) until nearly there and nearly still.
    public static class BBFollow
    {
        const float k_Settled = 1f;
        // A damped spring that eases out of rest and into place, taking about this long, no faster than
        // k_MaxSpeed degrees a second. A plain exponential catch-up felt locked to the head.
        public const float k_SmoothTime = 0.5f;
        const float k_MaxSpeed = 90f;

        // The next heading: unchanged while the head is within deadZone, then springing toward it.
        // Pure, for testing.
        public static float Yaw(float yaw, float headYaw, float deadZone, ref bool following, ref float speed, float deltaTime)
        {
            var off = Mathf.Abs(Mathf.DeltaAngle(yaw, headYaw));
            if (!following && off > deadZone)
                following = true;
            if (following && off < k_Settled && Mathf.Abs(speed) < 5f)
            {
                following = false;
                speed = 0f;
            }
            if (!following)
                return yaw;
            return Mathf.SmoothDampAngle(yaw, headYaw, ref speed, k_SmoothTime, k_MaxSpeed, deltaTime);
        }

        // Which way a transform faces around the vertical, in degrees, or fallback when it looks
        // straight up or down.
        public static float HeadingOf(Transform head, float fallback)
        {
            var flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            return flat.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(flat.normalized).eulerAngles.y : fallback;
        }
    }
}
