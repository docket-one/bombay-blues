using UnityEngine;
using UnityEngine.Rendering;

namespace BombayBlues.Auditorium
{
    // Generate the supplied auditorium once during scene compilation.
    internal sealed class SharedHall
    {
        Transform transform;
        public Material SurfaceMat;    // carpet, the floor
        public Material WallMat;       // oak slats
        public Material CeilingMat;    // plaster
        public Material SeatMat;       // leather
        public Material ConsoleMat;    // darker oak
        public Material MatteMat;      // the bezel and the screen wall
        public Material LiveMat;
        public Material StaticMat;
        // Albedo in linear space. Section 0.5.5: nothing is pure black, the carpet is the
        // darkest surface at about 8 percent and the oak at about 25.
        // Vertex colour is a tint, not the albedo: the albedo comes from the generated detail
        // textures. Alpha is the smoothness multiplier, so 1 leaves the material's value alone.
        static readonly Color Carpet      = new Color(1.00f, 1.00f, 1.00f, 1f);
        static readonly Color Oak         = new Color(1.00f, 1.00f, 1.00f, 1f);
        static readonly Color OakDark     = new Color(0.85f, 0.85f, 0.85f, 1f);
        static readonly Color MatteBlack  = new Color(1.00f, 1.00f, 1.00f, 1f);
        static readonly Color CeilingCol  = new Color(1.00f, 1.00f, 1.00f, 1f);
        static readonly Color SoffitCol   = new Color(0.90f, 0.90f, 0.90f, 1f);
        static readonly Color SeatCol     = new Color(1.00f, 1.00f, 1.00f, 1f);
        static readonly Color SeatBaseCol = new Color(0.70f, 0.70f, 0.70f, 1f);
        static readonly Color ArmCol      = new Color(0.85f, 0.85f, 0.85f, 1f);
        static readonly Color ConsoleCol  = new Color(1.00f, 1.00f, 1.00f, 1f);
        static readonly Color DrinkCol    = new Color(0.32f, 0.20f, 0.12f, 1f);
        // From the reference room: the LEDs are a bright cyan, not a deep blue, and the star
        // field is a cold white. The oak is warmer than a neutral brown, because that is what
        // makes the room read as a room and not as a dark box.
        static readonly Color LedBlue     = new Color(0.32f, 0.85f, 1.00f, 1f);
        static readonly Color StarCol     = new Color(0.92f, 0.96f, 1.00f, 1f);

        public static SharedHall Build(Transform parent)
        {
            GameObject go = new GameObject("SharedHall");
            if (parent != null) go.transform.SetParent(parent, false);

            SharedHall hall = new SharedHall { transform = go.transform };
            hall.CreateMaterials();
            hall.BuildFloor();
            hall.BuildWalls();
            hall.BuildCeiling();
            hall.BuildSeating();
            hall.BuildScreen();

            return hall;
        }

        void CreateMaterials()
        {
            Shader surface = Shader.Find("BombayBlues/HallSurface");

            // Smoothness and normal strength are what separate these surfaces from each other:
            // carpet has almost no specular, leather a broad one, oak a tighter one, and the
            // matte black around the screen none at all.
            SurfaceMat = Surface(surface, DetailTextures.CarpetAlbedo, DetailTextures.CarpetNormal,
                                 Color.white, 0.05f, 0f, 1.0f, 0.05f);
            WallMat    = Surface(surface, DetailTextures.OakAlbedo, DetailTextures.OakNormal,
                                 Color.white, 0.32f, 0f, 1.0f, 0.03f);
            CeilingMat = Surface(surface, DetailTextures.PlasterAlbedo, DetailTextures.PlasterNormal,
                                 Color.white, 0.08f, 0f, 0.6f, 0.02f);
            SeatMat    = Surface(surface, DetailTextures.LeatherAlbedo, DetailTextures.LeatherNormal,
                                 Color.white, 0.52f, 0f, 1.0f, 0.02f);
            ConsoleMat = Surface(surface, DetailTextures.OakAlbedo, DetailTextures.OakNormal,
                                 new Color(0.72f, 0.66f, 0.60f), 0.45f, 0f, 0.8f, 0.02f);
            MatteMat   = Surface(surface, DetailTextures.MatteAlbedo, DetailTextures.MatteNormal,
                                 Color.white, 0.10f, 0f, 0.5f, 0.04f);

            LiveMat = new Material(Shader.Find("BombayBlues/Emissive"));
            LiveMat.SetFloat("_Twinkle", 0f);
            LiveMat.SetFloat("_Intensity", 2.2f);

            StaticMat = new Material(Shader.Find("BombayBlues/Emissive"));
            StaticMat.SetFloat("_Twinkle", 1f);
            StaticMat.SetFloat("_Intensity", 1.1f);

        }

