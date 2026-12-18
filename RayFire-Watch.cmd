@echo off
setlocal
set "build=%~dp0unity\Kvartal01.RayFireSpike\Build\Spike"
if not exist "%build%\spike.exe" goto missing
if not exist "%build%\rayfire-watch-ready.txt" goto missing
start "RayFire" "%build%\spike.exe" -kvFractureSpike -kvSpikeWatch -kvSpikeProviders rayfire -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "%build%\rayfire-watch.log"
exit /b %errorlevel%

:missing
echo Build the updated RayFire demo first with RayFire-Test.cmd.
pause
exit /b 1
