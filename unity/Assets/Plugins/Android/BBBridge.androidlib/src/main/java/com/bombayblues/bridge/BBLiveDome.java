package com.bombayblues.bridge;

import android.opengl.GLES11Ext;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import static android.opengl.GLES30.*;

// The shared app's picture spread over the Dome, as BBDomeScreen does for a video in Unity: the film in front and
// its colours carried on over the rest, which light the hall. Two small copies on the GPU feed that: one of the
// film with softer and softer versions, one of the whole dome unrolled. A 64 x 64 copy finds black bars; it
// is overwritten twice a second and never leaves memory.
final class BBLiveDome {
    static final String FILM=
        "uniform vec4 part;uniform vec4 fit;uniform sampler2D soft;vec2 at;"+
        // Light is added up as light, not as stored colour.
        "vec3 film(vec3 d,out float beyond){"+
        "vec2 way=vec2(atan(d.x,d.z),asin(clamp(d.y,-1.,1.)));"+
        "at=vec2(way.x/fit.x,(way.y-fit.z)/fit.y);"+
        "beyond=length(max(abs(at)-1.,0.)*fit.xy);"+
        "vec2 back=1.-abs(1.-fract((at*.5+.5)*.5)*2.);"+
        "vec2 uv=clamp(back,.004,.996);"+
        "float melt=clamp(beyond*1.9,0.,1.);"+
        "float lod=mix(.2,4.6,pow(melt,.75));"+
        "vec2 wide=exp2(lod)*.002*vec2(1.,1.78);"+
        "vec3 c=textureLod(soft,uv,lod).rgb;vec3 sum=c*c;"+
        "c=textureLod(soft,uv+wide,lod).rgb;sum+=c*c;c=textureLod(soft,uv-wide,lod).rgb;sum+=c*c;"+
        "c=textureLod(soft,uv+vec2(wide.x,-wide.y),lod).rgb;sum+=c*c;"+
        "c=textureLod(soft,uv+vec2(-wide.x,wide.y),lod).rgb;sum+=c*c;"+
        "return sum*.2*exp(-beyond*.95)*clamp(fit.w-beyond*.12,0.,1.)*mix(1.,.8,melt);}";
    static final String COPY="#version 300 es\n"+
        "#extension GL_OES_EGL_image_external_essl3 : require\n"+
        "precision highp float;uniform samplerExternalOES feed;uniform mat4 st;uniform vec4 part;uniform vec2 size;"+
        "out vec4 color;void main(){vec2 uv=part.xy+gl_FragCoord.xy/size*part.zw;"+
        "color=vec4(texture(feed,(st*vec4(uv,0.,1.)).xy).rgb,1.);}";
    static final String UNROLL="#version 300 es\n"+
        "precision highp float;"+FILM+"out vec4 color;void main(){"+
        "vec2 uv=gl_FragCoord.xy/vec2(128.,64.);float yaw=(uv.x-.5)*6.28318,up=(uv.y-.5)*3.14159;float beyond;"+
        "color=vec4(sqrt(film(vec3(sin(yaw)*cos(up),sin(up),cos(yaw)*cos(up)),beyond)),1.);}";
    // LENS and PICTURE belong to BBLiveView: the same lens correction as Cinema.
    static final String PICTURE=
        "uniform vec3 middle;uniform vec3 sweet;uniform float radius;"+FILM+
        "void main(){"+BBLiveView.LENS+
        "vec3 from=eye-middle,way=normalize(ray);float along=dot(from,way);"+
        "vec3 hit=eye+way*(-along+sqrt(max(0.,along*along-dot(from,from)+radius*radius)));"+
        "float beyond;vec3 light=film(normalize(hit-sweet),beyond);"+
        "vec3 shown=sqrt(light);"+
        "if(beyond<=0.){"+
        "if(texelFetch(blank,ivec2(0),0).r>20.5/255.){"+
        "vec2 textUV=.5+vec2(at.x*fit.x,-at.y*fit.y)/vec2(1.1,.55);"+
        "if(all(greaterThan(textUV,vec2(0.)))&&all(lessThan(textUV,vec2(1.))))shown=texture(notice,textUV).rgb;"+
        "}else shown=texture(feed,(st*vec4(part.xy+(at*.5+.5)*part.zw,0.,1.)).xy).rgb;}"+
        // Seats and rails cover the picture where the hall was drawn.
        "vec2 atlas=.5+q/3.2;atlas.x=.5*atlas.x+(side>0.?.5:0.);"+
        "vec4 hall=texture(room,atlas);"+
        "color=vec4((shown*(1.-hall.a)+hall.rgb)*fade,1.);}";
    static final String VERTEX="#version 300 es\n"+
        "layout(location=0) in vec3 p;layout(location=1) in vec3 n;"+
        "layout(location=2) in vec2 kind;layout(location=3) in vec4 tint;"+
        "uniform mat3 pose;uniform float eye;uniform sampler2D seen;"+
        "out vec3 pos;out vec4 normal;out vec3 lit;"+
        "vec3 look(vec3 d,float lod){vec3 c=textureLod(seen,vec2(atan(d.x,d.z)/6.28318+.5,asin(clamp(d.y,-.999,.999))/3.14159+.5),lod).rgb;return c*c;}"+
        "void main(){vec3 v=transpose(pose)*p;v.x-=eye;"+
        "gl_Position=vec4(v.xy/1.6,v.z*1.001-.1001,v.z);pos=p;"+
        "vec3 all=look(vec3(0.,.5,.86),6.);"+
        "if(kind.x>2.5)lit=tint.rgb*.3;"+
        "else if(kind.x>1.5)lit=tint.rgb*(all*1.2+.05)*.9;"+
        "else lit=tint.rgb*((look(normalize(n+vec3(0.,.45,.25)),4.)*.55+look(normalize(n+vec3(0.,.15,.1)),3.)*.45)*.62+all*.03+.003);"+
        "normal=vec4(n,kind.x>.5?0.:kind.y);}";
    static final String FRAGMENT="#version 300 es\n"+
        "precision highp float;in vec3 pos;in vec4 normal;in vec3 lit;uniform sampler2D seen;out vec4 color;"+
        "void main(){vec3 total=lit;if(normal.w>.02){"+
        "vec3 n=normalize(normal.xyz),eye=normalize(-pos);float g=1.-clamp(abs(dot(n,eye)),0.,1.);"+
        "vec3 d=reflect(-eye,n);vec3 c=textureLod(seen,vec2(atan(d.x,d.z)/6.28318+.5,asin(clamp(d.y,-.999,.999))/3.14159+.5),mix(3.5,.3,normal.w)).rgb;"+
        "total+=c*c*(.05+.75*g*g*g*g)*normal.w;}"+
        "color=vec4(sqrt(total),1.);}";

