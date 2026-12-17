using UnityEngine;

namespace BombayBlues.Auditorium
{
    /// <summary>
    /// Every number in the hall, in metres, in one place.
    /// Source: "Three Buildable Products" section 0.5 (the hall), plus the user's
    /// ruling that the screen may extend past the field of view, so it is built to
    /// 96 degrees horizontal at the middle row instead of fitting inside the lens.
    ///
    /// Frame of reference:
    ///   x = 0 is the centre line. y = 0 is the floor at the FRONT row.
    ///   z = 0 is the wall behind the last row. z = RoomDepth is the screen wall.
    ///   +z points at the screen, so a viewer looks along +z.
    /// </summary>
    public static class HallSpec
    {
        // ---------------------------------------------------------------- room
        public const float RoomWidth  = 22.40f;   // x: -11.20 .. +11.20
        public const float RoomDepth  = 15.00f;   // z: 0 (rear wall) .. 15 (screen wall)
        public const float RoomHeight = 15.60f;   // y: 0 .. 15.60

        // -------------------------------------------------------------- screen
        public const float MiddleRowDistance = 9.32f;    // eye to screen, middle row
        public const float HorizontalAngle   = 96.0f;    // the number the build hits
        public const float ScreenAspect      = 16f / 9f;

        public static readonly float ScreenWidth  = 2f * MiddleRowDistance * Mathf.Tan(HorizontalAngle * 0.5f * Mathf.Deg2Rad);
        public static readonly float ScreenHeight = ScreenWidth / ScreenAspect;

        public const float ScreenBottom = 3.05f;         // clears the heads in front; see Clearance()
        public static readonly float ScreenTop     = ScreenBottom + ScreenHeight;
        public static readonly float ScreenCentreY = ScreenBottom + ScreenHeight * 0.5f;

        public const float BezelWidth   = 0.20f;         // matte black surround, proud of the screen
        public const float BezelProud   = 0.02f;
        public const float PlinthHeight = 0.04f;         // blue LED strip under the bottom edge

        // Halo: a band outside the bezel. Ring is the shipped default; Wall widens it.
        public const float HaloBandRing = 0.45f;
        public const float HaloBandWall = 0.90f;

        // ------------------------------------------------------------- seating
        public const int   RowCount     = 9;
        public const float RowPitch     = 1.10f;
        public const float Rake         = 0.15f;         // each row toward the screen sits this much lower
        public const float FirstRowFromScreen = 4.00f;   // front row line
        public const float SeatWidth    = 0.62f;
        public const float ConsoleWidth = 0.30f;
        public const float SeatPairWidth = ConsoleWidth + SeatWidth * 2f;   // 1.54 m

        public const float EyeHeight      = 1.20f;       // eye above the viewer's own tread
        public const float HeadTopHeight  = 1.35f;       // head top above the viewer's own tread
        public const float EyeForwardOfRowLine = 0.18f;  // the eye sits this far in front of the row line
        public const float SeatTopHeight  = 0.45f;
        public const float BackTopHeight  = 1.32f;

        // --------------------------------------------------------------- light
        public const int   StarCount      = 900;
        public const float WallBaseLedY   = 0.05f;
        public const float WallBaseLedH   = 0.05f;
        public const float StepLedH       = 0.03f;
        public const float SlatWidth      = 0.05f;
        public const float SlatGap        = 0.02f;
        public const float BayWidth       = 3.60f;       // slat bays along the side walls
        public const float BayReveal      = 0.30f;
        public const float SoffitWidth    = 0.40f;
        public const float SoffitDrop     = 1.90f;

        public const float SpillRadius    = 22.0f;       // metres; the hall surface shader's falloff

        // ------------------------------------------------------------ geometry
        /// <summary>Distance from the screen to row i's front edge. i = 1 is the front row.</summary>
        public static float RowDistanceFromScreen(int i) { return FirstRowFromScreen + RowPitch * (i - 1); }

        /// <summary>World z of row i's step edge.</summary>
        public static float RowZ(int i) { return RoomDepth - RowDistanceFromScreen(i); }

        /// <summary>World y of row i's tread.</summary>
        public static float RowTreadY(int i) { return Rake * (i - 1); }

        /// <summary>The three seating positions the app offers. 0 = front, 1 = middle, 2 = back.</summary>
        public static readonly int[] ViewerRows = { 5, 6, 7 };

        public static float ViewerEyeZ(int position) { return RowZ(ViewerRows[position]) + EyeForwardOfRowLine; }
        public static float ViewerEyeY(int position) { return RowTreadY(ViewerRows[position]) + EyeHeight; }
        public static float ViewerDistanceFromScreen(int position) { return RoomDepth - ViewerEyeZ(position); }

        /// <summary>
        /// Vertical clearance in metres between the sight line from the viewer's eye to the
        /// bottom edge of the screen, and the top of the head one row ahead.
        /// Positive means the picture is clear. The rule is 0.10 m minimum.
        /// </summary>
        public static float Clearance(int position)
        {
            int row = ViewerRows[position];
            float eyeY = ViewerEyeY(position);
            float headTopInFront = RowTreadY(row - 1) + HeadTopHeight;
            float d = ViewerDistanceFromScreen(position);
            float sightAtRowAhead = eyeY + (ScreenBottom - eyeY) * (RowPitch / d);
            return sightAtRowAhead - headTopInFront;
        }

        public static bool Clears(int position) { return Clearance(position) >= 0.10f; }

        /// <summary>Horizontal angle the screen subtends from a seating position, in degrees.</summary>
        public static float HorizontalAngleFrom(int position)
        {
            float d = ViewerDistanceFromScreen(position);
            return 2f * Mathf.Atan((ScreenWidth * 0.5f) / d) * Mathf.Rad2Deg;
        }

        /// <summary>Vertical angle from the eye to the top edge of the screen, in degrees.</summary>
        public static float TopEdgeAngleFrom(int position)
        {
            float d = ViewerDistanceFromScreen(position);
            return Mathf.Atan((ScreenTop - ViewerEyeY(position)) / d) * Mathf.Rad2Deg;
        }

        public static int SeatsPerRow()
        {
            int pairs = Mathf.FloorToInt(RoomWidth / SeatPairWidth);
            return pairs * 2;
        }

        public static string PositionName(int position)
        {
            if (position == 0) return "front";
            if (position == 1) return "middle";
            return "back";
        }

        /// <summary>Logs the numbers a developer needs to see. Called once at startup.</summary>
        public static void Log()
        {
            Debug.Log(string.Format(
                "[HALL] screen {0:F2} x {1:F2} m, bottom {2:F2}, top {3:F2}, centre {4:F2}",
                ScreenWidth, ScreenHeight, ScreenBottom, ScreenTop, ScreenCentreY));

            for (int p = 0; p < 3; p++)
            {
                Debug.Log(string.Format(
                    "[HALL] row {0} ({1}): eye {2:F2} m, {3:F2} m from the screen, {4:F1} deg horizontal, top edge {5:F1} deg up, clearance {6:F3} m {7}",
                    ViewerRows[p], PositionName(p), ViewerEyeY(p), ViewerDistanceFromScreen(p),
                    HorizontalAngleFrom(p), TopEdgeAngleFrom(p), Clearance(p),
                    Clears(p) ? "PASS" : "FAIL"));
            }

            Debug.Log(string.Format("[HALL] {0} seats per row, {1} rows, {2} seats",
                SeatsPerRow(), RowCount, SeatsPerRow() * RowCount));
        }
    }
}
