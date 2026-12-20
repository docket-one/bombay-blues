"""Play the QA bundled film twice. No recording, screenshot, consent or personal media."""
import argparse
from pathlib import Path
import re
import time

from monitor_android import PACKAGE, adb, sample
from verify_qa import verify


def analyze(log, power=False):
    if re.search(r"FATAL EXCEPTION|Fatal signal|\b\w*Exception:|\[Snap\] (Saved|Rendered)|"
                 r"\[ReturnQA\] (Unexpected|Cinema unavailable)|\[Tour\] Entry failed", log):
        raise RuntimeError("Unexpected failure or capture activity during Cinema QA")
    if "[ReturnQA] Complete" not in log:
        return None
    exits = re.findall(r"\[ReturnQA\] run=(\d+) home=True exitMs=([\d.]+) snapBusy=False", log)
    if [run for run, _ in exits] != ["1", "2"]:
        raise RuntimeError("Both idle-recorder Home transitions are required")
    runs = log.split("[Demos] Entering cinema:")[1:]
    if len(runs) != 2:
        raise RuntimeError("Expected two Cinema launches")
    if power and "[Thermal] Applied fps=30" not in log:
        raise RuntimeError("Missing thermal reduction")
    results = []
    for (run, total), section in zip(exits, runs):
        section = section.split("[ReturnQA] run=")[0]
        playing, sep, leaving = section.partition("[Demos] Exit requested app=cinema")
        size = re.search(r"\[Cinema\] Decoder (\d+x\d+)", playing)
        covered = re.search(r"\[Demos\] Transition coveredMs=([\d.]+) budget=(\d+)", leaving)
        if not sep or not size or not covered or "[ReturnQA] advancing=True" not in playing:
            raise RuntimeError("Missing decoder progress or transition measurements")
        results.append(dict(run=int(run), decoder=size[1], covered_ms=float(covered[1]),
                            exit_ms=float(total), budget=int(covered[2]),
                            resumed="[Demos] Resumed Home" in leaving))
    return results


def run(power):
    verify(Path(__file__).resolve().parents[1]/"Builds/BombayBlues.apk", strict=True)
    services = adb("shell", "dumpsys", "activity", "services", PACKAGE)
    if re.search(r"ServiceRecord.*(BBProjection|BBSnapSound)", services):
        raise RuntimeError("Capture active")
    if not re.search(r"Thermal Status:\s*[01]\b", adb("shell", "dumpsys", "thermalservice")):
        raise RuntimeError("Phone not cool enough to start")
    adb("shell", "am", "start", "-W", "-S", "-n",
        PACKAGE+"/com.unity3d.player.UnityPlayerGameActivity",
        "--ei", "dof", "3", "--ei", "qaCinemaReturn", "1", "--ei", "qaPower", str(int(power)))
    pid = adb("shell", "pidof", "-s", PACKAGE).strip()
    if not pid.isdecimal():
        raise RuntimeError("No QA player")
    start = time.monotonic()
    try:
        while time.monotonic()-start < 75:
            time.sleep(3)
            row = sample(pid)
            print(round(time.monotonic()-start, 1), "seconds",
                  {k:row[k] for k in ("thermal","skin_C","battery_C","pss_kb","foreground")}, flush=True)
            if not row["foreground"] or int(row["thermal"]) >= 3:
                raise RuntimeError("Lost foreground or severe thermal pressure")
            log = adb("logcat", "-d", "--pid="+pid, "-s", "Unity:I", "AndroidRuntime:E", "libc:F")
            result = analyze(log, power)
            if result:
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
    run(parser.parse_args().power)
