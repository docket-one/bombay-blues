using UnityEngine;

namespace BombayBlues.Auditorium
{
    /// <summary>
    /// Every texture in the hall is generated here, from a fixed seed, at startup. Nothing is
    /// downloaded and nothing is bought: the oak grain, the carpet pile, the leather grain and the
    /// plaster are all value noise pushed through a height field, and the normal map is that same
    /// height field differenced, so the bump lines up with the grain instead of sitting on top of
    /// it. That is most of the difference between "a grey room" and "a room".
    ///
    /// Cost: about 60 ms once, on the loading frame, for roughly 3 MB of texture memory.
    /// </summary>
    public static class DetailTextures
    {
        public static Texture2D OakAlbedo { get { if (_oakA == null) BuildOak(); return _oakA; } }
        public static Texture2D OakNormal { get { if (_oakN == null) BuildOak(); return _oakN; } }
        public static Texture2D CarpetAlbedo { get { if (_carpetA == null) BuildCarpet(); return _carpetA; } }
        public static Texture2D CarpetNormal { get { if (_carpetN == null) BuildCarpet(); return _carpetN; } }
        public static Texture2D LeatherAlbedo { get { if (_leatherA == null) BuildLeather(); return _leatherA; } }
        public static Texture2D LeatherNormal { get { if (_leatherN == null) BuildLeather(); return _leatherN; } }
        public static Texture2D MatteAlbedo { get { if (_matteA == null) BuildMatte(); return _matteA; } }
        public static Texture2D MatteNormal { get { if (_matteN == null) BuildMatte(); return _matteN; } }
        public static Texture2D PlasterAlbedo { get { if (_plasterA == null) BuildPlaster(); return _plasterA; } }
        public static Texture2D PlasterNormal { get { if (_plasterN == null) BuildPlaster(); return _plasterN; } }

        static Texture2D _oakA, _oakN, _carpetA, _carpetN, _leatherA, _leatherN, _matteA, _matteN, _plasterA, _plasterN;

