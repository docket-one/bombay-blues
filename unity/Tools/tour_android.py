"""Run the development-only QA tour. Save only foreground app views outside the repo."""
import argparse
import re
import subprocess
import time
from pathlib import Path

from monitor_android import PACKAGE, adb, sample
import json


def focused():
    window = adb("shell", "dumpsys", "window", "displays")
    focus = next((row for row in window.splitlines() if "mCurrentFocus=" in row), "")
    return PACKAGE + "/" in focus


def capture(path):
    if not focused():
        print("No QA window in focus. Skipping", path.name, flush=True)
        return False
    data = subprocess.check_output(["adb", "exec-out", "screencap", "-p"], timeout=12)
    if not data.startswith(b"\x89PNG"):
        raise RuntimeError("Screenshot failed")
    if not focused():
        return False
    path.write_bytes(data)
    return True


def tour(directory):
    directory.mkdir(parents=True, exist_ok=False)
    adb("shell", "am", "force-stop", PACKAGE)
    print(adb("shell", "am", "start", "-W", "-n", PACKAGE + "/com.unity3d.player.UnityPlayerGameActivity",
              "--ei", "qaTour", "1", "--ei", "qaTripod", "1"), flush=True)
    pid = adb("shell", "pidof", "-s", PACKAGE).strip()
    if not pid.isdecimal():
        raise RuntimeError("Missing QA process")
    seen = set()
    readings = {}
    def record(name):
        if not capture(directory / (name + ".png")):
            raise RuntimeError("Capture lost focus. Stopping without reopening the app.")
        seen.add(name)
        readings[name] = sample(pid)
        (directory / "measurements.json").write_text(json.dumps(readings, indent=2), encoding="utf8")

    deadline = time.monotonic() + 480
    while time.monotonic() < deadline:
        if adb("shell", "pidof", "-s", PACKAGE).strip() != pid:
            raise RuntimeError("QA exited or restarted")
        log = adb("logcat", "-d", "--pid", pid, "-s", "Unity:V", "AndroidRuntime:E")
        # Keep private file paths, picker activity and arbitrary application output out of evidence.
        lines = (line for line in log.splitlines() if re.search(
            r"\[(Tour|Frames|Hitch)\]|\[Cinema\] Decoder|FATAL EXCEPTION|\w+Exception:", line))
        (directory / "tour.log").write_text("\n".join(lines), encoding="utf8")
        if re.search(r"FATAL EXCEPTION|\w+Exception:|\[Tour\] (Entry|Home) failed", log):
            raise RuntimeError("Inspect tour.log")
        if "[Launcher] Opened" in log and "home" not in seen:
            time.sleep(1)
            record("home")
        for name in re.findall(r"\[Tour\] View ([a-z0-9-]+)", log):
            if name not in seen:
                print("Visited", name, flush=True)
                record(name)
        if "[Tour] Complete" in log:
            if not {"home", "cinema", "cinema-film"}.issubset(seen):
                raise RuntimeError("Missing Home, library or bundled movie evidence")
            print("Visits", len(seen), "captures", len(list(directory.glob("*.png"))))
            return
        time.sleep(.6)
    raise TimeoutError("Tour did not finish")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    tour(parser.parse_args().directory)
