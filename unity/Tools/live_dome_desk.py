"""Watch YouTube on the Dome on a PC, live: the phone's own shared-app shaders (BBLiveDome), one eye, filling the window.

  python live_dome_desk.py <hall.bin> [YouTube address]

As on the phone, nothing is downloaded or saved: YouTube plays in its own tab with its own ads and sound, and Chrome
shares that tab's picture into the hall. Chrome opens with an empty profile of its own, so none of your sign-ins are in it.
Close the window to finish.   Needs Node (it speaks to Chrome) and hall.bin from EscapeShots (-escape Dome).
"""
import functools, http.server, json, shutil, subprocess, sys, tempfile, threading, time, urllib.request
from pathlib import Path
from live_dome_preview import CHROME, strings

FLAT = """vec2 q=(gl_FragCoord.xy/viewport*2.-1.)*vec2(viewport.x/viewport.y,1.)*zoom;float side=-1.,fade=1.;
vec3 ray=pose*vec3(q,1.),eye=vec3(0.);"""

PAGE = r"""<!doctype html><title>The Dome</title><style>body{margin:0;background:#000;overflow:hidden;font:500 15px system-ui;color:#F4EFE4}canvas{width:100vw;height:100vh;display:block;cursor:grab}
#say{position:fixed;left:50%;bottom:34px;transform:translateX(-50%);background:#0F1A2ECC;border-radius:14px;padding:12px 20px;transition:opacity .6s;pointer-events:none;white-space:nowrap}</style>
<canvas id=c></canvas><div id=say>Taking your seat. The film starts in a few seconds.</div><video id=v muted playsinline style="display:none"></video><script>
const S=__SHADERS__, HELP='Drag to look round   ·   Wheel to zoom   ·   F fill or wrap   ·   Space pause   ·   ← → 10 seconds   ·   M sound   ·   H hall sound   ·   Enter full screen';
let timer;const say=(m,stay)=>{const e=document.getElementById('say');e.textContent=m;e.style.opacity=1;clearTimeout(timer);if(!stay)timer=setTimeout(()=>e.style.opacity=0,6000)};
let yaw=0,pitch=23,toYaw=0,toPitch=23,zoom=.72,wrap=false;window.frames_=0;
// How the Dome sounds from your seat, for headphones, as DomeAcoustics does on the phone: two walls of speakers that stay on the stage as you turn, deep bass and a short hall.
let ear;const hear=s=>{ear?.x.close();ear=null;if(!s.getAudioTracks().length)return;const x=new AudioContext(),from=x.createMediaStreamSource(new MediaStream(s.getAudioTracks())),out=x.createDynamicsCompressor(),hall=x.createGain(),plain=x.createGain(),two=x.createChannelSplitter(2);
 out.threshold.value=-5;out.knee.value=5;out.ratio.value=12;out.attack.value=.003;out.release.value=.16;const meter=x.createAnalyser(),each=x.createChannelSplitter(2),L=x.createAnalyser(),R=x.createAnalyser();out.connect(x.destination);out.connect(each);each.connect(L,0);each.connect(R,1);from.connect(plain);from.connect(two);plain.connect(out);hall.connect(out);
 const gain=(a,g)=>{const n=x.createGain();n.gain.value=g;a.connect(n);n.connect(hall);return n};
 for(const side of [-1,1]){const p=x.createPanner();p.panningModel='HRTF';p.refDistance=1;p.rolloffFactor=0;p.positionX.value=side*Math.sin(.66)*3;p.positionZ.value=-Math.cos(.66)*3;two.connect(p,side<0?0:1);gain(p,1.05)}
 gain(from,.28);const low=x.createBiquadFilter();low.type='lowpass';low.frequency.value=62;from.connect(low);gain(low,.7);
 const room=x.createConvolver(),n=Math.floor(x.sampleRate*1.7),b=x.createBuffer(2,n,x.sampleRate);for(let c=0;c<2;c++){const d=b.getChannelData(c);let soft=0;for(let i=0;i<n;i++){soft+=((Math.random()*2-1)-soft)*(.5-.35*i/n);d[i]=soft*Math.exp(-5.2*i/n)}}room.buffer=b;
 const late=x.createDelay();late.delayTime.value=.031;from.connect(late);late.connect(room);gain(room,.20);ear={x,hall,plain,L,R,on:true};plain.gain.value=0;
 ear.set=on=>{ear.on=on;hall.gain.setTargetAtTime(on?1:0,x.currentTime,.05);plain.gain.setTargetAtTime(on?0:1,x.currentTime,.05)};
 ear.turn=y=>{const l=x.listener;l.forwardX.setTargetAtTime(Math.sin(y),x.currentTime,.03);l.forwardZ.setTargetAtTime(-Math.cos(y),x.currentTime,.03)};
 ear.loud=()=>[L,R].map(a=>{const d=new Float32Array(2048);a.getFloatTimeDomainData(d);return Math.sqrt(d.reduce((q,w)=>q+w*w,0)/2048)})};
async function share(){const s=await navigator.mediaDevices.getDisplayMedia({video:{frameRate:60,width:1920,height:1080},audio:{suppressLocalAudioPlayback:true,echoCancellation:false,noiseSuppression:false,autoGainControl:false}});v.srcObject=s;await v.play();try{hear(s)}catch(e){window.quiet=''+e}say(HELP);return v.videoWidth+'x'+v.videoHeight}
// If Windows takes the graphics away for a moment, take a seat again: the driver joins the film back on.
c.addEventListener('webglcontextlost',e=>{e.preventDefault();window.ready=false;setTimeout(()=>location.reload(),1200)});
(async()=>{try{
const g=c.getContext('webgl2',{alpha:false,antialias:false,powerPreference:'high-performance'}),N=2048;
const link=(v,f)=>{const p=g.createProgram();for(const [k,s] of [[g.VERTEX_SHADER,v],[g.FRAGMENT_SHADER,f]]){const h=g.createShader(k);g.shaderSource(h,s);g.compileShader(h);if(!g.getShaderParameter(h,g.COMPILE_STATUS))throw g.getShaderInfoLog(h);g.attachShader(p,h)}g.linkProgram(p);if(!g.getProgramParameter(p,g.LINK_STATUS))throw g.getProgramInfoLog(p);const m={};return {p,u:n=>n in m?m[n]:m[n]=g.getUniformLocation(p,n)}};
const tex=(u,w,h,mips)=>{const t=g.createTexture();g.activeTexture(g.TEXTURE0+u);g.bindTexture(g.TEXTURE_2D,t);g.texParameteri(g.TEXTURE_2D,g.TEXTURE_MIN_FILTER,mips?g.LINEAR_MIPMAP_LINEAR:g.LINEAR);g.texParameteri(g.TEXTURE_2D,g.TEXTURE_MAG_FILTER,g.LINEAR);g.texParameteri(g.TEXTURE_2D,g.TEXTURE_WRAP_S,u==5?g.REPEAT:g.CLAMP_TO_EDGE);g.texParameteri(g.TEXTURE_2D,g.TEXTURE_WRAP_T,g.CLAMP_TO_EDGE);
 g.texImage2D(g.TEXTURE_2D,0,g.RGBA8,w,h,0,g.RGBA,g.UNSIGNED_BYTE,null);const f=g.createFramebuffer();g.bindFramebuffer(g.FRAMEBUFFER,f);g.framebufferTexture2D(g.FRAMEBUFFER,g.COLOR_ATTACHMENT0,g.TEXTURE_2D,t,0);if(mips)g.generateMipmap(g.TEXTURE_2D);return f};
const bytes=await (await fetch('hall.bin')).arrayBuffer(),d=new DataView(bytes);let at=4;const F=()=>{at+=4;return d.getFloat32(at-4,true)},I=()=>{at+=4;return d.getInt32(at-4,true)};
const middle=[F(),F(),F()],sweet=[F(),F(),F()],radius=F(),n=I(),parts=[];
for(let i=0;i<n;i++){I();F();const tw=I(),th=I();at+=tw*th*4;const v=I(),o=g.createVertexArray();g.bindVertexArray(o);
 g.bindBuffer(g.ARRAY_BUFFER,g.createBuffer());g.bufferData(g.ARRAY_BUFFER,new Uint8Array(bytes,at,v*36),g.STATIC_DRAW);at+=v*36;
 for(let a=0;a<4;a++)g.enableVertexAttribArray(a);g.vertexAttribPointer(0,3,g.FLOAT,false,36,0);g.vertexAttribPointer(1,3,g.FLOAT,false,36,12);g.vertexAttribPointer(2,2,g.FLOAT,false,36,24);g.vertexAttribPointer(3,4,g.UNSIGNED_BYTE,true,36,32);
 const k=I();g.bindBuffer(g.ELEMENT_ARRAY_BUFFER,g.createBuffer());g.bufferData(g.ELEMENT_ARRAY_BUFFER,new Uint8Array(bytes,at,k*4),g.STATIC_DRAW);at+=k*4;parts.push([o,k])}
g.bindVertexArray(null);
tex(0,4,4);const room=tex(1,N,N),blank=tex(2,1,1),notice=tex(3,4,4),soft=tex(4,512,288,true),seen=tex(5,128,64,true),small=tex(6,64,64);
// The hall smooth at its edges: drawn with four samples a pixel, then settled into the texture the picture reads.
const fine=g.createFramebuffer();g.bindFramebuffer(g.FRAMEBUFFER,fine);for(const [f,a] of [[g.RGBA8,g.COLOR_ATTACHMENT0],[g.DEPTH_COMPONENT24,g.DEPTH_ATTACHMENT]]){const b=g.createRenderbuffer();g.bindRenderbuffer(g.RENDERBUFFER,b);g.renderbufferStorageMultisample(g.RENDERBUFFER,4,f,N,N);g.framebufferRenderbuffer(g.FRAMEBUFFER,a,g.RENDERBUFFER,b)}
const copy=link(S.full,S.copy),unroll=link(S.full,S.unroll),hall=link(S.hallv,S.hallf),shown=link(S.full,S.flat),one=[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1];
// As BBFilmBars, but YouTube's page is dark grey (24) round a film and keeps a small arrow there. Finds the film inside black bars and closes in on it gently.
const M=64,SH=[16/9,2.39,2.35,2,1.85,4/3,1,3/4,9/16];let older=new Uint8Array(M*M),newer=new Uint8Array(M*M),looks=0,part=[0,0,1,1],now=[0,0,1,1],next=0;const px=new Uint8Array(M*M*4);
const dark=sides=>{for(let n=0;n<M/2;n++){let lit=0;for(let i=0;i<M;i++){const a=sides?i*M+n:n*M+i,b=sides?i*M+M-1-n:(M-1-n)*M+i;if(Math.max(older[a],newer[a],older[b],newer[b])>30&&++lit>3)return n}}return M/2};
const look=A=>{for(let i=0;i<M*M;i++)newer[i]=Math.max(newer[i],px[i*4],px[i*4+1],px[i*4+2]);looks++;const s=dark(true),e=dark(false);
 if(looks>=6&&s<M/2&&e<M/2){let w=1-2*s/M,h=1-2*e/M,shape=A*w/h,best=0;for(const t of SH)if(Math.abs(t/shape-1)<.05&&(!best||Math.abs(t/shape-1)<Math.abs(best/shape-1)))best=t;
  if(!s&&!e)w=h=1;else if(!best){w=part[2];h=part[3]}else if(!e)w=best/A;else if(!s)h=A/best;if(s)w*=.994;if(e)h*=.994;part=[(1-w)/2,(1-h)/2,w,h]}
 if(looks%20==0){older.set(newer);newer.fill(0)}};
const crop=(to,w,h,p)=>{g.useProgram(copy.p);g.bindFramebuffer(g.FRAMEBUFFER,to);g.viewport(0,0,w,h);g.uniform1i(copy.u('feed'),0);g.uniformMatrix4fv(copy.u('st'),false,one);g.uniform4fv(copy.u('part'),p);g.uniform2f(copy.u('size'),w,h);g.drawArrays(g.TRIANGLES,0,3)};
let fit=[1,.6,.6,1],size='',last=-1;
const frame=time=>{requestAnimationFrame(frame);
 const w=Math.round(innerWidth*devicePixelRatio),h=Math.round(innerHeight*devicePixelRatio);if(c.width!=w||c.height!=h){c.width=w;c.height=h}
 yaw+=(toYaw-yaw)*.25;ear?.turn(yaw*Math.PI/180);pitch+=(toPitch-pitch)*.25;g.disable(g.DEPTH_TEST);
 const live=v.readyState>=2;
 if(live){const key=v.videoWidth+'x'+v.videoHeight,A=v.videoWidth/v.videoHeight;if(key!=size){size=key;looks=0;older.fill(0);newer.fill(0);part=[0,0,1,1];now=[0,0,1,1]}
  if(v.currentTime!=last){last=v.currentTime;g.activeTexture(g.TEXTURE0);g.pixelStorei(g.UNPACK_FLIP_Y_WEBGL,true);g.texImage2D(g.TEXTURE_2D,0,g.RGBA,g.RGBA,g.UNSIGNED_BYTE,v);window.frames_++;
   crop(soft,512,288,now);g.activeTexture(g.TEXTURE4);g.generateMipmap(g.TEXTURE_2D)}
  if(time>next){next=time+500;crop(small,M,M,[0,0,1,1]);g.readPixels(0,0,M,M,g.RGBA,g.UNSIGNED_BYTE,px);look(A)}
  for(let i=0;i<4;i++)now[i]+=.08*(part[i]-now[i]);
  const a=Math.max(.3,Math.min(4,A*now[2]/now[3])),high=wrap?48:Math.min(37,62/a),goal=[(wrap?112:high*a),high,wrap?41:high-3].map(x=>x*Math.PI/180).concat(wrap?.6:1);for(let i=0;i<4;i++)fit[i]+=.12*(goal[i]-fit[i])}
 window.part_=now;
 g.useProgram(unroll.p);g.bindFramebuffer(g.FRAMEBUFFER,seen);g.viewport(0,0,128,64);g.uniform1i(unroll.u('soft'),4);g.uniform4fv(unroll.u('fit'),fit);g.drawArrays(g.TRIANGLES,0,3);g.activeTexture(g.TEXTURE5);g.generateMipmap(g.TEXTURE_2D);
 const y=yaw*Math.PI/180,p=pitch*Math.PI/180,C=Math.cos(y),s=Math.sin(y),U=Math.cos(p),V=Math.sin(p),pose=[C,0,-s,-s*V,U,-C*V,s*U,V,C*U];
 g.bindFramebuffer(g.FRAMEBUFFER,fine);g.viewport(0,0,N,N);g.enable(g.DEPTH_TEST);g.clearColor(0,0,0,0);g.clear(g.COLOR_BUFFER_BIT|g.DEPTH_BUFFER_BIT);g.useProgram(hall.p);g.uniform1i(hall.u('seen'),5);g.uniformMatrix3fv(hall.u('pose'),false,pose);g.uniform1f(hall.u('eye'),0);
 for(const [o,k] of parts){g.bindVertexArray(o);g.drawElements(g.TRIANGLES,k,g.UNSIGNED_INT,0)}g.bindVertexArray(null);g.disable(g.DEPTH_TEST);
 g.bindFramebuffer(g.READ_FRAMEBUFFER,fine);g.bindFramebuffer(g.DRAW_FRAMEBUFFER,room);g.blitFramebuffer(0,0,N,N,0,0,N,N,g.COLOR_BUFFER_BIT,g.NEAREST);
 g.bindFramebuffer(g.FRAMEBUFFER,null);g.viewport(0,0,w,h);g.useProgram(shown.p);[['feed',0],['room',1],['blank',2],['notice',3],['soft',4]].forEach(([k,i])=>g.uniform1i(shown.u(k),i));
 g.uniformMatrix4fv(shown.u('st'),false,one);g.uniform4fv(shown.u('part'),now);g.uniform4fv(shown.u('fit'),fit);g.uniform3fv(shown.u('middle'),middle);g.uniform3fv(shown.u('sweet'),sweet);g.uniform1f(shown.u('radius'),radius);g.uniformMatrix3fv(shown.u('pose'),false,pose);g.uniform2f(shown.u('viewport'),w,h);g.uniform1f(shown.u('zoom'),zoom);g.drawArrays(g.TRIANGLES,0,3)};
requestAnimationFrame(frame);window.ready=true;
}catch(e){window.failed=''+e;say('The Dome could not open: '+e,true)}})();
onpointerdown=e=>c.setPointerCapture(e.pointerId);onpointermove=e=>{if(e.buttons&1){toYaw-=e.movementX*.12*zoom;toPitch=Math.max(-50,Math.min(88,toPitch+e.movementY*.12*zoom))}};
onwheel=e=>zoom=Math.max(.35,Math.min(.85,zoom*(e.deltaY>0?1.06:.94)));
onkeydown=e=>{const k=e.key.toLowerCase();if(k=='f'){wrap=!wrap;say(wrap?'Wrap   ·   All round you':'Fill   ·   Film in front')}else if(k=='enter')document.fullscreenElement?document.exitFullscreen():document.documentElement.requestFullscreen();
 else if(k=='h'&&ear){ear.set(!ear.on);say(ear.on?'Hall sound':'Plain stereo')}
 else if([' ','arrowleft','arrowright','m'].includes(k)){e.preventDefault();fetch('key?'+encodeURIComponent(k))}};
</script>"""