        // ------------------------------------------------------------------ noise
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1274126177;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0x7fffffff) / 2147483647f;
            }
        }

        static float ValueNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3f - 2f * xf);
            float v = yf * yf * (3f - 2f * yf);
            float a = Hash(xi, yi, seed);
            float b = Hash(xi + 1, yi, seed);
            float c = Hash(xi, yi + 1, seed);
            float d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        static float Fbm(float x, float y, int seed, int octaves)
        {
            float sum = 0f, amp = 0.5f, f = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * ValueNoise(x * f, y * f, seed + i * 37);
                norm += amp;
                f *= 2f;
                amp *= 0.5f;
            }
            return sum / Mathf.Max(norm, 0.0001f);
        }

        // -------------------------------------------------------------- texture kit
        static Texture2D NewTexture(int size, bool repeat)
        {
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, true);
            t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            return t;
        }

        /// <summary>Turns a height field into a tangent-space normal map. y up, +z out.</summary>
        static Texture2D NormalFromHeight(float[] h, int size, float strength)
        {
            Texture2D t = NewTexture(size, true);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int yUp = (y + 1) % size;
                int yDn = (y - 1 + size) % size;
                for (int x = 0; x < size; x++)
                {
                    int xR = (x + 1) % size;
                    int xL = (x - 1 + size) % size;
                    float dx = (h[y * size + xL] - h[y * size + xR]) * strength;
                    float dy = (h[yDn * size + x] - h[yUp * size + x]) * strength;
                    Vector3 n = new Vector3(dx, dy, 1f).normalized;
                    px[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            t.SetPixels(px);
            t.Apply(true, false);
            return t;
        }

        // -------------------------------------------------------------------- oak
        static void BuildOak()
        {
            const int S = 512;
            float[] height = new float[S * S];
            Color[] px = new Color[S * S];

            // Vertical slats, 8 to a tile, with a 2 px shadow gap and a bevel at each edge.
            for (int y = 0; y < S; y++)
            {
                float v = (float)y / S;
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S;
                    float slat = u * 8f;
                    float inSlat = slat - Mathf.Floor(slat);
                    float gap = Mathf.SmoothStep(0f, 0.06f, inSlat) * Mathf.SmoothStep(1f, 0.94f, inSlat);

                    // Grain: long streaks along the slat, broken up across it.
                    float grain = Fbm(u * 90f, v * 6f, 11, 4);
                    float streak = Fbm(u * 220f, v * 2f, 23, 3);
                    float figure = Fbm(u * 14f, v * 3f, 31, 3);

                    float h = gap * (0.55f + 0.25f * grain + 0.2f * figure);
                    height[y * S + x] = h;

                    float tone = 0.72f + 0.5f * (grain - 0.5f) + 0.35f * (figure - 0.5f) + 0.12f * (streak - 0.5f);
                    tone = Mathf.Clamp(tone, 0.35f, 1.15f) * (0.35f + 0.65f * gap);

                    // Warm walnut, slightly red, dark in the gaps.
                    Color c = new Color(0.295f * tone, 0.190f * tone, 0.105f * tone, 1f);
                    px[y * S + x] = c;
                }
            }

            _oakA = NewTexture(S, true);
            _oakA.SetPixels(px);
            _oakA.Apply(true, false);
            _oakN = NormalFromHeight(height, S, 2.2f);
        }

        // ----------------------------------------------------------------- carpet
        static void BuildCarpet()
        {
            const int S = 256;
            float[] height = new float[S * S];
            Color[] px = new Color[S * S];

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;
                    float pile = Fbm(u * 160f, v * 160f, 7, 3);        // fine tufts
                    float weave = Fbm(u * 40f, v * 40f, 13, 2);        // the weave under it
                    float mottle = Fbm(u * 6f, v * 6f, 19, 2);         // a stain-free low-frequency shift

                    height[y * S + x] = 0.35f * pile + 0.4f * weave + 0.25f * mottle;

                    float tone = 0.75f + 0.5f * (pile - 0.5f) + 0.3f * (mottle - 0.5f);
                    tone = Mathf.Clamp(tone, 0.45f, 1.1f);
                    px[y * S + x] = new Color(0.082f * tone, 0.078f * tone, 0.088f * tone, 1f);
                }
            }

            _carpetA = NewTexture(S, true);
            _carpetA.SetPixels(px);
            _carpetA.Apply(true, false);
            _carpetN = NormalFromHeight(height, S, 1.1f);
        }

        // ---------------------------------------------------------------- leather
        static void BuildLeather()
        {
            const int S = 256;
            float[] height = new float[S * S];
            Color[] px = new Color[S * S];

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;

                    // Pebble grain: ridged noise makes cells rather than hills.
                    float n = Fbm(u * 70f, v * 70f, 3, 3);
                    float cells = 1f - Mathf.Abs(n * 2f - 1f);
                    float creases = 1f - Mathf.Abs(Fbm(u * 18f, v * 18f, 41, 2) * 2f - 1f);
                    float wear = Fbm(u * 5f, v * 5f, 53, 2);

                    height[y * S + x] = 0.65f * cells + 0.35f * creases;

                    float tone = 0.8f + 0.35f * (cells - 0.5f) + 0.25f * (wear - 0.5f);
                    tone = Mathf.Clamp(tone, 0.55f, 1.15f);
                    px[y * S + x] = new Color(0.115f * tone, 0.100f * tone, 0.095f * tone, 1f);
                }
            }

            _leatherA = NewTexture(S, true);
            _leatherA.SetPixels(px);
            _leatherA.Apply(true, false);
            _leatherN = NormalFromHeight(height, S, 1.6f);
        }

        // ------------------------------------------------------------------ matte
        static void BuildMatte()
        {
            const int S = 128;
            float[] height = new float[S * S];
            Color[] px = new Color[S * S];

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;
                    float n = Fbm(u * 110f, v * 110f, 29, 2);
                    height[y * S + x] = n;
                    float tone = 0.9f + 0.2f * (n - 0.5f);
                    px[y * S + x] = new Color(0.045f * tone, 0.045f * tone, 0.048f * tone, 1f);
                }
            }

            _matteA = NewTexture(S, true);
            _matteA.SetPixels(px);
            _matteA.Apply(true, false);
            _matteN = NormalFromHeight(height, S, 0.5f);
        }

        // ---------------------------------------------------------------- plaster
        static void BuildPlaster()
        {
            const int S = 256;
            float[] height = new float[S * S];
            Color[] px = new Color[S * S];

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;
                    float n = Fbm(u * 26f, v * 26f, 61, 3);
                    float fine = Fbm(u * 130f, v * 130f, 67, 2);
                    height[y * S + x] = 0.7f * n + 0.3f * fine;
                    float tone = 0.85f + 0.3f * (n - 0.5f) + 0.15f * (fine - 0.5f);
                    px[y * S + x] = new Color(0.062f * tone, 0.062f * tone, 0.068f * tone, 1f);
                }
            }

            _plasterA = NewTexture(S, true);
            _plasterA.SetPixels(px);
            _plasterA.Apply(true, false);
            _plasterN = NormalFromHeight(height, S, 0.7f);
        }
    }
}
