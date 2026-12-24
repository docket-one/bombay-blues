using UnityEngine;

namespace BombayBlues.Experiences
{
    // How loud background music is, in every title: 0 (off) to 10, kept on the phone. Low unless you raise it.
    public static class BBMusic
    {
        const string k_Key = "bb.music.level";
        public const int Most = 10, Usual = 3;

        public static int Level
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(k_Key, Usual), 0, Most);
            set => PlayerPrefs.SetInt(k_Key, Mathf.Clamp(value, 0, Most));
        }

        // As a source's volume. Songs are levelled to the same loudness, so one number suits them all.
        public static float Volume => VolumeAt(Level);
        public static float VolumeAt(int level) => 0.6f * Mathf.Pow(level / (float)Most, 1.2f);
        public static string Name => Level == 0 ? "Music off" : $"Music {Level}";
    }
}
