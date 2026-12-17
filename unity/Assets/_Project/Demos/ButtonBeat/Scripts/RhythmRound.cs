using System;

namespace CardboardXR.ButtonBeat
{
    public enum Judgment { None, Perfect, Good, Miss }
    public sealed class RhythmRound
    {
        public readonly struct Note
        {
            public Note(double at, int lane) { At = at; Lane = lane; }
            public double At { get; }
            public int Lane { get; }
        }

        readonly double window, perfect;
        readonly Note[] notes;
        int cursor;
        public ReadOnlySpan<Note> Notes => notes;
        public int Cursor => cursor;
        public int Score { get; private set; }
        public int Hits { get; private set; }
        public int Misses { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public bool Finished => cursor == notes.Length;
        public double Duration => notes[notes.Length - 1].At + window;

        public RhythmRound(uint seed, bool expert) : this(seed, expert, expert ? 72 : 36, expert ? 132 : 96) { }

        public static RhythmRound DailyJam(DateTime localDate)
        {
            uint seed = (uint)(localDate.Year * 10000 + localDate.Month * 100 + localDate.Day);
            return new RhythmRound(seed, false, 256, 128);
        }

        RhythmRound(uint seed, bool expert, int noteCount, int beatsPerMinute)
        {
            uint state = seed == 0 ? 1u : seed;
            notes = new Note[noteCount];
            window = expert ? .115 : .185;
            perfect = expert ? .055 : .085;
            double beat = 60.0 / beatsPerMinute;
            int lane = 1;
            for (int i = 0; i < notes.Length; i++)
            {
                unchecked { state ^= state << 13; state ^= state >> 17; state ^= state << 5; }
                if (expert || i % 2 == 0) lane = (lane + 1 + (int)(state % 2)) % 3;
                notes[i] = new Note((4 + i) * beat, lane);
            }
        }

        public void Advance(double now)
        {
            if (double.IsNaN(now) || double.IsInfinity(now)) return;
            while (!Finished && now > notes[cursor].At + window) Miss();
        }

        public Judgment Press(double now, int lane)
        {
            if (double.IsNaN(now) || double.IsInfinity(now) || lane < 0 || lane > 2) return Judgment.None;
            Advance(now);
            if (Finished) return Judgment.None;
            var note = notes[cursor];
            if (now < note.At - window) return Judgment.None;
            if (note.Lane != lane) { Miss(); return Judgment.Miss; }
            cursor++; Hits++; Combo++;
            BestCombo = Math.Max(BestCombo, Combo);
            bool exact = Math.Abs(now - note.At) <= perfect;
            Score += (exact ? 100 : 60) * Math.Min(5, 1 + (Combo - 1) / 5);
            return exact ? Judgment.Perfect : Judgment.Good;
        }

        void Miss() { cursor++; Misses++; Combo = 0; }
    }
}