        static Material Surface(Shader s, Texture2D albedo, Texture2D normal, Color tint,
                                float smoothness, float metallic, float bump, float ambient)
        {
            Material m = new Material(s);
            if (albedo != null) m.SetTexture("_MainTex", albedo);
            if (normal != null) m.SetTexture("_BumpMap", normal);
            m.SetColor("_Color", tint);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_BumpScale", bump);
            m.SetFloat("_Ambient", ambient);
            m.SetFloat("_SpillGain", 1.4f);
            return m;
        }

        // ------------------------------------------------------------------ floor
        void BuildFloor()
        {
            MeshKit k = new MeshKit();
            k.UvScale = 1.2f;              // one carpet tile per 1.2 m
            Vector3 up = Vector3.up;
            float halfW = HallSpec.RoomWidth * 0.5f;

            // Flat apron in front of the first row, level with the front row's tread.
            float apronStart = HallSpec.RowZ(1) + HallSpec.RowPitch;
            k.Quad(new Vector3(-halfW, 0f, apronStart), new Vector3(halfW, 0f, apronStart),
                   new Vector3(halfW, 0f, HallSpec.RoomDepth), new Vector3(-halfW, 0f, HallSpec.RoomDepth), Carpet, up);

            // Stepped treads and the riser at the front of each step.
            for (int i = 1; i <= HallSpec.RowCount; i++)
            {
                float y = HallSpec.RowTreadY(i);
                float zRear = HallSpec.RowZ(i);
                float zFront = zRear + HallSpec.RowPitch;

                k.Quad(new Vector3(-halfW, y, zRear), new Vector3(halfW, y, zRear),
                       new Vector3(halfW, y, zFront), new Vector3(-halfW, y, zFront), Carpet, up);

                if (i > 1)
                {
                    float yFront = HallSpec.RowTreadY(i - 1);
                    k.Quad(new Vector3(-halfW, yFront, zFront), new Vector3(halfW, yFront, zFront),
                           new Vector3(halfW, y, zFront), new Vector3(-halfW, y, zFront), Carpet, Vector3.forward);
                }
            }

            // Flat platform behind the last row.
            float rearZ = HallSpec.RowZ(HallSpec.RowCount);
            float rearY = HallSpec.RowTreadY(HallSpec.RowCount);
            k.Quad(new Vector3(-halfW, rearY, 0f), new Vector3(halfW, rearY, 0f),
                   new Vector3(halfW, rearY, rearZ), new Vector3(-halfW, rearY, rearZ), Carpet, up);

            k.Build("Hall_Floor", SurfaceMat, transform);
        }

