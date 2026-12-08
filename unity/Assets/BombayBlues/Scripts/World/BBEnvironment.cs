using UnityEngine;

namespace BombayBlues.World
{
    // What every Bombay Blues environment shares through global shader values (BombayBlues/Panorama,
    // /Warm, /RainGlass): how much the world is dimmed behind the launcher or a modal (docs/design.md
    // 3.3: 35%), eased so it never snaps. The shell sets the target; this eases toward it.
    public static class BBEnvironment
    {
        // design.md 3.3 and 7: the environment dims 35% under the launcher, over 300 ms.
        public const float k_LauncherDim = 0.35f;
        const float k_Seconds = 0.3f;

        static readonly int s_Dim = Shader.PropertyToID("_BBEnvDim");
        static float s_Current;
        static float s_Target;

        public static float Dim => s_Current;

        public static void SetDim(float target, bool instant = false)
        {
            s_Target = Mathf.Clamp01(target);
            if (instant)
                Apply(s_Target);
        }

        // Called each frame by BBEnvironmentDriver.
        internal static void Tick(float deltaTime)
        {
            if (Mathf.Approximately(s_Current, s_Target))
                return;
            Apply(Mathf.MoveTowards(s_Current, s_Target, deltaTime / k_Seconds));
        }

        static void Apply(float value)
        {
            s_Current = value;
            Shader.SetGlobalFloat(s_Dim, value);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            Apply(0f);
            s_Target = 0f;
            var driver = new GameObject("BB Environment") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(driver);
            driver.AddComponent<BBEnvironmentDriver>();
        }
    }

    sealed class BBEnvironmentDriver : MonoBehaviour
    {
        void Update() => BBEnvironment.Tick(Time.unscaledDeltaTime);
    }
}
