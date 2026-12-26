using UnityEngine;

namespace CardboardXR.Stereo
{
    // A single policy for the persistent stereo rig and hand pipeline across scene changes.
    public sealed class PowerBudget
    {
        public static int Current { get; private set; }
        public int Level { get; private set; }
        float coolSince = -1;
        // One forecast sample shared with diagnostics. Android's signal rises
        // toward 1 under pressure. A missing estimate must not override status.
        public static float Forecast { get; private set; } = float.NaN;
        public const int Moderate = 2, Severe = 3, Critical = 4;
        public static int Demand(int thermal, bool saver, float battery, bool discharging, bool memory,
            float forecast = float.NaN)
        {
            if (thermal >= 4) return Critical;
            if (thermal >= 3 || memory || (discharging && battery >= 0 && battery <= .08f)) return Severe;
            if (thermal >= 2 || (thermal == 1 && !float.IsInfinity(forecast) && forecast >= .88f)) return Moderate;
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

        public static float Scale(int level) => level switch { 0 => 1f, 1 => .88f, Moderate => .76f, Severe => .69f, _ => .6f };
        public static int Fps(int original, int level) => level == 0 ? original :
            Mathf.Min(original > 0 ? original : 60, level >= Severe ? 30 : 60);
        // Scope this to a playing, low-cadence flat film with no active interaction.
        // A missing heartbeat (scene unload, pause, exception) expires on the next frame.
        static int lastFilmFrame = -10;
        public static void ReportQuietFilm(bool eligible) => lastFilmFrame = eligible ? Time.frameCount : -10;
        public static bool QuietFilm => Time.frameCount - lastFilmFrame <= 1;

        public sealed class FilmPacing
        {
            Quaternion reference;
            float stillSince;
            bool watching;
            public bool Step(bool eligible, Quaternion head, float now)
            {
                if (!eligible || !watching || Quaternion.Angle(reference, head) >= .4f)
                {
                    watching = eligible;
                    reference = head;
                    stillSince = now;
                    return false;
                }
                return now - stillSince >= 2f;
            }
        }

        public static int PlaybackRate(int original, int level, bool still) =>
            still && level >= Moderate ? Mathf.Min(30, Fps(original, level)) : Fps(original, level);

        // While a game is played with hands they are its controls: they go before heat, until it is critical.
        public static bool HandsFirst { get; set; }
        static bool Favoured => HandsFirst && Current < Critical;
        // How often a second hand is looked for then, in seconds.
        public const float SecondHand = .12f;

        public static float HandInterval => Favoured ? 0 : Current switch { 0 => 0, 1 => 1f/24, Moderate => 1f/22, Severe => 1f/18, _ => 1f/12 };
        public static bool SearchesForBoth => Favoured;
        public static float SearchInterval => Favoured ? SecondHand : Current switch { 0 => 0, 1 => .20f, Moderate => .23f, Severe => .25f, _ => .33f };

        AndroidJavaObject power;
        float next, memoryUntil, nextLog;
        bool reported;
#if UNITY_ANDROID && !UNITY_EDITOR
        float nextForecast;
#endif
#if DEVELOPMENT_BUILD
        bool qaLoad;
#endif
        public void Open()
        {
            ReportQuietFilm(false);
            Current = Level = 0;
            Forecast = float.NaN;
#if UNITY_ANDROID && !UNITY_EDITOR
            nextForecast = 0;
#endif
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
            HandsFirst = false;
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
                if (now >= nextForecast)
                {
                    nextForecast = now + 10f;
                    try { Forecast = power.Call<float>("getThermalHeadroom", 10); }
                    catch (System.Exception)
                    {
                        Forecast = float.NaN;
                        nextForecast = float.PositiveInfinity;
                    }
                }
            }
#elif UNITY_IOS && !UNITY_EDITOR
            thermal = DeviceState.ThermalState switch { "fair" => 1, "serious" => 3, "critical" => 4, _ => 0 };
#endif
            float battery = SystemInfo.batteryLevel;
            var status = SystemInfo.batteryStatus;
            int before = Current;
            int demand = Demand(thermal, saver, battery, status == BatteryStatus.Discharging, now < memoryUntil, Forecast);
#if DEVELOPMENT_BUILD
            // Exercise reductions on a cool phone. Never suppress actual OS pressure.
            if (qaLoad && now >= 10f && now < 26f)
            {
                int floor = now < 16f ? 1 : Severe;
                demand = Mathf.Max(demand, floor);
                Debug.Log($"[Thermal] QA simulated minimum={floor} actualStatus={thermal}");
            }
#endif
            Current = Step(demand, now);
            if (Current != before || now >= nextLog)
            {
                nextLog = now + 30;
                Debug.Log($"[Thermal] status={thermal} saver={saver} battery={battery:P0} {status} budget={Current} forecast={Forecast:F2} allocatedMB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576}");
            }
            return Current != before;
        }
    }
}
