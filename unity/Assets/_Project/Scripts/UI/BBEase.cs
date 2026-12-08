using UnityEngine;

namespace CardboardXR.UI
{
    // Bombay Blues' named easing curves (design/tokens.json "motion.curve", docs/design.md 7.2), as
    // CSS-style cubic Béziers from (0,0) to (1,1). Use these, never a raw curve.
    public static class BBEase
    {
        // Appearing: most of the motion at the start, so the response feels instant.
        public static float EaseOut(float t) => Bezier(0.32f, 0.72f, 0f, 1f, t);
        // Leaving: gets out of the way at the end.
        public static float EaseIn(float t) => Bezier(0.55f, 0f, 1f, 0.45f, t);
        // Moving or resizing while on screen.
        public static float EaseInOut(float t) => Bezier(0.77f, 0f, 0.175f, 1f, t);

        // y at x = t on the curve with control points (x1, y1), (x2, y2): Newton steps on x, then y.
        public static float Bezier(float x1, float y1, float x2, float y2, float t)
        {
            t = Mathf.Clamp01(t);
            var u = t;
            for (var i = 0; i < 6; i++)
            {
                var x = Cubic(x1, x2, u) - t;
                var dx = Slope(x1, x2, u);
                if (Mathf.Abs(x) < 1e-4f || Mathf.Abs(dx) < 1e-6f)
                    break;
                u = Mathf.Clamp01(u - x / dx);
            }
            return Cubic(y1, y2, u);
        }

        static float Cubic(float p1, float p2, float u) => ((1f - 3f * p2 + 3f * p1) * u + (3f * p2 - 6f * p1)) * u * u + 3f * p1 * u;

        static float Slope(float p1, float p2, float u) => 3f * (1f - 3f * p2 + 3f * p1) * u * u + 2f * (3f * p2 - 6f * p1) * u + 3f * p1;
    }
}
