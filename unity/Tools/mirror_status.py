"""Read only BBProjection lifecycle and numeric transport counters. No capture or input."""
import argparse
import json
import re
import subprocess

def summarize(log):
    sessions=[]
    for line in log.splitlines():
        event=re.match(r"^\s*(\d+[.]\d+)\s+\d+\s+\d+\s+[IWE] BBProjection\s*: (.*)",line)
        if not event:
            continue
        t=float(event[1])
        text=event[2]
        if text.startswith("Cinema meshes="):
            # The local QA chart also loads geometry. It never starts capture.
            continue
        # A system stop can omit the service end marker. Each new renderer
        # resets its reporting interval, even when the same process survives.
        restart = (text.startswith("Transport ") and text.endswith(" windowMs=0")
                   and sessions and sessions[-1]["frames"] > 0)
        if (not sessions or "ended" in sessions[-1] or restart
                or text.startswith(("Requested return","Automatic return unavailable"))):
            samples=[]
            if restart and "ended" not in sessions[-1]:
                prior=sessions[-1]["samples"]
                if prior and prior[-1].get("visible") and t-prior[-1]["at"]<1:
                    samples.append(prior.pop())
            sessions.append(dict(request_time=samples[0]["at"] if samples else t,
                                 requested_return=False,frames=0,samples=samples))
        session=sessions[-1]
        if text.startswith("Requested return"):
            session["requested_return"]=True
        elif text.startswith("Automatic return unavailable"):
            session["request_rejected"]=True
        elif text.startswith("Session ended"):
            session["ended"]=t
        elif text.startswith("Selected source visible="):
            session["samples"].append(dict(at=t,visible=text.endswith("true")))
        else:
            match=re.fullmatch(r"Transport (\d+)x(\d+) frames=(\d+) windowMs=(\d+)",text)
            if not match:
                continue
            w,h,n,ms=map(int,match.groups())
            session["frames"]+=n
            session.setdefault("first_report_s",round(t-session["request_time"],3))
            session["samples"].append(dict(at=t,width=w,height=h,frames=n,
                window_ms=ms,transport_fps=round(n*1000/ms,2) if ms else None))
    return sessions

if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.parse_args()
    pid=subprocess.check_output(["adb","shell","pidof","-s","com.bombayblues.vr.qa"],text=True).strip()
    if not pid.isdecimal():
        raise RuntimeError("No QA process")
    lines=subprocess.check_output(["adb","logcat","-d","--pid="+pid,"-v","epoch","-s","BBProjection:I"],text=True,errors="replace")
    print(json.dumps(summarize(lines),indent=2))
