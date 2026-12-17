@echo off
setlocal
adb shell am start -W -n com.bombayblues.vr.qa/com.unity3d.player.UnityPlayerGameActivity
exit /b %errorlevel%
