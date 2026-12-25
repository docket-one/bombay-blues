"""Play the QA bundled film repeatedly. No recording, screenshot, consent or personal media."""
import argparse
from pathlib import Path
import re
import time
from statistics import median

from monitor_android import PACKAGE, adb, sample
from verify_qa import verify


def thermal_steps(log):
    """Report applied settings separately from actual Android heat observations."""
    steps = []
    sample = None
    for line in log.splitlines():
        reading = re.search(r"\[Thermal\] status=(\d+) .*?budget=(\d+) forecast=([\d.]+|NaN)",line)
        if reading:
            sample = {"status":int(reading[1]), "budget":int(reading[2]),
                      "forecast":None if reading[3]=="NaN" else float(reading[3])}
        applied = re.search(r"\[Thermal\] Applied fps=(\d+) scale=([\d.]+) samples=(\d+)",line)
        if applied and sample is not None:
            steps.append(dict(sample, target_fps=int(applied[1]), scale=float(applied[2]),
                              samples=int(applied[3])))
            sample = None
    return steps


def playback_stats(playing):
    # Exclude the initial scene load. Only inspect numeric telemetry during playback.
    section = playing.partition("[Cinema] Decoder ")[2]
    fps = [float(x) for x in re.findall(r"\[Frames\] ([\d.]+) fps", section)]
    converted = [float(x) for x in re.findall(
        r"\[Hands\] [\d.]+ images/s from the phone camera \(([\d.]+) frames/s\), placed 0 ", section)]
    return {"median_fps": median(fps) if fps else None,
            "idle_camera_hz": median(converted) if converted else None}


def analyze(log, power=False, sustained=False):
    if re.search(r"FATAL EXCEPTION|Fatal signal|\b\w*Exception:|\[Snap\] (Saved|Rendered)|"
                 r"\[ReturnQA\] (Unexpected|Cinema unavailable)|\[Tour\] Entry failed", log):
        raise RuntimeError("Unexpected failure or capture activity during Cinema QA")
    if "[ReturnQA] Complete" not in log:
        return None
    exits = re.findall(r"\[ReturnQA\] run=(\d+) home=True exitMs=([\d.]+) snapBusy=False", log)
    cycles = 4 if sustained else 2
    if [run for run, _ in exits] != [str(i+1) for i in range(cycles)]:
        raise RuntimeError("All idle-recorder Home transitions are required")
    runs = log.split("[Demos] Entering cinema:")[1:]
    if len(runs) != cycles:
        raise RuntimeError("Unexpected number of Cinema launches")
    if power and "[Thermal] Applied fps=30" not in log:
        raise RuntimeError("Missing thermal reduction")
    results = []
    for (run, total), section in zip(exits, runs):
        section = section.split("[ReturnQA] run=")[0]
        playing, sep, leaving = section.partition("[Demos] Exit requested app=cinema")
        size = re.search(r"\[Cinema\] Decoder (\d+x\d+)", playing)
        covered = re.search(r"\[Demos\] Transition coveredMs=([\d.]+) budget=(\d+)", leaving)
        if not sep or not size or not covered or playing.count("[ReturnQA] advancing=True") != (5 if sustained else 1):
            raise RuntimeError("Missing decoder progress or transition measurements")
        if sustained and size[1] != "1920x1080":
            raise RuntimeError("Unexpected decoder size")
        results.append(dict(run=int(run), decoder=size[1], covered_ms=float(covered[1]),
                            exit_ms=float(total), budget=int(covered[2]),
                            resumed="[Demos] Resumed Home" in leaving, **playback_stats(playing)))
    return results


def update_events(events, log):
    # Logcat can roll over during longer runs. Keep events keyed by the original
    # threadtime line, including timestamp, to avoid counting overlaps twice.
    for line in log.splitlines():
        if re.search(r"\[(ReturnQA|Demos|Frames|Hands|Thermal|Snap|Tour|Cinema)\]|"
                     r"FATAL EXCEPTION|Fatal signal|\b\w*Exception:", line):
            events[line] = None


def run(power, sustained=False):
    verify(Path(__file__).resolve().parents[1]/"Builds/BombayBlues.apk", strict=True)
    services = adb("shell", "dumpsys", "activity", "services", PACKAGE)
    if re.search(r"ServiceRecord.*(BBProjection|BBSnapSound)", services):
        raise RuntimeError("Capture active")
    if not re.search(r"Thermal Status:\s*[01]\b", adb("shell", "dumpsys", "thermalservice")):
        raise RuntimeError("Phone not cool enough to start")
    adb("shell", "am", "start", "-W", "-S", "-n",
        PACKAGE+"/com.unity3d.player.UnityPlayerGameActivity",
        "--ei", "qaSustained", str(int(sustained)), "--ei", "dof", "3", "--ei", "qaCinemaReturn", "1", "--ei", "qaPower", str(int(power)))
    pid = adb("shell", "pidof", "-s", PACKAGE).strip()
    if not pid.isdecimal():
        raise RuntimeError("No QA player")
    start = time.monotonic()
    events = {}
    completed = 0
    try:
        while time.monotonic()-start < (215 if sustained else 75):
            time.sleep(3)
            row = sample(pid)
            print(round(time.monotonic()-start, 1), "seconds",
                  {k:row[k] for k in ("thermal","skin_C","battery_C","pss_kb","foreground")}, flush=True)
            if not row["foreground"] or int(row["thermal"]) >= 3:
                raise RuntimeError("Lost foreground or severe thermal pressure")
            log = adb("logcat", "-d", "--pid="+pid, "-s", "Unity:I", "AndroidRuntime:E", "libc:F")
            update_events(events, log)
            combined = "\n".join(events)
            if "[ReturnQA] advancing=False" in combined:
                raise RuntimeError("Playback stalled")
            count = combined.count("[ReturnQA] run=")
            if count > completed:
                completed = count
                print("Completed returns", count, "decoder checks", combined.count("[ReturnQA] advancing=True"), flush=True)
            result = analyze(combined, power, sustained)
            if result:
                for step in thermal_steps(combined):
                    print("Thermal change", step)
                for metrics in result:
                    print(metrics)
                return
        raise RuntimeError("Cinema return test timed out")
    finally:
        if re.search(r"topResumedActivity=.*"+re.escape(PACKAGE)+"/", adb("shell", "dumpsys", "activity", "activities")):
            adb("shell", "input", "keyevent", "KEYCODE_HOME")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--power", action="store_true", help="Exercise QA power reductions")
    parser.add_argument("--sustained", action="store_true", help="Four playback cycles with five progress checks each")
    args = parser.parse_args()
    run(args.power, args.sustained)
