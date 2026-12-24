using System.Collections.Generic;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // The Dome's shape, in metres: the middle of its floor at the origin, the stage towards +z. The scene is
    // built from this and the show is seated by it, so the two always agree.
    public static class DomeHall
    {
        public const float Radius = 52f;
        public static readonly Vector3 Centre = new(0f, 6f, 0f);
        public static readonly Vector3 Stage = new(0f, 0f, 27f);
        // Pictures are drawn to look right from here, in the middle of the seats.
        public static readonly Vector3 Sweet = new(0f, 13f, -13f);

        // How high the screen's lower edge is, seen from the dome's centre (degrees), so many degrees round
        // from the stage: down behind the stage in front, over your head behind.
        public static float Edge(float yaw)
        {
            yaw = Mathf.Abs(Mathf.DeltaAngle(0f, yaw));
            return Mathf.Lerp(-6f, 58f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(68f, 172f, yaw)));
        }

        public static Vector3 OnScreen(float yaw, float up) => Centre + Quaternion.Euler(-up, yaw, 0f) * Vector3.forward * Radius;

        // Where a line from inside meets the screen.
        public static Vector3 Hit(Vector3 from, Vector3 toward)
        {
            toward = toward.normalized;
            var offset = from - Centre;
            var along = Vector3.Dot(offset, toward);
            return from + toward * (-along + Mathf.Sqrt(Mathf.Max(0f, along * along - offset.sqrMagnitude + Radius * Radius)));
        }

        // A level of seats: rows in arcs round the stage, each one higher than the last.
        public readonly struct Level
        {
            public readonly float Near, Low, Rake;
            public readonly int Rows;
            public Level(float near, float low, float rake, int rows) => (Near, Low, Rake, Rows) = (near, low, rake, rows);
            public float Out(int row) => Near + row * RowGap;
            public float Height(int row) => Low + row * RowGap * Rake;
        }

        public const float RowGap = 1.05f, SeatGap = 0.62f, HalfArc = 74f;
        // Stepped back rather than hung over each other: every seat sees the whole screen.
        public static readonly Level[] Levels = { new(13f, 0.4f, 0.26f, 15), new(31f, 6f, 0.5f, 13), new(47f, 14.5f, 0.72f, 11) };

        // Round the stage, 0 straight back from it.
        public static Vector3 At(Level level, int row, float round) =>
            Stage + Quaternion.Euler(0f, 180f + round, 0f) * Vector3.forward * level.Out(row) + Vector3.up * level.Height(row);

        // Room for a person between here and the wall.
        public static bool Fits(Vector3 seat) => (seat + Vector3.up * 1.5f - Centre).magnitude < Radius - 2f;

        public static readonly string[] SeatNames = { "Front", "Middle", "High" };
        static readonly (int level, int row)[] s_Seats = { (0, 4), (1, 3), (2, 2) };
        public static Vector3 Seat(int seat) => At(Levels[s_Seats[seat].level], s_Seats[seat].row, 0f);
        public static Vector3 Eye(int seat) => Seat(seat) + new Vector3(0f, 1.18f, 0.08f);

        // Every seat: where it is and which way is the stage.
        public static IEnumerable<(int level, int row, Vector3 at, float round)> Seats()
        {
            for (var l = 0; l < Levels.Length; l++)
            {
                for (var row = 0; row < Levels[l].Rows; row++)
                {
                    var step = SeatGap / Levels[l].Out(row) * Mathf.Rad2Deg;
                    var half = Mathf.FloorToInt(HalfArc / step);
                    for (var i = -half; i <= half; i++)
                    {
                        var round = i * step;
                        // Four aisles.
                        var aisle = Mathf.Abs(Mathf.Abs(round) - 22f) * Mathf.Deg2Rad * Levels[l].Out(row) < 0.75f || Mathf.Abs(Mathf.Abs(round) - 50f) * Mathf.Deg2Rad * Levels[l].Out(row) < 0.75f;
                        var at = At(Levels[l], row, round);
                        if (!aisle && Fits(at))
                            yield return (l, row, at, round);
                    }
                }
            }
        }
    }
}
