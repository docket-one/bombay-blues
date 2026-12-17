using UnityEngine;

namespace BombayBlues.Calm
{
    /// <summary>
    /// How the breathing light looks at a given fullness (0 empty .. 1 full). Pure, so it's tested.
    /// The orb sits 2.2 m ahead; at its fullest it spans about 11° of view, at its emptiest about 6°.
    /// With Reduce motion it keeps one size and breathes in brightness only (design.md 10).
    /// </summary>
    public static class OrbMotion
    {
        public const float Distance = 2.2f;
        public const float MinDiameter = 0.22f;
        public const float MaxDiameter = 0.42f;
        public const float StillDiameter = 0.32f;
        /// <summary>The halo around the core, as a multiple of the core's diameter.</summary>
        public const float HaloScale = 2.6f;

        public static float Diameter(float fullness, bool reduceMotion) =>
            reduceMotion ? StillDiameter : Mathf.Lerp(MinDiameter, MaxDiameter, Mathf.Clamp01(fullness));

        /// <summary>Core brightness 0..1: never dark, brightest when full.</summary>
        public static float Brightness(float fullness, bool reduceMotion) =>
            Mathf.Lerp(reduceMotion ? 0.35f : 0.6f, 1f, Mathf.Clamp01(fullness));

        /// <summary>Halo opacity 0..1: faint when empty, a warm bloom when full.</summary>
        public static float HaloAlpha(float fullness) => Mathf.Lerp(0.18f, 0.55f, Mathf.Clamp01(fullness));

        /// <summary>Caption opacity: shown for the first <paramref name="cycles"/> breaths, fading over the next one.</summary>
        public static float CaptionAlpha(int cycle, float phaseOfCycle01, int cycles = 3)
        {
            if (cycle < cycles) return 1f;
            if (cycle == cycles) return 1f - Mathf.Clamp01(phaseOfCycle01);
            return 0f;
        }
    }
}
