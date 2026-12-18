package com.bombayblues.bridge;

import android.app.Activity;
import android.content.Intent;
import android.content.Context;
import android.content.ContentValues;
import android.content.SharedPreferences;
import android.net.Uri;
import android.provider.MediaStore;
import android.database.Cursor;
import java.io.OutputStream;
import java.util.concurrent.atomic.AtomicInteger;
import android.graphics.*;
import android.media.*;
import android.os.*;
import android.view.Surface;
import androidx.core.content.FileProvider;
import java.io.File;
import java.nio.ByteBuffer;
import java.util.concurrent.*;

// Video always comes from the centre camera. Playback permission is for audio only.
public final class BBSnap {
    private static final ExecutorService worker=Executors.newSingleThreadExecutor();
    // Only one producer (Unity). A second slot absorbs back-to-back readbacks
    // without blocking the render thread or allowing a growing video backlog.
    private static final ArrayBlockingQueue<ByteBuffer> available=new ArrayBlockingQueue<>(2);
    private static MediaRecorder recorder;
    private static String recordingPath;
    private static Surface input;
    private static Bitmap bitmap;
    private static ByteBuffer rgba;
    private static volatile int result;
    private static volatile boolean failed;
    public static long free(String path){return new File(path).getUsableSpace();}
    private static final ExecutorService library=Executors.newSingleThreadExecutor();
    private static final AtomicInteger progress=new AtomicInteger();
    private static volatile PowerManager power;
    public static int thermal(){return power==null?0:power.getCurrentThermalStatus();}
    public static int published(){return progress.getAndSet(0);}

