@echo off
setlocal
python -B "%~dp0verify_qa.py" || exit /b 1
adb shell am start -W -n com.bombayblues.vr.qa/com.unity3d.player.UnityPlayerGameActivity
exit /b %errorlevel%
