namespace BombayBlues.Calm
{
    /// <summary>Every word Calm shows (design.md 5.2: short and plain; no medical claims).</summary>
    public static class CalmText
    {
        public const string Rhythm = "Rhythm";
        public const string Length = "Length";
        public const string Tones = "Tones";
        public const string On = "On";
        public const string Off = "Off";
        public const string Begin = "Begin";
        public const string End = "End";
        public const string Again = "Again";
        public const string Done = "Done";

        public static string Caption(BreathPhase phase)
        {
            switch (phase)
            {
                case BreathPhase.Inhale: return "Breathe in";
                case BreathPhase.Exhale: return "Breathe out";
                default: return "Hold";
            }
        }

        public static string Minutes(int minutes) => minutes + " min";

        /// <summary>"4 min left", then "Less than a minute" in the last minute.</summary>
        public static string TimeLeft(float seconds)
        {
            if (seconds < 60f) return "Less than a minute";
            int minutes = (int)System.Math.Ceiling(seconds / 60f);
            return minutes + " min left";
        }

        /// <summary>The garden line on the start panel.</summary>
        public static string GardenLine(GardenState garden, int steps, System.DateTime localNow)
        {
            if (garden.stage >= steps) return "Your garden is fully grown. Come back to breathe any time.";
            if (garden.PractisedToday(localNow)) return "Practised today. Your garden grows again tomorrow.";
            if (garden.stage == 0) return "Breathe for a minute or more and your garden starts to grow.";
            return "Your garden: step " + garden.stage + " of " + steps;
        }

        /// <summary>The end card's headline: what you did.</summary>
        public static string Breathed(float seconds)
        {
            if (seconds < 60f) return "A short breath.";
            int minutes = (int)System.Math.Round(seconds / 60f);
            return minutes == 1 ? "1 minute of breathing." : minutes + " minutes of breathing.";
        }

        /// <summary>The end card's second line: what happened to the garden, and what's next.</summary>
        public static string GardenResult(bool grew, float seconds, GardenState garden, int steps)
        {
            if (grew) return garden.stage >= steps
                ? "Your garden is fully grown. Well done."
                : "Your garden grew: step " + garden.stage + " of " + steps + ".";
            if (seconds < GardenState.MinCountedSeconds) return "Breathe for a minute or more to grow your garden.";
            if (garden.stage >= steps) return "Your garden is fully grown.";
            return "Practised today: your garden grows again tomorrow.";
        }
    }
}
