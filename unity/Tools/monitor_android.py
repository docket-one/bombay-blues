"""Sample a running QA process without changing Android settings or clearing logcat."""
import argparse
import csv
from pathlib import Path
import re
import subprocess
import time

PACKAGE = "com.bombayblues.vr.qa"


def adb(*args):
    return subprocess.check_output(["adb", *args], timeout=15, encoding="utf8", errors="replace")


def match(pattern, data):
    found = re.search(pattern, data, re.M)
    return found.group(1) if found else ""


def monitor(directory, seconds):
    pid = adb("shell", "pidof", "-s", PACKAGE).strip()
    if not pid.isdecimal():
        raise RuntimeError("Start the QA package first")
    directory.mkdir(parents=True, exist_ok=False)
    with (directory / "samples.csv").open("w", newline="") as samples, (directory / "frames.log").open("w") as log:
        writer = csv.writer(samples)
        writer.writerow(["elapsed_s", "foreground", "pss_kb", "thermal", "skin_C", "battery_C", "level_pct", "usb"])
        # Stream new records so long runs don't lose the beginning when logcat wraps.
        process = subprocess.Popen(["adb", "logcat", "-T", "1", "--pid", pid, "-s", "Unity:V", "AndroidRuntime:E"], stdout=log)
        try:
            start = time.monotonic()
            target = 0
            while True:
                time.sleep(max(0, start + target - time.monotonic()))
                if process.poll() is not None or adb("shell", "pidof", "-s", PACKAGE).strip() != pid:
                    raise RuntimeError("Log stream ended or QA restarted")
                info = adb("shell", "dumpsys", "meminfo", pid)
                heat = adb("shell", "dumpsys", "thermalservice")
                battery = adb("shell", "dumpsys", "battery")
                activity = adb("shell", "dumpsys", "activity", "activities")
                writer.writerow([
                    round(time.monotonic() - start, 2),
                    bool(re.search(r"(?:topResumedActivity|mResumedActivity).*" + re.escape(PACKAGE) + r"/", activity)),
                    match(r"TOTAL PSS:\s+(\d+)", info),
                    match(r"Thermal Status:\s*(\d+)", heat),
                    match(r"mValue=([\d.]+), mType=3, mName=skin", heat),
                    match(r"mValue=([\d.]+), mType=2, mName=battery", heat),
                    match(r"level:\s*(\d+)", battery),
                    match(r"USB powered:\s*(\w+)", battery)])
                samples.flush()
                if target == seconds:
                    break
                target = min(seconds, target + 30)
        finally:
            process.terminate()
            process.wait(timeout=5)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--seconds", default=1200, type=int)
    args = parser.parse_args()
    if args.seconds < 0:
        parser.error("Duration cannot be negative")
    monitor(args.directory, args.seconds)
