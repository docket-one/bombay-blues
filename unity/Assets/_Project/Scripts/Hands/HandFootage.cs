#if DEVELOPMENT_BUILD
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using CardboardXR.Stereo;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace CardboardXR.Hands
{
    // What the rear camera saw while hands were played with, to run the tracking on it again at a desk. Test builds only, only
    // when launched with "qaFootage 1" after whoever plays has agreed, at most a minute, and only on the phone itself.
    public static class HandFootage
    {
        const int k_Most = 1400;
        static readonly bool s_Asked = LaunchOptions.GetInt("qaFootage", 0) == 1;
        static readonly byte[][] s_Buffers = new byte[6][];
        static readonly bool[] s_Busy = new bool[6];
        static StreamWriter s_Index;
        static string s_Folder;

        public static int Count { get; private set; }
        public static bool Running => s_Asked && PowerBudget.HandsFirst && Count < k_Most;

        public static void Take(NativeArray<byte> rgba, HandImage image)
        {
            if (!Running)
                return;
            if (s_Index == null)
            {
                s_Folder = Path.Combine(Application.persistentDataPath, "footage");
                if (Directory.Exists(s_Folder))
                    Directory.Delete(s_Folder, true);
                Directory.CreateDirectory(s_Folder);
                s_Index = new StreamWriter(Path.Combine(s_Folder, "index.txt")) { AutoFlush = true };
                Debug.Log("[Hands] Recording the camera for a test: " + s_Folder);
            }
            var slot = System.Array.IndexOf(s_Busy, false);
            if (slot < 0)
                return;
            if (s_Buffers[slot] == null || s_Buffers[slot].Length != rgba.Length)
                s_Buffers[slot] = new byte[rgba.Length];
            rgba.CopyTo(s_Buffers[slot]);
            s_Busy[slot] = true;
            var file = Path.Combine(s_Folder, $"{Count:D5}.jpg");
            Quaternion q = image.Rotation;
            s_Index.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} {1} {2:F5} {3:F5} {4:F5} {5:F5} {6:F2} {7:F2} {8:F2} {9:F2} {10}", Count, image.TimestampNs, q.x, q.y, q.z, q.w,
                image.FocalLength.x, image.FocalLength.y, image.PrincipalPoint.x, image.PrincipalPoint.y, image.XOnScreen.x));
            Count++;
            var (width, height) = ((uint)image.Width, (uint)image.Height);
            Task.Run(() =>
            {
                try { File.WriteAllBytes(file, ImageConversion.EncodeArrayToJPG(s_Buffers[slot], GraphicsFormat.R8G8B8A8_SRGB, width, height, 0, 85)); }
                catch (System.Exception e) { Debug.LogException(e); }
                finally { s_Busy[slot] = false; }
            });
        }
    }
}
#endif
