namespace BombayBlues.Platform
{
    // A short tick the user feels when a prop fires, a blade hits, or a press lands (design.md 6, the
    // interaction engine). In a headset the phone is against the face, so it's only ever the lightest
    // effect the platform has, and it can be turned off (Settings, Controls). Android: the system's tick
    // effect; iOS: UIImpactFeedbackGenerator(.light), when the Mac arrives.
    public interface IHaptics
    {
        bool IsAvailable { get; }
        void Tick();
    }

    public static class Haptics
    {
        // Set by a platform adapter before the first scene loads; none means no haptics.
        public static System.Func<IHaptics> Factory;

        static IHaptics s_Instance;

        public static IHaptics Instance => s_Instance ??= Factory?.Invoke() ?? new NoHaptics();

        // The user's choice (Settings, Controls), on by default.
        public static bool Enabled
        {
            get => UnityEngine.PlayerPrefs.GetInt("haptics.on", 1) == 1;
            set => UnityEngine.PlayerPrefs.SetInt("haptics.on", value ? 1 : 0);
        }

        public static void Tick()
        {
            if (Enabled)
                Instance.Tick();
        }

        sealed class NoHaptics : IHaptics
        {
            public bool IsAvailable => false;
            public void Tick() { }
        }
    }
}
