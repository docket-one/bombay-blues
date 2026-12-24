package com.bombayblues.bridge;

import java.nio.ByteBuffer;

/** Pure JVM regression check. Uses the production filter, no Android runtime or model required. */
public class DepthFilterTest {
    public static void main(String[] args) {
        int n = 256 * 256;
        DepthFilter f = new DepthFilter();
        ByteBuffer rgba = ByteBuffer.allocate(4*n);
        ByteBuffer z = ByteBuffer.allocate(4*n);
        ByteBuffer rgb = ByteBuffer.allocate(12*n);
        ByteBuffer guide = ByteBuffer.allocate(4*n);
        for (int i=0; i<n; i++) {
            rgba.putInt(i*4, i < n/2 ? 0x000000ff : 0xff8040ff);
            z.putFloat(i*4, i < n/2 ? 20 : 2);
        }
        f.prepare(rgba,rgb);
        check(Math.abs(rgb.getFloat(0)-(255-115)/58f)<.0001f,"vertical origin");
        check(Math.abs(rgb.getFloat(4)-(128-115)/58f)<.0001f,"green normalization");
        f.finish(z,guide,true);
        check((guide.get(0)&255)<(guide.get(4*n-4)&255),"depth direction");
        check((guide.get(2)&255)==255,"validity");
        byte[] original = guide.array().clone();
        f.finish(z,guide,false);
        check(java.util.Arrays.equals(original,guide.array()),"static scene");
        z.putFloat(0,1000000);
        f.finish(z,guide,true);
        check(guide.get(0)==original[0] && guide.get(4*n-8)==original[4*n-8],"extreme outlier");
        for(int i=0;i<n;i++)z.putFloat(i*4,i<n/2?102:120);
        f.finish(z,guide,false);
        check((guide.get(0)&255)>(guide.get(4*n-4)&255),"depth cut with unchanged brightness");
        for(int i=0;i<n;i++)z.putFloat(i*4,12);
        z.putFloat(0,13);
        f.finish(z,guide,false);
        check(guide.getInt(4)==0,"flat depth with one outlier");
        for(int i=0;i<n;i++)z.putFloat(i*4,i<n/2?20:2);
        z.putFloat(0,Float.NaN);
        f.finish(z,guide,false);
        for(int i=0;i<n;i++) check(guide.getInt(4*i)==0,"nonfinite input");
        z.putFloat(0,20);
        f.prepare(ByteBuffer.allocate(4*n),rgb);
        f.finish(z,guide,false);
        for(int i=0;i<n;i++) check(guide.getInt(4*i)==0,"blank source");
        // A new shot as bright as the last: only its layout differs. Its depth range must apply at once.
        for(int i=0;i<n;i++){ rgba.putInt(i*4,(i&255)<128?0xffffffff:0x202020ff); z.putFloat(i*4,(i&255)<128?10:20); }
        f.prepare(rgba,rgb); f.finish(z,guide,true);
        for(int i=0;i<n;i++){ rgba.putInt(i*4,(i&255)<128?0x707070ff:0x8f8f8fff); z.putFloat(i*4,(i&255)<128?12:26); }
        f.prepare(rgba,rgb); f.finish(z,guide,false);
        int near=guide.get(4*200)&255, distant=guide.get(4*20)&255;
        check(Math.abs(near-201)<3 && Math.abs(distant-53)<3,"lookalike cut "+near+" "+distant);
        System.out.println("Depth filter tests passed");
    }
    static void check(boolean condition,String test){
        if(!condition)throw new AssertionError(test);
    }
}
