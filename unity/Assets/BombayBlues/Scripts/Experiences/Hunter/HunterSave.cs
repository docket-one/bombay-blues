using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // What is kept between rounds, in two copies: if the newer one is damaged, the one before it is used.
    [Serializable]
    public sealed class HunterSave
    {
        const string k_Now = "bb.hunter.save", k_Before = "bb.hunter.save.before";

        public int Points, Night = 1, Reached = 1, Rounds, Won, Catches, Escapes, Waited;
        public bool Learned;
        // What you chose last.
        public int Place, Mode, Side, Fur, Power;
        public string Kind = "Grinner";

        // What each monster costs, in the order of HunterCast.Monsters.
        static readonly int[] s_Price = { 0, 250, 600, 2400, 1700, 1100, 3200 };

        public static int Price(string kind) => Array.IndexOf(HunterCast.Monsters, kind) is var i && i >= 0 ? s_Price[i] : 0;
        public bool Has(string kind) => Points >= Price(kind);

        // The next one to earn; null when you have them all.
        public string Next
        {
            get
            {
                string next = null;
                foreach (var kind in HunterCast.Monsters)
                    if (!Has(kind) && (next == null || Price(kind) < Price(next)))
                        next = kind;
                return next;
            }
        }

        public static HunterSave Load() => Read(k_Now) ?? Read(k_Before) ?? new HunterSave();

        // A length in front shows whether all of it arrived.
        static HunterSave Read(string key)
        {
            var text = PlayerPrefs.GetString(key, "");
            var cut = text.IndexOf('|');
            if (cut < 1 || !int.TryParse(text[..cut], out var sum) || sum != Sum(text[(cut + 1)..]))
                return null;
            try
            {
                var save = JsonUtility.FromJson<HunterSave>(text[(cut + 1)..]);
                save.Reached = Mathf.Clamp(save.Reached, 1, HunterMatch.Nights);
                save.Night = Mathf.Clamp(save.Night, 1, save.Reached);
                save.Mode = Mathf.Clamp(save.Mode, 0, 3);
                save.Side = Mathf.Clamp(save.Side, 0, 2);
                save.Power = Mathf.Clamp(save.Power, 0, HunterMatch.Powers.Length - 1);
                save.Fur = Mathf.Clamp(save.Fur, 0, HunterCast.Furs.Length - 1);
                save.Place = Mathf.Clamp(save.Place, 0, 1);
                if (Array.IndexOf(HunterCast.Monsters, save.Kind) < 0 || !save.Has(save.Kind))
                    save.Kind = "Grinner";
                return save;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        static int Sum(string text)
        {
            var sum = 17;
            foreach (var c in text)
                sum = (sum * 31 + c) & 0x3fffffff;
            return sum;
        }

        public void Keep()
        {
            var text = JsonUtility.ToJson(this);
            if (Read(k_Now) != null)
                PlayerPrefs.SetString(k_Before, PlayerPrefs.GetString(k_Now));
            PlayerPrefs.SetString(k_Now, $"{Sum(text)}|{text}");
            PlayerPrefs.Save();
        }

        public static void Forget()
        {
            PlayerPrefs.DeleteKey(k_Now);
            PlayerPrefs.DeleteKey(k_Before);
            PlayerPrefs.Save();
        }
    }
}
