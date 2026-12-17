@echo off
rem The capture report: every scene the app can open, six directions from the seat and what each scene
rem costs to draw, in one folder (reports\captures). Then, if a phone is attached, the QA build's
rem [FramePace] lines and a screenshot into the same folder.
rem   .\unity\Tools\capture_report.cmd              editor part, then the phone part
rem   .\unity\Tools\capture_report.cmd -skip-device editor part only
rem UNITY=/path/to/Unity.exe picks another editor. Close the project in the Editor first: batch mode
rem needs the project lock. Same shape and error handling as test_android.cmd.
setlocal enabledelayedexpansion
cd /d "%~dp0.." || exit /b 1
set "PROJECT=%CD%"
for %%I in ("%PROJECT%\..") do set "ROOT=%%~fI"
set "OUT=%ROOT%\reports\captures"
if not exist "%UNITY%" set "UNITY=C:\Program Files\Unity\Hub\Editor\6000.6.8f1\Editor\Unity.exe"
if not exist "%UNITY%" (
  echo ERROR: Unity 6000.6.8f1 not found. Set UNITY to the full path of Unity.exe.
  exit /b 1
)
if not exist "%OUT%" mkdir "%OUT%" || (echo ERROR: cannot create "%OUT%" & exit /b 1)

echo == capture report (editor, batch mode)
rem -quit covers a crash inside the method, where the exit code is then Unity's; on success the script
rem exits with its own code.
"%UNITY%" -batchmode -quit -projectPath "%PROJECT%" -executeMethod ProjectBootstrap.CaptureReport.Run -logFile "%OUT%\editor.log"
set "RESULT=%ERRORLEVEL%"
if not "%RESULT%"=="0" (
  echo ERROR: the editor part failed with exit code %RESULT%.
  findstr /C:"another Unity instance" "%OUT%\editor.log" >nul 2>nul && echo   The Editor has this project open. Close it, then run again.
  echo   Read the [Capture] lines in "%OUT%\editor.log".
  exit /b %RESULT%
)
if not exist "%OUT%\report.md" (
  echo ERROR: no report.md in "%OUT%". Read "%OUT%\editor.log".
  exit /b 1
)
echo.
type "%OUT%\report.md"

if /i "%~1"=="-skip-device" (
  echo.
  echo Phone part skipped ^(-skip-device^).
  goto done
)
call :device
set "RESULT=%ERRORLEVEL%"
if not "%RESULT%"=="0" (
  echo.
  echo Editor part is in: %OUT%
  exit /b %RESULT%
)

:done
echo.
echo Capture folder: %OUT%
echo Send this whole folder back: %OUT%
exit /b 0

:device
echo.
echo == phone part
set "ADB="
where adb >nul 2>nul && set "ADB=adb"
if not defined ADB (
  for %%I in ("%UNITY%") do if exist "%%~dpIData\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe" set "ADB=%%~dpIData\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
)
if not defined ADB (
  echo No adb found: skipping the phone part. Install Unity's Android SDK tools, or put platform-tools on PATH.
  exit /b 0
)
"%ADB%" start-server >nul 2>nul
set "SERIAL="
for /f "usebackq delims=" %%S in (`"%ADB%" get-serialno 2^>nul`) do set "SERIAL=%%S"
if not defined SERIAL goto nodevice
if /i "!SERIAL!"=="unknown" goto nodevice
set "STATE="
for /f "usebackq delims=" %%T in (`"%ADB%" get-state 2^>nul`) do set "STATE=%%T"
if /i not "!STATE!"=="device" (
  echo Phone !SERIAL! is !STATE!, not ready: skipping the phone part. Unlock it and accept the USB debugging prompt.
  exit /b 0
)
set "ANDROID_SERIAL=!SERIAL!"
echo Phone: !SERIAL!

set "BASH_EXE=%ProgramFiles%\Git\bin\bash.exe"
if not exist "%BASH_EXE%" set "BASH_EXE=%LOCALAPPDATA%\Programs\Git\bin\bash.exe"
if not exist "%BASH_EXE%" (
  echo Git Bash not found: cannot run Tools/build_android_windows.sh. Install Git for Windows. Skipping the phone part.
  exit /b 0
)
rem The existing build path, not a second one: it builds the QA APK, installs it, launches it and
rem watches it for 32 seconds. Tests are off: this run is about how it looks and how it paces.
if not defined TESTS set "TESTS=0"
set "CARDBOARDXR_DEVELOPMENT=1"
set "CARDBOARDXR_BUNDLE_ID=com.bombayblues.vr.qa"
"%BASH_EXE%" Tools/build_android_windows.sh
if errorlevel 1 (
  echo ERROR: the phone build, install or launch failed. See %TEMP%\bombayblues.
  exit /b 1
)

set "PHONE=%OUT%\device"
if not exist "%PHONE%" mkdir "%PHONE%"
set "PKG=com.bombayblues.vr.qa"
"%ADB%" exec-out screencap -p > "%PHONE%\screen.png"
if exist "%PHONE%\screen.png" for %%F in ("%PHONE%\screen.png") do if %%~zF==0 echo WARNING: no screenshot written. Unlock the phone and run again.
set "PID="
for /f "tokens=1 delims= " %%P in ('"%ADB%" shell pidof %PKG% 2^>nul') do set "PID=%%P"
if defined PID (
  "%ADB%" logcat -d --pid=!PID! -s Unity:V AndroidRuntime:E > "%PHONE%\logcat.txt" 2>nul
) else (
  echo WARNING: %PKG% is not running. Taking the whole log buffer instead.
  "%ADB%" logcat -d -s Unity:V AndroidRuntime:E > "%PHONE%\logcat.txt" 2>nul
)
findstr /C:"[FramePace]" "%PHONE%\logcat.txt" > "%PHONE%\framepace.txt"
set "LINES=0"
for /f %%C in ('type "%PHONE%\framepace.txt" ^| find /c /v ""') do set "LINES=%%C"
echo [FramePace] lines: !LINES!
if "!LINES!"=="0" echo   None yet: PerformanceLog writes one every 5 s. Leave the app up a little longer and run the phone part again.
if exist "%TEMP%\bombayblues" copy /y "%TEMP%\bombayblues\*.log" "%PHONE%" >nul 2>nul
exit /b 0

:nodevice
echo No phone attached: skipping the phone part. Connect one authorized phone and run again.
exit /b 0
