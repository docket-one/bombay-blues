#!/usr/bin/env bash
# Windows (Git Bash) version of build_and_run.sh: builds the Android app in batch mode, installs it
# on the phone, launches it and prints ~30 s of tagged logs, refresh-rate votes and temperatures.
# Extra arguments go to `am start` as launch options, e.g.:
#   bash Tools/build_android_windows.sh --ei dof 3 --ei mono 1
# TESTS=1 runs the EditMode tests first. UNITY=/path/to/Unity.exe picks another editor.
# Close the project in the Editor first (batch mode needs the project lock).
set -u
export MSYS_NO_PATHCONV=1
P="$(cd "$(dirname "$0")/.." && pwd -W)"
U="${UNITY:-C:/Program Files/Unity/Hub/Editor/6000.6.8f1/Editor/Unity.exe}"
PKG="${CARDBOARDXR_BUNDLE_ID:-com.bombayblues.vr}"
# Unity and Python need native paths even when Git Bash maps TEMP to /tmp.
LOGS="$(cygpath -m "${TEMP:-/tmp}")/bombayblues"
mkdir -p "$LOGS" || exit 1
fail() { echo "ERROR: $*" >&2; exit 1; }
[ -f "$U" ] || fail "Unity.exe missing. Set UNITY to the full Editor path."
if ! command -v adb >/dev/null; then
  export PATH="$(dirname "$U")/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools:$PATH"
fi
command -v adb >/dev/null || fail "ADB missing. Install Unity Android SDK tools or add platform-tools to PATH."
adb start-server >/dev/null || fail "Could not start ADB"
serial=$(adb get-serialno | tr -d '\r')
[ -n "$serial" ] && [ "$serial" != unknown ] || fail "Connect one authorized device or set ANDROID_SERIAL"
export ANDROID_SERIAL="$serial"
[ "$(adb get-state | tr -d '\r')" = device ] || fail "Device unavailable"
echo "Device: $(adb shell getprop ro.product.model)"
cd "$P" || exit 1
# Only an Editor open on this project holds its lock (Unity Hub's CLI helper is also called unity.exe,
# and editors on other worktrees don't block this one).
if PROJ="$P" powershell -NoProfile -Command "\$p = \$env:PROJ.Replace('\\','/').TrimEnd('/').ToLower(); if (Get-CimInstance Win32_Process -Filter \"Name='Unity.exe'\" | Where-Object { \$_.ExecutablePath -like '*\\Editor\\Unity.exe' -and \$_.CommandLine -and \$_.CommandLine.Replace('\\','/').ToLower() -match ('-projectpath\\s+\"?' + [regex]::Escape(\$p) + '\"?(\\s|\$)') }) { exit 0 } else { exit 1 }"; then
  echo "The Unity Editor has this project open; close it first"; exit 1
fi

# Translate mktemp paths for native curl and Python.
env -u MSYS_NO_PATHCONV bash Tools/fetch_models.sh || fail "Could not fetch hand models"
if [ "${TESTS:-0}" = "1" ]; then
  echo "== EditMode tests"
  rm -f "$LOGS/tests.xml" || fail "Cannot reset test report"
  "$U" -batchmode -projectPath "$P" -buildTarget Android -runTests -testPlatform EditMode -testResults "$LOGS/tests.xml" -logFile "$LOGS/tests.log" || fail "EditMode run failed. See $LOGS/tests.log"
  [ -f "$LOGS/tests.xml" ] || { grep -E "error CS|Exception" "$LOGS/tests.log" | head -20; exit 1; }
  python -I - "$LOGS/tests.xml" <<'PY' || fail "EditMode test gate failed"
import sys, xml.etree.ElementTree as ET
r = ET.parse(sys.argv[1]).getroot()
n = int(r.get("passed", "0"))
print("EditMode", r.get("result"), n, "passed,", r.get("failed"), "failed,", r.get("skipped"), "skipped")
if r.tag != "test-run" or r.get("result") != "Passed" or n < 1 or r.get("failed") != "0":
    sys.exit(1)
PY
fi

python -B ../tools/store/store.py configure || fail "Store configuration failed (Python 3.11+ and cryptography required)"
echo "== build"
rm -f "$LOGS/build.log" || fail "Cannot reset log"
"$U" -batchmode -projectPath "$P" -buildTarget Android -executeMethod ProjectBootstrap.StereoBuilder.BuildAndroid -logFile "$LOGS/build.log" || fail "Unity build failed. See $LOGS/build.log"
grep -Eiq '\[Build\] (Development build|Build) Succeeded:' "$LOGS/build.log" || fail "Missing success marker in $LOGS/build.log"
[ -s Builds/BombayBlues.apk ] || fail "No APK produced"
python -B ../tools/store/store.py publish || fail "Could not publish QA content"
python -B ../tools/store/verify_export.py || fail "The APK or its published content failed verification"
echo "For USB downloads run tools/store/qa_origin.ps1 from the repository root."

echo "== install"
# Updating a foreground GameActivity can recreate it before the explicit cold start.
adb shell am force-stop "$PKG" || fail "Cannot stop package before update"
adb install -r Builds/BombayBlues.apk >"$LOGS/install.log" 2>&1 || { cat "$LOGS/install.log"; fail "Install failed. Existing app data retained."; }
grep -q '^Success' "$LOGS/install.log" || fail "Check $LOGS/install.log"
if [ "$PKG" = "com.bombayblues.vr.qa" ]; then
  python -B Tools/verify_qa.py || fail "QA installed package does not match the APK"
fi
adb shell am force-stop "$PKG" || fail "Cannot restart package"
adb shell am start -W -n "$PKG/com.unity3d.player.UnityPlayerGameActivity" "$@" >"$LOGS/launch.log" 2>&1 || fail "Cannot launch"
cat "$LOGS/launch.log"
grep -q '^Status: ok' "$LOGS/launch.log" || fail "Launch status is not OK"
app_pid() { adb shell pidof "$PKG" | tr -d '\r' | awk '{print $1}'; }
pid=$(app_pid)
[[ "$pid" =~ ^[0-9]+$ ]] || fail "No running process after launch"
sleep 32
adb logcat -d --pid="$pid" -s Unity:V AndroidRuntime:E >"$LOGS/runtime.log" || fail "No access to device logs"
[ "$(app_pid)" = "$pid" ] || fail "App exited or restarted during smoke test"
if grep -Ei 'FATAL EXCEPTION|Unhandled Exception|[A-Za-z]+Exception:' "$LOGS/runtime.log"; then
  fail "Runtime errors found in $LOGS/runtime.log"
fi
echo "32-second process check passed. Inspect $LOGS/runtime.log and verify both eyes manually."
echo "== display votes"
adb shell dumpsys display 2>/dev/null | grep -A14 "mVotesByDisplay" | grep -E "PRIORITY" | cut -c1-160 | head -10
echo "== temperatures"
adb shell dumpsys thermalservice 2>/dev/null | sed -n '/Current temperatures from HAL:/,/Current cooling/p' | grep -oE "mValue=[0-9.]+, mType=[0-9]+, mName=[A-Za-z_-]+" | grep -iE "skin|battery|cpu|gpu" | head -8

exit 0
