package com.bombayblues.bridge;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Context;
import android.content.Intent;
import android.graphics.Bitmap;
import android.graphics.ImageDecoder;
import android.media.projection.MediaProjectionManager;
import android.os.Bundle;
import android.os.Build;
import java.nio.ByteBuffer;

// Each picker gets a new generation. Late callbacks cannot publish into another session.
public final class BBVisual extends Activity {
    static volatile byte[] hall;
    static volatile boolean curved;
    // Which hall Unity last handed over. The first four bytes say so (BBLiveHall).
    static boolean dome(){byte[] h=hall;return h!=null && h.length>3 && h[0]==0x31 && h[1]==0x4D && h[2]==0x4F && h[3]==0x44;}
    static String place(){return dome()?"The Dome":"Cinema";}
    static String shapeKey(){return dome()?"domeWrap":"curve";}
    public static void prepareHall(byte[] data){
        hall=data;
        // A development launch can exercise the renderer without a projection grant.
        try{
            Activity a=(Activity)Class.forName("com.unity3d.player.UnityPlayer").getField("currentActivity").get(null);
            if(a!=null && qa(a) && a.getIntent().getBooleanExtra("qaSetup",false)){
                a.getIntent().removeExtra("qaSetup");
                a.runOnUiThread(()->open(a,true));
            }else if(a!=null && qa(a) && a.getIntent().getBooleanExtra("qaHall",false)){
                a.getIntent().removeExtra("qaHall");
                boolean blank=a.getIntent().getBooleanExtra("qaBlank",false);
                boolean compare=a.getIntent().getBooleanExtra("qaCompare",false);
                a.runOnUiThread(()->a.startActivity(new Intent(a,BBVisual.class)
                    .putExtra("chart",true).putExtra("blankTest",blank).putExtra("compare",compare)));
            }
        }catch(ReflectiveOperationException ignored){}
    }
    private static boolean qa(Activity a){
        return a.getPackageName().equals("com.bombayblues.vr.qa") &&
            (a.getApplicationInfo().flags & android.content.pm.ApplicationInfo.FLAG_DEBUGGABLE)!=0;
    }
    private BBLiveView chart;
    private android.graphics.SurfaceTexture testInput;
    private android.view.Surface testSurface;
    private final android.os.Handler timer=new android.os.Handler(android.os.Looper.getMainLooper());
    private void testFrame(){
        if(testSurface==null || isFinishing())return;
        android.graphics.Canvas c=testSurface.lockCanvas(null);
        try{
            android.graphics.Paint paint=new android.graphics.Paint(1);
            c.drawColor(0xff0a345a);
            paint.setColor(0xff458cb2);
            for(int i=0;i<=1280;i+=80)c.drawLine(i,0,i,720,paint);
            for(int i=0;i<=720;i+=80)c.drawLine(0,i,1280,i,paint);
            paint.setTextAlign(android.graphics.Paint.Align.CENTER);
            paint.setColor(0xffffffff);paint.setTextSize(58);
            c.drawText("BOMBAY BLUES",640,335,paint);
            paint.setTextSize(29);c.drawText("LIVE CINEMA   /   DISPLAY TEST",640,405,paint);
            paint.setColor(0xfffac377);
            c.drawCircle(50+android.os.SystemClock.uptimeMillis()%6000*.196f,550,30,paint);
            if(getIntent().getBooleanExtra("blankTest",false) &&
                    android.os.SystemClock.elapsedRealtime()%20000<13000)c.drawColor(0xff000000);
        }finally{testSurface.unlockCanvasAndPost(c);}
        timer.postDelayed(this::testFrame,33);
    }
    @Override protected void onDestroy(){
        timer.removeCallbacksAndMessages(null);
        if(chart!=null)chart.close();
        if(testSurface!=null)testSurface.release();
        if(testInput!=null)testInput.release();
        super.onDestroy();
    }
    public static void clearHall(){hall=null;}
    private static int generation;
    private static String status="";
    private static ByteBuffer pending;
    private static int width,height;
    private static java.lang.ref.WeakReference<Activity> protectedWindow;
    private static void restoreWindow(){
        Activity owner=protectedWindow==null?null:protectedWindow.get();
        protectedWindow=null;
        if(owner!=null)owner.runOnUiThread(()->owner.getWindow().clearFlags(android.view.WindowManager.LayoutParams.FLAG_SECURE));
    }
    private int token;
    private boolean live, headset, picking;
    private android.widget.RadioButton curve;

