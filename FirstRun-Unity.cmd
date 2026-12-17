@echo off
rem Zapusk pervogo zapuska Unity-proekta (zadacha U-00c). Parametry peredayutsya dalshe: FirstRun-Unity.cmd -Bench -Publish
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\unity-project\First-Run.ps1" %*
set "rc=%ERRORLEVEL%"
echo.
pause
exit /b %rc%
