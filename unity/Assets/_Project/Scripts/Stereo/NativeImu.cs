using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // The gyroscope and accelerometer read natively at their fastest rate, with hardware timestamps
    // (Plugins/Android/CardboardXRImu.cpp). Samples are in the phone's own frame, not rotated for the
    // screen, and time comes from NowNs's clock. Only available in Android players.
    //
    // The plugin is C++ source bound with DllImport("__Internal"), which Unity only compiles for Apple
    // platforms: an Android player has no such symbols unless a build adds them. So every call here
    // catches the missing-symbol failures, and the first one marks the native path unavailable for the
    // rest of the session (Supported goes false, the calls below return their empty values) so the
    // Input System's sensors take over instead of an exception reaching the caller.
    public static class NativeImu
    {
        public const int Gyroscope = 0;
        public const int Accelerometer = 1;

        // Matches Sample in CardboardXRImu.cpp.
        [StructLayout(LayoutKind.Sequential)]
        public struct Sample
        {
            public int type;
            int m_Reserved;
            public long timestampNs;
            public float x;
            public float y;
            public float z;
            float m_Reserved2;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        // Start's status when the native plugin isn't in this build; any non-zero status sends
        // GyroHeadTracker to the Input System's sensors.
        public const int Unavailable = -2;

        static bool s_Unavailable;

        public static bool Supported => !s_Unavailable;

        // 0 once both sensors deliver; see CardboardXR_ImuStart for the errors, and Unavailable when
        // the plugin's symbols aren't there.
        public static int Start(string packageName)
        {
            if (s_Unavailable)
                return Unavailable;
            try
            {
                return CardboardXR_ImuStart(packageName);
            }
            catch (EntryPointNotFoundException e)
            {
                return Fail(e);
            }
            catch (DllNotFoundException e)
            {
                return Fail(e);
            }
        }

        public static void Stop()
        {
            if (s_Unavailable)
                return;
            try
            {
                CardboardXR_ImuStop();
            }
            catch (EntryPointNotFoundException e)
            {
                Fail(e);
            }
            catch (DllNotFoundException e)
            {
                Fail(e);
            }
        }

        // Moves buffered samples, oldest first, into samples. Returns how many.
        public static int Read(Sample[] samples)
        {
            if (s_Unavailable)
                return 0;
            try
            {
                return CardboardXR_ImuRead(samples, samples.Length);
            }
            catch (EntryPointNotFoundException e)
            {
                return Fail(e);
            }
            catch (DllNotFoundException e)
            {
                return Fail(e);
            }
        }

        // 0 where the native clock isn't running, which callers already treat as "use another clock".
        public static long NowNs()
        {
            if (s_Unavailable)
                return 0;
            try
            {
                return CardboardXR_ImuNowNs();
            }
            catch (EntryPointNotFoundException e)
            {
                return Fail(e);
            }
            catch (DllNotFoundException e)
            {
                return Fail(e);
            }
        }

        public static long Dropped()
        {
            if (s_Unavailable)
                return 0;
            try
            {
                return CardboardXR_ImuDropped();
            }
            catch (EntryPointNotFoundException e)
            {
                return Fail(e);
            }
            catch (DllNotFoundException e)
            {
                return Fail(e);
            }
        }

        public static string Describe()
        {
            if (s_Unavailable)
                return "";
            try
            {
                var buffer = new byte[512];
                return Encoding.UTF8.GetString(buffer, 0, CardboardXR_ImuDescribe(buffer, buffer.Length));
            }
            catch (EntryPointNotFoundException e)
            {
                Fail(e);
                return "";
            }
            catch (DllNotFoundException e)
            {
                Fail(e);
                return "";
            }
        }

        // The symbols aren't in this build. Says so once, at warning level, and stops calling into them.
        static int Fail(Exception e)
        {
            s_Unavailable = true;
            Debug.LogWarning($"[Stereo] Native sensors are unavailable ({e.GetType().Name}: the CardboardXRImu " +
                             "plugin isn't in this build); using the Input System's sensors instead.");
            return Unavailable;
        }

        [DllImport("__Internal")] static extern int CardboardXR_ImuStart(string packageName);
        [DllImport("__Internal")] static extern void CardboardXR_ImuStop();
        [DllImport("__Internal")] static extern int CardboardXR_ImuRead([Out] Sample[] samples, int max);
        [DllImport("__Internal")] static extern long CardboardXR_ImuNowNs();
        [DllImport("__Internal")] static extern long CardboardXR_ImuDropped();
        [DllImport("__Internal")] static extern int CardboardXR_ImuDescribe(byte[] buffer, int size);
#else
        public static bool Supported => false;
        public static int Start(string packageName) => -1;
        public static void Stop() { }
        public static int Read(Sample[] samples) => 0;
        public static long NowNs() => 0;
        public static long Dropped() => 0;
        public static string Describe() => "";
#endif
    }
}