    public static synchronized void open(Activity parent,boolean screen){
        stop(parent);
        status="waiting";
        int id=generation;
        parent.runOnUiThread(()->{
            try{
                synchronized(BBVisual.class) {
                    if(!current(id))return;
                    int flag=android.view.WindowManager.LayoutParams.FLAG_SECURE;
                    if(screen && (parent.getWindow().getAttributes().flags & flag)==0){
                        parent.getWindow().addFlags(flag);
                        protectedWindow=new java.lang.ref.WeakReference<>(parent);
                    }
                }
                parent.startActivity(new Intent(parent,BBVisual.class)
                    .putExtra("live",screen).putExtra("id",id));
            }catch(RuntimeException e){finishSession(id,"Picker unavailable");}
        });
    }
    public static synchronized void stop(Context context){
        restoreWindow(); ++generation; pending=null; status="";
        context.stopService(new Intent(context,BBProjection.class));
    }
    static synchronized boolean current(int id){return id==generation;}
    static synchronized boolean available(int id){return current(id)&&pending==null;}
    static synchronized void finishSession(int id,String message){
        if(current(id)){restoreWindow();generation++;pending=null;status=message;}
    }
    static synchronized void publish(int id,ByteBuffer data,int w,int h){
        if(!available(id))return;
        width=w;height=h;pending=data;status="active";
    }
    public static synchronized String status(){return status;}
    public static synchronized ByteBuffer frame(){return pending;}
    public static synchronized int width(){return width;}
    public static synchronized int height(){return height;}
    public static synchronized void release(){pending=null;}

