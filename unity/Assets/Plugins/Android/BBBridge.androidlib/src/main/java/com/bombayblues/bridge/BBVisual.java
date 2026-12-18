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
    private boolean live, headset;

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
        token=getIntent().getIntExtra("id",-1);
        live=getIntent().getBooleanExtra("live",false);
        if(!current(token)){finish();return;}
        if(state!=null){headset=state.getBoolean("headset");return;}
        if(!live){pick();return;}
        if(Build.VERSION.SDK_INT<34){cancel("App sharing requires Android 14 or later");return;}
        new AlertDialog.Builder(this).setTitle("My Phone · Set up before mounting")
            .setMessage("Live headset keeps your game or video in front. Bombay Blues draws a private two-eye view over it. Select ONE APP only. Never select the entire screen or Bombay Blues.\n\nUse the app’s own controller support. Hold a downward look to exit, tap the view or use Android’s stop control. Protected content can remain black. No recording or transmission.\n\nTheatre switches back to Unity. Apps that pause in the background will stop.")
            .setPositiveButton("Live headset",(d,w)->{headset=true;pick();})
            .setNeutralButton("Theatre",(d,w)->{headset=false;pick();})
            .setNegativeButton("Cancel",(d,w)->cancel(""))
            .setOnCancelListener(d->cancel("")).show();
    }
    @Override protected void onSaveInstanceState(Bundle state){
        state.putBoolean("headset",headset);
        super.onSaveInstanceState(state);
    }
    private void pick(){
        try{
            Intent request=live?getSystemService(MediaProjectionManager.class).createScreenCaptureIntent():
                new Intent(Intent.ACTION_OPEN_DOCUMENT).setType("image/*").addCategory(Intent.CATEGORY_OPENABLE);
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
