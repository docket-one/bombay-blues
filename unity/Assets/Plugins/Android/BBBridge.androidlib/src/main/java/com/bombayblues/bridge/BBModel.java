package com.bombayblues.bridge;

import android.content.Context;
import android.os.Handler;
import android.os.HandlerThread;
import android.os.SystemClock;
import android.util.Log;

import org.tensorflow.lite.Interpreter;
import org.tensorflow.lite.Tensor;
import org.tensorflow.lite.gpu.GpuDelegate;

import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.util.HashMap;
import java.util.Map;

/**
 * One LiteRT model, run on its own thread so Unity's frame never waits for it. Unity writes the input
 * straight into {@link #input} (a direct buffer it reads the address of), calls {@link #submit()}, polls
 * {@link #completed()} once a frame, and reads {@link #output(int)} once its run is done. A GPU delegate
 * must be used on the thread that made it, so the interpreter is built on the worker thread too.
 */
public final class BBModel {
    private static final String TAG = "BBModel";

    private final HandlerThread thread;
    private final Handler handler;
    private Interpreter interpreter;
    private GpuDelegate gpu;
    private ByteBuffer inputBuffer;
    private ByteBuffer[] outputBuffers;
    private volatile String description = "";
    private volatile String error;
    private volatile boolean ready;
    private volatile int submitted;
    private volatile int completed;
    private volatile long lastRunNanos;

    /**
     * @param asset     path of the .tflite file in the APK's assets
     * @param useGpu    the GPU delegate; falls back to the CPU if the phone's GPU can't run the model
     * @param cpuThreads XNNPACK threads on the CPU
     */
    public BBModel(Context context, String asset, boolean useGpu, int cpuThreads) {
        thread = new HandlerThread("BBModel " + asset);
        thread.start();
        handler = new Handler(thread.getLooper());
        // Built on the worker without waiting: the GPU delegate takes ~3 s to compile its shaders on
        // the G57, which froze the app's frame when this waited for it. Unity polls ready().
        handler.post(() -> {
            try {
                ByteBuffer model = load(context, asset);
                Interpreter.Options options = new Interpreter.Options().setNumThreads(cpuThreads);
                String backend = "CPU x" + cpuThreads;
                if (useGpu) {
                    try {
                        gpu = new GpuDelegate();
                        options.addDelegate(gpu);
                        interpreter = new Interpreter(model, options);
                        backend = "GPU";
                    } catch (Throwable t) {
                        Log.w(TAG, "GPU delegate failed, using the CPU: " + t);
                        if (gpu != null) { gpu.close(); gpu = null; }
                        options = new Interpreter.Options().setNumThreads(cpuThreads);
                        interpreter = null;
                    }
                }
                if (interpreter == null) interpreter = new Interpreter(model, options);
                interpreter.allocateTensors();
                inputBuffer = direct(interpreter.getInputTensor(0).numBytes());
                int outputs = interpreter.getOutputTensorCount();
                outputBuffers = new ByteBuffer[outputs];
                StringBuilder d = new StringBuilder(asset).append(" on ").append(backend).append(": in ")
                        .append(shape(interpreter.getInputTensor(0))).append(", out");
                for (int i = 0; i < outputs; i++) {
                    Tensor t = interpreter.getOutputTensor(i);
                    outputBuffers[i] = direct(t.numBytes());
                    d.append(' ').append(t.name()).append(shape(t));
                }
                description = d.toString();
            } catch (Throwable t) {
                error = t.toString();
                Log.e(TAG, "Couldn't load " + asset, t);
            } finally {
                ready = true;
            }
        });
    }

    /** True once the model has loaded, or failed to (see error()). */
    public boolean ready() { return ready; }

    /** Null when the model loaded; otherwise why it didn't. */
    public String error() { return error; }

    public String describe() { return description; }

    public ByteBuffer input() { return inputBuffer; }

    public int outputCount() { return outputBuffers == null ? 0 : outputBuffers.length; }

    public ByteBuffer output(int index) { return outputBuffers[index]; }

    public String outputName(int index) { return interpreter.getOutputTensor(index).name(); }

    /** Runs the model on what's in the input buffer. Returns the run's number for {@link #completed()}. */
    public int submit() {
        final int run = ++submitted;
        handler.post(() -> {
            long start = SystemClock.elapsedRealtimeNanos();
            inputBuffer.rewind();
            Map<Integer, Object> outputs = new HashMap<>();
            for (int i = 0; i < outputBuffers.length; i++) {
                outputBuffers[i].rewind();
                outputs.put(i, outputBuffers[i]);
            }
            interpreter.runForMultipleInputsOutputs(new Object[] {inputBuffer}, outputs);
            lastRunNanos = SystemClock.elapsedRealtimeNanos() - start;
            completed = run;
        });
        return run;
    }

    /** The number of the newest run that has finished. */
    public int completed() { return completed; }

    /** How long the last run took on the worker thread, in milliseconds. */
    public float lastRunMs() { return lastRunNanos / 1e6f; }

    public void close() {
        handler.post(() -> {
            if (interpreter != null) interpreter.close();
            if (gpu != null) gpu.close();
            interpreter = null;
            gpu = null;
        });
        thread.quitSafely();
    }

    private static ByteBuffer direct(int bytes) {
        return ByteBuffer.allocateDirect(bytes).order(ByteOrder.nativeOrder());
    }

    private static String shape(Tensor t) {
        StringBuilder s = new StringBuilder("[");
        int[] dims = t.shape();
        for (int i = 0; i < dims.length; i++) s.append(i == 0 ? "" : ",").append(dims[i]);
        return s.append(']').toString();
    }

    private static ByteBuffer load(Context context, String asset) throws Exception {
        try (InputStream in = context.getAssets().open(asset)) {
            ByteArrayOutputStream bytes = new ByteArrayOutputStream();
            byte[] chunk = new byte[1 << 16];
            for (int n; (n = in.read(chunk)) > 0; ) bytes.write(chunk, 0, n);
            byte[] all = bytes.toByteArray();
            ByteBuffer buffer = direct(all.length);
            buffer.put(all).rewind();
            return buffer;
        }
    }
}
