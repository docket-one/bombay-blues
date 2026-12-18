package com.bombayblues.bridge;

import android.app.*;
import android.content.*;
import android.content.pm.PackageManager;
import android.media.projection.*;
import android.os.*;

// Every video needs a fresh playback grant. No virtual display is created.
public final class BBSnapConsent extends Activity {
    private int token;
    private boolean mic;
    private boolean handedOff;

    @Override protected void onCreate(Bundle saved) {
        super.onCreate(saved);
        token=getIntent().getIntExtra("token",-1);
        mic=getIntent().getBooleanExtra("mic",false);
        if(!BBSnapSound.waiting(token)){finish();return;}
        if(saved!=null && saved.getBoolean("asked")){asked=true;return;}
        new AlertDialog.Builder(this)
            .setTitle(mic?"Full system · Device + mic":"Device only · Mic off")
            .setMessage("ScreenSnap records eligible playback, including other apps. "+
                (mic?"Your microphone will also record your surroundings. Use headphones to avoid echo. ":
                     "Android requires audio permission even with the microphone off. ")+
                "Android will ask to share the screen for playback audio. Video comes only from Bombay Blues. Protected audio may be silent. Prepare for VR reserves access for one recording for up to 5 minutes. Audio starts only when recording starts.")
            .setPositiveButton("Continue",(d,i)->ask())
            .setNegativeButton("Cancel",(d,i)->finish())
            .setOnCancelListener(d->finish()).show();
    }
    private boolean asked;
    @Override protected void onSaveInstanceState(Bundle out){
        super.onSaveInstanceState(out);
        out.putBoolean("asked",asked);
    }
    private void ask(){
        asked=true;
        if(checkSelfPermission(android.Manifest.permission.RECORD_AUDIO)!=PackageManager.PERMISSION_GRANTED)
            requestPermissions(new String[]{android.Manifest.permission.RECORD_AUDIO},1);
        else project();
    }
    @Override public void onRequestPermissionsResult(int request,String[] names,int[] grants){
        super.onRequestPermissionsResult(request,names,grants);
        if(request==1 && grants.length>0 && grants[0]==PackageManager.PERMISSION_GRANTED)project();
        else finish();
    }
    private void project(){
        try{
            MediaProjectionManager manager=getSystemService(MediaProjectionManager.class);
            startActivityForResult(Build.VERSION.SDK_INT>=34
                ?manager.createScreenCaptureIntent(MediaProjectionConfig.createConfigForDefaultDisplay())
                :manager.createScreenCaptureIntent(),2);
        }catch(RuntimeException e){finish();}
    }
    @Override protected void onActivityResult(int request,int code,Intent data){
        super.onActivityResult(request,code,data);
        try{
            if(request==2 && code==RESULT_OK && data!=null && BBSnapSound.waiting(token)){
                startForegroundService(new Intent(this,BBSnapSound.class)
                    .putExtra("token",token).putExtra("mic",mic).putExtra("data",data));
                handedOff=true;
            }
        }catch(RuntimeException e){android.util.Log.w("BBSnap","Audio sharing unavailable",e);}
        finish();
    }
    @Override protected void onDestroy(){
        if(!handedOff && !isChangingConfigurations() && BBSnapSound.waiting(token))BBSnapSound.cancel();
        super.onDestroy();
    }
}
