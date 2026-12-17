using System;
using CardboardXR.Hands;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

namespace BombayBlues.Platform.Android
{
    // The rear camera for the hands in 3DoF through Camera2 (BBBridge.androidlib's BBCamera), with
    // auto-exposure held to 30 fps: Unity's WebCamTexture gave 15 fps indoors on the G57, halving how
    // often the hand updated. Frames arrive converted to RGBA in three direct buffers that Java fills in
    // turn; this copies the newest one out by its address.
    sealed class AndroidHandCamera : IHandCameraDevice
    {
        const string k_Class = "com.bombayblues.bridge.BBCamera";

        static bool s_Requested;
        readonly AndroidJavaObject m_Camera;
        readonly IntPtr[] m_Frames = new IntPtr[3];
        int m_Width, m_Height;
        Vector4 m_Intrinsics;
        int m_Rotation;

        public unsafe AndroidHandCamera(Vector2Int size, int fps)
        {
            // PhoneHandCamera retries every second. Do not create a Java handler thread or
            // repeat the prompt while waiting for the user's decision.
            const string camera = "android.permission.CAMERA";
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(camera))
            {
                Error = "Camera access required. Enable Camera in app settings or use look and tap.";
                if (!s_Requested && Application.isFocused)
                {
                    s_Requested = true;
                    UnityEngine.Android.Permission.RequestUserPermission(camera);
                }
                return;
            }
            s_Requested = false;
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            m_Camera = new AndroidJavaObject(k_Class, activity, size.x, size.y, fps);
            Error = m_Camera.Call<string>("error");
            if (Error != null)
                return;
            m_Width = m_Camera.Call<int>("width");
            m_Height = m_Camera.Call<int>("height");
            var k = m_Camera.Call<float[]>("intrinsics");
            m_Intrinsics = new Vector4(k[0], k[1], k[2], k[3]);
            m_Rotation = m_Camera.Call<int>("rotation");
            for (var i = 0; i < m_Frames.Length; i++)
            {
                using var buffer = m_Camera.Call<AndroidJavaObject>("frame", i);
                m_Frames[i] = (IntPtr)AndroidJNI.GetDirectBufferAddress(buffer.GetRawObject());
            }
            Description = m_Camera.Call<string>("describe");
        }

        public string Description { get; } = "Camera2";
        public string Error { get; private set; }
        public int FrameCount => m_Camera?.Call<int>("frameCount") ?? 0;

        public void Tick()
        {
            // The camera can drop out (another app took it, an error); the owner reopens it.
            if (Error == null)
                Error = m_Camera.Call<string>("error");
        }

        public unsafe bool TryTakeFrame(ref NativeArray<byte> rgba, long afterNs, out int width, out int height, out long timestampNs,
            out Vector4 intrinsics, out int rotation)
        {
            width = m_Width;
            height = m_Height;
            intrinsics = m_Intrinsics;
            rotation = m_Rotation;
            timestampNs = 0;
            if (m_Camera == null) return false;
            var index = m_Camera.Call<int>("latest");
            if (index < 0)
                return false;
            timestampNs = m_Camera.Call<long>("stamp", index);
            if (timestampNs <= afterNs)
                return false;
            var length = m_Width * m_Height * 4;
            if (!rgba.IsCreated || rgba.Length != length)
            {
                if (rgba.IsCreated)
                    rgba.Dispose();
                rgba = new NativeArray<byte>(length, Allocator.Persistent);
            }
            UnsafeUtility.MemCpy(rgba.GetUnsafePtr(), (void*)m_Frames[index], length);
            return true;
        }

        public void Dispose()
        {
            if (m_Camera == null) return;
            m_Camera.Call("close");
            m_Camera.Dispose();
        }
    }

    static class AndroidHandCameras
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => HandCameraDevices.Factory = (size, fps) => new AndroidHandCamera(size, fps);
    }
}
