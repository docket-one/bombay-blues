package com.bombayblues.bridge;

import android.app.Activity;
import android.app.job.*;
import android.content.*;
import android.content.pm.ApplicationInfo;
import android.os.Build;
import android.util.Base64;
import java.io.*;
import java.net.*;
import java.nio.file.Files;
import java.security.*;
import java.security.spec.X509EncodedKeySpec;
import java.util.*;
import java.util.concurrent.*;
import org.json.*;

// Signed indices, immutable objects, app-private receipts. One writer for all installs and GC.
public final class BBStore extends JobService {
    private static final ExecutorService io = Executors.newSingleThreadExecutor();
    private static final int JOB = 18765;
    private static volatile boolean stopped;
    private static volatile String notice = "Connecting";
    private static SharedPreferences prefs(Context c) {
        return c.getSharedPreferences("bb_store_v1", MODE_PRIVATE);
    }
    private static File root(Context c) {
        File dir = new File(c.getNoBackupFilesDir(),"store");
        dir.mkdirs();
        return dir;
    }
    private static File file(Context c,JSONObject f) throws Exception {
        String hash=f.getString("sha256");
        if(!hash.matches("[0-9a-f]{64}")) throw new IOException("Invalid object");
        return new File(root(c),hash+("video".equals(f.getString("kind"))?".mp4":""));
    }
    private static JSONObject config(Context c) throws Exception {
        try(InputStream in=c.getAssets().open("bb_store.json")) {
            return new JSONObject(read(in,16384));
        }
    }
    private static String read(InputStream in,int max) throws Exception {
        ByteArrayOutputStream out=new ByteArrayOutputStream();
        byte[] buf=new byte[8192];
        for(int n;(n=in.read(buf))!=-1;) {
            if(out.size()+n>max)throw new IOException("Index too large");
            out.write(buf,0,n);
        }
        return out.toString("UTF-8");
    }
    private static HttpURLConnection open(Context c,String path,long start) throws Exception {
        String url=config(c).getString("origin");
        boolean debug=(c.getApplicationInfo().flags & ApplicationInfo.FLAG_DEBUGGABLE)!=0;
        if(!url.startsWith("https://") && !(debug && url.equals("http://127.0.0.1:18765")))
            throw new IOException("HTTPS required");
        HttpURLConnection conn=(HttpURLConnection)new URL(url+path).openConnection();
        conn.setConnectTimeout(6000);
        conn.setReadTimeout(12000);
        conn.setInstanceFollowRedirects(false);
        conn.setRequestProperty("Accept-Encoding","identity");
        if(start>0)conn.setRequestProperty("Range","bytes="+start+"-");
        return conn;
    }
    private static void refresh(Context c) {
        try {
            HttpURLConnection conn=open(c,"/catalog.json",0);
            JSONObject envelope;
            try(InputStream in=conn.getInputStream()) {
                envelope=new JSONObject(read(in,4000000));
            } finally {conn.disconnect();}
            byte[] data=Base64.decode(envelope.getString("payload"),0);
            Signature sig=Signature.getInstance("SHA256withRSA");
            sig.initVerify(KeyFactory.getInstance("RSA").generatePublic(new X509EncodedKeySpec(
                Base64.decode(config(c).getString("publicKey"),0))));
            sig.update(data);
            if(!sig.verify(Base64.decode(envelope.getString("signature"),0)))throw new IOException("Bad signature");
            JSONObject index=new JSONObject(new String(data,"UTF-8"));
            SharedPreferences p=prefs(c);
            int revision=index.getInt("revision");
            if(index.getInt("schema")!=1 || revision<p.getInt("revision",0))throw new IOException("Index rejected");
            SharedPreferences.Editor edit=p.edit().putInt("revision",revision);
            for(String k:p.getAll().keySet())if(k.startsWith("app."))edit.remove(k);
            JSONArray apps=index.getJSONArray("apps");
            for(int i=0;i<apps.length();i++){
                JSONObject a=apps.getJSONObject(i);
                String id=a.getString("id");
                if(!id.matches("[a-z0-9-]{1,64}"))throw new IOException("Invalid ID");
                edit.putString("app."+id,a.toString());
            }
            if(!edit.commit())throw new IOException("Index not saved");
            // Resume only previously requested network interruptions after a
            // verified reconnect. Never retry a user pause or integrity failure.
            synchronized(BBStore.class){
                for(String key:p.getAll().keySet()){
                    if(!key.startsWith("queue.") || !"offline".equals(p.getString(key,"")))continue;
                    String id=key.substring(6);
                    JSONObject app=new JSONObject(p.getString("app."+id,"{}"));
                    if(!compatible(app))continue;
                    p.edit().putString(key,"downloading").apply();
                    schedule(c);
                }
            }
            notice="Not available";
            android.util.Log.i("BBStore","Verified revision "+revision);
        }catch(Exception ex){
            notice="Offline · Refresh to retry";
            android.util.Log.w("BBStore","Index unavailable",ex);
        }
    }
    private static boolean compatible(JSONObject a){
        return a.optInt("runtime")==1 && a.optInt("minApi",1000)<=Build.VERSION.SDK_INT;
    }
    private static JSONArray objects(JSONObject a) throws Exception {return a.getJSONArray("files");}
    static File depth(Context c) throws Exception {
        JSONObject receipt=new JSONObject(prefs(c).getString("installed.mirror","{}"));
        JSONArray files=objects(receipt);
        for(int i=0;i<files.length();i++){
            JSONObject f=files.getJSONObject(i);
            if("depth".equals(f.getString("kind")))return file(c,f);
        }
        throw new FileNotFoundException("Depth model unavailable");
    }
    private static void schedule(Context c){
        JobScheduler scheduler=c.getSystemService(JobScheduler.class);
        if(scheduler.getPendingJob(JOB)==null)
            scheduler.schedule(new JobInfo.Builder(JOB,new ComponentName(c,BBStore.class))
                .setRequiredNetworkType(JobInfo.NETWORK_TYPE_ANY).build());
    }
    public static synchronized String request(Activity owner,String action,String id) {
        Context c=owner.getApplicationContext();
        SharedPreferences p=prefs(c);
        try {
            if("refresh".equals(action)){
                io.execute(()->refresh(c));
                for(String k:p.getAll().keySet())if(k.startsWith("queue.") && "downloading".equals(p.getString(k,"")))schedule(c);
            }
            JSONObject a=new JSONObject(p.getString("app."+id,"{}"));
            JSONObject active=new JSONObject(p.getString("installed."+id,"{}"));
            JSONObject out=new JSONObject();
            String queue="queue."+id;
            if("remove".equals(action)){
                p.edit().remove(queue).remove("installed."+id).apply();
                io.execute(()->collect(c));
                return "{}";
            }
            if("pause".equals(action))p.edit().putString(queue,"paused").apply();
            if(("install".equals(action)||"resume".equals(action)) && compatible(a)){
                p.edit().putString(queue,"downloading").apply();
                schedule(c);
            }
            int version=active.optInt("version");
            if(compatible(active)){
                JSONArray list=objects(active);
                boolean intact=true;
                for(int i=0;i<list.length();i++){
                    JSONObject f=list.getJSONObject(i);
                    File object=file(c,f);
                    if(object.length()!=f.getLong("bytes"))intact=false;
                    out.put(f.getString("kind"),object.getAbsolutePath());
                }
                if(!intact){out.remove("bundle");version=0;}
            }else version=0;
            String state=version>0?"installed":"unavailable", message=version>0?"Installed":notice;
            if(a.has("id")){
                out.put("description",a.getString("description"));
                if(!compatible(a)){state="incompatible";message="Requires Android API "+a.getInt("minApi")+" and runtime "+a.getInt("runtime");}
                else {
                    if(version<a.getInt("version")){state=version>0?"update":"available";message=version>0?"Update available":"Download";}
                    if(p.contains(queue)){
                        state=p.getString(queue,"");
                        message=state;
                        if("offline".equals(state)){
                            state="failed";
                            message=config(c).getString("origin").startsWith("http://127.0.0.1:")
                                ?"QA Store offline · Reconnect USB and retry":"Store offline · Retry when connected";
                        }
                    }
                    long done=0,total=0;
                    JSONArray list=objects(a);
                    for(int i=0;i<list.length();i++){
                        JSONObject f=list.getJSONObject(i);
                        File obj=file(c,f);
                        total+=f.getLong("bytes");
                        done+=obj.exists()?obj.length():new File(obj+".part").length();
                    }
                    out.put("bytes",done).put("total",total);
                }
            }
            return out.put("version",version).put("state",state).put("message",message).toString();
        }catch(Exception ex){android.util.Log.e("BBStore","Request",ex);return "{\"state\":\"failed\"}";}
    }
    private static boolean wanted(Context c,String id){
        return !stopped && "downloading".equals(prefs(c).getString("queue."+id,""));
    }
    private static void fetch(Context c,String id,JSONObject f) throws Exception {
        File target=file(c,f),tmp=new File(target+".part");
        long size=f.getLong("bytes");
        if(size<=0 || size>4294967296L)throw new IOException("Invalid size");
        if(target.length()==size)return;
        long start=tmp.length();
        if(target.getParentFile().getUsableSpace()<size-start+32000000)throw new IOException("Low storage");
        if(start<size){
            HttpURLConnection conn=open(c,"/objects/"+f.getString("sha256"),start);
            try{
                int status=conn.getResponseCode();
                if(status==200)start=0;
                else if(status!=206 || !("bytes "+start+"-"+(size-1)+"/"+size).equals(conn.getHeaderField("Content-Range")))
                    throw new IOException("Bad range");
                try(InputStream in=conn.getInputStream(); FileOutputStream out=new FileOutputStream(tmp,start>0)){
                    byte[] buf=new byte[65536];
                    for(int n;(n=in.read(buf))!=-1;){
                        if(!wanted(c,id))return;
                        if((start+=n)>size)throw new IOException("Too many bytes");
                        out.write(buf,0,n);
                    }
                    out.getFD().sync();
                }
            }finally{conn.disconnect();}
        }
        if(tmp.length()<size)throw new EOFException();
        MessageDigest md=MessageDigest.getInstance("SHA-256");
        try(InputStream in=new FileInputStream(tmp)){
            byte[] buf=new byte[65536];
            for(int n;(n=in.read(buf))!=-1;)md.update(buf,0,n);
        }
        String hash=String.format(Locale.ROOT,"%064x",new java.math.BigInteger(1,md.digest()));
        if(!hash.equals(f.getString("sha256"))){Files.deleteIfExists(tmp.toPath());throw new IOException("Hash mismatch");}
        Files.move(tmp.toPath(),target.toPath(),java.nio.file.StandardCopyOption.ATOMIC_MOVE);
    }
    private static void collect(Context c){
        try{
            Set<String> keep=new HashSet<>();
            SharedPreferences p=prefs(c);
            for(String k:p.getAll().keySet()){
                if(!k.startsWith("installed.") && !(k.startsWith("app.") && p.contains("queue."+k.substring(4))))continue;
                JSONArray list=objects(new JSONObject(p.getString(k,"{}")));
                for(int i=0;i<list.length();i++)keep.add(file(c,list.getJSONObject(i)).getName());
            }
            for(File f:root(c).listFiles())if(!keep.contains(f.getName().replace(".part","")))Files.deleteIfExists(f.toPath());
        }catch(Exception ex){android.util.Log.w("BBStore","Cleanup deferred",ex);}
    }
    @Override public boolean onStartJob(JobParameters params){
        stopped=false;
        io.execute(()->{
            SharedPreferences p=prefs(this);
            for(String k:p.getAll().keySet()){
                if(!k.startsWith("queue."))continue;
                String id=k.substring(6);
                if(!wanted(this,id))continue;
                try{
                    JSONObject a=new JSONObject(p.getString("app."+id,"{}"));
                    if(!compatible(a))throw new IOException("Incompatible");
                    JSONArray list=objects(a);
                    for(int i=0;i<list.length() && wanted(this,id);i++)fetch(this,id,list.getJSONObject(i));
                    synchronized(BBStore.class){
                        if(wanted(this,id)){
                            p.edit().putString("installed."+id,a.toString()).remove(k).commit();
                            android.util.Log.i("BBStore","Installed "+id);
                        }
                    }
                    collect(this);
                }catch(Exception ex){
                    android.util.Log.e("BBStore","Download "+id,ex);
                    synchronized(BBStore.class){
                        boolean offline=ex instanceof SocketException || ex instanceof SocketTimeoutException ||
                            ex instanceof UnknownHostException;
                        if(wanted(this,id))p.edit().putString(k,offline?"offline":"failed").apply();
                    }
                }
            }
            if(!stopped){
                boolean more=false;
                for(String k:p.getAll().keySet())if(k.startsWith("queue.") && wanted(this,k.substring(6)))more=true;
                jobFinished(params,more);
            }
        });
        return true;
    }
    @Override public boolean onStopJob(JobParameters params){stopped=true;return true;}
}
