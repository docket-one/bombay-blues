"""Draw the phone's shared-app Dome (BBLiveDome) on a PC, in Chrome's WebGL 2, which runs the same shader language.

  python live_dome_preview.py <hall.bin> <picture> <out folder>

hall.bin comes from EscapeShots (-escape Dome). The picture stands for the shared app; it is placed on a 20:9 phone
screen with black at both ends, as YouTube does. Shaders are read out of the Java source, so this checks what ships.
It doesn't run the Java itself or the phone's GPU.
"""
import functools, http.server, json, re, shutil, subprocess, sys, tempfile, threading
from pathlib import Path

JAVA = Path(__file__).resolve().parents[1] / "Assets/Plugins/Android/BBBridge.androidlib/src/main/java/com/bombayblues/bridge"
CHROME = [r"C:\Program Files\Google\Chrome\Application\chrome.exe", "google-chrome", "chrome"]


def raw(owner, key):
    """The shader text a `String NAME="..."+OTHER+...;` constant joins up to, as WebGL takes it."""
    found = {}
    for name in ("BBLiveView", "BBLiveDome"):
        code = "\n".join(re.sub(r"^\s*//.*", "", line) for line in (JAVA / f"{name}.java").read_text("utf-8").splitlines())
        for match in re.finditer(r"String (\w+)=((?:\s*(?:\"(?:[^\"\\]|\\.)*\"|[\w.]+)\s*\+?)+);", code):
            found[(name, match[1])] = match[2]

    def value(name, key):
        out = ""
        for part in re.finditer(r"\"((?:[^\"\\]|\\.)*)\"|([\w.]+)", found[(name, key)]):
            if part[2]:
                owner, _, inner = part[2].rpartition(".")
                out += value(owner or name, inner)
            else:
                out += part[1].replace("\\n", "\n")
        return out

    def web(code):
        return code.replace("#extension GL_OES_EGL_image_external_essl3 : require\n", "").replace("samplerExternalOES", "sampler2D")
    return web(value(owner, key))


def strings():
    return dict(
        full=raw("BBLiveView", "VERTEX"), lens=raw("BBLiveView", "HEAD") + raw("BBLiveDome", "PICTURE"),
        cinema=raw("BBLiveView", "FRAGMENT"),
        copy=raw("BBLiveDome", "COPY"), unroll=raw("BBLiveDome", "UNROLL"),
        hallv=raw("BBLiveDome", "VERTEX"), hallf=raw("BBLiveDome", "FRAGMENT"))