# Speaks to Chrome's own control port: start the film, fill its tab, share it into the hall, bring the hall forward.
DRIVER = r"""const [port,dome,film]=process.argv.slice(2);const wait=t=>new Promise(r=>setTimeout(r,t));
const get=async p=>(await fetch(`http://127.0.0.1:${port}/json${p}`)).json(),tab=async u=>(await get('')).find(t=>t.type=='page'&&t.url.includes(u));
const open=async address=>{const w=new WebSocket(address);await new Promise((a,b)=>{w.onopen=a;w.onerror=b});let id=0;const on={};w.onmessage=m=>{const d=JSON.parse(m.data);on[d.id]?.(d);delete on[d.id]};
 const call=(method,params={})=>new Promise(r=>{on[++id]=r;w.send(JSON.stringify({id,method,params}));setTimeout(()=>r({}),15000)});
 return {w,call,run:async e=>{const r=await call('Runtime.evaluate',{expression:e,awaitPromise:true,userGesture:true,returnByValue:true});return r.result?.exceptionDetails?'! '+(r.result.exceptionDetails.exception?.description||''):r.result?.result?.value}}};
const until=async(what,tries=60)=>{for(let i=0;i<tries;i++){try{const r=await what();if(r)return r}catch{}await wait(400)}};
let Y;
(async()=>{const B=await open((await get('/version')).webSocketDebuggerUrl);
await B.call('Target.createTarget',{url:film,newWindow:true,background:true,width:1600,height:1000});
const y=await until(()=>tab('youtube.com'));Y=await open(y.webSocketDebuggerUrl);
await until(()=>Y.run("(document.querySelector('video')?.readyState||0)>=2"));const plays="(async()=>{const m=document.getElementById('movie_player'),q=()=>document.querySelector('video').currentTime,a=q();m?.playVideo?.();await new Promise(r=>setTimeout(r,1200));return q()>a})()";
if(!await until(()=>Y.run(plays),12))console.log('The film has not started by itself: press Space');
// Joins the film to the hall whenever the hall has none: at the start, and after a reload.
// Only a hall that is really closed ends the evening: Chrome being busy for a moment does not.
let first=true,showing='',gone=0,lost=0;for(;;){let d;try{d=await tab('/dome.html');lost=0}catch{if(++lost>15)break;await wait(1000);continue}
 if(!d){if(++gone>2)break;await wait(700);continue}gone=0;let D;try{
 if(Y.w.readyState>1){const again=await tab('youtube.com');if(again)Y=await open(again.webSocketDebuggerUrl)}
 D=await open(d.webSocketDebuggerUrl);
 if(await D.run('!!window.ready&&!(v.srcObject&&v.srcObject.active)')){console.log('shared',await D.run('share()'));
  if(first){first=false;console.log('film',await Y.run("document.title+' | '+document.querySelector('video').videoWidth+'x'+document.querySelector('video').videoHeight+' | fills its window '+!!document.fullscreenElement+' | ad '+!!document.querySelector('.ad-showing')"));console.log('READY')}}
 // A film newly chosen in YouTube's window fills it, and the hall comes back to the front. Once each, so you can still leave.
 const id=await Y.run("location.pathname=='/watch'&&document.querySelector('video')?.currentTime>0?new URLSearchParams(location.search).get('v'):''");
 if(id&&id!=showing){showing=id;await Y.call('Emulation.setFocusEmulationEnabled',{enabled:true});
  for(let i=0;i<4&&!(await Y.run('!!document.fullscreenElement'));i++){await Y.run("document.querySelector('.ytp-fullscreen-button').click()");await wait(700)}
  await Y.run("document.getElementById('movie_player')?.setPlaybackQualityRange?.('hd1080','hd1080')");await D.call('Page.bringToFront');console.log('showing',await Y.run('document.title'))}
 }catch(e){console.log('again: '+e)}finally{D?.w.close()}await wait(1500)}
B.call('Browser.close');await wait(500);process.exit(0)})().catch(e=>{console.log('FAILED '+e);process.exit(1)});
const keys={' ':"const v=document.querySelector('video');v.paused?m.playVideo():m.pauseVideo()",arrowleft:"m.seekBy(-10)",arrowright:"m.seekBy(10)",m:"m.isMuted()?m.unMute():m.mute()"};
process.stdin.setEncoding('utf8').on('data',async s=>{for(const k of s.split(/\r?\n/))if(Y&&keys[k])await Y.run(`{const m=document.getElementById('movie_player');${keys[k]}}`)});"""


