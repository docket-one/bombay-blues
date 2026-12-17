"""Run the development-only QA tour. Save only foreground app views outside the repo."""
import argparse
import re
import subprocess
import time
from pathlib import Path

from monitor_android import PACKAGE, adb


def capture(path):
    window = adb("shell", "dumpsys", "window", "displays")
    focus = next((row for row in window.splitlines() if "mCurrentFocus=" in row), "")
    if PACKAGE + "/" not in focus:
        print("No QA window in focus. Skipping", path.name, flush=True)
        return False
    data = subprocess.check_output(["adb", "exec-out", "screencap", "-p"], timeout=12)
    if not data.startswith(b"\x89PNG"):
        raise RuntimeError("Screenshot failed")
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
    deadline = time.monotonic() + 480
    while time.monotonic() < deadline:
        if adb("shell", "pidof", "-s", PACKAGE).strip() != pid:
            raise RuntimeError("QA exited or restarted")
        log = adb("logcat", "-d", "--pid", pid, "-s", "Unity:V", "AndroidRuntime:E")
        (directory / "tour.log").write_text(log, encoding="utf8")
        if re.search(r"FATAL EXCEPTION|\w+Exception:|\[Tour\] (Entry|Home) failed", log):
            raise RuntimeError("Inspect tour.log")
        if "[Launcher] Opened" in log and "home" not in seen:
            time.sleep(1)
            if capture(directory / "home.png"):
                seen.add("home")
        for name in re.findall(r"\[Tour\] View ([a-z0-9-]+)", log):
            if name not in seen:
                seen.add(name)
                print("Visited", name, flush=True)
                capture(directory / (name + ".png"))
        if "[Tour] Complete" in log:
            print("Visits", len(seen), "captures", len(list(directory.glob("*.png"))))
            return
        time.sleep(.6)
    raise TimeoutError("Tour did not finish")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    tour(parser.parse_args().directory)