    // Temporary encoder output is retained only until a verified MediaStore
    // publication. A failed transfer can resume on the next launch.
    public static void publish(Activity owner,String path){
        Context context=owner.getApplicationContext();
        power=context.getSystemService(PowerManager.class);
        library.execute(()->{
            File target=new File(path);
            File[] files=target.isDirectory()?target.listFiles():new File[]{target};
            if(files==null)return;
            int saved=0,errors=0;
            for(File f:files){
                if(!f.isFile() || !(f.getName().endsWith(".mp4") || f.getName().endsWith(".jpg")))continue;
                try{
                    if(export(context,f))saved++;
                }catch(Exception ex){
                    errors++;
                    android.util.Log.w("BBSnap","MediaStore export failed: "+ex.getClass().getSimpleName());
                }
            }
            if(saved+errors>0){
                android.util.Log.i("BBSnap","Phone saves="+saved+" errors="+errors);
                if(errors>0)progress.set(-1);
                else progress.compareAndSet(0,1);
            }
        });
    }
    private static boolean export(Context c,File file) throws Exception {
        String name=file.getName();
        SharedPreferences prefs=c.getSharedPreferences("snap_exports",Context.MODE_PRIVATE);
        if(!name.matches("[0-9]{8}-[0-9]{6}-[0-9]{3}_[a-z0-9-]+[.](mp4|jpg)"))return false;
        boolean video=name.endsWith(".mp4");
        Uri table=video?MediaStore.Video.Media.EXTERNAL_CONTENT_URI:MediaStore.Images.Media.EXTERNAL_CONTENT_URI;
        String folder=(video?Environment.DIRECTORY_MOVIES:Environment.DIRECTORY_PICTURES)+"/Bombay Blues/";
        android.content.ContentResolver resolver=c.getContentResolver();
        // Migrate the earlier app gallery without duplicating public media.
        // Require an owned, published object with the same name, folder and hash.
        try(Cursor found=resolver.query(table,new String[]{"_id"},
                "relative_path=? AND _display_name=? AND _size=? AND is_pending=0 AND owner_package_name=?",
                new String[]{folder,name,Long.toString(file.length()),c.getPackageName()},null)){
            if(found==null)throw new java.io.IOException("MediaStore query failed");
            while(found.moveToNext()){
                Uri existing=android.content.ContentUris.withAppendedId(table,found.getLong(0));
                if(matches(resolver,existing,file)){
                    java.nio.file.Files.delete(file.toPath());
                    prefs.edit().remove(name).apply();
                    return false;
                }
            }
        }
        ContentValues values=new ContentValues();
        values.put(MediaStore.MediaColumns.DISPLAY_NAME,name);
        values.put(MediaStore.MediaColumns.RELATIVE_PATH,folder);
        values.put(MediaStore.MediaColumns.MIME_TYPE,video?"video/mp4":"image/jpeg");
        values.put(MediaStore.MediaColumns.DATE_TAKEN,file.lastModified());
        values.put(MediaStore.MediaColumns.IS_PENDING,1);
        Uri uri=resolver.insert(table,values);
        if(uri==null)throw new java.io.IOException("MediaStore unavailable");
        boolean complete=false;
        try{
            try(OutputStream out=resolver.openOutputStream(uri,"w")){
                if(out==null || java.nio.file.Files.copy(file.toPath(),out)!=file.length())
                    throw new java.io.IOException("Short export");
            }
            if(!matches(resolver,uri,file))throw new java.io.IOException("MediaStore verification failed");
            values.clear();
            values.put(MediaStore.MediaColumns.IS_PENDING,0);
            if(resolver.update(uri,values,null,null)!=1)throw new java.io.IOException("MediaStore pending");
            complete=true;
            java.nio.file.Files.delete(file.toPath());
            prefs.edit().remove(name).apply();
            return true;
        }finally{
            if(!complete)resolver.delete(uri,null,null);
        }
    }
    private static byte[] digest(java.io.InputStream stream) throws Exception {
        if(stream==null)throw new java.io.IOException("Missing stream");
        try(java.io.InputStream in=stream){
            java.security.MessageDigest hash=java.security.MessageDigest.getInstance("SHA-256");
            byte[] block=new byte[65536];
            for(int n;(n=in.read(block))!=-1;)hash.update(block,0,n);
            return hash.digest();
        }
    }
    private static boolean matches(android.content.ContentResolver resolver,Uri uri,File source) throws Exception {
        return source.length()>0 && java.security.MessageDigest.isEqual(
            digest(new java.io.FileInputStream(source)),digest(resolver.openInputStream(uri)));
    }
    private static BBSnapAudio audio;
    public static void request(Activity owner,boolean mic){BBSnapSound.request(owner,mic);}
    public static void cancel(){BBSnapSound.cancel();}
    public static int state(){return BBSnapSound.state;}
    public static long inspect(String path){
        MediaMetadataRetriever m=new MediaMetadataRetriever();
        try{
            m.setDataSource(path);
            if(!"yes".equals(m.extractMetadata(MediaMetadataRetriever.METADATA_KEY_HAS_VIDEO)))return 0;
            long ms=Long.parseLong(m.extractMetadata(MediaMetadataRetriever.METADATA_KEY_DURATION));
            return ms*2+("yes".equals(m.extractMetadata(MediaMetadataRetriever.METADATA_KEY_HAS_AUDIO))?1:0);
        }catch(Exception ex){return 0;}
        finally{try{m.release();}catch(Exception ignored){}}
    }
    public static boolean begin(String path,int w,int h,int seconds,boolean synthetic) {
        if(recorder!=null)return false;
        try{
            MediaFormat format=MediaFormat.createVideoFormat("video/avc",w,h);
            format.setInteger(MediaFormat.KEY_FRAME_RATE,30);
            if(new MediaCodecList(MediaCodecList.REGULAR_CODECS).findEncoderForFormat(format)==null)return false;
            result=0;failed=false;
            recorder=new MediaRecorder();
            recorder.setVideoSource(MediaRecorder.VideoSource.SURFACE);
            recorder.setOutputFormat(MediaRecorder.OutputFormat.MPEG_4);
            recordingPath=path;
            recorder.setOutputFile(path);
            recorder.setVideoSize(w,h);
            recorder.setVideoFrameRate(30);
            recorder.setVideoEncodingBitRate(6000000);
            recorder.setVideoEncoder(MediaRecorder.VideoEncoder.H264);
            recorder.setOnErrorListener((r,what,extra)->failed=true);
            recorder.prepare();
            input=recorder.getSurface();
            bitmap=Bitmap.createBitmap(w,h,Bitmap.Config.ARGB_8888);
            available.clear();
            for(int i=0;i<2;i++)available.add(ByteBuffer.allocateDirect(w*h*4));
            if(synthetic && !path.contains("/com.bombayblues.vr.qa/"))throw new SecurityException();
            audio=synthetic?BBSnapAudio.test(seconds):BBSnapSound.start(seconds);
            recorder.start();
            return true;
        }catch(Exception e){android.util.Log.e("BBSnap","encoder",e);cancel();release();return false;}
    }
    public static ByteBuffer acquire(){
        if(failed || rgba!=null)return null;
        rgba=available.poll();
        if(rgba==null)return null;
        rgba.clear();
        return rgba;
    }
    public static void post(){
        final ByteBuffer frame=rgba;
        rgba=null;
        if(frame==null)return;
        worker.execute(()->{
            try{
                audio.firstFrame();
                bitmap.copyPixelsFromBuffer(frame);
                Canvas canvas=input.lockHardwareCanvas();
                try{
                    canvas.scale(1,-1,0,bitmap.getHeight()/2f);
                    canvas.drawBitmap(bitmap,0,0,null);
                }finally{input.unlockCanvasAndPost(canvas);}
            }catch(Exception e){failed=true;cancel();android.util.Log.e("BBSnap","frame",e);}
            finally{available.offer(frame);}
        });
    }
    private static void release(){
        if(input!=null)input.release();
        if(bitmap!=null)bitmap.recycle();
        if(recorder!=null)recorder.release();
        audio=null;input=null;bitmap=null;recorder=null;rgba=null;available.clear();
    }
    // Keep original sample times. Only a normal timer completion may set the
    // duration of the last image. Reject large gaps instead of hiding stalls.
    private static void finishTimed(int duration) throws Exception {
        long endUs=duration>0?duration*1000000L:inspect(recordingPath)/2*1000L;
        audio.encode(endUs);
        File temp=new File(recordingPath+".mux");
        MediaExtractor reader=new MediaExtractor();
        MediaMuxer writer=null;
        try{
            reader.setDataSource(recordingPath);
            reader.selectTrack(0);
            MediaFormat format=reader.getTrackFormat(0);
            writer=new MediaMuxer(temp.getPath(),MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4);
            int index=writer.addTrack(format);
            int sound=writer.addTrack(audio.format);
            writer.start();
            ByteBuffer buffer=ByteBuffer.allocateDirect(4194304);
            MediaCodec.BufferInfo info=new MediaCodec.BufferInfo();
            long last=-1;
            while(reader.getSampleTime()>=0 && reader.getSampleTime()<endUs){
                audio.writeUntil(writer,sound,reader.getSampleTime(),buffer,info);
                buffer.clear();
                int n=reader.readSampleData(buffer,0);
                long t=reader.getSampleTime();
                if(n<0 || t<=last)throw new java.io.IOException("Invalid frame timestamp");
                last=t;
                int flags=(reader.getSampleFlags() & MediaExtractor.SAMPLE_FLAG_SYNC)!=0 ? MediaCodec.BUFFER_FLAG_KEY_FRAME : 0;
                info.set(0,n,t,flags);
                writer.writeSampleData(index,buffer,info);
                if(!reader.advance())break;
            }
            // A scene transition can straddle the deadline. Preserve audio
            // and hold the last good frame only for a short loading interval.
            if(last<0 || endUs-last>3000000)throw new java.io.IOException("Incomplete recording");
            audio.writeUntil(writer,sound,endUs,buffer,info);
            info.set(0,0,endUs,MediaCodec.BUFFER_FLAG_END_OF_STREAM);
            writer.writeSampleData(index,buffer,info);
            writer.writeSampleData(sound,buffer,info);
            writer.stop();
            writer.release();writer=null;
            java.nio.file.Files.move(temp.toPath(),new File(recordingPath).toPath(),java.nio.file.StandardCopyOption.ATOMIC_MOVE);
        }finally{
            reader.release();
            if(writer!=null)writer.release();
            java.nio.file.Files.deleteIfExists(temp.toPath());
        }
    }
    public static void end(int duration){
        cancel();
        worker.execute(()->{
            int saved=2;
            try{
                recorder.stop();
                if(!failed){
                    try{finishTimed(duration);saved=1;}
                    catch(Exception ex){android.util.Log.w("BBSnap","Saving video without sound",ex);}
                }
            }catch(Exception ex){failed=true;android.util.Log.e("BBSnap","stop",ex);}
            finally{release();result=failed?-1:saved;}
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