def main(hall, film="https://www.youtube.com/watch?v=eRsGyueVLvQ", *extra):
    chrome = next(c for c in CHROME if Path(c).exists() or shutil.which(c))
    shaders = strings()
    from live_dome_preview import raw
    picture = raw("BBLiveView", "HEAD") + "uniform float zoom;" + raw("BBLiveDome", "PICTURE").replace(raw("BBLiveView", "LENS"), FLAT)
    pair = "atlas.x=.5*atlas.x+(side>0.?.5:0.);"      # the phone keeps two eyes side by side
    assert FLAT in picture and pair in picture
    picture = picture.replace(pair, "")
    shaders["flat"] = picture
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as temp:
        temp = Path(temp)
        (temp / "web").mkdir()
        shutil.copy(hall, temp / "web/hall.bin")
        (temp / "web/dome.html").write_text(PAGE.replace("__SHADERS__", json.dumps(shaders)), "utf-8")
        (temp / "drive.mjs").write_text(DRIVER, "utf-8")
        driver = None

        class Handler(http.server.SimpleHTTPRequestHandler):
            def do_GET(self):
                if self.path.startswith("/key?"):
                    from urllib.parse import unquote
                    driver.stdin.write(unquote(self.path[5:]) + "\n"); driver.stdin.flush()
                    self.send_response(204); self.end_headers()
                    return
                super().do_GET()

            def log_message(self, *a): pass
        server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), functools.partial(Handler, directory=str(temp / "web")))
        threading.Thread(target=server.serve_forever, daemon=True).start()
        dome = f"http://127.0.0.1:{server.server_port}/dome.html"
        profile = temp / "profile"
        window = subprocess.Popen([chrome, f"--user-data-dir={profile}", "--remote-debugging-port=0", "--no-first-run", "--no-default-browser-check", "--start-maximized", "--disable-backgrounding-occluded-windows", "--disable-renderer-backgrounding",
                                   "--autoplay-policy=no-user-gesture-required", "--auto-select-tab-capture-source-by-title=YouTube", "--remote-allow-origins=*", *extra, f"--app={dome}"])
        port = profile / "DevToolsActivePort"
        for _ in range(60):
            if port.exists() and port.read_text().strip(): break
            time.sleep(0.5)
        number = port.read_text().split()[0]
        print("control port", number, flush=True)
        driver = subprocess.Popen(["node", str(temp / "drive.mjs"), number, dome, film], stdin=subprocess.PIPE, text=True)
        window.wait()
        driver.kill()
        server.shutdown()


if __name__ == "__main__":
    main(*sys.argv[1:])
