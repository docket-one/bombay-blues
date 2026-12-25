"""Read-only Android QA monitor. Writes numeric samples and hardware capabilities only."""
import argparse
import csv
import json
from pathlib import Path
import re
import subprocess
import threading
import time

PACKAGE = "com.bombayblues.vr.qa"


def adb(*args):
    return subprocess.check_output(["adb", *args], timeout=15, encoding="utf8", errors="replace")


def match(pattern, data):
    found = re.search(pattern, data, re.M)
    return found.group(1) if found else ""


def inventory():
    """Only retain allowlisted device properties. Never persist serials or raw dumps."""
    keys = ("ro.product.manufacturer", "ro.product.model", "ro.soc.model",
            "ro.build.version.release", "ro.build.version.sdk")
    result = {key: adb("shell", "getprop", key).strip() for key in keys}
    memory = adb("shell", "head", "-3", "/proc/meminfo")
    for key in ("MemTotal", "MemAvailable"):
        result[key + "_kib"] = match(key + r":\s+(\d+)", memory)
    display = adb("shell", "dumpsys", "display")
    primary = match(r"mBaseDisplayInfo=(.*displayId 0,.*)", display)
    result["resolution"] = match(r"real (\d+ x \d+)", primary)
    result["physical_modes_hz"] = sorted({round(float(hz), 2)
                                          for hz in re.findall(r"fps=([\d.]+)", primary)})
    surface = adb("shell", "dumpsys", "SurfaceFlinger")
    result["gles"] = match(r"^\s*GLES:\s*([^\n]+)", surface).strip()
    result["astc_ldr_advertised"] = "GL_KHR_texture_compression_astc_ldr" in surface
    features = adb("shell", "pm", "list", "features")
    result["features"] = sorted(re.findall(
        r"^feature:android\.hardware\.((?:sensor|camera|vulkan)\.[\w.=]+)$", features, re.M))
    result["perfetto"] = bool(adb("shell", "command -v perfetto || true").strip())
    return result


def temperature(heat, kind):
    # Prefer current HAL readings. Where there are several CPU or GPU sensors, report peak.
    current = heat.split("Current temperatures from HAL:")[-1]
    values = re.findall(r"Temperature\{mValue=(-?[\d.]+), mType=" + str(kind) + ",", current)
    return max(map(float, values), default="")


def sample(pid):
    info = adb("shell", "dumpsys", "meminfo", "--local", "-s", pid)
    heat = adb("shell", "dumpsys", "thermalservice")
    battery = adb("shell", "dumpsys", "battery")
    activity = adb("shell", "dumpsys", "activity", "activities")
    if adb("shell", "pidof", "-s", PACKAGE).strip() != pid:
        raise RuntimeError("QA restarted")
    return {
        "foreground": bool(re.search(r"(?:topResumedActivity|mResumedActivity).*" +
                                     re.escape(PACKAGE) + "/", activity)),
        "pss_kb": match(r"TOTAL PSS:\s+(\d+)", info),
        "rss_kb": match(r"TOTAL RSS:\s+(\d+)", info),
        "thermal": match(r"Thermal Status:\s*(\d+)", heat),
        "skin_C": temperature(heat, 3), "battery_C": temperature(heat, 2),
        "cpu_max_C": temperature(heat, 0), "gpu_max_C": temperature(heat, 1),
        "level_pct": match(r"level:\s*(\d+)", battery),
        "charge_uah": match(r"^\s*Charge counter:\s*(\d+)", battery),
        "powered": any(value == "true" for value in re.findall(r"powered:\s*(true|false)", battery))
                   if "powered:" in battery else "",
        "usb": match(r"USB powered:\s*(\w+)", battery),
    }


# Keep the threadtime prefix for summarize_android.py. Exclude arbitrary log text,
# local video paths, microphone events and activity names from evidence files.
FRAME = re.compile(
    r"^(\d\d-\d\d \d\d:\d\d:\d\d\.\d+\s+(\d+)\s+\d+\s+I Unity\s*:\s*"
    r"\[Frames\] [\d.]+ fps \(target -?\d+\), worst [\d.]+ ms, [\d.]+% late, display \d+ Hz"
    r"(?:; typical cpu [\d.]+ ms: main [\d.]+, render [\d.]+, present wait [\d.]+, gpu [\d.]+)?)")


def record_frames(stream, pid, log):
    for line in stream:
        frame = FRAME.match(line)
        if frame and frame[2] == pid:
            print(frame[1], file=log, flush=True)


def monitor(directory, seconds, interval=30):
    pid = adb("shell", "pidof", "-s", PACKAGE).strip()
    if not pid.isdecimal():
        raise RuntimeError("Start the QA package first")
    directory.mkdir(parents=True, exist_ok=False)
    (directory / "device.json").write_text(json.dumps(inventory(), indent=2), encoding="utf8")
    with (directory / "samples.csv").open("w", newline="") as samples, (directory / "frames.log").open("w") as log:
        # Start from the device clock rather than including an old buffered frame.
        since = adb("shell", "date", "+%s.%3N").strip()
        command = ["adb", "logcat", "-v", "threadtime", "-T", since, "--pid", pid,
                   "-e", r"\[Frames\]", "-s", "Unity:I"]
        with subprocess.Popen(command, stdout=subprocess.PIPE, encoding="utf8", errors="replace") as process:
            reader = threading.Thread(target=record_frames, args=(process.stdout, pid, log))
            reader.start()
            try:
                start = time.monotonic()
                target = 0
                while True:
                    time.sleep(max(0, start + target - time.monotonic()))
                    if process.poll() is not None or not reader.is_alive():
                        raise RuntimeError("QA log stream ended")
                    row = sample(pid)
                    if target == 0:
                        writer = csv.DictWriter(samples, fieldnames=["elapsed_s", *row])
                        writer.writeheader()
                    writer.writerow({"elapsed_s": round(time.monotonic() - start, 2), **row})
                    samples.flush()
                    if target == seconds:
                        break
                    target = min(seconds, target + interval)
            finally:
                process.terminate()
                process.wait(timeout=5)
                reader.join()
    if not (directory / "frames.log").stat().st_size:
        print("No Unity frame records. This run cannot establish rendering performance.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--seconds", default=1200, type=int)
    parser.add_argument("--interval", default=30, type=int)
    args = parser.parse_args()
    if args.seconds < 0 or args.interval < 1:
        parser.error("Duration must be nonnegative and interval positive")
    monitor(args.directory, args.seconds, args.interval)
