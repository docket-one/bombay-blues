using System;

namespace BombayBlues.Experiences
{
    // Nine windows; the three presets are created by legal moves from the all-lit state.
    public sealed class DioramaBoard
    {
        const int AllLit = (1 << 9) - 1;
        static readonly int[][] Seeds = { new[] { 0,4 }, new[] { 2,6,4 }, new[] { 0,2,7,8 } };
        public const int Windows = 9;
        public static int LevelCount => Seeds.Length;
        public int Level { get; }
        public int Lights { get; private set; }
        public int Moves { get; private set; }
        public bool Solved => Lights == AllLit;

        public DioramaBoard(int level)
        {
            if (level < 0) throw new ArgumentOutOfRangeException(nameof(level));
            Level = level;
            Reset();
        }

        public bool IsLit(int window) => (uint)window < Windows && (Lights & (1 << window)) != 0;

        public void Reset()
        {
            Lights = AllLit;
            if (Level < LevelCount)
            {
                foreach (int tile in Seeds[Level]) Lights ^= MaskFor(tile);
            }
            else
            {
                int[] tiles = {0,1,2,3,4,5,6,7,8};
                var rng = new Random(unchecked(Level * 17389 + 2753));
                int presses = 4 + Level % 4;
                for (int i=0;i<presses;i++)
                {
                    int other = rng.Next(i,Windows);
                    (tiles[i],tiles[other]) = (tiles[other],tiles[i]);
                    Lights ^= MaskFor(tiles[i]);
                }
                if (Lights==AllLit) Lights ^= MaskFor(Level%Windows);
            }
            Moves = 0;
        }

        public bool Press(int window)
        {
            if ((uint)window >= Windows || Solved) return false;
            Lights ^= MaskFor(window);
            Moves++;
            return true;
        }

        public static int MaskFor(int window)
        {
            if ((uint)window >= Windows) return 0;
            int r = window / 3, c = window % 3;
            int result = 1 << window;
            if (r > 0) result |= 1 << (window - 3);
            if (r < 2) result |= 1 << (window + 3);
            if (c > 0) result |= 1 << (window - 1);
            if (c < 2) result |= 1 << (window + 1);
            return result;
        }
    }

    // Pure one-shot recognizer shared by button, pinch and head-gaze input.
    public sealed class DioramaDwell
    {
        public const float Seconds = 1f;
        int target = -1;
        float elapsed;
        bool latched;
        bool consumedByDwell;
        bool armed;
        public float Progress => latched || target < 0 ? 0f : elapsed / Seconds;

        public bool AcceptDirect(int id)
        {
            if (target == id && consumedByDwell) return false;
            target = id;
            elapsed = 0f;
            latched = true;
            consumedByDwell = false;
            return true;
        }

        public bool Step(int id, float dt)
        {
            if (id != target)
            {
                target = id;
                elapsed = 0f;
                latched = false;
                consumedByDwell = false;
            }
            if (id < 0) { armed = true; return false; }
            if (!armed || latched) return false;
            if (float.IsNaN(dt) || dt < 0f) return false;
            elapsed = Math.Min(Seconds, elapsed + dt);
            if (elapsed < Seconds) return false;
            latched = true;
            consumedByDwell = true;
            return true;
        }
    }
}
