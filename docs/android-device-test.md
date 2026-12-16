# Android phone test on Windows

Use a fresh checkout of the commit under test. A separate checkout protects unsaved Unity work and isolates generated assets. Open the project only if you need to finish first-time Unity licensing or package setup. Close its editor before batch mode.

1. Install Unity 6000.6.8f1 with Android Build Support, SDK, NDK and OpenJDK, plus Git for Windows and Python 3. Check that Python runs as `python` in Git Bash.
2. Connect the phone by USB. Enable USB debugging and accept the authorization prompt for this PC. Use one authorized device or set ANDROID_SERIAL explicitly. Keep the phone unlocked.
3. From the repository root in PowerShell, run `.\unity\Tools\test_android.cmd`. It builds a development APK using `com.bombayblues.vr.qa` so the regular package is preserved. If this QA package is already present, the test updates that package in place. Never uninstall an existing app to work around a signature conflict without the owner's approval.

For nonstandard Git installations, run these commands in Git Bash instead. Set UNITY to the path to Unity.exe if the editor lives outside the standard Hub directory.

```bash
cd unity
TESTS=1 CARDBOARDXR_DEVELOPMENT=1 CARDBOARDXR_BUNDLE_ID=com.bombayblues.vr.qa bash Tools/build_android_windows.sh
```

## What to check

The script obtains hand models, runs EditMode tests, builds the APK, installs it, checks activity startup, and watches the app process for 32 seconds. Read the current run's tests.xml, tests.log, build.log, install.log, launch.log and runtime.log under %TEMP%\bombayblues. Save each run separately before retrying. Later stages may leave old logs behind if an earlier gate fails.

The APK is at `unity/Builds/BombayBlues.apk`. Keep builds, diagnostic logs and personal screenshots out of version control. Do not distribute a QA build.

Confirm both eyes, recentering, scene transitions, sound, headset fit and tracking on hardware. Test hand loss, camera denial, controller reconnect, app resume and a 20-minute thermal run. Record only measured values. A surviving process does not prove comfort or frame rate. Multiplayer and shared cinema require two clients.

## Scope

This test runs the source in this checkout. The archived standalone projects have their own Unity settings. Never copy their Assets or ProjectSettings wholesale into the active project.
