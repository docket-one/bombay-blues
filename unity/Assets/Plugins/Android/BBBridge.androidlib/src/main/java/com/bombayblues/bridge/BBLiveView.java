package com.bombayblues.bridge;

import android.content.Context;
import android.graphics.PixelFormat;
import android.graphics.SurfaceTexture;
import android.hardware.*;
import android.opengl.*;
import android.os.*;
import android.util.Log;
import android.view.*;
import android.widget.FrameLayout;
import android.widget.TextView;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.function.Consumer;
import javax.microedition.khronos.egl.EGLConfig;
import javax.microedition.khronos.opengles.GL10;

import static android.opengl.GLES30.*;
import static android.view.WindowManager.LayoutParams.*;

// A head-locked stereo monitor. Only the selected activity owns key/gamepad focus.
// The headset window consumes touch to exit. No event forwarding, synthetic input,
// recording, pixel readback, cross-app control or network access.
final class BBLiveView implements GLSurfaceView.Renderer, SensorEventListener {
    private final BBProjection service;
    private final Consumer<SurfaceTexture> connect;
    private final Runnable stop;
    private final Handler main=new Handler(Looper.getMainLooper());
    private final WindowManager wm;
    private final SensorManager sensors;
    private final FrameLayout root;
    private final GLSurfaceView gl;
    private final TextView message;
    private final AtomicBoolean dirty=new AtomicBoolean();
    private final float[] transform=new float[16];
    private volatile boolean closed;
    private volatile int sw=1,sh=1;
    private int width,height,program,external,frames;
    private long since,lastPulse,downSince;
    private boolean ready,attached,armed;
    private SurfaceTexture source;
    private final Runnable hide=()->{if(!closed && downSince==0)hideMessage();};

    BBLiveView(BBProjection service, Consumer<SurfaceTexture> connect, Runnable stop){
        this.service=service;
        this.connect=connect;
        this.stop=stop;
        Context context=service.createDisplayContext(service.getSystemService(
            android.hardware.display.DisplayManager.class).getDisplay(Display.DEFAULT_DISPLAY))
            .createWindowContext(TYPE_APPLICATION_OVERLAY,null);
        wm=context.getSystemService(WindowManager.class);
        sensors=context.getSystemService(SensorManager.class);
        root=new FrameLayout(context);
        gl=new GLSurfaceView(context);
        gl.setSecure(true);
        gl.setEGLContextClientVersion(3);
        gl.setEGLConfigChooser(8,8,8,8,0,0);
        gl.getHolder().setFormat(PixelFormat.TRANSLUCENT);
        gl.setRenderer(this);
        gl.setRenderMode(GLSurfaceView.RENDERMODE_WHEN_DIRTY);
        root.addView(gl,new FrameLayout.LayoutParams(-1,-1));
        message=new TextView(context);
        message.setTextColor(0xffffdfa8);
        message.setGravity(Gravity.CENTER);
        message.setTextSize(15);
        message.setBackgroundColor(0xdc09132a);
        message.setPadding(20,14,20,14);
        FrameLayout.LayoutParams label=new FrameLayout.LayoutParams(-2,-2,Gravity.CENTER_HORIZONTAL|Gravity.BOTTOM);
        label.bottomMargin=40;
        root.addView(message,label);
        root.setOnTouchListener((v,event)->{
            if(event.getActionMasked()==MotionEvent.ACTION_UP)stop.run();
            return true;
        });
    }
    void show(){
        WindowManager.LayoutParams params=new WindowManager.LayoutParams(-1,-1,TYPE_APPLICATION_OVERLAY,
            FLAG_NOT_FOCUSABLE|FLAG_SECURE|FLAG_KEEP_SCREEN_ON|FLAG_LAYOUT_IN_SCREEN,PixelFormat.TRANSLUCENT);
        params.setTitle("Bombay Blues · Live headset");
        message.setText("LIVE HEADSET   ·   Look down and hold or tap to exit");
        wm.addView(root,params);
        attached=true;
        Sensor gravity=sensors.getDefaultSensor(Sensor.TYPE_GRAVITY);
        if(gravity!=null)sensors.registerListener(this,gravity,SensorManager.SENSOR_DELAY_UI);
        main.postDelayed(hide,4200);
    }
    void sourceSize(int w,int h){sw=w;sh=h;}
    void close(){
        closed=true;
        main.removeCallbacksAndMessages(null);
        sensors.unregisterListener(this);
        if(attached){
            attached=false;
            try{wm.removeViewImmediate(root);}catch(IllegalArgumentException ignored){}
        }
    }
    private void hideMessage(){message.setVisibility(View.GONE);}
    @Override public void onAccuracyChanged(Sensor s,int n){}
    @Override public void onSensorChanged(SensorEvent event){
        if(closed)return;
        float z=event.values[2];
        if(Math.abs(z)<4.0f)armed=true; // Laying flat at setup never triggers exit.
        if(!armed)return;
        if(z<6.8f){
            if(downSince!=0)hideMessage();
            downSince=0;
            return;
        }
        if(z<8.3f && downSince==0)return;
        long now=SystemClock.elapsedRealtime();
        if(downSince==0)downSince=now;
        long remaining=2500-(now-downSince);
        if(remaining<=0){armed=false;stop.run();return;}
        message.setText("Look up to cancel   ·   Closing in "+(1+remaining/1000));
        message.setVisibility(View.VISIBLE);
    }