    @Override protected void onCreate(Bundle state){
        super.onCreate(state);
        if(qa(this) && getIntent().getBooleanExtra("chart",false)){
            if(hall==null){finish();return;}
            chart=new BBLiveView(this,input->{
                testInput=input;input.setDefaultBufferSize(1280,720);
                testSurface=new android.view.Surface(input);
                chart.sourceSize(1280,720);
                testFrame();
            },this::finish);
            chart.show();
            return;
        }
        token=getIntent().getIntExtra("id",-1);
        live=getIntent().getBooleanExtra("live",false);
        if(!current(token)){finish();return;}
        if(state!=null && state.getBoolean("picking")){
            headset=state.getBoolean("headset");picking=true;return;
        }
        if(!live){pick();return;}
        if(Build.VERSION.SDK_INT<34){cancel("App sharing requires Android 14 or later");return;}
        // Keep the shape selector above the scrolling disclosure, even in landscape.
        float dp=getResources().getDisplayMetrics().density;
        android.widget.LinearLayout title=new android.widget.LinearLayout(this);
        title.setOrientation(android.widget.LinearLayout.VERTICAL);
        title.setPadding((int)(22*dp),(int)(14*dp),(int)(22*dp),0);
        android.widget.TextView heading=new android.widget.TextView(this);
        heading.setText("My Phone  ·  "+(dome()?"The Dome":"Live Cinema"));
        heading.setTextColor(0xffeef5ff);
        heading.setTextSize(20);
        title.addView(heading);
        android.widget.RadioGroup shapes=new android.widget.RadioGroup(this);
        shapes.setOrientation(android.widget.RadioGroup.HORIZONTAL);
        android.widget.RadioButton flat=new android.widget.RadioButton(this);
        curve=new android.widget.RadioButton(this);
        flat.setId(android.view.View.generateViewId());
        curve.setId(android.view.View.generateViewId());
        flat.setText(dome()?"Fill · Film in front":"Flat");
        curve.setText(dome()?"Wrap · All round":"Curve · Larger");
        for(android.widget.RadioButton option:new android.widget.RadioButton[]{flat,curve}){
            option.setMinHeight((int)(48*dp));
            option.setTextSize(17);
            option.setTextColor(0xffeef5ff);
            option.setButtonTintList(android.content.res.ColorStateList.valueOf(0xff72d8ff));
            shapes.addView(option,new android.widget.RadioGroup.LayoutParams(0,-2,1f));
        }
        boolean saved=getSharedPreferences("cinema",MODE_PRIVATE).getBoolean(shapeKey(),false);
        shapes.check((state!=null?state.getBoolean("curve",saved):saved)?curve.getId():flat.getId());
        title.addView(shapes);
        AlertDialog.Builder ask=new AlertDialog.Builder(this).setCustomTitle(title)
            .setMessage("Share ONE APP before mounting. Never select the whole display or Bombay Blues. Local only. No recording. Protected video may appear black.\n\nTap with two fingers to switch size. Double tap for phone controls. Tap ↩ "+place()+" to return. Hold to centre. Look down for 4 seconds or use Android’s stop control to exit."+
                (dome()?"\n\nFor YouTube: choose YouTube, start the video, make it full screen, then mount the phone.":"\n\nUnity view may pause the source app."))
            .setPositiveButton(dome()?"Choose app":"Live Cinema",(d,w)->{
                if(hall==null){cancel("Reopen it to load the hall");return;}
                curved=curve.isChecked();
                getSharedPreferences("cinema",MODE_PRIVATE).edit().putBoolean(shapeKey(),curved).apply();
                headset=true;pick();
            })
            .setNegativeButton("Cancel",(d,w)->cancel(""))
            .setOnCancelListener(d->cancel(""));
        // The Dome only works with the shared app in front.
        if(!dome())ask.setNeutralButton("Unity view",(d,w)->{headset=false;pick();});
        ask.show();
    }
    @Override protected void onSaveInstanceState(Bundle state){
        state.putBoolean("headset",headset);
        state.putBoolean("picking",picking);
        if(curve!=null)state.putBoolean("curve",curve.isChecked());
        super.onSaveInstanceState(state);
    }
    private void pick(){
        try{
            Intent request=live?getSystemService(MediaProjectionManager.class).createScreenCaptureIntent():
                new Intent(Intent.ACTION_OPEN_DOCUMENT).setType("image/*").addCategory(Intent.CATEGORY_OPENABLE);
            picking=true;
            startActivityForResult(request,41);
        }catch(RuntimeException e){cancel("Picker unavailable");}
    }
    private void cancel(String message){finishSession(token,message);finish();}
    @Override protected void onActivityResult(int code,int result,Intent data){
        super.onActivityResult(code,result,data);
        if(!current(token)){finish();return;}
        if(code!=41 || result!=RESULT_OK || data==null){cancel("");return;}
        if(live){
            try{
                startForegroundService(new Intent(this,BBProjection.class)
                    .putExtra("id",token).putExtra("headset",headset).putExtra("grant",data));
            }catch(RuntimeException e){
                cancel("Could not start sharing. Try again before mounting.");return;
            }
            // Live mode renders as a non-focusable view. Never take foreground
            // ownership from the app the user chose, even if the overlay is refused.
            if(headset){finish();return;}
            try{
                // Only after this user's explicit grant, once, and only our own existing task.
                // Android can reject the request. No repeated relaunches or overlay permissions.
                int taskId=getTaskId();
                for(android.app.ActivityManager.AppTask task :
                        getSystemService(android.app.ActivityManager.class).getAppTasks()){
                    android.app.ActivityManager.RecentTaskInfo info=task.getTaskInfo();
                    if(info.id==taskId && info.baseActivity!=null &&
                            getPackageName().equals(info.baseActivity.getPackageName())){
                        task.moveToFront();
                        android.util.Log.i("BBProjection","Requested return to existing VR task");
                        break;
                    }
                }
            }
            catch(RuntimeException e){
                android.util.Log.w("BBProjection","Automatic return unavailable: "+e.getClass().getSimpleName());
            }
        }else{
            Context ctx=getApplicationContext();
            int id=token;
            new Thread(()->{
                try{
                    ImageDecoder.Source source=ImageDecoder.createSource(ctx.getContentResolver(),data.getData());
                    Bitmap b=ImageDecoder.decodeBitmap(source,(decoder,info,s)->{
                        int w=info.getSize().getWidth(),h=info.getSize().getHeight();
                        double scale=Math.min(1,2048.0/Math.max(w,h));
                        decoder.setAllocator(ImageDecoder.ALLOCATOR_SOFTWARE);
                        decoder.setTargetColorSpace(android.graphics.ColorSpace.get(android.graphics.ColorSpace.Named.SRGB));
                        decoder.setTargetSize(Math.max(1,(int)(w*scale)),Math.max(1,(int)(h*scale)));
                    });
                    Bitmap rgba=b.getConfig()==Bitmap.Config.ARGB_8888?b:b.copy(Bitmap.Config.ARGB_8888,false);
                    ByteBuffer frame=ByteBuffer.allocateDirect(rgba.getByteCount());
                    rgba.copyPixelsToBuffer(frame);frame.rewind();
                    publish(id,frame,rgba.getWidth(),rgba.getHeight());
                    if(rgba!=b)rgba.recycle();
                    b.recycle();
                }catch(Exception | OutOfMemoryError e){finishSession(id,"Cannot open that image");}
            },"BB photo").start();
        }
        finish();
    }
}
