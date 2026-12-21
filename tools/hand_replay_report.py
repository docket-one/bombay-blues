"""Generate local diagnostics beside LEFT/RIGHT.mp4 and Unity replay CSV files."""
import csv
import json
import math
import statistics
import sys
from pathlib import Path


def load(path):
    with path.open(encoding="utf-8-sig") as stream:
        return list(csv.DictReader(stream))


def measure(rows):
    starts, errors = [], []
    held = False
    for n, row in enumerate(rows):
        if row["pinched"] == "1" and not held:
            starts.append(n)
        held = row["pinched"] == "1"
        if 40 <= n < 126 and row["status"] == "tracked":
            errors.append(math.hypot(float(row["aimx"]) - float(row["tx"]),
                                     float(row["aimy"]) - float(row["ty"])))
    return {"starts": starts, "median": round(statistics.median(errors), 2),
            "releases": sum(r["released"] == "1" for r in rows)}


def compare(folder, side):
    before = load(folder / (side + ".before.csv"))
    after = load(folder / (side + ".csv"))
    if [r["time"] for r in before] != [r["time"] for r in after]:
        raise ValueError("Different frame timestamps")
    points = []
    for a, b in zip(before, after):
        def number(row, field):
            return round(float(row[field]), 3) if row[field] else None
        points.append([float(b["time"]), number(b,"tx"), number(b,"ty"),
                       number(a,"aimx"), number(a,"aimy"), number(b,"aimx"),
                       number(b,"aimy"), b["pinched"] == "1"])
    return {"before": measure(before), "after": measure(after), "points": points}


