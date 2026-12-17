using System.Collections.Generic;
using UnityEngine;

namespace BombayBlues.Calm
{
    /// <summary>
    /// What a Calm pack contains (engine API 1). One asset of this type goes in the pack's
    /// Pack Definition assets; the world itself is the pack's entry scene.
    /// </summary>
    [CreateAssetMenu(menuName = "Bombay Blues/Calm Pack Data", fileName = "CalmPackData")]
    public class CalmPackData : ScriptableObject
    {
        public const string AssetName = "CalmPackData";

        [Tooltip("Rhythms offered in this world. Empty = the app's presets.")]
        public List<BreathPattern> patterns = new List<BreathPattern>();
        [Tooltip("Session lengths offered, in minutes")]
        public List<int> minutes = new List<int> { 1, 3, 5, 10 };
        [Tooltip("How many growth steps the garden has (the scene shows stage 0..gardenStages)")]
        [Range(1, 60)] public int gardenStages = 21;

        public IReadOnlyList<BreathPattern> Patterns => patterns.Count > 0 ? (IReadOnlyList<BreathPattern>)patterns : BreathPattern.Presets;

        /// <summary>Problems that should stop the pack being built or opened.</summary>
        public List<string> Problems()
        {
            var list = new List<string>();
            foreach (var p in Patterns)
            {
                var problem = p?.Problem();
                if (problem != null) list.Add(problem);
            }
            if (minutes == null || minutes.Count == 0) list.Add("no session lengths");
            else foreach (var m in minutes) if (m < 1 || m > 60) list.Add("session length " + m + " min is outside 1–60");
            if (gardenStages < 1) list.Add("garden needs at least one stage");
            return list;
        }
    }
}
