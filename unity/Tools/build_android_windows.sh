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
LOGS="${TEMP:-/tmp}/bombayblues"
mkdir -p "$LOGS"
cd "$P" || exit 1
# Only an Editor open on this project holds its lock (Unity Hub's CLI helper is also called unity.exe,
# and editors on other worktrees don't block this one).
if PROJ="$P" powershell -NoProfile -Command "\$p = \$env:PROJ.Replace('\\','/').TrimEnd('/').ToLower(); if (Get-CimInstance Win32_Process -Filter \"Name='Unity.exe'\" | Where-Object { \$_.ExecutablePath -like '*\\Editor\\Unity.exe' -and \$_.CommandLine -and \$_.CommandLine.Replace('\\','/').ToLower() -match ('-projectpath\\s+\"?' + [regex]::Escape(\$p) + '\"?(\\s|\$)') }) { exit 0 } else { exit 1 }"; then
  echo "The Unity Editor has this project open; close it first"; exit 1
fi

if [ "${TESTS:-0}" = "1" ]; then
  echo "== EditMode tests"
  rm -f "$LOGS/tests.xml"
  "$U" -batchmode -projectPath "$P" -runTests -testPlatform EditMode -testResults "$LOGS/tests.xml" -logFile "$LOGS/tests.log"
  [ -f "$LOGS/tests.xml" ] || { grep -E "error CS|Exception" "$LOGS/tests.log" | head -20; exit 1; }
  grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' "$LOGS/tests.xml" | head -1
fi

bash Tools/fetch_models.sh || { echo "Couldn't fetch the models"; exit 1; }

echo "== build"
rm -f "$LOGS/build.log"
"$U" -batchmode -projectPath "$P" -buildTarget Android -executeMethod ProjectBootstrap.StereoBuilder.BuildAndroid -logFile "$LOGS/build.log"
grep -E "\[Build\]|error CS|[Ll]icen[cs]e" "$LOGS/build.log" | head -20
grep -q "Build Succeeded" "$LOGS/build.log" || { echo "Build failed; full log: $LOGS/build.log"; exit 1; }

echo "== install"
adb start-server >/dev/null 2>&1
adb shell am force-stop "$PKG"
INSTALL=$(adb install -r Builds/BombayBlues.apk 2>&1 | tail -1)
echo "$INSTALL"
case "$INSTALL" in *Success*) ;; *) echo "Install failed; not launching."; exit 1 ;; esac
adb logcat -c
adb shell am start -W -n "$PKG/com.unity3d.player.UnityPlayerGameActivity" "$@" | grep -E "Status|LaunchState"
sleep 32
adb logcat -d -s Unity:V AndroidRuntime:E | grep -E "\[Shell\]|\[Launcher\]|\[Escape\]|\[SkylinePop\]|\[Cinema\]|\[Media\]|\[BBIcons\]|\[BBArt\]|\[Home\]|\[Cursor\]|\[Palm\]|\[Toast\]|\[Quick\]|\[Branding\]|\[Demos\]|\[AR\]|\[Pose\]|\[Hands\]|\[Pinch\]|\[Perf\]|\[Frames\]|\[Hitch\]|\[Stereo\] (Head|Preferred)|Exception|FATAL" | grep -v AssetPackManager | cut -c1-300 | head -40
echo "== display votes"
adb shell dumpsys display 2>/dev/null | grep -A14 "mVotesByDisplay" | grep -E "PRIORITY" | cut -c1-160 | head -10
echo "== temperatures"
adb shell dumpsys thermalservice 2>/dev/null | sed -n '/Current temperatures from HAL:/,/Current cooling/p' | grep -oE "mValue=[0-9.]+, mType=[0-9]+, mName=[A-Za-z_-]+" | grep -iE "skin|battery|cpu|gpu" | head -8
