package com.bombayblues.bridge;

import android.media.*;
import android.media.projection.MediaProjection;
import android.util.Log;
import java.nio.*;
import java.util.ArrayList;

// Fixed duration PCM buffers keep the encoder off the rendering and audio threads.
final class BBSnapAudio {
    static final int RATE=48000;
    private final Source device,mic;
    private volatile boolean stopped;
    private boolean synthetic;
    private long epoch;

    BBSnapAudio(int seconds,boolean full){
        if(seconds!=30 && seconds!=60 && seconds!=120)throw new IllegalArgumentException();
        device=new Source(seconds);
        mic=full?new Source(seconds):null;
    }
    static BBSnapAudio test(int seconds){
        BBSnapAudio a=new BBSnapAudio(seconds,true);
        a.synthetic=true;
        return a;
    }
    void prepare(MediaProjection grant){
        AudioPlaybackCaptureConfiguration config=new AudioPlaybackCaptureConfiguration.Builder(grant)
            .addMatchingUsage(AudioAttributes.USAGE_MEDIA).addMatchingUsage(AudioAttributes.USAGE_GAME)
            .addMatchingUsage(AudioAttributes.USAGE_UNKNOWN).build();
        device.open(new AudioRecord.Builder().setAudioPlaybackCaptureConfig(config));
        if(mic!=null)mic.open(new AudioRecord.Builder().setAudioSource(MediaRecorder.AudioSource.MIC));
    }
    synchronized void firstFrame(){
        if(stopped || synthetic || epoch!=0)return;
        epoch=System.nanoTime();
        device.start();
        if(mic!=null)mic.start();
    }
    synchronized void stop(){
        if(stopped)return;
        stopped=true;
        device.close();
        if(mic!=null)mic.close();
    }
    private final class Source {
        final short[] samples;
        AudioRecord reader;
        Thread thread;
        int count,offset,peak;
        Source(int seconds){samples=new short[seconds*RATE];}
        void open(AudioRecord.Builder builder){
            int min=AudioRecord.getMinBufferSize(RATE,AudioFormat.CHANNEL_IN_MONO,AudioFormat.ENCODING_PCM_16BIT);
            reader=builder.setAudioFormat(new AudioFormat.Builder().setSampleRate(RATE)
                .setEncoding(AudioFormat.ENCODING_PCM_16BIT).setChannelMask(AudioFormat.CHANNEL_IN_MONO).build())
                .setBufferSizeInBytes(Math.max(min*2,19200)).build();
            if(reader.getState()!=AudioRecord.STATE_INITIALIZED)throw new IllegalStateException("Audio unavailable");
        }
        void start(){
            reader.startRecording();
            if(reader.getRecordingState()!=AudioRecord.RECORDSTATE_RECORDING)throw new IllegalStateException("Audio start");
            thread=new Thread(()->{
                try{
                    while(!stopped && count<samples.length){
                        int n=reader.read(samples,count,Math.min(960,samples.length-count),AudioRecord.READ_BLOCKING);
                        if(n<=0)break;
                        if(count==0)offset=(int)Math.max(0,(System.nanoTime()-epoch)*RATE/1000000000L-n);
                        for(int i=count;i<count+n;i++)peak=Math.max(peak,Math.abs((int)samples[i]));
                        count+=n;
                    }
                }catch(RuntimeException e){Log.w("BBSnap","Audio interrupted");}
                if(!stopped && count<samples.length)BBSnapSound.cancel();
            },"ScreenSnap PCM");
            thread.start();
        }
        void close(){
            if(reader==null)return;
            try{reader.stop();}catch(IllegalStateException ignored){}
            reader.release();
        }
        void finish() throws Exception {
            if(thread!=null)thread.join(1500);
            if(count==0 || (thread!=null && thread.isAlive()))throw new IllegalStateException("Audio missing");
            Log.i("BBSnap","PCM frames="+count+" offset="+offset+" signal="+(peak>0));
        }
        int at(int pos){
            int i=pos-offset;
            return i<0 || i>=count?0:samples[i];
        }
    }
    private short sample(int i){
        if(synthetic)return mix((int)(8000*Math.sin(2*Math.PI*440*i/RATE)),(int)(8000*Math.sin(2*Math.PI*880*i/RATE)));
        return mic==null?(short)device.at(i):mix(device.at(i),mic.at(i));
    }
    private static short mix(int a,int b){
        int sum=a+b;
        return (short)(sum*32767L/(32767+Math.abs(sum)));
    }

    MediaFormat format;
    final ArrayList<byte[]> packets=new ArrayList<>();
    final ArrayList<Long> times=new ArrayList<>();
    void encode(long endUs) throws Exception {
        if(!synthetic){device.finish();if(mic!=null)mic.finish();}
        MediaFormat f=MediaFormat.createAudioFormat(MediaFormat.MIMETYPE_AUDIO_AAC,RATE,1);
        f.setInteger(MediaFormat.KEY_AAC_PROFILE,MediaCodecInfo.CodecProfileLevel.AACObjectLC);
        f.setInteger(MediaFormat.KEY_BIT_RATE,128000);
        MediaCodec codec=MediaCodec.createEncoderByType(MediaFormat.MIMETYPE_AUDIO_AAC);
        try{
            codec.configure(f,null,null,MediaCodec.CONFIGURE_FLAG_ENCODE);
            codec.start();
            int total=(int)Math.min(device.samples.length,endUs*RATE/1000000L),pos=0,idle=0;
            MediaCodec.BufferInfo info=new MediaCodec.BufferInfo();
            boolean sent=false;
            while(true){
                if(++idle>500)throw new IllegalStateException("AAC timeout");
                int in=sent?-1:codec.dequeueInputBuffer(1000);
                if(in>=0){
                    ShortBuffer block=codec.getInputBuffer(in).order(ByteOrder.nativeOrder()).asShortBuffer();
                    int n=Math.min(Math.min(block.capacity(),1024),total-pos);
                    for(int i=0;i<n;i++)block.put(sample(pos+i));
                    sent=n==0;
                    codec.queueInputBuffer(in,0,n*2,pos*1000000L/RATE,sent?MediaCodec.BUFFER_FLAG_END_OF_STREAM:0);
                    pos+=n;
                    idle=0;
                }
                int out=codec.dequeueOutputBuffer(info,in>=0?0:10000);
                if(out==MediaCodec.INFO_OUTPUT_FORMAT_CHANGED)format=codec.getOutputFormat();
                if(out<0)continue;
                idle=0;
                if(info.size>0 && (info.flags&MediaCodec.BUFFER_FLAG_CODEC_CONFIG)==0 &&
                        info.presentationTimeUs>=0 && info.presentationTimeUs<endUs){
                    byte[] bytes=new byte[info.size];
                    codec.getOutputBuffer(out).get(bytes);
                    packets.add(bytes);
                    times.add(info.presentationTimeUs);
                }
                codec.releaseOutputBuffer(out,false);
                if((info.flags&MediaCodec.BUFFER_FLAG_END_OF_STREAM)!=0)break;
            }
            if(format==null || packets.isEmpty())throw new IllegalStateException("Empty audio");
        }finally{codec.release();}
    }
    private int next;
    void writeUntil(MediaMuxer mux,int track,long time,ByteBuffer buffer,MediaCodec.BufferInfo info){
        while(next<times.size() && times.get(next)<=time){
            byte[] packet=packets.get(next);
            buffer.clear();
            buffer.put(packet);
            buffer.flip();
            info.set(0,packet.length,times.get(next),0);
            mux.writeSampleData(track,buffer,info);
            next++;
        }
    }
}
