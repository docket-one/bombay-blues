using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // Six clubs, one after another, each better than the last. Saved after every match and at half-time, with the save
    // before it kept in case one is damaged.
    [Serializable]
    public sealed class FootballSeason
    {
        const string k_Key = "bb.gfc.season", k_Before = "bb.gfc.season.before";

        public readonly struct Club
        {
            public readonly string Name;
            public readonly float Skill;
            public readonly Color Pulse;
            public readonly bool City;                       // on the glass pitch among the towers
            public readonly FootballGame.Weather Weather;
            public Club(string name, float skill, Color pulse, bool city, FootballGame.Weather weather) => (Name, Skill, Pulse, City, Weather) = (name, skill, pulse, city, weather);
        }

        public static readonly Club[] Clubs =
        {
            new("Paper Moons", 0.05f, new Color(0.95f, 0.75f, 0.15f), false, FootballGame.Weather.Clear),
            new("Harbour Lights", 0.22f, new Color(0.10f, 0.95f, 0.55f), false, FootballGame.Weather.Rain),
            new("Iron Orchard", 0.40f, new Color(0.75f, 1f, 0.10f), true, FootballGame.Weather.Clear),
            new("Salt & Thunder", 0.58f, new Color(0.65f, 0.20f, 1f), true, FootballGame.Weather.Rain),
            new("Red Meridian", 0.78f, new Color(1f, 0.30f, 0.05f), false, FootballGame.Weather.Snow),
            new("Night Kings", 1f, new Color(1f, 0.08f, 0.38f), true, FootballGame.Weather.Snow),
        };

        public int Round, Won, Drawn, Lost, For, Against, Yours, Best;
        public string Results = "";                          // W, D or L for each match played
        // A match left after half-time.
        public bool Halfway;
        public int HalfHome, HalfAway;

        public bool Over => Round >= Clubs.Length;
        public int Points => Won * 3 + Drawn;
        // Earned by winning, never bought.
        public bool HasRedLocal => Won >= 2 || PlayerPrefs.GetInt("bb.gfc.redlocal", 0) == 1;

        public static FootballSeason Load() => Read(k_Key) ?? Read(k_Before) ?? new FootballSeason();

        static FootballSeason Read(string key)
        {
            try
            {
                var season = JsonUtility.FromJson<FootballSeason>(PlayerPrefs.GetString(key, ""));
                return season != null && season.Round is >= 0 and <= 6 && season.Won >= 0 && season.Won + season.Drawn + season.Lost == season.Round ? season : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        public void Save()
        {
            var last = PlayerPrefs.GetString(k_Key, "");
            if (last.Length > 0 && Read(k_Key) != null)
                PlayerPrefs.SetString(k_Before, last);
            PlayerPrefs.SetString(k_Key, JsonUtility.ToJson(this));
            if (HasRedLocal)
                PlayerPrefs.SetInt("bb.gfc.redlocal", 1);
            PlayerPrefs.Save();
        }

        public void Played(int home, int away, int yours)
        {
            if (Over)
                return;
            Round++;
            Results = (Results ?? "") + (home > away ? 'W' : home < away ? 'L' : 'D');
            if (home > away)
                Won++;
            else if (home < away)
                Lost++;
            else
                Drawn++;
            (For, Against, Yours) = (For + home, Against + away, Yours + yours);
            Best = Mathf.Max(Best, Points);
            (Halfway, HalfHome, HalfAway) = (false, 0, 0);
            Save();
        }

        public static void Forget()
        {
            foreach (var key in new[] { k_Key, k_Before, "bb.gfc.redlocal" })
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }
}
