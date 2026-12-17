using System;
using System.IO;
using UnityEngine;

namespace BombayBlues.Calm
{
    /// <summary>Your last choices in this pack (rhythm, length, tones), saved beside the garden.</summary>
    [Serializable]
    public class CalmPrefs
    {
        public const string FileName = "prefs.json";

        public string pattern = "";
        public int minutes = 3;
        public bool tones = true;

        public static CalmPrefs Load(string saveDirectory)
        {
            try
            {
                var path = Path.Combine(saveDirectory, FileName);
                if (File.Exists(path))
                {
                    var p = JsonUtility.FromJson<CalmPrefs>(File.ReadAllText(path));
                    if (p != null) { p.pattern = p.pattern ?? ""; return p; }
                }
            }
            catch (Exception e) { Debug.LogWarning("[Calm] prefs unreadable, using defaults: " + e.Message); }
            return new CalmPrefs();
        }

        public void Save(string saveDirectory)
        {
            try
            {
                Directory.CreateDirectory(saveDirectory);
                File.WriteAllText(Path.Combine(saveDirectory, FileName), JsonUtility.ToJson(this));
            }
            catch (Exception e) { Debug.LogWarning("[Calm] prefs not saved: " + e.Message); }
        }
    }
}
