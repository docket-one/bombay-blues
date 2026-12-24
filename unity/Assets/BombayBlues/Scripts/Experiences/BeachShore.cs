using UnityEngine;

namespace BombayBlues.Experiences
{
    // Where Starlit Beach's sea meets its sand, in metres round the seat (origin at the eyes, +Z ahead),
    // drawn once as a curve: for each yaw, how far below eye level the foam line is, and where the water
    // ends (the rocks, or as far out as a hand can stir it). The land, the sea, the hands and the stones all use it.
    //
    // Waves: one reaches the shore every Period seconds. Art/Shaders/BeachWaves.hlsl holds the same numbers.
    public static class BeachShore
    {
        public const float Eye = 1.35f;
        public const float YawFrom = -168f, YawTo = 111f;
        public const float Period = 8f;
        // How far out a hand can stir the sea, and how far a stone can skip from there.
        public const float Reach = 11f;

        // yaw, foam line's pitch down, water's far end's pitch down (degrees).
        static readonly Vector3[] s_Line =
        {
            new(-168f, 4.8f, 4.3f), new(-160f, 8.2f, 4.3f), new(-155f, 10.7f, 4.4f), new(-145f, 14.7f, 4.4f),
            new(-138f, 16.8f, 2.6f), new(-130f, 18.7f, 2f), new(-120f, 21f, 2f), new(-100f, 23.7f, 2f),
            new(-85f, 27f, 2f), new(-75f, 29.2f, 2f), new(-60f, 30.4f, 2f), new(-50f, 32f, 2f),
            new(-40f, 32.9f, 2f), new(-30f, 32.4f, 2f), new(-20f, 31.4f, 2f), new(-10f, 30.9f, 2f),
            new(0f, 31.2f, 2f), new(10f, 30.1f, 2f), new(20f, 29.4f, 2f), new(40f, 27.1f, 2f),
            new(55f, 25.2f, 2.2f), new(62f, 23.8f, 4.4f), new(70f, 22f, 5.1f), new(75f, 20.1f, 5.2f),
            new(85f, 18.5f, 5.2f), new(95f, 16.2f, 5.6f), new(100f, 15f, 6f), new(107f, 11.5f, 6.6f),
            new(111f, 8f, 7.6f),
        };

        static Vector2[] s_Points;

        static Vector2 Pitches(float yaw)
        {
            if (yaw <= s_Line[0].x)
                return new Vector2(s_Line[0].y, s_Line[0].z);
            for (var i = 1; i < s_Line.Length; i++)
            {
                if (yaw > s_Line[i].x)
                    continue;
                var t = Mathf.InverseLerp(s_Line[i - 1].x, s_Line[i].x, yaw);
                return Vector2.Lerp(new Vector2(s_Line[i - 1].y, s_Line[i - 1].z), new Vector2(s_Line[i].y, s_Line[i].z), t);
            }
            return new Vector2(s_Line[^1].y, s_Line[^1].z);
        }

        // Averaged a little, so the line has no corners.
        static Vector2 Smooth(float yaw) => (Pitches(yaw - 3f) + Pitches(yaw) * 2f + Pitches(yaw + 3f)) / 4f;

        static float Metres(float pitch) => Eye / Mathf.Tan(pitch * Mathf.Deg2Rad);

        public static bool HasSea(float yaw) => yaw >= YawFrom && yaw <= YawTo;
        public static float Near(float yaw) => Metres(Smooth(yaw).x);
        public static float Far(float yaw) => Mathf.Max(Near(yaw) + 0.05f, Metres(Smooth(yaw).y));

        public static float Yaw(Vector3 point) => Mathf.Atan2(point.x, point.z) * Mathf.Rad2Deg;

        // Metres out to sea from the foam line, square to it; negative on the sand.
        public static float Offshore(float x, float z)
        {
            if (s_Points == null)
            {
                var points = new Vector2[141];
                for (var i = 0; i < points.Length; i++)
                {
                    var yaw = Mathf.Lerp(YawFrom, YawTo, i / (points.Length - 1f));
                    points[i] = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad)) * Near(yaw);
                }
                s_Points = points;
            }
            var point = new Vector2(x, z);
            var nearest = float.MaxValue;
            for (var i = 1; i < s_Points.Length; i++)
            {
                var a = s_Points[i - 1];
                var along = s_Points[i] - a;
                var t = Mathf.Clamp01(Vector2.Dot(point - a, along) / along.sqrMagnitude);
                nearest = Mathf.Min(nearest, (point - a - along * t).sqrMagnitude);
            }
            var at = Mathf.Atan2(x, z) * Mathf.Rad2Deg;
            var sea = HasSea(at) && point.magnitude > Near(at);
            return sea ? Mathf.Sqrt(nearest) : -Mathf.Sqrt(nearest);
        }

        public static bool IsWater(Vector3 point)
        {
            var yaw = Yaw(point);
            var r = new Vector2(point.x, point.z).magnitude;
            return HasSea(yaw) && r > Near(yaw) && r < Far(yaw);
        }

        // Where a ray meets water near enough to touch. The sea is flat at eye height below the origin.
        public static bool TryHit(Ray ray, out Vector3 point)
        {
            point = default;
            if (ray.direction.y > -0.01f || ray.origin.y <= -Eye)
                return false;
            point = ray.GetPoint((-Eye - ray.origin.y) / ray.direction.y);
            return new Vector2(point.x, point.z).sqrMagnitude < Reach * Reach && IsWater(point);
        }

        // 0..1 through the current wave: 0 as it reaches the shore.
        public static float Phase(float time) => Mathf.Repeat(time / Period, 1f);
    }
}
