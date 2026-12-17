"""Check the installed Bombay Blues launcher and exact build, without changing phone data."""
import argparse
import hashlib
from pathlib import Path
import re
from monitor_android import PACKAGE, adb


def launchers():
    data = adb("shell", "cmd", "package", "query-activities", "--brief", "-a",
               "android.intent.action.MAIN", "-c", "android.intent.category.LAUNCHER")
    return sorted(re.findall(r"^\s*(com\.bombayblues\.[\w.]+/[\w.$]+)\s*$", data, re.M))


def verify(apk, strict=False):
    expected = PACKAGE + "/com.unity3d.player.UnityPlayerGameActivity"
    entries = launchers()
    if expected not in entries:
        raise RuntimeError(f"QA is not launchable. Found {entries}")
    if entries != [expected]:
        message = f"Ambiguous Bombay Blues launchers: {entries}"
        if strict:
            raise RuntimeError(message)
        print("WARNING", message)
    paths = adb("shell", "pm", "path", PACKAGE).splitlines()
    if len(paths) != 1 or not paths[0].startswith("package:") or not paths[0].endswith("/base.apk"):
        raise RuntimeError("Expected one installed QA base APK")
    path = paths[0][8:]
    if not re.fullmatch(r"/data/app/[a-zA-Z0-9/_.=~+-]+", path):
        raise RuntimeError("Unexpected package path")
    digest = hashlib.sha256()
    with apk.open("rb") as source:
        for block in iter(lambda: source.read(1024*1024), b""):
            digest.update(block)
    actual = adb("shell", "sha256sum", path).split()[0]
    if actual != digest.hexdigest():
        raise RuntimeError(f"QA build has changed. Phone {actual}, local {digest.hexdigest()}")
    print("Verified", expected, actual)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--only", action="store_true", help="require one Bombay Blues launcher")
    parser.add_argument("--apk", type=Path, default=Path(__file__).resolve().parents[1]/"Builds/BombayBlues.apk")
    args = parser.parse_args()
    verify(args.apk, args.only)