PAGE = r"""<!doctype html><body style="margin:0;background:#000"><canvas id=c width=1440 height=648></canvas><pre id=log></pre><script>
const S=__SHADERS__, view=__VIEW__;
(async()=>{ const log=m=>document.getElementById('log').textContent+=m+'\n'; try{
const g=c.getContext('webgl2',{preserveDrawingBuffer:true,alpha:false}), N=1024;
const link=(v,f)=>{const p=g.createProgram();for(const [k,s] of [[g.VERTEX_SHADER,v],[g.FRAGMENT_SHADER,f]]){const h=g.createShader(k);g.shaderSource(h,s);g.compileShader(h);if(!g.getShaderParameter(h,g.COMPILE_STATUS))throw g.getShaderInfoLog(h);g.attachShader(p,h)}g.linkProgram(p);if(!g.getProgramParameter(p,g.LINK_STATUS))throw g.getProgramInfoLog(p);return p};
const tex=(u,w,h,mips,data)=>{const t=g.createTexture();g.activeTexture(g.TEXTURE0+u);g.bindTexture(g.TEXTURE_2D,t);g.texParameteri(g.TEXTURE_2D,g.TEXTURE_MIN_FILTER,mips?g.LINEAR_MIPMAP_LINEAR:g.LINEAR);g.texParameteri(g.TEXTURE_2D,g.TEXTURE_MAG_FILTER,g.LINEAR);g.texParameteri(g.TEXTURE_2D,g.TEXTURE_WRAP_S,u==5?g.REPEAT:g.CLAMP_TO_EDGE);g.texParameteri(g.TEXTURE_2D,g.TEXTURE_WRAP_T,g.CLAMP_TO_EDGE);
 if(data){g.pixelStorei(g.UNPACK_FLIP_Y_WEBGL,true);g.texImage2D(g.TEXTURE_2D,0,g.RGBA,g.RGBA,g.UNSIGNED_BYTE,data)}else g.texImage2D(g.TEXTURE_2D,0,g.RGBA8,w,h,0,g.RGBA,g.UNSIGNED_BYTE,null);
 const f=g.createFramebuffer();g.bindFramebuffer(g.FRAMEBUFFER,f);g.framebufferTexture2D(g.FRAMEBUFFER,g.COLOR_ATTACHMENT0,g.TEXTURE_2D,t,0);if(mips&&!data)g.generateMipmap(g.TEXTURE_2D);return f};
const u=(p,n)=>g.getUniformLocation(p,n);
link(S.full,S.cinema);
const img=new Image();img.src='picture';await img.decode();
const phone=document.createElement('canvas');phone.width=1440;phone.height=648;const x=phone.getContext('2d');x.fillStyle='#000';x.fillRect(0,0,1440,648);x.drawImage(img,144,0,1152,648);
const w=16/9/(1440/648), part=view.crop?[(1-w)/2,0,w,1]:[0,0,1,1], aspect=1440/648*part[2]/part[3];
const high=view.wrap?48:Math.min(37,62/aspect), fit=[(view.wrap?112:high*aspect),high,view.wrap?41:high-3].map(a=>a*Math.PI/180).concat(view.wrap?.6:1);
const bytes=await (await fetch('hall.bin')).arrayBuffer(), d=new DataView(bytes);let at=4;const F=()=>{at+=4;return d.getFloat32(at-4,true)},I=()=>{at+=4;return d.getInt32(at-4,true)};
const middle=[F(),F(),F()],sweet=[F(),F(),F()],radius=F(),n=I(),parts=[];let tris=0;
for(let i=0;i<n;i++){I();F();const tw=I(),th=I();at+=tw*th*4;const v=I(),o=g.createVertexArray();g.bindVertexArray(o);
 g.bindBuffer(g.ARRAY_BUFFER,g.createBuffer());g.bufferData(g.ARRAY_BUFFER,new Uint8Array(bytes,at,v*36),g.STATIC_DRAW);at+=v*36;
 for(let a=0;a<4;a++)g.enableVertexAttribArray(a);g.vertexAttribPointer(0,3,g.FLOAT,false,36,0);g.vertexAttribPointer(1,3,g.FLOAT,false,36,12);g.vertexAttribPointer(2,2,g.FLOAT,false,36,24);g.vertexAttribPointer(3,4,g.UNSIGNED_BYTE,true,36,32);
 const k=I();g.bindBuffer(g.ELEMENT_ARRAY_BUFFER,g.createBuffer());g.bufferData(g.ELEMENT_ARRAY_BUFFER,new Uint8Array(bytes,at,k*4),g.STATIC_DRAW);at+=k*4;tris+=k/3;parts.push([o,k])}
if(at!=bytes.byteLength)throw 'hall.bin has '+(bytes.byteLength-at)+' bytes left over';
g.bindVertexArray(null);log(n+' parts, '+tris+' triangles, '+bytes.byteLength+' bytes');
tex(0,0,0,false,phone);const room=tex(1,2*N,N),blank=tex(2,1,1),notice=tex(3,4,4),soft=tex(4,512,288,true),seen=tex(5,128,64,true);
g.bindFramebuffer(g.FRAMEBUFFER,blank);g.clearColor(view.blank?1:0,0,0,1);g.clear(g.COLOR_BUFFER_BIT);g.bindFramebuffer(g.FRAMEBUFFER,notice);g.clearColor(.1,.2,.4,1);g.clear(g.COLOR_BUFFER_BIT);
const one=[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1];
let p=link(S.full,S.copy);g.useProgram(p);g.bindFramebuffer(g.FRAMEBUFFER,soft);g.viewport(0,0,512,288);g.uniform1i(u(p,'feed'),0);g.uniformMatrix4fv(u(p,'st'),false,one);g.uniform4fv(u(p,'part'),part);g.uniform2f(u(p,'size'),512,288);g.drawArrays(g.TRIANGLES,0,3);g.activeTexture(g.TEXTURE4);g.generateMipmap(g.TEXTURE_2D);
p=link(S.full,S.unroll);g.useProgram(p);g.bindFramebuffer(g.FRAMEBUFFER,seen);g.viewport(0,0,128,64);g.uniform1i(u(p,'soft'),4);g.uniform4fv(u(p,'fit'),fit);g.drawArrays(g.TRIANGLES,0,3);g.activeTexture(g.TEXTURE5);g.generateMipmap(g.TEXTURE_2D);
const yaw=view.yaw*Math.PI/180,pitch=view.pitch*Math.PI/180,C=Math.cos(yaw),s=Math.sin(yaw),U=Math.cos(pitch),V=Math.sin(pitch),pose=[C,0,-s,-s*V,U,-C*V,s*U,V,C*U];
g.bindFramebuffer(g.FRAMEBUFFER,room);const rb=g.createRenderbuffer();g.bindRenderbuffer(g.RENDERBUFFER,rb);g.renderbufferStorage(g.RENDERBUFFER,g.DEPTH_COMPONENT24,2*N,N);g.framebufferRenderbuffer(g.FRAMEBUFFER,g.DEPTH_ATTACHMENT,g.RENDERBUFFER,rb);
g.enable(g.DEPTH_TEST);g.clearColor(0,0,0,0);g.clear(g.COLOR_BUFFER_BIT|g.DEPTH_BUFFER_BIT);p=link(S.hallv,S.hallf);g.useProgram(p);g.uniform1i(u(p,'seen'),5);g.uniformMatrix3fv(u(p,'pose'),false,pose);
for(let e=0;e<2;e++){g.viewport(e*N,0,N,N);g.uniform1f(u(p,'eye'),e?.03:-.03);for(const [o,k] of parts){g.bindVertexArray(o);g.drawElements(g.TRIANGLES,k,g.UNSIGNED_INT,0)}}
g.bindVertexArray(null);g.disable(g.DEPTH_TEST);g.bindFramebuffer(g.FRAMEBUFFER,null);g.viewport(0,0,1440,648);
p=link(S.full,S.lens);g.useProgram(p);[['feed',0],['room',1],['blank',2],['notice',3],['soft',4],['turn',0]].forEach(([k,v])=>g.uniform1i(u(p,k),v));
g.uniformMatrix4fv(u(p,'st'),false,one);g.uniform4fv(u(p,'part'),part);g.uniform4fv(u(p,'fit'),fit);g.uniform3fv(u(p,'middle'),middle);g.uniform3fv(u(p,'sweet'),sweet);g.uniform1f(u(p,'radius'),radius);g.uniformMatrix3fv(u(p,'pose'),false,pose);g.uniform2f(u(p,'viewport'),1440,648);g.uniform1f(u(p,'ipd'),620);
g.drawArrays(g.TRIANGLES,0,3);const err=g.getError();if(err)throw 'GL error '+err;log('DREW');}catch(e){log('FAILED '+e)}
await fetch('log?'+encodeURIComponent(document.getElementById('log').textContent)); })()</script>"""

