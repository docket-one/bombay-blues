"""Check a running qaPad session without storing logs or accessing media."""
import re
import time
from monitor_android import PACKAGE, adb

STEPS = (
    "[Shell] Gamepad connected: True",
    "[Shell] Experience:",
    "[Quick] Opened",
    "[PadQA] Quick Back stayed in Cinema",
    "[PadQA] ScreenSnap Back stayed in Cinema",
    "[Shell] Back home",
    "[Shell] Gamepad connected: False",
    "[PadQA] Returned Home and disconnected",
)


def check(log):
    if "[Cinema] Preparing video" in log:
        raise RuntimeError("Unexpected playback during controller test")
    if re.search(r"FATAL EXCEPTION|\w+Exception:|\[PadQA\].*(?:failed|Requires)", log):
        raise RuntimeError("App or QA error. Inspect the QA process log.")
    if STEPS[-1] not in log:
        return False
    if not re.search(r"\[Cinema\] [1-9]\d* videos", log):
        raise RuntimeError("No playable Cinema library confirmed")
    pos = 0
    for step in STEPS:
        pos = log.find(step, pos)
        if pos < 0:
            raise RuntimeError(f"Missing or out-of-order event {step}")
        pos += len(step)
    active, _, after = log.partition(STEPS[-2])
    camera = "[Hands] Phone camera open:"
    if camera in active.partition(STEPS[0])[2]:
        raise RuntimeError("Hand camera reopened in controller mode")
    if "[Gaze] Clicked" in after.partition("[PadQA] Idle Home checked")[0]:
        raise RuntimeError("Stationary gaze clicked after disconnect")
    return camera in after and "[Hands] Detector:" in after and "[PadQA] Idle Home checked" in after


if __name__ == "__main__":
    pid = adb("shell", "pidof", PACKAGE).strip()
    if not pid.isdigit():
        raise RuntimeError("Expected a single running QA process")
    for _ in range(30):
        log = adb("logcat", "-d", "--pid=" + pid, "-s", "Unity:I", "AndroidRuntime:E")
        if check(log):
            print("PASS Virtual gamepad, panel dismissal, no playback, Home, disconnect and hand model recovery")
            break
        time.sleep(1.5)
    else:
        raise RuntimeError("Incomplete qaPad run")