PAGE = """<!doctype html><html lang=en><meta charset=utf-8>
<meta name=viewport content="width=device-width,initial-scale=1">
<title>Bombay Blues · Hand replay</title>
<style>
*{box-sizing:border-box}body{background:#0b111c;color:#f1f6ff;font:16px/1.45 system-ui;margin:0}
main{max-width:1020px;margin:auto;padding:34px 26px}header,nav,.legend{display:flex;align-items:center;gap:12px;flex-wrap:wrap}
header{justify-content:space-between}h1{font-size:30px;letter-spacing:-1px;margin:6px 0}
small{font-size:11px;text-transform:uppercase;letter-spacing:2px;color:#91accc;font-weight:700}
button{color:#d5e4f8;font:inherit;background:#202e43;border:none;padding:9px 16px;border-radius:24px;cursor:pointer}
button[aria-pressed=true]{color:#08222c;background:#74e1d3}
section{display:grid;grid-template-columns:1.6fr 1fr;gap:26px;margin-top:20px}
.stage{aspect-ratio:4/3;position:relative;overflow:hidden;border-radius:16px;background:black}
video,canvas{position:absolute;width:100%;height:100%;inset:0}canvas{pointer-events:none}
aside{padding:18px 22px;background:#141f30;border-radius:16px}
h2{margin:6px 0 14px;font-size:22px}h3{font-size:25px;margin:3px 0 10px}
p,.legend{color:#b1c1d6;font-size:14px}.legend{gap:16px;margin-top:12px}
input{accent-color:#74e1d3;width:100%;margin:15px 0 8px}
#frames{display:grid;grid-template-columns:repeat(5,1fr);gap:6px}#frames button{padding:7px 1px;font-size:13px}
a{color:#91cadf}b{color:#74e1d3}#status{font:14px monospace}
@media(max-width:740px){section{grid-template-columns:1fr}main{padding:20px}}
</style><main><header><div><small>Bombay Blues &nbsp; / &nbsp; Unity CPU replay</small><h1>Fingertip alignment</h1></div>
<nav><button id=left>Left hand</button><button id=right>Right hand</button></nav></header>
<section><div><div class=stage><video id=film muted playsinline preload=auto></video>
<canvas id=marks width=640 height=480></canvas></div>
<div class=legend><span style="color:#ffac72">◯ Previous aim</span><span style="color:#74e1d3">◯ Revised aim</span><span style="color:white">● Detected fingertip</span></div>
<input id=seek aria-label="Video frame" type=range min=0 value=0 step=1>
<nav><button id=play>Play at ¼ speed</button><span id=status></span></nav></div>
<aside><small>Detected pinch starts</small><h3 id=events></h3><small>Median alignment gap</small>
<h3 id=gap></h3><p>Distance from the aim to the model’s fingertip in frames 40–125, at 640 × 480. The markers show aim before any button lock.</p>
<h2>Inspect a pinch</h2><div id=frames></div>
<p id=release></p></aside></section>
<p>Each clip contains ten observed closures. The final pinch stays closed as the hand leaves view. The updated thresholds were tuned on these clips. These results do not measure physical headset accuracy or display latency.</p>
<p>Source footage from the <a href="https://github.com/ROC-HCI/PARK/tree/main/code/feature_extraction_pipeline/finger_tapping/sample_videos">ROC-HCI PARK sample videos</a>. All playback and calculations run locally.</p></main>
<script>
const data=DATA_HERE, el=id=>document.getElementById(id), film=el('film'), ctx=el('marks').getContext('2d'), seek=el('seek');
let d;
function mark(x,y,r,c,fill=false){
 if(x===null||y===null)return;
 ctx.beginPath();ctx.arc(x,y,r,0,Math.PI*2);ctx.lineWidth=2.6;ctx.shadowColor='black';ctx.shadowBlur=3;
 ctx.strokeStyle=ctx.fillStyle=c;fill?ctx.fill():ctx.stroke();
}
function draw(n){
 const [t,x,y,ax,ay,bx,by,down]=d.points[n];ctx.clearRect(0,0,640,480);
 mark(ax,ay,14,'#ff9146');mark(bx,by,8,'#20ffd4');mark(x,y,3,'white',true);
 el('status').textContent='Frame '+n+' · '+t.toFixed(2)+' s · '+(x===null?'No hand':down?'Pinched':'Open');seek.value=n;
}
function jump(n){film.pause();film.currentTime=d.points[n][0]+.001;draw(n)}
function select(side){
 d=data[side];film.pause();film.src=side+'.mp4';seek.max=d.points.length-1;
 for(const id of ['left','right'])el(id).setAttribute('aria-pressed',id.toUpperCase()===side);
 el('events').innerHTML=d.before.starts.length+' → <b>'+d.after.starts.length+'</b>';
 el('gap').innerHTML=d.before.median+' → <b>'+d.after.median+' px</b>';
 el('release').textContent=d.after.releases+' detected releases. Choose a number to jump to that pinch.';
 el('frames').replaceChildren(...d.after.starts.map((n,i)=>{const b=document.createElement('button');b.textContent=i+1;b.onclick=()=>jump(n);return b}));
 film.onloadedmetadata=()=>jump(d.after.starts[0]??0);
}
function show(t){let n=0;while(n+1<d.points.length&&d.points[n+1][0]<=t+.001)n++;draw(n)}
if(film.requestVideoFrameCallback){function step(_,meta){if(!film.paused)show(meta.mediaTime);film.requestVideoFrameCallback(step)}film.requestVideoFrameCallback(step)}
else film.ontimeupdate=()=>{if(!film.paused)show(film.currentTime)};
el('play').onclick=()=>{if(film.paused){film.playbackRate=.25;film.play()}else film.pause()};
film.onplay=()=>el('play').textContent='Pause';film.onpause=()=>el('play').textContent='Play at ¼ speed';
seek.oninput=()=>jump(+seek.value);el('left').onclick=()=>select('LEFT');el('right').onclick=()=>select('RIGHT');select('LEFT');
</script></html>"""


if __name__ == "__main__":
    directory = Path(sys.argv[1])
    report = {s: compare(directory, s) for s in ("LEFT", "RIGHT")}
    (directory / "index.html").write_text(PAGE.replace("DATA_HERE", json.dumps(report, allow_nan=False)), encoding="utf-8")
