package com.bombayblues.bridge;

import android.app.*;
import android.content.Intent;
import android.content.pm.ServiceInfo;
import android.graphics.PixelFormat;
import android.hardware.display.*;
import android.media.*;
import android.media.projection.*;
import android.os.*;
import java.nio.ByteBuffer;

// Bounded, latest-frame-only capture. No recording, sound capture or input injection.
public final class BBProjection extends Service {
    private int id=-1;
    private MediaProjection projection;
    private VirtualDisplay display;
    private BBLiveView headset;
    private boolean liveMode;
    private final Runnable hidden=()->end("Selected app is no longer visible");
    private final Runnable limit=()->end("Live session ended");
    private int sourceWidth,sourceHeight;
    private android.view.Surface surface;
    private android.graphics.SurfaceTexture texture;
    private ImageReader reader;
    private HandlerThread frames;
    private volatile boolean ended;
    private long last, interval;
    private int accepted;
    private ByteBuffer pixels;
    private final Handler watchdog = new Handler(Looper.getMainLooper());
    private final Runnable idle = () -> end("App sharing timed out");
    private final MediaProjection.Callback events=new MediaProjection.Callback(){
        @Override public void onStop(){end("App sharing ended");}
        @Override public void onCapturedContentVisibilityChanged(boolean visible){
            android.util.Log.i("BBProjection","Selected source visible="+visible);
            if(liveMode && !ended){
                watchdog.removeCallbacks(hidden);
                if(!visible)watchdog.postDelayed(hidden,600);
            }
        }
        @Override public void onCapturedContentResize(int w,int h){
            if(!ended && (liveMode || display!=null) && w>0 && h>0){
                try{resize(w,h);}catch(RuntimeException e){end("Could not resize app view");}
            }
        }
    };
    @Override public IBinder onBind(Intent i){return null;}
    @Override public int onStartCommand(Intent intent,int flags,int startId){
        if(intent==null || "stop".equals(intent.getAction())){end("App sharing ended");return START_NOT_STICKY;}
        int next=intent.getIntExtra("id",-1);
        if(!BBVisual.current(next) || projection!=null){end("");return START_NOT_STICKY;}
        id=next;
        liveMode=intent.getBooleanExtra("headset",false);
        try{
            String channel="bb_share";
            getSystemService(NotificationManager.class).createNotificationChannel(
                new NotificationChannel(channel,"App sharing",NotificationManager.IMPORTANCE_LOW));
            PendingIntent stop=PendingIntent.getService(this,1,new Intent(this,BBProjection.class).setAction("stop"),PendingIntent.FLAG_IMMUTABLE);
            Notification notice=new Notification.Builder(this,channel).setSmallIcon(android.R.drawable.ic_menu_view)
                .setContentTitle("Bombay Blues is viewing your app").setContentText("Tap to stop sharing")
                .setContentIntent(stop).setOngoing(true).build();
            startForeground(732,notice,ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION);
            Intent grant=intent.getParcelableExtra("grant",Intent.class);
            projection=getSystemService(MediaProjectionManager.class).getMediaProjection(Activity.RESULT_OK,grant);
            projection.registerCallback(events,new Handler(Looper.getMainLooper()));
            if(liveMode){
                // No ImageReader, CPU copies or Unity activity in this mode.
                watchdog.postDelayed(this::attachHeadset,180);
                watchdog.postDelayed(limit,30*60*1000L);
                return START_NOT_STICKY;
            }
            frames=new HandlerThread("BB app view");frames.start();
            android.util.DisplayMetrics dm=getResources().getDisplayMetrics();
            resize(dm.widthPixels,dm.heightPixels);
            watchdog.postDelayed(idle,45000);
        }catch(RuntimeException e){end("App sharing unavailable");}
        return START_NOT_STICKY;
    }
    private void attachHeadset(){
        if(ended || !BBVisual.current(id)){end("Session closed");return;}
        try{
            if(!android.provider.Settings.canDrawOverlays(this)){
                android.widget.Toast.makeText(this,"Live headset unavailable. Check Display over other apps for Bombay Blues.",android.widget.Toast.LENGTH_LONG).show();
                end("Overlay permission unavailable");return;
            }
            android.util.DisplayMetrics dm=getResources().getDisplayMetrics();
            sourceWidth=dm.widthPixels;
            sourceHeight=dm.heightPixels;
            headset=new BBLiveView(this,this::connectTexture,()->end("Headset closed"));
            headset.show();
            watchdog.postDelayed(idle,15000);
        }catch(RuntimeException ex){failLive(ex);}
    }
    private void failLive(RuntimeException ex){
        android.util.Log.w("BBProjection","Live view unavailable: "+ex.getClass().getSimpleName());
        end("Live headset unavailable");
    }
    private void connectTexture(android.graphics.SurfaceTexture input){
        if(ended || input==null){if(input!=null)input.release();return;}
        try{
            if(display!=null)display.setSurface(null);
            if(surface!=null)surface.release();
            if(texture!=null)texture.release();
            texture=input;
            surface=new android.view.Surface(input);
            resize(sourceWidth,sourceHeight);
        }catch(RuntimeException ex){failLive(ex);}
    }
    void liveFrame(){
        if(ended)return;
        watchdog.removeCallbacks(idle);
        watchdog.postDelayed(idle,120000);
    }
    private void resize(int w,int h){
        if(liveMode){
            sourceWidth=w;sourceHeight=h;
            if(texture==null)return;
            double ratio=Math.min(1,1440.0/Math.max(w,h));
            int x=Math.max(2,(int)(w*ratio)&~1),y=Math.max(2,(int)(h*ratio)&~1);
            texture.setDefaultBufferSize(x,y);
            headset.sourceSize(x,y);
            int density=getResources().getDisplayMetrics().densityDpi;
            if(display==null){
                display=projection.createVirtualDisplay("BB Live",x,y,density,
                    DisplayManager.VIRTUAL_DISPLAY_FLAG_AUTO_MIRROR,surface,null,null);
                if(display==null)throw new IllegalStateException();
            }else{
                display.resize(x,y,density);
                display.setSurface(surface);
            }
            return;
        }
        double scale=Math.min(1,960.0/Math.max(w,h));
        int x=Math.max(1,(int)(w*scale)),y=Math.max(1,(int)(h*scale));
        if(reader!=null && reader.getWidth()==x && reader.getHeight()==y)return;
        ImageReader old=reader;
        reader=ImageReader.newInstance(x,y,PixelFormat.RGBA_8888,3);
        reader.setOnImageAvailableListener(this::copy,new Handler(frames.getLooper()));
        int dpi=getResources().getDisplayMetrics().densityDpi;
        try{
            if(display==null)display=projection.createVirtualDisplay("BB Cinema",x,y,dpi,
                DisplayManager.VIRTUAL_DISPLAY_FLAG_AUTO_MIRROR,reader.getSurface(),null,null);
            else{display.resize(x,y,dpi);display.setSurface(reader.getSurface());}
            if(display==null)throw new IllegalStateException();
        }finally{if(old!=null)old.close();}
    }
    private void copy(ImageReader source){
        try(Image img=source.acquireLatestImage()){
            long now=SystemClock.elapsedRealtime();
            if(img==null || ended || now-last<41 || !BBVisual.available(id))return;
            int w=img.getWidth(),h=img.getHeight(),size=w*h*4;
            Image.Plane p=img.getPlanes()[0];
            if(p.getPixelStride()!=4)return;
            if(pixels==null || pixels.capacity()!=size)pixels=ByteBuffer.allocateDirect(size);
            pixels.clear();
            ByteBuffer src=p.getBuffer();
            for(int row=0;row<h;row++){
                int at=row*p.getRowStride();
                src.limit(at+w*4).position(at);pixels.put(src);
            }
            pixels.rewind();last=now;
            BBVisual.publish(id,pixels,w,h);
            accepted++;
            if(interval==0 || now-interval>=3000){
                android.util.Log.i("BBProjection","Transport "+w+"x"+h+" frames="+accepted+" windowMs="+(interval==0?0:now-interval));
                interval=now;accepted=0;
            }
            watchdog.removeCallbacks(idle);
            if(!ended)watchdog.postDelayed(idle,45000);
        }catch(IllegalStateException ignored){ /* old surface during resize */ }
    }
    private void end(String reason){
        if(!ended){
            android.util.Log.i("BBProjection","Session ended: "+reason);
            ended=true;BBVisual.finishSession(id,reason);
        }
        stopSelf();
    }
    @Override public void onDestroy(){
        ended=true;watchdog.removeCallbacksAndMessages(null);
        BBVisual.finishSession(id,"App sharing ended");
        if(display!=null)display.release();
        if(headset!=null)headset.close();
        if(surface!=null)surface.release();
        if(texture!=null)texture.release();
        if(reader!=null)reader.close();
        if(projection!=null){projection.unregisterCallback(events);projection.stop();}
        if(frames!=null)frames.quitSafely();
        stopForeground(STOP_FOREGROUND_REMOVE);
        super.onDestroy();
    }
}
