"""QA-only local smoke test. Run when the phone is available. Never approves capture."""
from pathlib import Path
import argparse
import json
import re
import subprocess
import sys
import time

PKG = "com.bombayblues.vr.qa"
DIR = "/sdcard/Android/data/"+PKG+"/files/Captures/"
ROOT = Path(__file__).resolve().parents[2]

def adb(*args):
    return subprocess.check_output(["adb",*args], text=True, errors="replace", timeout=30)

def captures():
    return set(re.findall(r"^\d{8}-\d{6}-\d{3}_escape-beach\.(?:jpg|mp4)$",
                          adb("shell", "ls "+DIR+" 2>/dev/null || true"), re.M))

def inspect(path):
    result = subprocess.check_output(["ffprobe","-v","error","-show_entries",
        "stream=codec_name,width,height,duration,nb_frames,avg_frame_rate","-of","json",str(path)])
    streams=json.loads(result)["streams"]
    if len(streams)!=1:
        raise RuntimeError("Unexpected streams")
    s=streams[0]
    if (s["width"],s["height"])!=(1280,720):
        raise RuntimeError("Unexpected resolution")
    if path.suffix==".mp4":
        if s["codec_name"]!="h264":
            raise RuntimeError("Unexpected codec")
        subprocess.run(["ffmpeg","-v","error","-xerror","-i",str(path),"-enc_time_base","demux","-fps_mode","passthrough","-f","null","-"],check=True)
    return s

def thermal_status():
    match=re.search(r"Thermal Status:\s*(\d+)",adb("shell","dumpsys","thermalservice"))
    if not match:
        raise RuntimeError("Cannot determine device thermal status")
    return int(match[1])

def run(folder,seconds=30,offline=False,pan=False):
    if thermal_status()>=2:
        raise RuntimeError("Wait for the device to cool before launching the QA trial")
    if re.search(r"ServiceRecord.*BBProjection",adb("shell","dumpsys","activity","services",PKG)):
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
              "--ei","qaStore","1","--ei","qaPan","1" if pan else "0","--ei","qaDuration",str(seconds),"--ei","dof","3"),flush=True)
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
    evidence={}
    for name in sorted(captures()-old):
        path=folder/name
        adb("pull",DIR+name,str(path))
        evidence[name]=inspect(path)
    print(json.dumps(evidence,indent=2))
    (folder/"captures.json").write_text(json.dumps(evidence,indent=2))
    if {Path(name).suffix for name in evidence}!={".jpg",".mp4"}:
        raise RuntimeError("Both new capture files are required")
    clip=next(v for k,v in evidence.items() if k.endswith(".mp4"))
    if abs(float(clip["duration"])-seconds)>.001:
        raise RuntimeError("Recording ended early or exceeded the timing tolerance")
    print("Inspect orientation, distortion, precise duration and frame pacing separately.")

if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder",type=Path)
    parser.add_argument("--seconds",type=int,choices=[30,60,120],default=30)
    parser.add_argument("--offline",action="store_true",help="Disconnect the QA content origin before launch")
    parser.add_argument("--pan",action="store_true",help="Off-headset only. Script the Beach camera during the capture.")
    args=parser.parse_args()
    run(args.folder,args.seconds,args.offline,args.pan)
