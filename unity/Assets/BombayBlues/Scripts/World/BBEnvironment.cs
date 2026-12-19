using UnityEngine;

namespace BombayBlues.World
{
    // What every Bombay Blues environment shares through global shader values (BombayBlues/Panorama,
    // /Warm, /RainGlass): how much the world is dimmed behind the launcher or a modal (docs/design.md
    // 3.3: 35%), eased so it never snaps. The shell sets the target; this eases toward it.
    public static class BBEnvironment
    {
        // design.md 3.3 and 7: the environment dims 35% under the launcher, over 300 ms.
        public const float k_LauncherDim = 0.5f;
        const float k_Seconds = 0.3f;

        static readonly int s_Dim = Shader.PropertyToID("_BBEnvDim");
        // Room controls live in the additive Home scene. The shell uses the
        // same switches as a person pointing at the furnishings.
        public enum Setting { View, Lamps, Curtains }
        public interface ISwitch
        {
            Setting Group { get; }
            int Choice { get; }
            void Select(int choice);
        }
        static readonly System.Collections.Generic.List<ISwitch> switches = new();
        public static event System.Action Changed;
        public static void Register(ISwitch item) { if (!switches.Contains(item)) switches.Add(item); }
        public static void Unregister(ISwitch item) => switches.Remove(item);

        public static int Choice(Setting setting)
        {
            int result = -1;
            foreach (var item in switches)
            {
                if (item.Group != setting) continue;
                if (result >= 0 && result != item.Choice) return -1;
                result = item.Choice;
            }
            return result;
        }

        public static void Select(Setting setting, int choice)
        {
            foreach (var item in switches)
                if (item.Group == setting) item.Select(choice);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void ChangedInRoom()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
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
