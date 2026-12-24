package com.bombayblues.bridge;

import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import static android.opengl.GLES30.*;

// Geometry and finishes come from the installed Unity hall at session setup.
// Draw an undistorted pair with a depth buffer. The final lens pass samples
// the external app directly so the video never goes through the room buffer.
final class BBLiveHall {
    private static final int N=1024;
    final float[] screen=new float[4]; // distance, centre height, half width, half height
    final BBLiveDome dome; // null in Cinema
    private final int program,target,room;
    private final Part[] parts;
    private static final String VERTEX="#version 300 es\n"+
        "layout(location=0) in vec3 p;layout(location=1) in vec3 n;"+
        "layout(location=2) in vec2 uv;layout(location=3) in vec4 tint;"+
        "uniform mat3 pose;uniform float eye;uniform vec4 screen;"+
        "out vec3 pos;out vec3 normal;out vec2 tex;out vec4 shade;"+
        "void main(){vec3 v=transpose(pose)*p;v.x-=eye;"+
        "gl_Position=vec4(v.xy/1.6,v.z*1.002-.08008,v.z);"+
        "pos=p;normal=n;tex=uv;shade=tint;}";
    private static final String FRAGMENT="#version 300 es\n"+
        "precision highp float;in vec3 pos;in vec3 normal;in vec2 tex;in vec4 shade;"+
        "uniform sampler2D finishMap;uniform vec4 screen;uniform int light;"+
        "uniform float gloss;uniform float twinkle;out vec4 color;"+
        "void main(){if(light!=0){color=vec4(shade.rgb*shade.a*(light==1?twinkle:1.65),1.);return;}"+
        "vec3 base=texture(finishMap,tex).rgb*shade.rgb;"+
        "vec3 l=normalize(vec3(0.,screen.y,screen.x)-pos),v=normalize(-pos),n=normalize(normal);"+
        "float cove=1./(1.+abs(10.7-abs(pos.x))*.65);"+
        "vec3 fill=vec3(.15,.18,.25)+cove*vec3(.035,.065,.115);"+
        "float edge=pow(1.-clamp(dot(n,v),0.,1.),3.)*gloss;"+
        "float spec=pow(max(0.,dot(normalize(l+v),n)),24.)*gloss;"+
        "vec3 spill=vec3(.29,.43,.65)*(.28+max(0.,dot(n,l)));"+
        // SharedHall's oak has a high red channel. Keep the slat grain in a dark
        // blue-black finish, with indirect light at the screen and cove.
        "float wall=smoothstep(10.50,10.65,abs(pos.x));"+
        "float grain=dot(base,vec3(.299,.587,.114));"+
        "vec3 oak=grain*vec3(.23,.44,.78);"+
        "base=mix(base,oak,wall);"+
        "float reveal=abs(pos.z-screen.x+.09);"+
        "float top=abs(pos.y-(screen.y+5.82+1.35-max(0.,screen.x-3.8)*.13636));"+
        "vec3 cyan=vec3(.08,.57,1.);"+
        "vec3 wash=cyan*wall*(.21*exp(-reveal*2.7)+.055*exp(-top*2.));"+
        "color=vec4(base*(fill+spill)+cyan*(.18*edge+.019*cove)+spec*.12+wash,1.);}";
    private static ByteBuffer take(ByteBuffer b,int bytes){
        ByteBuffer v=b.slice().order(ByteOrder.LITTLE_ENDIAN);
        v.limit(bytes);b.position(b.position()+bytes);return v;
    }
    private static int texture(){
        int[] id=new int[1];glGenTextures(1,id,0);glBindTexture(GL_TEXTURE_2D,id[0]);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);
        return id[0];
    }
    private static class Part {
        final int vao,map,light,count;
        final float gloss;
        Part(ByteBuffer b){
            light=b.getInt();gloss=b.getFloat();
            int w=b.getInt(),h=b.getInt();
            map=texture();
            if(w>0){
                glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA8,w,h,0,GL_RGBA,GL_UNSIGNED_BYTE,take(b,w*h*4));
                glGenerateMipmap(GL_TEXTURE_2D);
                glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR_MIPMAP_LINEAR);
            }else{
                glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA8,1,1,0,GL_RGBA,GL_UNSIGNED_BYTE,null);
            }
            int[] id=new int[2];glGenVertexArrays(1,id,0);vao=id[0];glBindVertexArray(vao);
            glGenBuffers(2,id,0);
            int bytes=b.getInt()*36;
            glBindBuffer(GL_ARRAY_BUFFER,id[0]);
            glBufferData(GL_ARRAY_BUFFER,bytes,take(b,bytes),GL_STATIC_DRAW);
            for(int a=0;a<4;a++)glEnableVertexAttribArray(a);
            glVertexAttribPointer(0,3,GL_FLOAT,false,36,0);
            glVertexAttribPointer(1,3,GL_FLOAT,false,36,12);
            glVertexAttribPointer(2,2,GL_FLOAT,false,36,24);
            glVertexAttribPointer(3,4,GL_UNSIGNED_BYTE,true,36,32);
            count=b.getInt();
            glBindBuffer(GL_ELEMENT_ARRAY_BUFFER,id[1]);
            glBufferData(GL_ELEMENT_ARRAY_BUFFER,count*4,take(b,count*4),GL_STATIC_DRAW);
            glBindVertexArray(0);
        }
    }
    BBLiveHall(byte[] data){
        if(data==null)throw new IllegalStateException("Open Mirror to load Cinema");
        ByteBuffer b=ByteBuffer.allocateDirect(data.length).order(ByteOrder.LITTLE_ENDIAN);
        b.put(data);b.rewind();
        int kind=b.getInt();
        if(kind!=0x48414C31 && kind!=0x444F4D31)throw new IllegalStateException("Unknown hall");
        dome=kind==0x444F4D31?new BBLiveDome(b):null;
        if(dome==null)for(int i=0;i<4;i++)screen[i]=b.getFloat();
        parts=new Part[b.getInt()];
        int triangles=0;
        for(int i=0;i<parts.length;i++){parts[i]=new Part(b);triangles+=parts[i].count/3;}
        if(b.hasRemaining()||parts.length==0)throw new IllegalStateException("Incomplete Cinema");
        program=dome!=null?BBLiveView.link(BBLiveDome.VERTEX,BBLiveDome.FRAGMENT):BBLiveView.link(VERTEX,FRAGMENT);
        int[] id=new int[1];
        glGenFramebuffers(1,id,0);target=id[0];glBindFramebuffer(GL_FRAMEBUFFER,target);
        room=texture();
        glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA8,2*N,N,0,GL_RGBA,GL_UNSIGNED_BYTE,null);
        glFramebufferTexture2D(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_TEXTURE_2D,room,0);
        glGenRenderbuffers(1,id,0);glBindRenderbuffer(GL_RENDERBUFFER,id[0]);
        glRenderbufferStorage(GL_RENDERBUFFER,GL_DEPTH_COMPONENT24,2*N,N);
        glFramebufferRenderbuffer(GL_FRAMEBUFFER,GL_DEPTH_ATTACHMENT,GL_RENDERBUFFER,id[0]);
        if(glCheckFramebufferStatus(GL_FRAMEBUFFER)!=GL_FRAMEBUFFER_COMPLETE)
            throw new IllegalStateException("Incomplete stereo framebuffer");
        glBindFramebuffer(GL_FRAMEBUFFER,0);
        android.util.Log.i("BBProjection",(dome!=null?"Dome":"Cinema")+" meshes="+parts.length+" triangles="+triangles);
    }
    private int u(String name){return glGetUniformLocation(program,name);}
    void draw(float[] pose){
        glBindFramebuffer(GL_FRAMEBUFFER,target);
        glEnable(GL_DEPTH_TEST);
        // Empty where the Dome's screen shows through.
        if(dome!=null)glClearColor(0,0,0,0);
        glClear(GL_COLOR_BUFFER_BIT|GL_DEPTH_BUFFER_BIT);
        glUseProgram(program);
        glUniformMatrix3fv(u("pose"),1,false,pose,0);
        if(dome!=null)dome.light(program);
        glUniform4fv(u("screen"),1,screen,0);
        glUniform1f(u("twinkle"),1.1f+.10f*(float)Math.sin(android.os.SystemClock.uptimeMillis()*.0006283));
        glActiveTexture(GL_TEXTURE1);
        glUniform1i(u("finishMap"),1);
        int eye=u("eye"),light=u("light"),gloss=u("gloss");
        for(int i=0;i<2;i++){
            glViewport(i*N,0,N,N);
            glUniform1f(eye,i==0?-.03f:.03f);
            for(Part p:parts){
                glBindVertexArray(p.vao);
                glBindTexture(GL_TEXTURE_2D,p.map);
                glUniform1i(light,p.light);glUniform1f(gloss,p.gloss);
                glDrawElements(GL_TRIANGLES,p.count,GL_UNSIGNED_INT,0);
            }
        }
        glBindVertexArray(0);
        glDisable(GL_DEPTH_TEST);
        glBindFramebuffer(GL_FRAMEBUFFER,0);
        glBindTexture(GL_TEXTURE_2D,room);
    }
}
