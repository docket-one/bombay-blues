using BombayBlues.UI;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // The "uiScale" launch option: how much bigger than Android XR's sizes the Material UI is drawn, in
    // percent (default BBTheme.k_DefaultCardboardScale), for tuning legibility through a viewer
    // without a rebuild. Set before the first scene loads, so every BBCanvas wakes with it.
    static class UiScaleOption
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            var percent = LaunchOptions.GetInt("uiScale", 0);
            if (percent <= 0)
                return;
            BBTheme.CardboardScale = percent / 100f;
            Debug.Log($"[Stereo] UI scale {BBTheme.CardboardScale:F2} times Android XR's sizes");
        }
    }
}
