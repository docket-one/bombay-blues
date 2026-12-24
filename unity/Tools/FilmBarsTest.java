package com.bombayblues.bridge;

import java.nio.ByteBuffer;

/** Pure JVM check of BBFilmBars, which finds the film inside the phone's picture. */
public class FilmBarsTest {
    static ByteBuffer picture(float w,float h,int light){
        ByteBuffer b=ByteBuffer.allocate(64*64*4);
        for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            if(Math.abs((x+.5f)/64-.5f)<w/2 && Math.abs((y+.5f)/64-.5f)<h/2)
                for(int c=0;c<3;c++)b.put((y*64+x)*4+c,(byte)light);
        return b;
    }
    static void near(float[] part,float w,float h,String what){
        if(Math.abs(part[2]-w)>.012f || Math.abs(part[3]-h)>.012f || Math.abs(part[0]-(1-w)/2)>.012f || Math.abs(part[1]-(1-h)/2)>.012f)
            throw new AssertionError(what+" "+java.util.Arrays.toString(part));
    }
    public static void main(String[] args){
        float phone=20/9f,video=16/9f/phone;
        BBFilmBars b=new BBFilmBars();
        for(int i=0;i<8;i++)b.look(picture(video,1,180),phone);
        near(b.part,video,1,"16:9 on a long phone");
        for(int i=0;i<60;i++)b.look(picture(1,1,3),phone);
        near(b.part,video,1,"a dark scene keeps the last shape");
        for(int i=0;i<2;i++)b.look(picture(1,1,120),phone);
        near(b.part,1,1,"a picture that fills the screen, at once");
        for(int i=0;i<50;i++)b.look(picture(video,1,180),phone);
        near(b.part,video,1,"back to a video after the app's own pages");
        b.reset();near(b.part,1,1,"reset");
        for(int i=0;i<8;i++)b.look(picture(video,video*phone/2.39f,180),phone);
        near(b.part,.8125f,.75f,"a 2.39 film inside a 16:9 video: bars on all four sides");
    }
}
