using System;

namespace BombayBlues.Experiences
{
    // Deterministic fictional arcade race, independent from Unity, rendering and any device transport.
    public sealed class DroneSoloRace
    {
        public struct Point
        {
            public float X, Z;
            public Point(float x, float z) { X = x; Z = z; }
        }
        public const float Radius = 0.62f;
        public const float Speed = 3.4f;
        public const int Laps = 2;
        public readonly Point[] Gates;
        public Point Position { get; private set; }
        public int Passed { get; private set; }
        public int TargetIndex { get { return Passed % Gates.Length; } }
        public float Seconds { get; private set; }
        public bool Finished { get { return Passed == Gates.Length * Laps; } }
        public DroneSoloRace(int course)
        {
            Gates = course == 0
                ? new[] { new Point(-2.2f, 6f), new Point(-1.6f, 9f), new Point(1.6f, 9f), new Point(2.2f, 6f), new Point(0, 5f) }
                : course == 1
                ? new[] { new Point(2.2f, 6f), new Point(-1.8f, 7.4f), new Point(2.1f, 9f), new Point(-2.2f, 9.3f), new Point(0, 5f) }
                : new[] { new Point(0, 9.5f), new Point(-2.4f, 8f), new Point(2.4f, 8f), new Point(1.3f, 5.5f), new Point(0, 5f) };
            Position = new Point(0, 5f);
        }
        // Direction cosine relative to the neutral pose. Ignore small involuntary motion.
        public static float Axis(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return 0f;
            return Math.Sign(value) * Math.Min(1f, Math.Max(0f, (Math.Abs(value) - .05f) / .25f));
        }
        public Point Assist()
        {
            var target = Gates[TargetIndex];
            return new Point(target.X - Position.X, target.Z - Position.Z);
        }
        static float Clamp(float x, float min, float max) { return Math.Max(min, Math.Min(max, x)); }
        public void Step(float x, float z, float dt)
        {
            if (Finished || float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z) || !(dt > 0) || dt > 0.1f) return;
            Seconds += dt;
            var mag = Math.Sqrt((double)x*x + (double)z*z);
            if (mag < 0.15) return;
            var prev = Position;
            Position = new Point(Clamp(prev.X + (float)(x / Math.Max(1, mag)) * Speed * dt, -3.2f, 3.2f),
                                 Clamp(prev.Z + (float)(z / Math.Max(1, mag)) * Speed * dt, 4.3f, 10.1f));
            var gate = Gates[TargetIndex];
            float dx = Position.X - prev.X, dz = Position.Z - prev.Z, length = dx*dx + dz*dz;
            var projection = length == 0 ? 0 : Clamp(((gate.X - prev.X)*dx + (gate.Z - prev.Z)*dz) / length, 0, 1);
            float gx = prev.X + projection*dx - gate.X, gz = prev.Z + projection*dz - gate.Z;
            if (gx*gx + gz*gz <= Radius*Radius) Passed++;
        }
    }
}
