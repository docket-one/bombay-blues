package com.bombayblues.bridge;

// Run with javac alongside the Android-independent BBHallPose class.
public final class HallPoseTest {
    static void check(boolean pass){
        if(!pass)throw new AssertionError();
    }
    static float[] device(int side,double yaw,double pitch,double roll){
        float a=(float)Math.cos(yaw),b=(float)Math.sin(yaw);
        float c=(float)Math.cos(pitch),d=(float)Math.sin(pitch);
        float s=(float)Math.sin(roll),t=(float)Math.cos(roll);
        float[] right={a,-b,0},up={-b*d,-a*d,c},forward={b*c,a*c,d};
        float[] r=new float[9];
        for(int i=0;i<3;i++){
            r[3*i]=side*(up[i]*t-right[i]*s);
            r[3*i+1]=-side*(right[i]*t+up[i]*s);
            r[3*i+2]=-forward[i];
        }
        return r;
    }
    public static void main(String[] args){
        for(int side:new int[]{1,-1})for(int display=0;display<4;display++){
            BBHallPose tracker=new BBHallPose();
            float[] p=new float[9];
            double base=1.85;
            tracker.update(device(side,base,0,0),display,p);
            check(p[0]>.999f && p[4]>.92f && p[8]>.92f && Math.abs(p[6])<.001f);
            int mount=side==1?1:3;
            check(tracker.turn(display,(display&1)==0)==(mount+4-display)%4);
            for(int sign:new int[]{1,-1}){
                tracker.update(device(side,base+.4*sign,0,0),0,p);
                check(p[6]*sign>.38f && p[2]*sign<-.35f);
                tracker.update(device(side,base,.25*sign,0),3,p);
                check((p[7]-.390731f)*sign>.2f);
                tracker.update(device(side,base,0,.25*sign),1,p);
                check(p[1]*sign>.2f);
            }
            tracker.reset();
            tracker.update(device(-side,base+.7,0,0),0,p);
            check(p[0]>.999f && Math.abs(p[6])<.001f);
        }
        System.out.println("Both mounts, four display orientations, yaw, pitch, roll and recenter passed");
    }
}
