@echo off
setlocal
cd /d "%~dp0.." || exit /b 1
set "BASH_EXE=%ProgramFiles%\Git\bin\bash.exe"
if not exist "%BASH_EXE%" set "BASH_EXE=%LOCALAPPDATA%\Programs\Git\bin\bash.exe"
if not exist "%BASH_EXE%" (
  echo Use Git Bash from the unity folder. See docs/android-device-test.md.
  exit /b 1
)
set "TESTS=1"
set "CARDBOARDXR_DEVELOPMENT=1"
set "CARDBOARDXR_BUNDLE_ID=com.bombayblues.vr.qa"
"%BASH_EXE%" Tools/build_android_windows.sh
set "RESULT=%ERRORLEVEL%"
echo Device test exit code %RESULT%. Logs in %TEMP%\bombayblues
exit /b %RESULT%
