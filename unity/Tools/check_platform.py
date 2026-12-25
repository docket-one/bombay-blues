"""QA-only local smoke test. Run when the phone is available. Never approves capture."""
from pathlib import Path
import argparse
import array
import math
import json
import re
import subprocess
import sys
import time

PKG = "com.bombayblues.vr.qa"
DIR = {".mp4": "/sdcard/Movies/Bombay Blues/", ".jpg": "/sdcard/Pictures/Bombay Blues/"}
ROOT = Path(__file__).resolve().parents[2]

def adb(*args):
    return subprocess.check_output(["adb",*args], text=True, errors="replace", timeout=30)

def captures():
    return set(re.findall(r"^\d{8}-\d{6}-\d{3}_escape-beach\.(?:jpg|mp4)$",
                          "\n".join(adb("shell", "ls '"+folder+"' 2>/dev/null || true")
                                    for folder in DIR.values()), re.M))

def frame_pacing(path,duration):
    # Encoder configuration is a ceiling. Inspect actual presentation times,
    # including the last visible image, so a loading freeze is counted too.
    result=subprocess.check_output(["ffprobe","-v","error","-select_streams","v:0",
        "-show_entries","packet=pts_time","-of","json",str(path)])
    times=sorted(float(p["pts_time"]) for p in json.loads(result)["packets"])
    if len(times)<2 or times[0]<0 or times[-1]>=duration:
        raise RuntimeError("Incomplete video time range")
    gaps=[1000*(b-a) for a,b in zip(times,times[1:]+[duration])]
    if min(gaps)<=0:
        raise RuntimeError("Repeated video timestamp")
    ordered=sorted(gaps)
    return {"actual_fps":round(len(times)/duration,2),
            "median_ms":round(ordered[len(gaps)//2],2),
            "p95_ms":round(ordered[math.ceil(.95*len(gaps))-1],2),
            "longest_ms":round(max(gaps),2),
            "over_100ms":sum(g>100 for g in gaps),
            "longest_at_seconds":times[gaps.index(max(gaps))]}

def inspect(path):
    result = subprocess.check_output(["ffprobe","-v","error","-show_entries",
        "stream=codec_name,width,height,duration,nb_frames,avg_frame_rate","-of","json",str(path)])
    streams=json.loads(result)["streams"]
    audio=None
    if path.suffix==".mp4":
        if len(streams)!=2 or streams[1]["codec_name"]!="aac":
            raise RuntimeError("Expected H.264 and AAC")
        audio=streams.pop()
        if abs(float(audio["duration"])-float(streams[0]["duration"]))>.05:
            raise RuntimeError("Audio and video durations differ")
        # The development Store trial feeds generated tones instead of opening either input.
        for second in (1, int(float(audio["duration"]))-2):
            raw=subprocess.check_output(["ffmpeg","-v","error","-ss",str(second),"-i",str(path),
                "-map","0:a:0","-t","1","-ac","1","-ar","48000","-f","s16le","-"])
            samples=array.array("h",raw)
            if sys.byteorder!="little":
                samples.byteswap()
            if len(samples)!=48000:
                raise RuntimeError("Incomplete audio")
            for hz in (440,880):
                step=2*math.pi*hz/48000
                power=math.hypot(*(sum(v*fn(i*step) for i,v in enumerate(samples))
                                  for fn in (math.sin, math.cos)))/len(samples)
                if power<1000:
                    raise RuntimeError(f"Missing {hz} Hz test input at {second}s")
    if len(streams)!=1:
        raise RuntimeError("Unexpected streams")
    s=streams[0]
    if (s["width"],s["height"])!=(1280,720):
        raise RuntimeError("Unexpected resolution")
    if path.suffix==".mp4":
        if s["codec_name"]!="h264":
            raise RuntimeError("Unexpected codec")
        subprocess.run(["ffmpeg","-v","error","-xerror","-i",str(path),"-map","0:v:0","-enc_time_base","demux","-fps_mode","passthrough","-f","null","-"],check=True)
    if audio:
        s["audio"]=audio
        s["pacing"]=frame_pacing(path,float(s["duration"]))
    return s

def thermal_status():
    match=re.search(r"Thermal Status:\s*(\d+)",adb("shell","dumpsys","thermalservice"))
    if not match:
        raise RuntimeError("Cannot determine device thermal status")
    return int(match[1])

def run(folder,seconds=30,offline=False,pan=False,cross=False,power=False):
    if thermal_status()>=2:
        raise RuntimeError("Wait for the device to cool before launching the QA trial")
    if re.search(r"ServiceRecord.*(BBProjection|BBSnapSound)",adb("shell","dumpsys","activity","services",PKG)):
        raise RuntimeError("Finish the current projection before testing")
    subprocess.run([sys.executable,"-B",str(ROOT/"tools/store/verify_export.py")],check=True)
    subprocess.run([sys.executable,"-B",str(ROOT/"unity/Tools/verify_qa.py"),"--only"],check=True,cwd=ROOT)
    folder.mkdir(parents=True,exist_ok=False)
    if offline:
        if "tcp:18765" in adb("reverse","--list"):
            adb("reverse","--remove","tcp:18765")
    else:
        adb("reverse","tcp:18765","tcp:18765")
    old=captures()
    adb("shell","am","force-stop",PKG)
    print(adb("shell","am","start","-W","-n",PKG+"/com.unity3d.player.UnityPlayerGameActivity",
              "--ei","qaPower","1" if power else "0","--ei","qaStore","1","--ei","qaCross","1" if cross else "0",
              "--ei","qaInstallCinema","1" if cross and not offline else "0",
              "--ei","qaCurve","1" if cross else "0","--ei","qaPan","1" if pan else "0","--ei","qaDuration",str(seconds),"--ei","dof","3"),flush=True)
    pid=adb("shell","pidof","-s",PKG).strip()
    if not pid.isdecimal():
        raise RuntimeError("QA player failed to start")
    monitor=subprocess.Popen([sys.executable,"-B",str(ROOT/"unity/Tools/monitor_android.py"),
                              str(folder/"performance"),"--seconds",str(seconds+32),"--interval","5"])
    try:
        deadline=time.monotonic()+seconds+210
        previous=""
        while time.monotonic()<deadline:
            time.sleep(3)
            if thermal_status()>=3:
                if re.search(r"mCurrentFocus=.*"+re.escape(PKG)+"/com.unity3d",adb("shell","dumpsys","window")):
                    adb("shell","input","keyevent","KEYCODE_HOME")
                raise RuntimeError("Severe thermal throttling. QA trial suspended.")
            log=adb("logcat","-d","--pid="+pid,"-s","Unity:V","BBStore:V","BBSnap:V","AndroidRuntime:E")
            (folder/"runtime.log").write_text(log,encoding="utf8")
            selected="\n".join(row for row in log.splitlines() if re.search(
                r"StoreQA|BBStore|BBSnap|\[Snap\]|\[Demos\]|Exception|FATAL",row))
            if selected!=previous:
                print(selected[len(previous):],flush=True)
                previous=selected
            if "Mirror ready for manual consent" in log:
                break
            if "FATAL EXCEPTION" in log or "[StoreQA] Install failed" in log or "[StoreQA] Entry failed" in log:
                raise RuntimeError("Smoke test failed. See runtime.log")
            if adb("shell","pidof","-s",PKG).strip()!=pid:
                raise RuntimeError("QA process changed")
        else:
            raise RuntimeError("Smoke test timed out")
    finally:
        monitor.wait(timeout=seconds+70)
    if power and ("QA simulated minimum=2" not in log or "[Thermal] Applied fps=30" not in log):
        raise RuntimeError("Did not exercise the simulated power reduction")
    if cross:
        routes=re.findall(r"\[Snap\] Now recording ([a-z-]+)",log)
        if routes!=["home","cinema","home"] or "[Cinema] Curve chart" not in log:
            raise RuntimeError(f"Unexpected ScreenSnap route changes {routes}")
    evidence={}
    # A cold start may also recover older clips. Only retrieve this trial's saves.
    created=set(re.findall(r"\[Snap\] Saved (\d{8}-\d{6}-\d{3}_escape-beach\.(?:jpg|mp4)) frames=",log))
    for name in sorted((captures()-old) & created):
        path=folder/name
        adb("pull",DIR[path.suffix]+name,str(path))
        evidence[name]=inspect(path)
        staged="/sdcard/Android/data/"+PKG+"/files/Captures/"+name
        if adb("shell","if [ -f '"+staged+"' ]; then echo pending; fi").strip():
            raise RuntimeError("Recording still present in app storage")
    print(json.dumps(evidence,indent=2))
    (folder/"captures.json").write_text(json.dumps(evidence,indent=2))
    if {Path(name).suffix for name in evidence}!={".jpg",".mp4"}:
        raise RuntimeError("Both new capture files are required")
    clip=next(v for k,v in evidence.items() if k.endswith(".mp4"))
    submissions=re.search(r"\[Snap\] Saved [^ ]+\.mp4 frames=(\d+)",log)
    if not submissions or int(submissions[1])>seconds*30+3:
        raise RuntimeError("Capture exceeded its render budget")
    if abs(float(clip["duration"])-seconds)>.001:
        raise RuntimeError("Recording ended early or exceeded the timing tolerance")
    print("Inspect orientation, distortion, precise duration and frame pacing separately.")

if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder",type=Path)
    parser.add_argument("--seconds",type=int,choices=[30,60,120],default=30)
    parser.add_argument("--offline",action="store_true",help="Disconnect the QA content origin before launch")
    parser.add_argument("--pan",action="store_true",help="Off-headset only. Script the Beach camera during the capture.")
    parser.add_argument("--cross",action="store_true",help="Record through Home and the Cinema QA grid. Installs Cinema from the QA Store if missing unless --offline.")
    parser.add_argument("--power",action="store_true",help="Simulate reduced rendering budgets without changing Android temperature state.")
    args=parser.parse_args()
    run(args.folder,args.seconds,args.offline,args.pan,args.cross,args.power)