    private static final String VERTEX="#version 300 es\n"+
        "void main(){vec2 q=vec2(float((gl_VertexID<<1)&2),float(gl_VertexID&2));"+
        "gl_Position=vec4(q*2.-1.,0.,1.);}";
    private static final String FRAGMENT="#version 300 es\n"+
        "#extension GL_OES_EGL_image_external_essl3 : require\n"+
        "precision highp float;uniform samplerExternalOES feed;uniform mat4 st;"+
        "uniform vec2 viewport;uniform float aspect;uniform float ipd;out vec4 color;"+
        "void main(){vec2 p=gl_FragCoord.xy/viewport;vec2 size=viewport;"+
        "if(size.y>size.x){p=vec2(1.-p.y,p.x);size=size.yx;}"+
        "float side=p.x<.5? -1.:1.;"+
        "vec2 d=(p-.5)*size-vec2(side*ipd*.5,0.);"+
        "float halfW=min(ipd*.48,(size.x-ipd)*.47);"+
        "vec2 extent=vec2(min(halfW,size.y*.44*aspect),min(size.y*.44,halfW/aspect));"+
        "vec2 ray=d/(ipd*.70);float rr=dot(ray,ray);"+
        "vec2 uv=.5+.5*d*(1.+.441*rr+.156*rr*rr)/extent;"+
        "if(any(lessThan(uv,vec2(0.)))||any(greaterThan(uv,vec2(1.)))){"+
        "color=vec4(.012,.022,.052,1.);return;}"+
        "color=vec4(texture(feed,(st*vec4(uv,0.,1.)).xy).rgb,1.);}";
    private static int shader(int kind,String code){
        int shader=glCreateShader(kind);
        glShaderSource(shader,code);
        glCompileShader(shader);
        int[] ok=new int[1];
        glGetShaderiv(shader,GL_COMPILE_STATUS,ok,0);
        if(ok[0]==0)throw new IllegalStateException(glGetShaderInfoLog(shader));
        return shader;
    }
    @Override public void onSurfaceCreated(GL10 unused,EGLConfig config){
        if(closed)return;
        try{
            ready=false;dirty.set(false);
            program=glCreateProgram();
            int v=shader(GL_VERTEX_SHADER,VERTEX),f=shader(GL_FRAGMENT_SHADER,FRAGMENT);
            glAttachShader(program,v);glAttachShader(program,f);glLinkProgram(program);
            glDeleteShader(v);glDeleteShader(f);
            int[] id=new int[1];
            glGetProgramiv(program,GL_LINK_STATUS,id,0);
            if(id[0]==0)throw new IllegalStateException(glGetProgramInfoLog(program));
            glGenTextures(1,id,0);external=id[0];
            int target=GLES11Ext.GL_TEXTURE_EXTERNAL_OES;
            glBindTexture(target,external);
            glTexParameteri(target,GL_TEXTURE_MIN_FILTER,GL_LINEAR);
            glTexParameteri(target,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
            glTexParameteri(target,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);
            glTexParameteri(target,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
            SurfaceTexture created=new SurfaceTexture(external);
            source=created;
            created.setOnFrameAvailableListener(t->{
                if(!closed && t==source && dirty.compareAndSet(false,true))gl.requestRender();
            },main);
            main.post(()->{if(closed)created.release();else connect.accept(created);});
        }catch(RuntimeException ex){failure(ex);}
    }
    @Override public void onSurfaceChanged(GL10 unused,int w,int h){
        width=w;height=h;
        glViewport(0,0,w,h);
    }
    @Override public void onDrawFrame(GL10 unused){
        if(closed || source==null)return;
        try{
            glClearColor(0.01f,0.02f,0.04f,1);glClear(GL_COLOR_BUFFER_BIT);
            boolean fresh=dirty.getAndSet(false);
            if(fresh){
                source.updateTexImage();
                source.getTransformMatrix(transform);
                ready=true;
            }
            if(!ready)return;
            glUseProgram(program);
            glActiveTexture(GL_TEXTURE0);
            glBindTexture(GLES11Ext.GL_TEXTURE_EXTERNAL_OES,external);
            glUniform1i(glGetUniformLocation(program,"feed"),0);
            glUniformMatrix4fv(glGetUniformLocation(program,"st"),1,false,transform,0);
            glUniform2f(glGetUniformLocation(program,"viewport"),width,height);
            glUniform1f(glGetUniformLocation(program,"aspect"),(float)sw/sh);
            float dpi=gl.getResources().getDisplayMetrics().xdpi;
            float span=Math.max(width,height);
            glUniform1f(glGetUniformLocation(program,"ipd"),Math.min(span*.5f,Math.max(span*.36f,60*dpi/25.4f)));
            glDrawArrays(GL_TRIANGLES,0,3);
            if(glGetError()!=GL_NO_ERROR)throw new IllegalStateException("External texture drawing failed");
            if(!fresh)return;
            long now=SystemClock.elapsedRealtime();
            if(now-lastPulse>=1000){lastPulse=now;main.post(service::liveFrame);}
            frames++;
            if(since==0 || now-since>=3000){
                Log.i("BBProjection","Transport "+sw+"x"+sh+" frames="+frames+" windowMs="+(since==0?0:now-since));
                frames=0;since=now;
            }
        }catch(RuntimeException ex){failure(ex);}
    }
    private void failure(RuntimeException ex){
        Log.w("BBProjection","GPU viewer unavailable",ex);
        main.post(stop);
    }
}