    private static final int SOFT_W=512,SOFT_H=288;
    private final float[] middle=new float[3],sweet=new float[3];
    private final float radius;
    private final int copy,unroll,soft,seen,small;
    private final int[] target=new int[3],reader=new int[1];
    private final BBFilmBars bars=new BBFilmBars();
    private final float[] shown={0,0,1,1},fit=new float[4];
    private long nextLook;
    private boolean asked;
    private int sw,sh;

    BBLiveDome(ByteBuffer b){
        for(int i=0;i<3;i++)middle[i]=b.getFloat();
        for(int i=0;i<3;i++)sweet[i]=b.getFloat();
        radius=b.getFloat();
        copy=BBLiveView.link(BBLiveView.VERTEX,COPY);
        unroll=BBLiveView.link(BBLiveView.VERTEX,UNROLL);
        glGenFramebuffers(3,target,0);
        soft=surface(0,SOFT_W,SOFT_H,true);
        seen=surface(1,128,64,true);
        small=surface(2,BBFilmBars.N,BBFilmBars.N,false);
        glBindFramebuffer(GL_FRAMEBUFFER,0);
        glGenBuffers(1,reader,0);
        glBindBuffer(GL_PIXEL_PACK_BUFFER,reader[0]);
        glBufferData(GL_PIXEL_PACK_BUFFER,BBFilmBars.N*BBFilmBars.N*4,null,GL_STREAM_READ);
        glBindBuffer(GL_PIXEL_PACK_BUFFER,0);
    }
    private int surface(int i,int w,int h,boolean mips){
        int[] id=new int[1];glGenTextures(1,id,0);glBindTexture(GL_TEXTURE_2D,id[0]);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,mips?GL_LINEAR_MIPMAP_LINEAR:GL_LINEAR);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,i==1?GL_REPEAT:GL_CLAMP_TO_EDGE);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
        glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA8,w,h,0,GL_RGBA,GL_UNSIGNED_BYTE,null);
        if(mips)glGenerateMipmap(GL_TEXTURE_2D);
        glBindFramebuffer(GL_FRAMEBUFFER,target[i]);
        glFramebufferTexture2D(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_TEXTURE_2D,id[0],0);
        if(glCheckFramebufferStatus(GL_FRAMEBUFFER)!=GL_FRAMEBUFFER_COMPLETE)throw new IllegalStateException("Incomplete dome light");
        return id[0];
    }
    // Half width, half height and middle of the film in radians, and how far its colours reach. As DomeVideo.For.
    static void fit(float aspect,boolean wrap,float[] to){
        aspect=Math.max(.3f,Math.min(4,aspect));
        float high=wrap?48:Math.min(37,62/aspect),wide=wrap?112:high*aspect,up=wrap?41:high-3;
        to[0]=(float)Math.toRadians(wide);to[1]=(float)Math.toRadians(high);to[2]=(float)Math.toRadians(up);to[3]=wrap?.6f:1;
    }
    // Before the hall is drawn: new copies of the picture, and the light they throw.
    void prepare(int external,float[] st,int w,int h,boolean fresh,boolean wrap,long now){
        if(w!=sw || h!=sh){sw=w;sh=h;bars.reset();asked=false;System.arraycopy(bars.part,0,shown,0,4);}
        float aspect=(float)w/h;
        // A newly found bar is closed in on gently.
        for(int i=0;i<4;i++)shown[i]+=.08f*(bars.part[i]-shown[i]);
        fit(aspect*shown[2]/shown[3],wrap,fit);
        glDisable(GL_DEPTH_TEST);
        if(fresh)draw(external,st,0,SOFT_W,SOFT_H,shown);
        if(fresh){glActiveTexture(GL_TEXTURE4);glBindTexture(GL_TEXTURE_2D,soft);glGenerateMipmap(GL_TEXTURE_2D);}
        if(now>=nextLook){
            nextLook=now+500;
            glBindBuffer(GL_PIXEL_PACK_BUFFER,reader[0]);
            if(asked){
                // Asked for half a second ago, so nothing waits for the GPU.
                ByteBuffer pixels=(ByteBuffer)glMapBufferRange(GL_PIXEL_PACK_BUFFER,0,BBFilmBars.N*BBFilmBars.N*4,GL_MAP_READ_BIT);
                if(pixels!=null){bars.look(pixels.order(ByteOrder.nativeOrder()),aspect);glUnmapBuffer(GL_PIXEL_PACK_BUFFER);}
            }
            draw(external,st,2,BBFilmBars.N,BBFilmBars.N,new float[]{0,0,1,1});
            glReadPixels(0,0,BBFilmBars.N,BBFilmBars.N,GL_RGBA,GL_UNSIGNED_BYTE,0);
            glBindBuffer(GL_PIXEL_PACK_BUFFER,0);
            asked=true;
        }
        glUseProgram(unroll);
        glBindFramebuffer(GL_FRAMEBUFFER,target[1]);
        glViewport(0,0,128,64);
        film(unroll);
        glDrawArrays(GL_TRIANGLES,0,3);
        glActiveTexture(GL_TEXTURE5);glBindTexture(GL_TEXTURE_2D,seen);glGenerateMipmap(GL_TEXTURE_2D);
        glBindFramebuffer(GL_FRAMEBUFFER,0);
    }
    private void draw(int external,float[] st,int i,int w,int h,float[] part){
        glUseProgram(copy);
        glBindFramebuffer(GL_FRAMEBUFFER,target[i]);
        glViewport(0,0,w,h);
        glActiveTexture(GL_TEXTURE0);
        glBindTexture(GLES11Ext.GL_TEXTURE_EXTERNAL_OES,external);
        glUniform1i(glGetUniformLocation(copy,"feed"),0);
        glUniformMatrix4fv(glGetUniformLocation(copy,"st"),1,false,st,0);
        glUniform4fv(glGetUniformLocation(copy,"part"),1,part,0);
        glUniform2f(glGetUniformLocation(copy,"size"),w,h);
        glDrawArrays(GL_TRIANGLES,0,3);
    }
    private void film(int program){
        glActiveTexture(GL_TEXTURE4);glBindTexture(GL_TEXTURE_2D,soft);
        glUniform1i(glGetUniformLocation(program,"soft"),4);
        glUniform4fv(glGetUniformLocation(program,"part"),1,shown,0);
        glUniform4fv(glGetUniformLocation(program,"fit"),1,fit,0);
    }
    void light(int program){
        glActiveTexture(GL_TEXTURE5);glBindTexture(GL_TEXTURE_2D,seen);
        glUniform1i(glGetUniformLocation(program,"seen"),5);
    }
    void bind(int program){
        film(program);
        glUniform3fv(glGetUniformLocation(program,"middle"),1,middle,0);
        glUniform3fv(glGetUniformLocation(program,"sweet"),1,sweet,0);
        glUniform1f(glGetUniformLocation(program,"radius"),radius);
    }
}
