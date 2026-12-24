package com.bombayblues.bridge;

import java.nio.ByteBuffer;

// Bottom-up RGBA from Unity, top-down RGB for MiDaS, bottom-up depth for Unity.
// Steadies only the overall range. Following motion and smoothing over time happen on the GPU (BBImmersiveFollow).
final class DepthFilter {
    static final int N=256*256;
    final float[] light=new float[N];
    // Average brightness of 16x16 tiles, to notice a new shot even when its overall brightness matches.
    final float[] tile=new float[256], lastTile=new float[256];
    // One sample per 4x4 block, staggered so thin vertical lines do not dominate.
    final float[] sample=new float[N/16];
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
        double sum=0,squared=0,brightness=0,energy=0;
        for(int i=0;i<N;i++){
            float z=depth.getFloat(i*4);
            sum+=z;squared+=(double)z*z;
            brightness+=light[i];energy+=light[i]*light[i];
        }
        double mean=sum/N;
        float dev=(float)Math.sqrt(Math.max(0,squared/N-mean*mean));
        if(!Float.isFinite(dev)||dev<1e-5 || energy/N-Math.pow(brightness/N,2)<.00008){
            for(int i=0;i<N;i++)out.putInt(i*4,0);
            history=false;return;
        }
        // Avoid a single extreme depth collapsing the stereo range across a whole shot.
        for(int k=0;k<sample.length;k++) {
            int x=(k%64)*4+(k/64)%4, y=(k/64)*4+k%4;
            sample[k]=depth.getFloat(4*(y*256+x));
        }
        java.util.Arrays.sort(sample);
        int trim=sample.length/50;
        float low=sample[trim], high=sample[sample.length-1-trim];
        if(high-low<1e-5f) {
            for(int i=0;i<N;i++)out.putInt(i*4,0);
            history=false;return;
        }
        // Keep the inter-eye displacement bounded. A large change of the raw
        // depth scale should not leave the new picture saturated for several frames.
        float span=high-low;
        float targetLo=low-.35f*span, targetHi=high+.35f*span;
        boolean cut=newShot() || reset || !history || low>hi || high<lo;
        if(cut) { lo=targetLo; hi=targetHi; }
        else { lo+=.22f*(targetLo-lo); hi+=.22f*(targetHi-hi); }
        for(int i=0;i<N;i++){
            int j=(i^0xff00)*4;
            float z=Math.max(0,Math.min(1,(depth.getFloat(i*4)-lo)/Math.max(hi-lo,1e-5f)));
            out.put(j,(byte)Math.round(z*255));
            out.put(j+1,(byte)0);
            out.put(j+2,(byte)255);
            out.put(j+3,(byte)255);
        }
        history=true;
    }

    // Compares the layout of light and dark with the last sample's. A new shot has a different one.
    private boolean newShot() {
        java.util.Arrays.fill(tile,0);
        for(int i=0;i<N;i++)tile[(i>>12)*16+((i&255)>>4)]+=light[i]/256f;
        double a=0,b=0,aa=0,bb=0,ab=0,change=0;
        for(int i=0;i<256;i++){
            double p=tile[i],q=lastTile[i];
            a+=p;b+=q;aa+=p*p;bb+=q*q;ab+=p*q;change+=Math.abs(p-q);
        }
        System.arraycopy(tile,0,lastTile,0,256);
        double spread=Math.sqrt(Math.max(0,aa-a*a/256)*Math.max(0,bb-b*b/256));
        return change/256>.125 || spread>.05 && (ab-a*b/256)/spread<.5;
    }
}
