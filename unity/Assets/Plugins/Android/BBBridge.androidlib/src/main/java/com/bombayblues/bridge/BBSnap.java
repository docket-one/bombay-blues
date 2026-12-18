package com.bombayblues.bridge;

import android.app.Activity;
import android.content.Intent;
import android.graphics.*;
import android.media.*;
import android.os.*;
import android.view.Surface;
import androidx.core.content.FileProvider;
import java.io.File;
import java.nio.ByteBuffer;
import java.util.concurrent.*;
import java.util.concurrent.atomic.AtomicBoolean;

// Local rendering only. No screen projection or microphone permissions.
public final class BBSnap {
    private static final ExecutorService worker=Executors.newSingleThreadExecutor();
    private static final AtomicBoolean busy=new AtomicBoolean();
    private static MediaRecorder recorder;
    private static Surface input;
    private static Bitmap bitmap;
    private static ByteBuffer rgba;
    private static volatile int result;
    private static volatile boolean failed;
    public static long free(String path){return new File(path).getUsableSpace();}
    public static boolean begin(String path,int w,int h) {
        if(recorder!=null)return false;
        try{
            MediaFormat format=MediaFormat.createVideoFormat("video/avc",w,h);
            format.setInteger(MediaFormat.KEY_FRAME_RATE,30);
            if(new MediaCodecList(MediaCodecList.REGULAR_CODECS).findEncoderForFormat(format)==null)return false;
            result=0;failed=false;
            recorder=new MediaRecorder();
            recorder.setVideoSource(MediaRecorder.VideoSource.SURFACE);
            recorder.setOutputFormat(MediaRecorder.OutputFormat.MPEG_4);
            recorder.setOutputFile(path);
            recorder.setVideoSize(w,h);
            recorder.setVideoFrameRate(30);
            recorder.setVideoEncodingBitRate(6000000);
            recorder.setVideoEncoder(MediaRecorder.VideoEncoder.H264);
            recorder.setOnErrorListener((r,what,extra)->failed=true);
            recorder.prepare();
            input=recorder.getSurface();
            bitmap=Bitmap.createBitmap(w,h,Bitmap.Config.ARGB_8888);
            rgba=ByteBuffer.allocateDirect(w*h*4);
            recorder.start();
            return true;
        }catch(Exception e){android.util.Log.e("BBSnap","encoder",e);release();return false;}
    }
    public static ByteBuffer acquire(){
        if(failed || rgba==null || !busy.compareAndSet(false,true))return null;
        rgba.clear();
        return rgba;
    }
    public static void post(){
        worker.execute(()->{
            try{
                bitmap.copyPixelsFromBuffer(rgba);
                Canvas canvas=input.lockHardwareCanvas();
                try{
                    canvas.scale(1,-1,0,bitmap.getHeight()/2f);
                    canvas.drawBitmap(bitmap,0,0,null);
                }finally{input.unlockCanvasAndPost(canvas);}
            }catch(Exception e){failed=true;android.util.Log.e("BBSnap","frame",e);}
            finally{busy.set(false);}
        });
    }
    private static void release(){
        if(input!=null)input.release();
        if(bitmap!=null)bitmap.recycle();
        if(recorder!=null)recorder.release();
        input=null;bitmap=null;recorder=null;rgba=null;busy.set(false);
    }
    public static void end(){
        worker.execute(()->{
            try{recorder.stop();}catch(Exception ex){failed=true;android.util.Log.e("BBSnap","stop",ex);}
            finally{release();result=failed?-1:1;}
        });
    }
    public static int result(){return result;}
    public static void share(Activity owner,String path){
        owner.runOnUiThread(()->{
            try{
                android.net.Uri uri=FileProvider.getUriForFile(owner,owner.getPackageName()+".captures",new File(path));
                Intent intent=new Intent(Intent.ACTION_SEND).setType(path.endsWith(".mp4")?"video/mp4":"image/jpeg")
                    .putExtra(Intent.EXTRA_STREAM,uri).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
                owner.startActivity(Intent.createChooser(intent,"Share capture"));
            }catch(Exception ex){android.util.Log.e("BBSnap","Share unavailable",ex);}
        });
    }
}
