using System;
using Unity.InferenceEngine;

namespace CardboardXR.Hands
{
    // Which of MediaPipe's two hand models a runner holds.
    public enum HandModel
    {
        Detector,
        Landmarker,
    }

    // Runs one hand model without making the frame wait: wait for IsReady (a runner may load on its own
    // thread; Error says if it couldn't), Schedule the input (NHWC floats), poll IsDone once a frame,
    // then read the outputs. Platform adapters supply a faster runner through Factory
    // (Bombay Blues' Android one runs LiteRT on its own thread: BombayBlues/Platform/Android); without
    // one, the model runs on Unity Inference's CPU backend.
    public interface IHandModelRunner : IDisposable
    {
        // What runs it and the model's inputs and outputs, for the log.
        string Description { get; }
        bool IsReady { get; }
        // Null unless it couldn't load; then the caller uses the default runner instead.
        string Error { get; }
        void Schedule(float[] input);
        bool IsDone { get; }
        // The output with this name, or the fallback index when no output has it.
        int OutputIndex(string name, int fallback);
        // Copies as much of the output as fits.
        void ReadOutput(int index, float[] values);
        // How long the last run took where it ran, in milliseconds; NaN when unknown.
        float LastRunMs { get; }
    }

    public static class HandModelRunners
    {
        // Set by a platform adapter before the hands start. Returns null to use the default.
        public static Func<HandModel, IHandModelRunner> Factory;

        public static IHandModelRunner Create(HandModel which, ModelAsset fallback) =>
            Factory?.Invoke(which) ?? CreateDefault(which, fallback);

        // Unity Inference on the CPU: where there's no platform runner, or it couldn't load.
        public static IHandModelRunner CreateDefault(HandModel which, ModelAsset model)
        {
            var size = which == HandModel.Detector ? PalmDecoder.InputSize : k_LandmarkerSize;
            return new InferenceRunner(ModelLoader.Load(model), new TensorShape(1, size, size, 3));
        }

        // The landmarker's input is this many pixels square.
        public const int k_LandmarkerSize = 224;
    }

    // Unity Inference on the CPU: the Editor's runner, and any platform without its own.
    sealed class InferenceRunner : IHandModelRunner
    {
        readonly Model m_Model;
        readonly Worker m_Worker;
        Tensor<float> m_Input;
        Tensor<float> m_Pending;

        public InferenceRunner(Model model, TensorShape input)
        {
            m_Model = model;
            m_Worker = new Worker(model, BackendType.CPU);
            m_Input = new Tensor<float>(input);
        }

        public string Description => $"Unity Inference on the CPU, in {m_Input.shape}";
        public bool IsReady => true;
        public string Error => null;

        public void Schedule(float[] input)
        {
            m_Input.Upload(input);
            m_Worker.Schedule(m_Input);
            m_Pending = m_Worker.PeekOutput(0) as Tensor<float>;
            m_Pending.ReadbackRequest();
        }

        public bool IsDone => m_Pending == null || m_Pending.IsReadbackRequestDone();

        public int OutputIndex(string name, int fallback)
        {
            for (var i = 0; i < m_Model.outputs.Count; i++)
            {
                if (m_Model.outputs[i].name == name)
                    return i;
            }
            return fallback;
        }

        public void ReadOutput(int index, float[] values)
        {
            using var output = (m_Worker.PeekOutput(index) as Tensor<float>).ReadbackAndClone();
            var count = Math.Min(values.Length, output.shape.length);
            for (var i = 0; i < count; i++)
                values[i] = output[i];
        }

        public float LastRunMs => float.NaN;

        public void Dispose()
        {
            m_Worker.Dispose();
            m_Input?.Dispose();
            m_Input = null;
        }
    }
}
