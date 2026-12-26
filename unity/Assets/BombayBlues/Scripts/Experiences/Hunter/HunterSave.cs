using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // What is kept between rounds, in two copies: if the newer one is damaged, the one before it is used.
    [Serializable]
    public sealed class HunterSave
    {
        const string k_Now = "bb.hunter.save", k_Before = "bb.hunter.save.before";

        public int Points, Night = 1, Rounds, Won, Catches, Escapes, Waited;
        // How many nights you got out of, in each building.
        public int[] Out = new int[3];
        // Saves from before 26 December 2026: the furthest night of the first two buildings.
        public int Reached;
        public bool Learned;
        // What you chose last.
        public int Place, Mode, Side, Fur, Power;
        public string Kind = "Grinner";

        // What each monster costs, in the order of HunterCast.Monsters.
        static readonly int[] s_Price = { 0, 250, 600, 2400, 1700, 1100, 3200 };

        public static int Price(string kind) => Array.IndexOf(HunterCast.Monsters, kind) is var i && i >= 0 ? s_Price[i] : 0;
        public bool Has(string kind) => Points >= Price(kind);

        // Each building's first night is open; getting out of one opens the next.
        public bool Open(int night) => night >= 1 && night <= HunterMatch.Nights && (night - 1) % HunterMatch.Each <= Out[(night - 1) / HunterMatch.Each];

        public void GotOut(int night)
        {
            ref var most = ref Out[(night - 1) / HunterMatch.Each];
            most = Mathf.Max(most, (night - 1) % HunterMatch.Each + 1);
            Night = Mathf.Min(night + 1, HunterMatch.Nights);
        }

        // The next open night that way, or the same one.
        public int Beside(int by)
        {
            for (var night = Night + by; night >= 1 && night <= HunterMatch.Nights; night += by)
                if (Open(night))
                    return night;
            return Night;
        }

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
                if (save.Out == null || save.Out.Length != 3)
                    save.Out = new int[3];
                for (var i = 0; i < 3; i++)
                    save.Out[i] = Mathf.Clamp(Mathf.Max(save.Out[i], i < 2 ? save.Reached - 1 - HunterMatch.Each * i : 0), 0, HunterMatch.Each);
                save.Reached = 0;
                if (!save.Open(save.Night))
                    save.Night = 1;
                save.Mode = Mathf.Clamp(save.Mode, 0, 3);
                save.Side = Mathf.Clamp(save.Side, 0, 2);
                save.Power = Mathf.Clamp(save.Power, 0, HunterMatch.Powers.Length - 1);
                save.Fur = Mathf.Clamp(save.Fur, 0, HunterCast.Furs.Length - 1);
                save.Place = Mathf.Clamp(save.Place, 0, 2);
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
