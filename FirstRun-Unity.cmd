@echo off
rem U-00c. First-time setup for the Unity project. Forwards all arguments, e.g. FirstRun-Unity.cmd -Bench -Publish
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\unity-project\First-Run.ps1" %*
set "rc=%ERRORLEVEL%"
echo.
pause
exit /b %rc%
