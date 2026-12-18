package com.bombayblues.bridge;

import android.app.*;
import android.content.*;
import android.content.pm.ServiceInfo;
import android.media.projection.*;
import android.os.*;

// The projection is used only for AudioPlaybackCapture. Never share Mirror's grant.
public final class BBSnapSound extends Service {
    static volatile int state; // 0 idle, 1 requesting, 2 ready, 3 recording
    private static int generation;
    private static BBSnapSound active;
    private static final Handler main=new Handler(Looper.getMainLooper());
    private MediaProjection projection;
    private BBSnapAudio take;
    private boolean mic;

    static synchronized boolean waiting(int token){return generation==token && state==1;}
    static synchronized void request(Activity owner,boolean mic){
        if(state!=0)throw new IllegalStateException("Already sharing");
        int token=++generation;
        state=1;
        owner.runOnUiThread(()->{
            try{owner.startActivity(new Intent(owner,BBSnapConsent.class)
                .putExtra("mic",mic).putExtra("token",token));}
            catch(RuntimeException e){if(waiting(token))cancel();}
        });
        main.postDelayed(()->{if(waiting(token))cancel();},120000);
    }
    @Override public IBinder onBind(Intent i){return null;}
    @Override public int onStartCommand(Intent i,int flags,int id){
        synchronized(BBSnapSound.class){
            if(i!=null && "stop".equals(i.getAction())){
                expire(i.getIntExtra("session",-1),false);
                if(active==null)stopSelf(id);
                return START_NOT_STICKY;
            }
            if(i==null || !waiting(i.getIntExtra("token",-1))){stopSelf(id);return START_NOT_STICKY;}
            active=this;
            try{
                int token=generation;
                mic=i.getBooleanExtra("mic",false);
                String channel="bb_snap";
                getSystemService(NotificationManager.class).createNotificationChannel(
                    new NotificationChannel(channel,"ScreenSnap",NotificationManager.IMPORTANCE_LOW));
                PendingIntent stop=PendingIntent.getService(this,token,new Intent(this,BBSnapSound.class)
                    .setAction("stop").putExtra("session",token),PendingIntent.FLAG_IMMUTABLE);
                Notification n=new Notification.Builder(this,channel).setSmallIcon(android.R.drawable.ic_menu_camera)
                    .setContentTitle("ScreenSnap").setContentText(mic?"Device audio + microphone":"Device audio only")
                    .setOngoing(true).addAction(new Notification.Action.Builder(null,"Stop",stop).build()).build();
                int types=ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION;
                if(mic && Build.VERSION.SDK_INT>=30)types|=ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE;
                startForeground(734,n,types);
                Intent data=i.getParcelableExtra("data");
                projection=getSystemService(MediaProjectionManager.class).getMediaProjection(Activity.RESULT_OK,data);
                projection.registerCallback(new MediaProjection.Callback(){
                    @Override public void onStop(){expire(token,false);}
                },main);
                state=2;
                main.postDelayed(()->expire(token,true),300000);
            }catch(Exception e){android.util.Log.w("BBSnap","Projection failed",e);cancel();}
        }
        return START_NOT_STICKY;
    }
    static synchronized BBSnapAudio start(int seconds){
        if(state!=2 || active==null)throw new IllegalStateException("No audio grant");
        active.take=new BBSnapAudio(seconds,active.mic);
        active.take.prepare(active.projection);
        state=3;
        int token=generation;
        main.postDelayed(()->expire(token,false),(seconds+3)*1000L);
        return active.take;
    }
    private static synchronized void expire(int token,boolean onlyReady){
        if(generation==token && (!onlyReady || state==2))cancel();
    }
    static synchronized void cancel(){
        state=0;
        generation++;
        BBSnapSound service=active;
        active=null;
        if(service==null)return;
        if(service.take!=null)service.take.stop();
        if(service.projection!=null)service.projection.stop();
        service.stopForeground(STOP_FOREGROUND_REMOVE);
        service.stopSelf();
    }
    @Override public void onDestroy(){
        synchronized(BBSnapSound.class){if(active==this)cancel();}
        super.onDestroy();
    }
}
