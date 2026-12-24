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

// A tracked stereo cinema. Only the selected activity owns key/gamepad focus.
// Double tap shrinks the window so the source can receive ordinary touches. No event forwarding, synthetic input,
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
    private BBLiveHall hall;
    private BBBlankNotice warning;
    private final float[] rotation=new float[9], pose=new float[9], drawPose=new float[9];
    private final BBHallPose tracking=new BBHallPose();
    private int poses,draws;
    private long lastPoseLog;
    private final boolean preview,compare,blankTest;
    private long pressed,lastTap;
    private float pressX,pressY,lastX,lastY;
    private boolean moved,compact,pair;
    private float secondX,secondY;
    private volatile boolean curved;
    private final Runnable center=()->{
        synchronized(pose){tracking.reset();}
        armed=false;
        downSince=0;
        hideMessage();
    };
    private final Runnable hide=()->{if(!closed && !compact && downSince==0)hideMessage();};

    BBLiveView(Context owner, Consumer<SurfaceTexture> connect, Runnable stop){
        preview=owner instanceof BBVisual;
        compare=preview && ((BBVisual)owner).getIntent().getBooleanExtra("compare",false);
        blankTest=preview && ((BBVisual)owner).getIntent().getBooleanExtra("blankTest",false);
        curved=preview || BBVisual.curved;
        BBProjection service=preview?null:(BBProjection)owner;
        this.service=service;
        this.connect=connect;
        this.stop=stop;
        pose[0]=1;pose[4]=pose[8]=.920505f;pose[5]=-.390731f;pose[7]=.390731f;
        Context context=preview?owner:owner.createDisplayContext(owner.getSystemService(
            android.hardware.display.DisplayManager.class).getDisplay(Display.DEFAULT_DISPLAY))
            .createWindowContext(TYPE_APPLICATION_OVERLAY,null);
        wm=context.getSystemService(WindowManager.class);
        sensors=context.getSystemService(SensorManager.class);
        root=new FrameLayout(context);
        gl=new GLSurfaceView(context);
        gl.setSecure(!preview);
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
            int action=event.getActionMasked();
            float x=event.getX(),y=event.getY();
            long now=event.getEventTime();
            if(action==MotionEvent.ACTION_DOWN){
                pressed=now;pressX=x;pressY=y;moved=false;pair=false;
            }
            ViewConfiguration cfg=ViewConfiguration.get(v.getContext());
            if(action==MotionEvent.ACTION_POINTER_DOWN && !compact && !moved &&
                    event.getPointerCount()==2 && now-pressed<=180){
                pair=true;
                secondX=event.getX(1);secondY=event.getY(1);
            }
            if(pair && (event.getPointerCount()!=2 || now-pressed>350 ||
                    Math.hypot(x-pressX,y-pressY)>cfg.getScaledTouchSlop() ||
                    Math.hypot(event.getX(1)-secondX,event.getY(1)-secondY)>cfg.getScaledTouchSlop()))
                pair=false;
            if(pair && action==MotionEvent.ACTION_POINTER_UP){
                pair=false;
                curved=!curved;
                if(!preview){
                    BBVisual.curved=curved;
                    service.getSharedPreferences("cinema",Context.MODE_PRIVATE).edit().putBoolean(BBVisual.shapeKey(),curved).apply();
                }
                Log.i("BBLiveHall",curved?"Curve XL":"Flat");
                message.setText(BBVisual.dome()?curved?"WRAP   ·   All round you":"FILL   ·   Film in front":curved?"CURVE   ·   Larger screen":"FLAT   ·   Original size");
                message.setVisibility(View.VISIBLE);main.removeCallbacks(hide);main.postDelayed(hide,1600);
                gl.requestRender();
            }
            if(event.getPointerCount()!=1 || action==MotionEvent.ACTION_CANCEL ||
                    Math.hypot(x-pressX,y-pressY)>cfg.getScaledTouchSlop()){
                moved=true;lastTap=0;
            }
            if(action==MotionEvent.ACTION_UP && !moved){
                if(compact){setCompact(false);return true;}
                if(now-pressed>=600){lastTap=0;center.run();}
                else if(lastTap!=0 && now-lastTap<=ViewConfiguration.getDoubleTapTimeout() &&
                        Math.hypot(x-lastX,y-lastY)<=cfg.getScaledDoubleTapSlop()){
                    lastTap=0;
                    if(!preview)setCompact(true);
                }else{lastTap=now;lastX=x;lastY=y;}
            }
            return true;
        });
    }
    // A small, opaque return button leaves the rest of the selected app exposed.
    // Keep the same SurfaceTexture and projection. Never forward touches through VR.
    private void setCompact(boolean small){
        if(closed || !attached || preview)return;
        WindowManager.LayoutParams params=(WindowManager.LayoutParams)root.getLayoutParams();
        float density=root.getResources().getDisplayMetrics().density;
        compact=small;downSince=0;armed=false;
        main.removeCallbacks(hide);
        params.width=small?Math.round(112*density):-1;
        params.height=small?Math.round(48*density):-1;
        params.gravity=small?Gravity.TOP|Gravity.END:Gravity.CENTER;
        params.y=small?Math.round(48*density):0;
        FrameLayout.LayoutParams label=(FrameLayout.LayoutParams)message.getLayoutParams();
        label.width=small?-1:-2;label.height=small?-1:-2;label.bottomMargin=small?0:40;
        message.setLayoutParams(label);
        if(small){
            message.setBackgroundColor(0xff081323);
            message.setText("↩  "+BBVisual.place());
            message.setVisibility(View.VISIBLE);
        }else{
            center.run();
        }
        try{
            wm.updateViewLayout(root,params);
            Log.i("BBLiveHall",small?"Phone controls":"Hall restored");
        }catch(IllegalArgumentException ex){failure(ex);}
    }
    void show(){
        WindowManager.LayoutParams params=new WindowManager.LayoutParams(-1,-1,TYPE_APPLICATION_OVERLAY,
            FLAG_NOT_FOCUSABLE|FLAG_SECURE|FLAG_KEEP_SCREEN_ON|FLAG_LAYOUT_IN_SCREEN,PixelFormat.TRANSLUCENT);
        params.setTitle("Bombay Blues · "+BBVisual.place());
        Log.i("BBLiveHall",curved?"Curve XL":"Flat");
        message.setText("Two fingers for size   ·   Double tap for phone controls   ·   Hold to centre");
        Sensor rotationSensor=sensors.getDefaultSensor(Sensor.TYPE_GAME_ROTATION_VECTOR);
        if(rotationSensor==null)rotationSensor=sensors.getDefaultSensor(Sensor.TYPE_ROTATION_VECTOR);
        if(rotationSensor==null || !sensors.registerListener(this,rotationSensor,SensorManager.SENSOR_DELAY_GAME))
            throw new IllegalStateException("Head tracking unavailable");
        if(preview)((BBVisual)root.getContext()).setContentView(root);
        else wm.addView(root,params);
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
            try{if(!preview)wm.removeViewImmediate(root);}catch(IllegalArgumentException ignored){}
        }
    }
    private void hideMessage(){message.setVisibility(View.GONE);}
    @Override public void onAccuracyChanged(Sensor s,int n){}
    @Override public void onSensorChanged(SensorEvent event){
        if(closed)return;
        if(event.sensor.getType()!=Sensor.TYPE_GRAVITY){
            SensorManager.getRotationMatrixFromVector(rotation,event.values);
            synchronized(pose){
                tracking.update(rotation,wm.getDefaultDisplay().getRotation(),pose);
                poses++;
            }
            gl.requestRender();
            return;
        }
        if(compact)return;
        float z=event.values[2];
        if(Math.abs(z)<4.0f)armed=true; // Laying flat at setup never triggers exit.
        if(!armed || preview)return;
        if(z<6.8f){
            if(downSince!=0)hideMessage();
            downSince=0;
            return;
        }
        if(z<8.3f && downSince==0)return;
        long now=SystemClock.elapsedRealtime();
        if(downSince==0)downSince=now;
        long remaining=4000-(now-downSince);
        if(remaining<=0){armed=false;stop.run();return;}
        message.setText("Look up to cancel   ·   Closing in "+(1+remaining/1000));
        message.setVisibility(View.VISIBLE);
    }

    static final String VERTEX="#version 300 es\n"+
        "void main(){vec2 q=vec2(float((gl_VertexID<<1)&2),float(gl_VertexID&2));"+
        "gl_Position=vec4(q*2.-1.,0.,1.);}";
    // Everything both pictures need: the phone's picture, the hall, and the way through the lens.
    private static final String HEAD="#version 300 es\n"+
        "#extension GL_OES_EGL_image_external_essl3 : require\n"+
        "precision highp float;uniform samplerExternalOES feed;uniform mat4 st;"+
        "uniform vec2 viewport;uniform float aspect;uniform float ipd;out vec4 color;"+
        "uniform sampler2D blank;uniform sampler2D notice;"+
        "uniform bool curved;uniform int turn;uniform sampler2D room;uniform mat3 pose;uniform vec4 screen;";
    static final String LENS=
        "vec2 p=gl_FragCoord.xy/viewport;vec2 size=viewport;"+
        "if(turn==1){p=vec2(1.-p.y,p.x);size=size.yx;}"+
        "else if(turn==2)p=1.-p;"+
        "else if(turn==3){p=vec2(p.y,1.-p.x);size=size.yx;}"+
        "float side=p.x<.5? -1.:1.;"+
        "vec2 d=(p-.5)*size-vec2(side*ipd*.5,0.);"+
        "vec2 q=d/(ipd*.70);float rr=dot(q,q);"+
        "q*=1.+.441*rr+.156*rr*rr;"+
        "float fade=1.-smoothstep(1.38,1.59,max(abs(q.x),abs(q.y)));"+
        "if(fade<=0.){color=vec4(0.,0.,0.,1.);return;}"+
        "vec3 ray=pose*vec3(q,1.),eye=pose[0]*(side*.03);";
    private static final String FRAGMENT=HEAD+
        "void main(){"+LENS+
        "vec2 hit=eye.xy+ray.xy*((screen.x-eye.z)/max(ray.z,.001))-vec2(0.,screen.y);"+
        "vec2 halfSize=min(screen.zw,screen.wz*vec2(aspect,1./aspect));"+
        // Ray against a vertical cylinder. Arc length matches the fitted picture width.
        // Select the front intersection and use height directly, with no latitude warp.
        "if(curved && ray.z>.001){"+
        "float r=halfSize.x/radians(30.);"+
        "float centre=max(screen.y*.84,halfSize.y+.30);"+
        "vec2 offset=eye.xz-vec2(0.,screen.x*.84-r);"+
        "float a=dot(ray.xz,ray.xz),b=dot(ray.xz,offset);"+
        "float disc=b*b-a*(dot(offset,offset)-r*r);"+
        "float t=(sqrt(max(0.,disc))-b)/a;"+
        "vec2 radial=offset+t*ray.xz;"+
        "if(t>0.&&disc>=0.&&radial.y>0.)"+
        "hit=vec2(r*atan(radial.x,radial.y),eye.y+t*ray.y-centre);"+
        "}"+
        "if(ray.z>0. && all(lessThan(abs(hit),screen.zw))){"+
        "if(texelFetch(blank,ivec2(0),0).r>20.5/255.){"+
        "vec2 textUV=.5+hit/vec2(15.,-7.5);"+
        "if(all(greaterThan(textUV,vec2(0.)))&&all(lessThan(textUV,vec2(1.)))){"+
        "color=vec4(texture(notice,textUV).rgb*fade,1.);return;}}"+
        "vec2 uv=.5+.5*hit/halfSize;"+
        "if(any(lessThan(uv,vec2(0.)))||any(greaterThan(uv,vec2(1.)))){"+
        "color=vec4(.004,.005,.009,1.);return;}"+
        "color=vec4(texture(feed,(st*vec4(uv,0.,1.)).xy).rgb*fade,1.);return;}"+
        "vec2 atlas=.5+q/3.2;atlas.x=.5*atlas.x+(side>0.?.5:0.);"+
        "vec3 wall=texture(room,atlas).rgb;"+
        "vec3 spill=texture(feed,(st*vec4(.5+.21*side,.44,0.,1.)).xy).rgb;"+
        "color=vec4(wall*fade*(.93+.24*spill),1.);}";
    private static int shader(int kind,String code){
        int shader=glCreateShader(kind);
        glShaderSource(shader,code);
        glCompileShader(shader);
        int[] ok=new int[1];
        glGetShaderiv(shader,GL_COMPILE_STATUS,ok,0);
        if(ok[0]==0)throw new IllegalStateException(glGetShaderInfoLog(shader));
        return shader;
    }
    static int link(String vertex,String fragment){
            int program=glCreateProgram();
            int v=shader(GL_VERTEX_SHADER,vertex),f=shader(GL_FRAGMENT_SHADER,fragment);
            glAttachShader(program,v);glAttachShader(program,f);glLinkProgram(program);
            glDeleteShader(v);glDeleteShader(f);
            int[] id=new int[1];
            glGetProgramiv(program,GL_LINK_STATUS,id,0);
            if(id[0]==0)throw new IllegalStateException(glGetProgramInfoLog(program));
            return program;
    }
    @Override public void onSurfaceCreated(GL10 unused,EGLConfig config){
        if(closed)return;
        try{
            ready=false;dirty.set(false);
            hall=new BBLiveHall(BBVisual.hall);
            warning=new BBBlankNotice(VERTEX);
            program=link(VERTEX,hall.dome!=null?HEAD+BBLiveDome.PICTURE:FRAGMENT);
            int[] id=new int[1];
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
            warning.sample(external,transform,ready,SystemClock.elapsedRealtime());
            int count,turn;
            synchronized(pose){
                System.arraycopy(pose,0,drawPose,0,9);count=poses;
                turn=tracking.turn(wm.getDefaultDisplay().getRotation(),height>width);
            }
            if(preview){
                // Deterministic sweep for inspecting the hall with a stationary QA phone.
                int step=compare || blankTest?0:(int)((SystemClock.elapsedRealtime()/5000)%4);
                if(compare)curved=(SystemClock.elapsedRealtime()/5000)%2==1;
                float yaw=(float)Math.toRadians(step==1?65:step==2?160:0);
                float pitch=(float)Math.toRadians(step==0?23:step==1?2:step==2?0:68);
                float c=(float)Math.cos(yaw),s=(float)Math.sin(yaw);
                float u=(float)Math.cos(pitch),v=(float)Math.sin(pitch);
                drawPose[0]=c;drawPose[1]=0;drawPose[2]=-s;
                drawPose[3]=-s*v;drawPose[4]=u;drawPose[5]=-c*v;
                drawPose[6]=s*u;drawPose[7]=v;drawPose[8]=c*u;
            }
            // Keep the last film mix across frames without a new picture, so the hall's light stays put.
            if(hall.dome!=null && ready)hall.dome.prepare(external,transform,sw,sh,fresh,curved,SystemClock.elapsedRealtime());
            hall.draw(drawPose);
            glViewport(0,0,width,height);
            glUseProgram(program);
            warning.bind(program);
            glUniform1i(glGetUniformLocation(program,"turn"),turn);
            glUniform1i(glGetUniformLocation(program,"curved"),curved?1:0);
            glUniform1i(glGetUniformLocation(program,"room"),1);
            if(hall.dome!=null)hall.dome.bind(program);
            glUniformMatrix3fv(glGetUniformLocation(program,"pose"),1,false,drawPose,0);
            glUniform4fv(glGetUniformLocation(program,"screen"),1,hall.screen,0);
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
            long now=SystemClock.elapsedRealtime();
            draws++;
            if(now-lastPoseLog>=5000){
                Log.i("BBLiveHall","draws="+draws+" poses="+count+" elapsedMs="+(lastPoseLog==0?0:now-lastPoseLog));
                draws=0;lastPoseLog=now;
            }
            if(!fresh || preview)return;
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