        // ------------------------------------------------------------------ walls
        void BuildWalls()
        {
            MeshKit k = new MeshKit();
            k.UvScale = 0.55f;             // the oak tile holds eight slats, so 6.9 cm a slat
            MeshKit front = new MeshKit();
            front.UvScale = 1.0f;
            float halfW = HallSpec.RoomWidth * 0.5f;
            float depth = HallSpec.RoomDepth;
            float height = HallSpec.RoomHeight;

            // Front wall (the screen wall) in matte black, and the wall behind the last row in
            // the same matte: the room is dark at both ends so the picture is the only bright
            // thing in it.
            front.Quad(new Vector3(-halfW, 0f, depth), new Vector3(halfW, 0f, depth),
                       new Vector3(halfW, height, depth), new Vector3(-halfW, height, depth), Color.white, Vector3.back);
            front.Quad(new Vector3(halfW, 0f, 0f), new Vector3(-halfW, 0f, 0f),
                       new Vector3(-halfW, height, 0f), new Vector3(halfW, height, 0f), Color.white, Vector3.forward);

            // Side walls: a dark backing plane, then vertical oak slats in bays.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = halfW * side;
                Vector3 inward = new Vector3(-side, 0f, 0f);

                k.Quad(new Vector3(x, 0f, 0f), new Vector3(x, 0f, depth),
                       new Vector3(x, height, depth), new Vector3(x, height, 0f), OakDark, inward);

                float bayStart = HallSpec.BayReveal;
                int slatIndex = 0;
                while (bayStart < depth - HallSpec.BayReveal)
                {
                    float bayEnd = Mathf.Min(bayStart + HallSpec.BayWidth, depth - HallSpec.BayReveal);
                    float pitch = HallSpec.SlatWidth + HallSpec.SlatGap;
                    float xSlat = x - side * 0.02f;   // 2 cm proud of the backing

                    for (float z = bayStart; z + HallSpec.SlatWidth <= bayEnd; z += pitch)
                    {
                        float shade = 0.85f + 0.15f * Mathf.PerlinNoise(slatIndex * 0.37f, side * 3.1f);
                        Color c = new Color(Oak.r * shade, Oak.g * shade, Oak.b * shade, 1f);
                        k.Quad(new Vector3(xSlat, 0f, z), new Vector3(xSlat, 0f, z + HallSpec.SlatWidth),
                               new Vector3(xSlat, height, z + HallSpec.SlatWidth), new Vector3(xSlat, height, z), c, inward);
                        slatIndex++;
                    }

                    bayStart += HallSpec.BayWidth + HallSpec.BayReveal;
                }
            }

            k.Build("Hall_Walls", WallMat, transform);
            front.Build("Hall_FrontWall", MatteMat, transform);
        }

        // ---------------------------------------------------------------- ceiling
        void BuildCeiling()
        {
            float halfW = HallSpec.RoomWidth * 0.5f;
            float depth = HallSpec.RoomDepth;
            float height = HallSpec.RoomHeight;
            float dropY = height - HallSpec.SoffitDrop;
            float w = HallSpec.SoffitWidth;
            Vector3 down = Vector3.down;

            MeshKit k = new MeshKit();
            k.UvScale = 3.0f;
            k.Quad(new Vector3(-halfW, height, 0f), new Vector3(-halfW, height, depth),
                   new Vector3(halfW, height, depth), new Vector3(halfW, height, 0f), CeilingCol, down);

            // Perimeter soffit: a bottom band plus its inner face, four sides.
            k.Quad(new Vector3(-halfW, dropY, 0f), new Vector3(halfW, dropY, 0f),
                   new Vector3(halfW, dropY, w), new Vector3(-halfW, dropY, w), SoffitCol, down);
            k.Quad(new Vector3(-halfW, dropY, w), new Vector3(halfW, dropY, w),
                   new Vector3(halfW, height, w), new Vector3(-halfW, height, w), SoffitCol, Vector3.forward);

            k.Quad(new Vector3(-halfW, dropY, depth - w), new Vector3(halfW, dropY, depth - w),
                   new Vector3(halfW, dropY, depth), new Vector3(-halfW, dropY, depth), SoffitCol, down);
            k.Quad(new Vector3(-halfW, dropY, depth - w), new Vector3(halfW, dropY, depth - w),
                   new Vector3(halfW, height, depth - w), new Vector3(-halfW, height, depth - w), SoffitCol, Vector3.back);

            k.Quad(new Vector3(-halfW, dropY, w), new Vector3(-halfW, dropY, depth - w),
                   new Vector3(-halfW + w, dropY, depth - w), new Vector3(-halfW + w, dropY, w), SoffitCol, down);
            k.Quad(new Vector3(-halfW + w, dropY, w), new Vector3(-halfW + w, dropY, depth - w),
                   new Vector3(-halfW + w, height, depth - w), new Vector3(-halfW + w, height, w), SoffitCol, Vector3.right);

            k.Quad(new Vector3(halfW - w, dropY, w), new Vector3(halfW - w, dropY, depth - w),
                   new Vector3(halfW, dropY, depth - w), new Vector3(halfW, dropY, w), SoffitCol, down);
            k.Quad(new Vector3(halfW - w, dropY, w), new Vector3(halfW - w, dropY, depth - w),
                   new Vector3(halfW - w, height, depth - w), new Vector3(halfW - w, height, w), SoffitCol, Vector3.left);

            k.Build("Hall_Ceiling", CeilingMat, transform);

            // The star field: 600 emissive points, irregular, one mesh, one material.
            MeshKit stars = new MeshKit();
            Random.State prev = Random.state;
            Random.InitState(20261211);
            float innerX = halfW - w - 0.2f;
            float innerZ0 = w + 0.2f;
            float innerZ1 = depth - w - 0.2f;
            float starY = height - 0.01f;

            for (int i = 0; i < HallSpec.StarCount; i++)
            {
                // Triangular density across the width and the depth, so the field is dense over
                // the seats and thins toward the cove, which is how the reference photograph
                // reads. Two uniforms summed is the cheapest way to get that.
                float sx = (Random.value + Random.value - 1f) * innerX;
                float sz = Mathf.Lerp(innerZ0, innerZ1, (Random.value + Random.value) * 0.5f);
                float s = Random.Range(0.006f, 0.016f) * 0.5f;
                float a = Random.Range(0.30f, 1.0f);
                Color c = new Color(StarCol.r, StarCol.g, StarCol.b, a);
                stars.Quad(new Vector3(sx - s, starY, sz - s), new Vector3(sx + s, starY, sz - s),
                           new Vector3(sx + s, starY, sz + s), new Vector3(sx - s, starY, sz + s), c, Vector3.down);
            }
            Random.state = prev;

            stars.Build("Hall_Stars", StaticMat, transform);
        }

