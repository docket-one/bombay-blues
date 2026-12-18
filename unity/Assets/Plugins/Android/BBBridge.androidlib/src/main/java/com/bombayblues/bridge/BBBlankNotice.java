package com.bombayblues.bridge;

import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Typeface;
import android.opengl.GLUtils;
import android.opengl.GLES11Ext;
import static android.opengl.GLES30.*;

// MediaProjection has no "protected" callback. A blank region is only a clue.
// Keep a saturating counter on the GPU. No image or measurement is read back.
final class BBBlankNotice {
    private static final String CHECK="#version 300 es\n"+
        "#extension GL_OES_EGL_image_external_essl3 : require\n"+
        "precision highp float;uniform samplerExternalOES feed;uniform sampler2D last;"+
        "uniform mat4 st;uniform bool waiting;out vec4 value;"+
        "void main(){float lit=0.;"+
        "if(!waiting){for(int y=0;y<9;y++)for(int x=0;x<15;x++){"+
        "vec2 uv=.5+vec2(float(x-7)*.043,float(y-4)*.068);"+
        "vec3 c=texture(feed,(st*vec4(uv,0.,1.)).xy).rgb;"+
        "lit+=step(3./255.,max(c.r,max(c.g,c.b)));}}"+
        "float ticks=texelFetch(last,ivec2(0),0).r;"+
        "value=vec4(lit>2.?0.:min(1.,ticks+1./255.),0.,0.,1.);}";
    private final int program,card;
    private final int[] state=new int[2],fbo=new int[2];
    private int current;
    private long next;
    BBBlankNotice(String vertex){
        program=BBLiveView.link(vertex,CHECK);
        glActiveTexture(GL_TEXTURE2);
        glGenTextures(2,state,0);glGenFramebuffers(2,fbo,0);
        glDisable(GL_DITHER);
        for(int i=0;i<2;i++){
            glBindTexture(GL_TEXTURE_2D,state[i]);
            glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_NEAREST);
            glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_NEAREST);
            glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA8,1,1,0,GL_RGBA,GL_UNSIGNED_BYTE,null);
            glBindFramebuffer(GL_FRAMEBUFFER,fbo[i]);
            glFramebufferTexture2D(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_TEXTURE_2D,state[i],0);
            if(glCheckFramebufferStatus(GL_FRAMEBUFFER)!=GL_FRAMEBUFFER_COMPLETE)
                throw new IllegalStateException("Notice state unavailable");
            glClearColor(0,0,0,1);glClear(GL_COLOR_BUFFER_BIT);
        }
        glBindFramebuffer(GL_FRAMEBUFFER,0);
        int[] id=new int[1];glGenTextures(1,id,0);card=id[0];
        glActiveTexture(GL_TEXTURE3);
        glBindTexture(GL_TEXTURE_2D,card);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR_MIPMAP_LINEAR);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
        Bitmap image=Bitmap.createBitmap(1024,512,Bitmap.Config.ARGB_8888);
        Canvas c=new Canvas(image);
        Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
        p.setTextAlign(Paint.Align.CENTER);
        p.setColor(0xff0b1628);c.drawRoundRect(0,0,1024,512,40,40,p);
        p.setColor(0xff87dcff);p.setTextSize(34);p.setTypeface(Typeface.DEFAULT_BOLD);
        c.drawText("Possible reason for a blank screen",512,91,p);
        p.setTextSize(48);p.setColor(0xfff5f8ff);
        c.drawText("This app prevents your device",512,187,p);
        c.drawText("from mirroring its screen as",512,251,p);
        c.drawText("the content is protected",512,315,p);
        p.setTextSize(33);p.setTypeface(Typeface.DEFAULT);p.setColor(0xffadc5da);
        c.drawText("Double tap to watch on your phone",512,430,p);
        GLUtils.texImage2D(GL_TEXTURE_2D,0,image,0);
        image.recycle();
        glGenerateMipmap(GL_TEXTURE_2D);
        glActiveTexture(GL_TEXTURE0);
    }
    void sample(int external,float[] transform,boolean ready,long now){
        if(now<next)return;
        next=now+250;
        glUseProgram(program);
        glBindFramebuffer(GL_FRAMEBUFFER,fbo[1-current]);
        glViewport(0,0,1,1);
        glActiveTexture(GL_TEXTURE0);
        glBindTexture(GLES11Ext.GL_TEXTURE_EXTERNAL_OES,external);
        glUniform1i(glGetUniformLocation(program,"feed"),0);
        glUniformMatrix4fv(glGetUniformLocation(program,"st"),1,false,transform,0);
        glUniform1i(glGetUniformLocation(program,"waiting"),ready?0:1);
        glActiveTexture(GL_TEXTURE2);
        glBindTexture(GL_TEXTURE_2D,state[current]);
        glUniform1i(glGetUniformLocation(program,"last"),2);
        glDrawArrays(GL_TRIANGLES,0,3);
        glBindFramebuffer(GL_FRAMEBUFFER,0);
        current=1-current;
    }
    void bind(int display){
        glActiveTexture(GL_TEXTURE2);
        glBindTexture(GL_TEXTURE_2D,state[current]);
        glUniform1i(glGetUniformLocation(display,"blank"),2);
        glActiveTexture(GL_TEXTURE3);
        glBindTexture(GL_TEXTURE_2D,card);
        glUniform1i(glGetUniformLocation(display,"notice"),3);
    }
}
