using System.IO;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using System.Runtime.InteropServices;
using UnityEngine;

namespace BombayBlues.Shell
{
    static class SnapNative
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static readonly AndroidJavaClass API = new("com.bombayblues.bridge.BBSnap");
        public static bool HasAudio => true;
        public static void Publish(string path)
        {
            using var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var owner=player.GetStatic<AndroidJavaObject>("currentActivity");
            API.CallStatic("publish",owner,path);
        }
        public static int Thermal => API.CallStatic<int>("thermal");
        public static int Published => API.CallStatic<int>("published");
        public static void Request(bool mic)
        {
            using var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var owner=player.GetStatic<AndroidJavaObject>("currentActivity");
            API.CallStatic("request",owner,mic);
        }
        public static int State => API.CallStatic<int>("state");
        public static void Cancel() => API.CallStatic("cancel");
        public static bool StartVideo(string path,int w,int h,int seconds,bool synthetic) =>
            API.CallStatic<bool>("begin",path,w,h,seconds,synthetic);
        public static long Inspect(string path) => API.CallStatic<long>("inspect",path);
        public static long Free(string path) => API.CallStatic<long>("free",path);
        public static unsafe bool Frame(NativeArray<byte> data)
        {
            // The Java worker owns the direct buffer until it signals availability.
            // Never retain a Unity readback pointer beyond its callback.
            using var buffer=API.CallStatic<AndroidJavaObject>("acquire");
            if(buffer==null)return false;
            var raw=buffer.GetRawObject();
            if(AndroidJNI.GetDirectBufferCapacity(raw)!=data.Length)throw new InvalidDataException("Capture buffer size");
            UnsafeUtility.MemCpy(AndroidJNI.GetDirectBufferAddress(raw),data.GetUnsafeReadOnlyPtr(),data.Length);
            API.CallStatic("post");
            return true;
        }
        public static void Stop(int duration) => API.CallStatic("end",duration);
        public static int Result() => API.CallStatic<int>("result");
        public static void Share(string path)
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var owner = player.GetStatic<AndroidJavaObject>("currentActivity");
            API.CallStatic("share",owner,path);
        }
#else
        public static bool HasAudio => false;
        public static void Publish(string path) {}
        public static int Thermal => 0;
        public static int Published => 0;
        public static void Request(bool mic) {}
        public static int State => 0;
        public static void Cancel() {}
        public static bool StartVideo(string path,int w,int h,int seconds,bool synthetic)=>Start(path,w,h);
        public static long Inspect(string path) => 0;
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal",EntryPoint="BBSnapFree")] public static extern long Free(string path);
        [DllImport("__Internal",EntryPoint="BBSnapBegin")] [return: MarshalAs(UnmanagedType.I1)] public static extern bool Start(string path,int w,int h);
        [DllImport("__Internal",EntryPoint="BBSnapFrame")] [return: MarshalAs(UnmanagedType.I1)] public static extern bool Push(System.IntPtr data);
        public static unsafe bool Frame(NativeArray<byte> data)=>Push((System.IntPtr)data.GetUnsafeReadOnlyPtr());
        [DllImport("__Internal",EntryPoint="BBSnapEnd")] static extern void Finish();
        public static void Stop(int duration)=>Finish();
        [DllImport("__Internal",EntryPoint="BBSnapResult")] public static extern int Result();
        [DllImport("__Internal",EntryPoint="BBSnapShare")] public static extern void Share(string path);
#else
        public static long Free(string path)=>new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace;
        public static bool Start(string path,int w,int h)=>false;
        public static bool Frame(NativeArray<byte> data)=>false;
        public static void Stop(int duration){}
        public static int Result()=>-1;
        public static void Share(string path)=>Application.OpenURL(new System.Uri(path).AbsoluteUri);
#endif
#endif
    }
}