        // ---------------------------------------------------------------- seating
        void BuildSeating()
        {
            MeshKit seats = new MeshKit();
            seats.UvScale = 0.5f;          // leather grain, one tile per 50 cm
            MeshKit consoles = new MeshKit();
            consoles.UvScale = 0.4f;

            int pairs = Mathf.FloorToInt(HallSpec.RoomWidth / HallSpec.SeatPairWidth);
            float rowWidth = pairs * HallSpec.SeatPairWidth;
            float startX = -rowWidth * 0.5f;

            for (int i = 1; i <= HallSpec.RowCount; i++)
            {
                float y = HallSpec.RowTreadY(i);
                float z = HallSpec.RowZ(i);

                for (int p = 0; p < pairs; p++)
                {
                    float x0 = startX + p * HallSpec.SeatPairWidth;

                    AddConsole(consoles, new Vector3(x0 + HallSpec.ConsoleWidth * 0.5f, y, z));
                    AddSeat(seats, new Vector3(x0 + HallSpec.ConsoleWidth + HallSpec.SeatWidth * 0.5f, y, z));
                    AddSeat(seats, new Vector3(x0 + HallSpec.ConsoleWidth + HallSpec.SeatWidth * 1.5f, y, z));
                }
            }

            seats.Build("Hall_Seats", SeatMat, transform);
            consoles.Build("Hall_Consoles", ConsoleMat, transform);
        }

