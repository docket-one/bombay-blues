using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace BombayBlues.Platform.Android
{
    sealed class AndroidVisualMedia : IVisualMedia
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => VisualMedia.Create = () => new AndroidVisualMedia();

        readonly AndroidJavaClass picker = new("com.bombayblues.bridge.BBVisual");
        readonly AndroidJavaObject activity;
        AndroidJavaObject depth;

        AndroidVisualMedia()
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            activity = player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        public void Pick(bool live) => picker.CallStatic("open", activity, live);
        public void Hall(byte[] packed)
        {
            if (packed == null) { picker.CallStatic("clearHall"); return; }
            var bytes = new sbyte[packed.Length];
            Buffer.BlockCopy(packed, 0, bytes, 0, bytes.Length);
            picker.CallStatic("prepareHall", bytes);
        }
        public string Status => picker.CallStatic<string>("status");
        public void Stop() => picker.CallStatic("stop", activity);

        static unsafe IntPtr Pointer(AndroidJavaObject data, int bytes)
        {
            var raw = data.GetRawObject();
            if (AndroidJNI.GetDirectBufferCapacity(raw) < bytes) throw new ArgumentException("Frame size");
            return (IntPtr)AndroidJNI.GetDirectBufferAddress(raw);
        }

        public bool Read(ref Texture2D image)
        {
            using var frame = picker.CallStatic<AndroidJavaObject>("frame");
            if (frame == null) return false;
            try
            {
                int w = picker.CallStatic<int>("width"), h = picker.CallStatic<int>("height");
                if (image == null || image.width != w || image.height != h)
                {
                    if (image != null) UnityEngine.Object.Destroy(image);
                    image = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                }
                image.LoadRawTextureData(Pointer(frame, w*h*4), w*h*4);
                image.Apply(false);
                return true;
            }
            finally { picker.CallStatic("release"); }
        }

        public int DepthState
        {
            get
            {
                depth ??= new AndroidJavaObject("com.bombayblues.bridge.BBDepth", activity);
                return depth.Call<int>("state");
            }
        }
        public void Estimate(byte[] rgba, bool reset)
        {
            using var data = depth.Call<AndroidJavaObject>("input");
            Marshal.Copy(rgba, 0, Pointer(data, rgba.Length), rgba.Length);
            depth.Call("submit", reset);
        }
        public void Receive(Texture2D map)
        {
            using var data = depth.Call<AndroidJavaObject>("output");
            const int bytes = 256*256*4;
            map.LoadRawTextureData(Pointer(data, bytes), bytes);
            map.Apply(false);
            depth.Call("take");
        }
        public void CloseDepth()
        {
            if (depth == null) return;
            depth.Call("close");
            depth.Dispose();
            depth = null;
        }
        public void Dispose()
        {
            Stop();
            CloseDepth();
            picker.Dispose();
            activity.Dispose();
        }
    }
}
