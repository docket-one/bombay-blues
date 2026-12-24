package com.bombayblues.bridge;

import java.nio.ByteBuffer;

// Finds the film inside a phone's picture: a 16:9 video on a long screen has black at both ends. Same idea as
// DomeVideo.Bars in Unity. Remembers the brightest each spot has been lately, so a dark scene isn't taken for a
// bar, and only accepts shapes films really come in.
final class BBFilmBars {
    static final int N=64;
    private static final float[] SHAPES={16/9f,2.39f,2.35f,2f,1.85f,4/3f,1f,3/4f,9/16f};
    private final int[] older=new int[N*N],newer=new int[N*N];
    private int looks;
    // x, y, width and height of the film within the picture.
    final float[] part={0,0,1,1};

    void reset(){
        looks=0;
        java.util.Arrays.fill(older,0);java.util.Arrays.fill(newer,0);
        part[0]=part[1]=0;part[2]=part[3]=1;
    }
    // RGBA, any row first: bars come in equal pairs. aspect is the whole picture's.
    void look(ByteBuffer rgba,float aspect){
        for(int i=0;i<N*N;i++){
            int c=Math.max(rgba.get(i*4)&255,Math.max(rgba.get(i*4+1)&255,rgba.get(i*4+2)&255));
            newer[i]=Math.max(newer[i],c);
        }
        looks++;
        int side=dark(true),end=dark(false);
        if(looks>=6 && side<N/2 && end<N/2){
            // The column that is partly film counts as film.
            float w=1-2f*side/N,h=1-2f*end/N,shape=aspect*w/h;
            float best=0;
            for(float s:SHAPES)if(Math.abs(s/shape-1)<.05f && (best==0 || Math.abs(s/shape-1)<Math.abs(best/shape-1)))best=s;
            if(side==0 && end==0){w=h=1;}
            else if(best==0){w=part[2];h=part[3];}
            else if(end==0)w=best/aspect;
            else if(side==0)h=aspect/best;
            // A hair inside the edge, so no black line is left round the film.
            if(side>0)w*=.994f;
            if(end>0)h*=.994f;
            part[0]=(1-w)/2;part[1]=(1-h)/2;part[2]=w;part[3]=h;
        }
        if(looks%20==0){System.arraycopy(newer,0,older,0,N*N);java.util.Arrays.fill(newer,0);}
    }
    private int dark(boolean sides){
        for(int n=0;n<N/2;n++)
            for(int i=0;i<N;i++){
                int a=sides?i*N+n:n*N+i,b=sides?i*N+N-1-n:(N-1-n)*N+i;
                if(Math.max(Math.max(older[a],newer[a]),Math.max(older[b],newer[b]))>19)return n;
            }
        return N/2;
    }
}