        /// <summary>
        /// A recliner, not a box: a chamfered plinth, a cushion tilted 6 degrees nose-up, a
        /// backrest leaning 12 degrees with its front face on the row line (the sight-line
        /// arithmetic in HallSpec depends on that), a headrest, and one armrest on the console
        /// side. 220 triangles, so 252 of them is about 55k triangles in one draw call.
        /// </summary>
        void AddSeat(MeshKit k, Vector3 origin)
        {
            // Plinth, narrower than the cushion so the seat reads as resting on something.
            k.RoundedBox(Matrix4x4.TRS(origin + new Vector3(0f, 0.15f, 0.16f), Quaternion.identity, Vector3.one),
                         new Vector3(0.44f, 0.30f, 0.42f), 0.030f, SeatBaseCol);

            // Cushion, top at 0.48 m.
            Quaternion tilt = Quaternion.Euler(6f, 0f, 0f);
            k.RoundedBox(Matrix4x4.TRS(origin + new Vector3(0f, 0.40f, 0.19f), tilt, Vector3.one),
                         new Vector3(0.62f, 0.17f, 0.56f), 0.055f, SeatCol);

            // One tall back with a rounded crown, like the reference room: no separate headrest
            // block, because the photograph's chairs are a single upholstered shape.
            Quaternion lean = Quaternion.Euler(-12f, 0f, 0f);
            k.RoundedBox(Matrix4x4.TRS(origin + new Vector3(0f, 0.86f, -0.07f), lean, Vector3.one),
                         new Vector3(0.60f, 1.00f, 0.18f), 0.085f, SeatCol);

            // One wide armrest on the console side, with a recessed cupholder in its top. Two per
            // seat would interpenetrate inside a pair.
            k.RoundedBox(Matrix4x4.TRS(origin + new Vector3(-0.315f, 0.62f, 0.10f), Quaternion.identity, Vector3.one),
                         new Vector3(0.14f, 0.10f, 0.54f), 0.032f, ArmCol);
            k.Disc(Matrix4x4.TRS(origin + new Vector3(-0.315f, 0.672f, 0.26f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one),
                   0.032f, 8, SeatBaseCol);
        }

        void AddConsole(MeshKit k, Vector3 origin)
        {
            // Table top at armrest height, 0.62 m, with a chamfered edge like the seats.
            k.RoundedBox(Matrix4x4.TRS(origin + new Vector3(0f, 0.595f, 0.05f), Quaternion.identity, Vector3.one),
                         new Vector3(HallSpec.ConsoleWidth, 0.05f, 0.60f), 0.018f, ConsoleCol);
            k.Box(Matrix4x4.TRS(origin + new Vector3(0f, 0.29f, 0.05f), Quaternion.identity, Vector3.one),
                  new Vector3(0.09f, 0.56f, 0.09f), SeatBaseCol);

            // One drink per table.
            k.Cylinder(Matrix4x4.TRS(origin + new Vector3(0f, 0.695f, 0.22f), Quaternion.identity, Vector3.one),
                       0.040f, 0.15f, 8, DrinkCol, DrinkCol);
        }

        // ------------------------------------------------------------ reflection probe
        /// <summary>
        /// One probe for the room, re-rendered a face per frame every few seconds. The bezel and
        /// the floor pick up the picture, which is the difference between a lit room and a room
        /// with a bright rectangle in it.
        /// </summary>
        void BuildScreen()
        {
            float halfW = HallSpec.ScreenWidth * 0.5f;
            float zScreen = HallSpec.RoomDepth - 0.01f;
            float zBezel = HallSpec.RoomDepth - 0.03f;
            float zHalo = HallSpec.RoomDepth - 0.04f;

            // Bezel: matte black frame, 0.20 m, proud of the screen.
            MeshKit bezel = new MeshKit();
            float bx = halfW + HallSpec.BezelWidth;
            float by0 = HallSpec.ScreenBottom - HallSpec.BezelWidth;
            float by1 = HallSpec.ScreenTop + HallSpec.BezelWidth;
            Vector3 back = Vector3.back;

            bezel.Quad(new Vector3(-bx, by0, zBezel), new Vector3(bx, by0, zBezel),
                       new Vector3(bx, HallSpec.ScreenBottom, zBezel), new Vector3(-bx, HallSpec.ScreenBottom, zBezel), MatteBlack, back);
            bezel.Quad(new Vector3(-bx, HallSpec.ScreenTop, zBezel), new Vector3(bx, HallSpec.ScreenTop, zBezel),
                       new Vector3(bx, by1, zBezel), new Vector3(-bx, by1, zBezel), MatteBlack, back);
            bezel.Quad(new Vector3(-bx, by0, zBezel), new Vector3(-halfW, by0, zBezel),
                       new Vector3(-halfW, by1, zBezel), new Vector3(-bx, by1, zBezel), MatteBlack, back);
            bezel.Quad(new Vector3(halfW, by0, zBezel), new Vector3(bx, by0, zBezel),
                       new Vector3(bx, by1, zBezel), new Vector3(halfW, by1, zBezel), MatteBlack, back);
            bezel.UvScale = 1.0f;
            bezel.Build("Hall_Bezel", MatteMat, transform);

            // Live LEDs: the plinth under the screen, the wall base line, every step nosing.
            MeshKit leds = new MeshKit();
            Vector3 fwd = Vector3.forward;

            float plinthTop = by0 - 0.01f;
            leds.Quad(new Vector3(-halfW, plinthTop - HallSpec.PlinthHeight, zHalo), new Vector3(halfW, plinthTop - HallSpec.PlinthHeight, zHalo),
                      new Vector3(halfW, plinthTop, zHalo), new Vector3(-halfW, plinthTop, zHalo), LedBlue, back);

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (HallSpec.RoomWidth * 0.5f - 0.05f);
                Vector3 inward = new Vector3(-side, 0f, 0f);
                leds.Quad(new Vector3(x, HallSpec.WallBaseLedY, 0f), new Vector3(x, HallSpec.WallBaseLedY, HallSpec.RoomDepth),
                          new Vector3(x, HallSpec.WallBaseLedY + HallSpec.WallBaseLedH, HallSpec.RoomDepth),
                          new Vector3(x, HallSpec.WallBaseLedY + HallSpec.WallBaseLedH, 0f), LedBlue, inward);
            }

            float halfRoom = HallSpec.RoomWidth * 0.5f;
            for (int i = 2; i <= HallSpec.RowCount; i++)
            {
                float y = HallSpec.RowTreadY(i);
                float z = HallSpec.RowZ(i) + HallSpec.RowPitch + 0.005f;
                leds.Quad(new Vector3(-halfRoom, y - HallSpec.StepLedH, z), new Vector3(halfRoom, y - HallSpec.StepLedH, z),
                          new Vector3(halfRoom, y, z), new Vector3(-halfRoom, y, z), LedBlue, fwd);
            }

            // The reference room's brightest features, in order: a vertical strip at the front
            // edge of each side wall, a bright line where the seating platform meets the floor,
            // and the wall base line. All of them cyan.
            float wallTop = HallSpec.RoomHeight - HallSpec.SoffitDrop;

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (HallSpec.RoomWidth * 0.5f - 0.02f);
                Vector3 inward = new Vector3(-side, 0f, 0f);
                float zStrip = HallSpec.RoomDepth - 0.10f;

                // Full-height strip at the screen end of the side wall.
                leds.Quad(new Vector3(x, 0.06f, zStrip - 0.03f), new Vector3(x, 0.06f, zStrip + 0.03f),
                          new Vector3(x, wallTop - 0.10f, zStrip + 0.03f), new Vector3(x, wallTop - 0.10f, zStrip - 0.03f),
                          LedBlue, inward);

                // A dim warm line along the top of the slats, where the cove meets the wall: the
                // reference room washes its wood warm from above and cool from below, and that
                // contrast is most of why it looks expensive.
                Color dim = new Color(1.00f, 0.72f, 0.42f, 0.26f);
                leds.Quad(new Vector3(x, wallTop - 0.04f, 0.1f), new Vector3(x, wallTop - 0.04f, zStrip - 0.05f),
                          new Vector3(x, wallTop, zStrip - 0.05f), new Vector3(x, wallTop, 0.1f), dim, inward);
            }

            // The line across the front of the seating, set into the floor: the glow at the
            // bottom of the reference room's photograph.
            float zFront = HallSpec.RowZ(1) + HallSpec.RowPitch;
            float halfRoomW = HallSpec.RoomWidth * 0.5f;
            leds.Quad(new Vector3(-halfRoomW, 0.004f, zFront - 0.05f), new Vector3(halfRoomW, 0.004f, zFront - 0.05f),
                      new Vector3(halfRoomW, 0.004f, zFront + 0.05f), new Vector3(-halfRoomW, 0.004f, zFront + 0.05f),
                      LedBlue, Vector3.up);

            leds.Build("Hall_LiveLeds", LiveMat, transform);
        }

        /// <summary>Where the screen is, for the spill term in the hall shader.</summary>
    }
}
