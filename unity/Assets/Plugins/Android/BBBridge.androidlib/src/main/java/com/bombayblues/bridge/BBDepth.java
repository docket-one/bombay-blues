package com.bombayblues.bridge;

import android.content.Context;
import android.os.Handler;
import android.os.HandlerThread;
import java.io.InputStream;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import org.tensorflow.lite.Interpreter;

// One outstanding inference. Unity polls for completion and never waits for the CPU.
public final class BBDepth {
    private static final int N=256*256;
    private final HandlerThread thread=new HandlerThread("BB immersive depth");
    private final Handler worker;
    private final ByteBuffer input=direct(N*4), output=direct(N*4);
    private final ByteBuffer rgb=direct(N*12), depth=direct(N*4);
    private final DepthFilter filter=new DepthFilter();
    private ByteBuffer model;
    private Interpreter engine;
    private volatile int state; // 0 loading, 1 idle, 2 busy, 3 result, -1 error
    private volatile boolean closed;

    public BBDepth(Context context) {
        thread.start();
        worker=new Handler(thread.getLooper());
        worker.post(()->{
            try(InputStream stream=context.getAssets().open("bb_models/midas-small.tflite")) {
                model=direct(66338288);
                byte[] bytes=new byte[65536];
                for(int n;(n=stream.read(bytes))>0;) model.put(bytes,0,n);
                if(model.hasRemaining())throw new IllegalStateException("Incomplete depth model");
                model.rewind();
                engine=new Interpreter(model,new Interpreter.Options().setNumThreads(2));
                engine.allocateTensors();
                if(engine.getInputTensor(0).numBytes()!=rgb.capacity() ||
                   engine.getOutputTensor(0).numBytes()!=depth.capacity())throw new IllegalStateException("Depth shape");
                state=1;
            } catch(Exception | LinkageError | OutOfMemoryError e){ fail(e); }
        });
    }
    private void fail(Throwable e){
        android.util.Log.w("BBDepth","Immersive unavailable",e);
        state=-1;
    }
    private static ByteBuffer direct(int n){return ByteBuffer.allocateDirect(n).order(ByteOrder.nativeOrder());}
    public ByteBuffer input(){return input;}
    public ByteBuffer output(){return output;}
    public int state(){return state;}
    public void take(){if(state==3)state=1;}
    public void submit(boolean reset) {
        if(state!=1 || closed)return;
        state=2;
        worker.post(()->{
            if(closed)return;
            try{
                filter.prepare(input,rgb);
                depth.rewind();
                engine.run(rgb,depth);
                filter.finish(depth,output,reset);
                state=3;
            }catch(Exception | LinkageError | OutOfMemoryError e){fail(e);}
        });
    }
    public void close(){
        closed=true;
        worker.post(()->{if(engine!=null)engine.close();engine=null;model=null;});
        thread.quitSafely();
    }
}
