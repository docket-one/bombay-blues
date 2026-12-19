using UnityEngine;

namespace CardboardXR.Stereo
{
    // A single policy for the persistent stereo rig and hand pipeline across scene changes.
    public sealed class PowerBudget
    {
        public static int Current { get; private set; }
        public int Level { get; private set; }
        float coolSince = -1;
        public static int Demand(int thermal, bool saver, float battery, bool discharging, bool memory)
        {
            if (thermal >= 4) return 3;
            if (thermal >= 3 || memory || (discharging && battery >= 0 && battery <= .08f)) return 2;
            if (thermal >= 1 || saver || (discharging && battery >= 0 && battery <= .20f)) return 1;
            return 0;
        }

        public int Step(int demand, float now)
        {
            if (demand >= Level)
            {
                Level = demand;
                coolSince = -1;
            }
            else if (coolSince < 0) coolSince = now;
            else if (now - coolSince >= 30f)
            {
                Level--;
                coolSince = now;
            }
            return Level;
        }

        public static float Scale(int level) => level switch { 0 => 1f, 1 => .88f, 2 => .75f, _ => .6f };
        public static int Fps(int original, int level) => level == 0 ? original :
            Mathf.Min(original > 0 ? original : 60, level >= 2 ? 30 : 60);
        public static float HandInterval => Current switch { 0 => 0, 1 => 1f/24, 2 => 1f/18, _ => 1f/12 };
        public static float SearchInterval => Current switch { 0 => 0, 1 => .20f, 2 => .25f, _ => .33f };

        AndroidJavaObject power;
        float next, memoryUntil, nextLog;
        bool reported;
#if DEVELOPMENT_BUILD
        bool qaLoad;
#endif
        public void Open()
        {
            Current = Level = 0;
#if DEVELOPMENT_BUILD
            qaLoad = Application.identifier == "com.bombayblues.vr.qa" && LaunchOptions.GetInt("qaPower", 0) == 1;
#endif
            coolSince = -1;
            next = nextLog = 0;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var owner = player.GetStatic<AndroidJavaObject>("currentActivity");
                power = owner.Call<AndroidJavaObject>("getSystemService", "power");
            }
            catch (System.Exception e) { Report(e); }
#endif
            Application.lowMemory += LowMemory;
        }

        void Report(System.Exception e)
        {
            if (!reported) Debug.LogWarning("[Thermal] Power service unavailable " + e.GetType().Name);
            reported = true;
        }

        void LowMemory()
        {
            memoryUntil = Time.realtimeSinceStartup + 45;
            next = 0;
            Debug.LogWarning("[Thermal] Memory pressure");
        }

        public void Close()
        {
            Application.lowMemory -= LowMemory;
            power?.Dispose();
            power = null;
            Current = 0;
        }

        public bool Poll()
        {
            float now = Time.realtimeSinceStartup;
            if (now < next) return false;
            next = now + 2f;
            int thermal = 0;
            bool saver = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (power != null)
            {
                try
                {
                    saver = power.Call<bool>("isPowerSaveMode");
                    thermal = power.Call<int>("getCurrentThermalStatus");
                }
                catch (System.Exception e) { Report(e); }
            }
#elif UNITY_IOS && !UNITY_EDITOR
            thermal = DeviceState.ThermalState switch { "fair" => 1, "serious" => 3, "critical" => 4, _ => 0 };
#endif
            float battery = SystemInfo.batteryLevel;
            var status = SystemInfo.batteryStatus;
            int before = Current;
            int demand = Demand(thermal, saver, battery, status == BatteryStatus.Discharging, now < memoryUntil);
#if DEVELOPMENT_BUILD
            // Exercise reductions on a cool phone. Never suppress actual OS pressure.
            if (qaLoad && now >= 10f && now < 26f)
            {
                int floor = now < 16f ? 1 : 2;
                demand = Mathf.Max(demand, floor);
                Debug.Log($"[Thermal] QA simulated minimum={floor} actualStatus={thermal}");
            }
#endif
            Current = Step(demand, now);
            if (Current != before || now >= nextLog)
            {
                nextLog = now + 30;
                Debug.Log($"[Thermal] status={thermal} saver={saver} battery={battery:P0} {status} budget={Current} allocatedMB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576}");
            }
            return Current != before;
        }
    }
}
