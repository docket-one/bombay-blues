package com.bombayblues.bridge;

import java.nio.ByteBuffer;

// Bottom-up RGBA from Unity, top-down RGB for MiDaS, bottom-up depth and reference luminance for Unity.
final class DepthFilter {
    static final int N=256*256;
    final float[] light=new float[N], last=new float[N], smooth=new float[N];
    boolean history;
    float lo,hi;

    void prepare(ByteBuffer pixels,ByteBuffer rgb) {
        rgb.clear();
        for(int i=0;i<N;i++){
            int j=(i^0xff00)*4;
            int r=pixels.get(j)&255,g=pixels.get(j+1)&255,b=pixels.get(j+2)&255;
            light[i]=(.2126f*r+.7152f*g+.0722f*b)/255f;
            rgb.putFloat((r-115)/58f).putFloat((g-115)/58f).putFloat((b-115)/58f);
        }
        rgb.rewind();
    }

    void finish(ByteBuffer depth,ByteBuffer out,boolean reset) {
        double sum=0,squared=0,change=0,brightness=0,energy=0;
        for(int i=0;i<N;i++){
            float z=depth.getFloat(i*4);
            sum+=z;squared+=(double)z*z;
            change+=Math.abs(light[i]-last[i]);
            brightness+=light[i];energy+=light[i]*light[i];
        }
        double mean=sum/N;
        float dev=(float)Math.sqrt(Math.max(0,squared/N-mean*mean));
        if(!Float.isFinite(dev)||dev<1e-5 || energy/N-Math.pow(brightness/N,2)<.00008){
            for(int i=0;i<N;i++)out.putInt(i*4,0);
            history=false;return;
        }
        boolean cut=reset || !history || change/N>.125;
        float a=cut?1:.22f;
        lo+=a*((float)mean-2*dev-lo);
        hi+=a*((float)mean+2*dev-hi);
        for(int i=0;i<N;i++){
            int j=(i^0xff00)*4;
            float z=Math.max(0,Math.min(1,(depth.getFloat(i*4)-lo)/Math.max(hi-lo,1e-5f)));
            float blend=cut?1:Math.min(1,.32f+5*Math.abs(light[i]-last[i]));
            smooth[i]+=blend*(z-smooth[i]);
            last[i]=light[i];
            out.put(j,(byte)Math.round(smooth[i]*255));
            out.put(j+1,(byte)Math.round(light[i]*255));
            out.put(j+2,(byte)255);
            out.put(j+3,(byte)255);
        }
        history=true;
    }
}
