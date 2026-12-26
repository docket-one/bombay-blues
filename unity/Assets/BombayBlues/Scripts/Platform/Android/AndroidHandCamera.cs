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
    // turn; this copies the newest one out by its address. It asks for the camera permission before
    // opening anything (CAMERA, declared in the androidlib's manifest).
    sealed class AndroidHandCamera : IHandCameraDevice, IIdleHandCamera, IQuickHandCamera, IOffThread
    {
        const string k_Class = "com.bombayblues.bridge.BBCamera";
        // The camera permission is asked for once, the way AndroidMediaLibrary asks for the videos.
        static bool s_Asked;

        readonly AndroidJavaObject m_Camera;
        readonly IntPtr[] m_Frames = new IntPtr[3];
        int m_Width, m_Height;
        Vector4 m_Intrinsics;
        int m_Rotation;

        public unsafe AndroidHandCamera(Vector2Int size, int fps)
        {
            // BBCamera reports "no camera permission" and never opens without it, so ask before it is
            // built: until the answer comes, there is no camera to open and no reason to make one.
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
            {
                if (Application.isFocused) AskForCameraPermission();
                Error = "no camera permission yet";
                return;
            }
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
            m_Latest = AndroidJNIHelper.GetMethodID(m_Camera.GetRawClass(), "latest", "()I");
            m_Stamp = AndroidJNIHelper.GetMethodID(m_Camera.GetRawClass(), "stamp", "(I)J");
            Description = m_Camera.Call<string>("describe");
        }

        // Called for every picture and from another thread, so by their ids and not looked up by name each time.
        readonly IntPtr m_Latest, m_Stamp;
        readonly jvalue[] m_None = Array.Empty<jvalue>(), m_Which = new jvalue[1];

        public void Enter() => AndroidJNI.AttachCurrentThread();
        public void Leave() => AndroidJNI.DetachCurrentThread();

        public string Description { get; } = "Camera2";
        public string Error { get; private set; }
        public int FrameCount => m_Camera != null ? m_Camera.Call<int>("frameCount") : 0;

        public void DeferConversion(int milliseconds) => m_Camera.Call("deferConversion", milliseconds);

        bool m_Quick;
        float m_Asked;

        public void Quick(bool on)
        {
            // Said again now and then: a camera that has only just opened doesn't know its own exposure yet.
            if (m_Camera == null || on == m_Quick && Time.unscaledTime < m_Asked)
                return;
            if (on != m_Quick)
                Debug.Log($"[Hands] Shutter: {(on ? "short" : "the camera's own")}");
            (m_Quick, m_Asked) = (on, Time.unscaledTime + 2f);
            m_Camera.Call("setQuick", on);
        }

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
            var index = AndroidJNI.CallIntMethod(m_Camera.GetRawObject(), m_Latest, m_None);
            if (index < 0)
                return false;
            m_Which[0].i = index;
            timestampNs = AndroidJNI.CallLongMethod(m_Camera.GetRawObject(), m_Stamp, m_Which);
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
            if (m_Camera == null)
                return;
            m_Camera.Call("close");
            m_Camera.Dispose();
        }

        // Just in time, once: a refusal is the user's answer, so the owner's retry backs off instead of
        // asking again (PhoneHandCamera), and the warning says where to allow it.
        static void AskForCameraPermission()
        {
            if (s_Asked)
                return;
            s_Asked = true;
            var callbacks = new UnityEngine.Android.PermissionCallbacks();
            callbacks.PermissionGranted += _ => Debug.Log("[Hands] Camera permission granted");
            callbacks.PermissionDenied += _ => Debug.LogWarning(
                "[Hands] Camera permission denied: hand tracking needs it. Allow Camera for this app in " +
                "Android's settings, then bring the app back to the front.");
            UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera, callbacks);
        }
    }

    static class AndroidHandCameras
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => HandCameraDevices.Factory = (size, fps) => new AndroidHandCamera(size, fps);
    }
}
