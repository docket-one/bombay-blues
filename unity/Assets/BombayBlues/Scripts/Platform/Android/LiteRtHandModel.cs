using System;
using System.Runtime.InteropServices;
using CardboardXR.Hands;
using UnityEngine;

namespace BombayBlues.Platform.Android
{
    // MediaPipe's hand models on LiteRT's GPU delegate (BBBridge.androidlib's BBModel), off Unity's main
    // thread. On the G57 (8 Dec): 11 ms a run on the GPU, 37 ms on LiteRT's CPU (4 threads; in a game, 26 Dec, 16 to 30
    // against 44 to 60, and with it 9 looks a second instead of 15), ~50 ms on Unity Inference's CPU backend, whose GPU backends stalled the camera. The model loads on its own
    // thread (the GPU delegate takes ~3 s the first time); IsReady says when. The input and outputs are
    // direct buffers shared with Java, so a run costs one copy in and one out.
    sealed class LiteRtHandModel : IHandModelRunner, IOffThread
    {
        const string k_Class = "com.bombayblues.bridge.BBModel";

        readonly AndroidJavaObject m_Model;
        readonly string m_Asset;
        IntPtr m_Input;
        int m_InputFloats;
        IntPtr[] m_Outputs;
        int[] m_OutputFloats;
        string[] m_OutputNames;
        int m_Submitted;
        bool m_Ready;

        // Called often and from another thread, so by their ids and not looked up by name each time.
        readonly IntPtr m_Submit, m_Completed;
        readonly jvalue[] m_None = Array.Empty<jvalue>();

        public void Enter() => AndroidJNI.AttachCurrentThread();
        public void Leave() => AndroidJNI.DetachCurrentThread();

        public LiteRtHandModel(string asset)
        {
            m_Asset = asset;
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            m_Model = new AndroidJavaObject(k_Class, activity, asset, true, 4);
            m_Submit = AndroidJNIHelper.GetMethodID(m_Model.GetRawClass(), "submit", "()I");
            m_Completed = AndroidJNIHelper.GetMethodID(m_Model.GetRawClass(), "completed", "()I");
        }

        public string Description { get; private set; } = "LiteRT (loading)";

        public string Error { get; private set; }

        public bool IsReady
        {
            get
            {
                if (m_Ready || Error != null || !m_Model.Call<bool>("ready"))
                    return m_Ready;
                var error = m_Model.Call<string>("error");
                if (error != null)
                {
                    Error = $"LiteRT couldn't load {m_Asset}: {error}";
                    return false;
                }
                Description = "LiteRT " + m_Model.Call<string>("describe");
                using (var input = m_Model.Call<AndroidJavaObject>("input"))
                    (m_Input, m_InputFloats) = Address(input);
                var count = m_Model.Call<int>("outputCount");
                m_Outputs = new IntPtr[count];
                m_OutputFloats = new int[count];
                m_OutputNames = new string[count];
                for (var i = 0; i < count; i++)
                {
                    using (var output = m_Model.Call<AndroidJavaObject>("output", i))
                        (m_Outputs[i], m_OutputFloats[i]) = Address(output);
                    m_OutputNames[i] = m_Model.Call<string>("outputName", i);
                }
                m_Ready = true;
                return true;
            }
        }

        public void Schedule(float[] input)
        {
            Marshal.Copy(input, 0, m_Input, Math.Min(input.Length, m_InputFloats));
            m_Submitted = AndroidJNI.CallIntMethod(m_Model.GetRawObject(), m_Submit, m_None);
        }

        public bool IsDone => AndroidJNI.CallIntMethod(m_Model.GetRawObject(), m_Completed, m_None) >= m_Submitted;

        public int OutputIndex(string name, int fallback)
        {
            var index = Array.IndexOf(m_OutputNames, name);
            return index >= 0 ? index : fallback;
        }

        public void ReadOutput(int index, float[] values) =>
            Marshal.Copy(m_Outputs[index], values, 0, Math.Min(values.Length, m_OutputFloats[index]));

        public float LastRunMs => m_Model.Call<float>("lastRunMs");

        public void Dispose()
        {
            m_Model.Call("close");
            m_Model.Dispose();
        }

        internal static unsafe (IntPtr address, int floats) Address(AndroidJavaObject buffer)
        {
            var raw = buffer.GetRawObject();
            return ((IntPtr)AndroidJNI.GetDirectBufferAddress(raw), (int)(AndroidJNI.GetDirectBufferCapacity(raw) / sizeof(float)));
        }
    }

    static class LiteRtHands
    {
        // Registers LiteRT as the hand models' runner on Android.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            HandModelRunners.Factory = which => new LiteRtHandModel(which == HandModel.Detector
                ? "bb_models/hand_detector.tflite"
                : "bb_models/hand_landmarks_detector.tflite");
        }
    }
}
