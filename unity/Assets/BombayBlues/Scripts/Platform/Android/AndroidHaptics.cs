using UnityEngine;

namespace BombayBlues.Platform.Android
{
    // Haptics on Android: VibrationEffect.EFFECT_TICK (API 29+), the lightest effect the vibrator has, so
    // it reads as a click rather than a buzz against the face. Older phones get a 8 ms one-shot.
    sealed class AndroidHaptics : IHaptics
    {
        const int k_EffectTick = 2;

        readonly AndroidJavaObject m_Vibrator;
        readonly AndroidJavaObject m_Tick;

        public AndroidHaptics()
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            m_Vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            using var version = new AndroidJavaClass("android.os.Build$VERSION");
            using var effect = new AndroidJavaClass("android.os.VibrationEffect");
            m_Tick = version.GetStatic<int>("SDK_INT") >= 29
                ? effect.CallStatic<AndroidJavaObject>("createPredefined", k_EffectTick)
                : effect.CallStatic<AndroidJavaObject>("createOneShot", 8L, 80);
            IsAvailable = m_Vibrator != null && m_Vibrator.Call<bool>("hasVibrator");
        }

        public bool IsAvailable { get; }

        public void Tick()
        {
            if (IsAvailable)
                m_Vibrator.Call("vibrate", m_Tick);
        }
    }

    static class AndroidHapticsRegistration
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => Haptics.Factory = () => new AndroidHaptics();
    }
}