VIEWS = {"ahead": dict(yaw=0, pitch=23), "down": dict(yaw=0, pitch=-15), "side": dict(yaw=75, pitch=12), "behind": dict(yaw=170, pitch=10),
         "wrap": dict(yaw=0, pitch=30, wrap=True), "bars": dict(yaw=0, pitch=23, crop=False), "protected": dict(yaw=0, pitch=23, blank=True)}


def main(hall, picture, out):
    out = Path(out)
    out.mkdir(parents=True, exist_ok=True)
    chrome = next(c for c in CHROME if Path(c).exists() or shutil.which(c))
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as temp:
        temp = Path(temp)
        shutil.copy(hall, temp / "hall.bin")
        shutil.copy(picture, temp / "picture")
        shaders = json.dumps(strings())
        for name, view in VIEWS.items():
            (temp / f"{name}.html").write_text(PAGE.replace("__SHADERS__", shaders).replace("__VIEW__", json.dumps({"crop": True, **view})), "utf-8")
        logs = {}

        class Handler(http.server.SimpleHTTPRequestHandler):
            def do_GET(self):
                if self.path.startswith("/log?"):
                    from urllib.parse import unquote
                    logs[self.headers["Referer"].rsplit("/", 1)[1]] = unquote(self.path[5:])
                    self.send_response(204); self.end_headers()
                    return
                super().do_GET()

            def log_message(self, *a): pass
        server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), functools.partial(Handler, directory=str(temp)))
        threading.Thread(target=server.serve_forever, daemon=True).start()

        def shot(name):
            subprocess.run([chrome, "--headless=new", "--enable-unsafe-swiftshader", f"--user-data-dir={temp/('p'+name)}", "--window-size=1440,648", "--hide-scrollbars",
                            "--virtual-time-budget=15000", f"--screenshot={out/(name+'.png')}", f"http://127.0.0.1:{server.server_port}/{name}.html"], capture_output=True, timeout=90)
        jobs = list(VIEWS)
        while jobs:         # three at a time
            now, jobs = jobs[:3], jobs[3:]
            threads = [threading.Thread(target=shot, args=(n,)) for n in now]
            [t.start() for t in threads]; [t.join() for t in threads]
        server.shutdown()
    for name in VIEWS:
        print(name, logs.get(name + ".html", "no answer").strip().replace("\n", " | "))
    sys.exit(0 if all("DREW" in logs.get(n + ".html", "") for n in VIEWS) else 1)


if __name__ == "__main__":
    main(*sys.argv[1:4])
