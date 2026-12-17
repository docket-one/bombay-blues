using UnityEngine;

namespace BombayBlues.Input
{
    // Fit a line to a short, contiguous ring of world-space palm samples.
    // Times are relative to now to avoid subtracting large squared clock values.
    public static class BBReleaseMotion
    {
        public const float Window = 0.1f;
        public const float MaxSpeed = 6f;

        public static Vector3 Estimate(float[] times, Vector3[] positions, int next, int count, float now)
        {
            if (count < 3) return Vector3.zero;
            var newest = (next + times.Length - 1) % times.Length;
            var origin = positions[newest];
            float sum = 0, squares = 0, previous = 0;
            var delta = Vector3.zero;
            var weighted = Vector3.zero;
            int n = 0;
            for (; n < count; n++)
            {
                var i = (newest - n + times.Length) % times.Length;
                var t = times[i] - now;
                if (t > 0 || t < -Window || previous - t > 0.055f || (n > 0 && t >= previous))
                    break;
                var p = positions[i] - origin;
                sum += t;
                squares += t * t;
                delta += p;
                weighted += p * t;
                previous = t;
            }
            if (n < 3 || times[newest] - now - previous < 0.025f) return Vector3.zero;
            var d = n * squares - sum * sum;
            if (!(d > 0.000001f)) return Vector3.zero;
            var velocity = (weighted * n - delta * sum) / d;
            if (float.IsNaN(velocity.sqrMagnitude) || float.IsInfinity(velocity.sqrMagnitude)) return Vector3.zero;
            return Vector3.ClampMagnitude(velocity, MaxSpeed);
        }
    }
}
