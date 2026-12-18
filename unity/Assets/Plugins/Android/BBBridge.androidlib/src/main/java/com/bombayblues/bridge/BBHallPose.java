package com.bombayblues.bridge;

// SensorManager reports the physical device frame regardless of the orientation
// requested by the source app. Lock the mount from gravity, independent of that app.
final class BBHallPose {
    private int mount=1;
    private boolean aligned;
    private float fx,fy;

    void reset(){aligned=false;}
    int turn(int display,boolean portrait){
        // Display rotation and the GL surface can change on different frames.
        if(((display&1)==0)!=portrait)display=portrait?0:mount;
        return (mount-display+4)%4;
    }
    void update(float[] r,int display,float[] pose){
        float x=-r[2],y=-r[5];
        float len=(float)Math.hypot(x,y);
        if(!aligned){
            mount=display==3?3:1;
            if(Math.abs(r[6])<.55f || len<.55f)return;
            // LandscapeLeft (port right): phone +X points up and -Y points right.
            // LandscapeRight is the inverse. Ignore later portrait UI changes.
            mount=r[6]>0?1:3;
            fx=x/len;fy=y/len;
            aligned=true;
        }
        int right=mount==1?-1:1;
        // Columns are right, up and forward in the +Z Cinema coordinate frame.
        // Project onto initial horizontal heading and elevate the gaze by 23 deg.
        for(int c=0;c<3;c++){
            int k=c==0?1:c==1?0:2;
            int sign=c==0?right:c==1?-right:-1;
            float a=r[k]*sign,b=r[k+3]*sign,h=r[k+6]*sign;
            float f=fx*a+fy*b;
            pose[3*c]=fy*a-fx*b;
            pose[3*c+1]=.920505f*h+.390731f*f;
            pose[3*c+2]=.920505f*f-.390731f*h;
        }
    }
}
