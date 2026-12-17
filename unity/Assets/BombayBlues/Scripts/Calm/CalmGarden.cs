using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace BombayBlues.Calm
{
    /// <summary>
    /// The habit garden: it grows one step on each day you finish a session. It never shrinks and
    /// never scolds: missing days only pauses it (founder: Maloka-style habit, design.md 1: calm).
    /// </summary>
    [Serializable]
    public class GardenState
    {
        public const int CurrentSchema = 1;
        /// <summary>A session counts towards growth only if it lasted at least this long.</summary>
        public const float MinCountedSeconds = 60f;

        public int schema = CurrentSchema;
        public int stage;
        public int sessions;
        public float totalSeconds;
        public int daysPractised;
        /// <summary>Local date (yyyy-MM-dd) of the last day that grew the garden.</summary>
        public string lastGrowthDay = "";

        public static string DayKey(DateTime localNow) => localNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>
        /// Records a finished session. Returns true when the garden grew a step (the caller plays the
        /// growth moment). <paramref name="maxStage"/> comes from the pack's garden.
        /// </summary>
        public bool RecordSession(float seconds, DateTime localNow, int maxStage)
        {
            if (seconds <= 0) return false;
            sessions++;
            totalSeconds += seconds;
            if (seconds < MinCountedSeconds) return false;

            var today = DayKey(localNow);
            if (string.CompareOrdinal(today, lastGrowthDay) <= 0) return false; // already grew today, or the clock went back
            lastGrowthDay = today;
            daysPractised++;
            if (stage >= maxStage) return false;
            stage++;
            return true;
        }

        public bool PractisedToday(DateTime localNow) => lastGrowthDay == DayKey(localNow);
    }

    /// <summary>
    /// Saves the garden as JSON in the pack's save folder (PackSession.SaveDirectory), which
    /// survives pack updates and removal. Writes go to a temp file first; the previous save is kept
    /// as .bak and used if the main file is ever unreadable.
    /// </summary>
    public class GardenStore
    {
        public const string FileName = "garden.json";
        readonly string path;

        public GardenStore(string saveDirectory)
        {
            Directory.CreateDirectory(saveDirectory);
            path = Path.Combine(saveDirectory, FileName);
        }

        public GardenState Load()
        {
            return TryRead(path) ?? TryRead(path + ".bak") ?? new GardenState();
        }

        public void Save(GardenState state)
        {
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(state, true));
            if (File.Exists(path))
            {
                if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
                File.Move(path, path + ".bak");
            }
            File.Move(tmp, path);
        }

        static GardenState TryRead(string file)
        {
            try
            {
                if (!File.Exists(file)) return null;
                var s = JsonUtility.FromJson<GardenState>(File.ReadAllText(file));
                if (s == null || s.schema != GardenState.CurrentSchema || s.stage < 0 || s.sessions < 0) return null;
                if (s.lastGrowthDay == null) s.lastGrowthDay = "";
                return s;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Calm] could not read " + Path.GetFileName(file) + ": " + e.Message);
                return null;
            }
        }
    }
}
