@echo off
setlocal
set "dir=%~dp0unity\Kvartal01.RayFireSpike\Build\RayFireCar"
if not exist "%dir%\rayfire-car.txt" goto missing
if not exist "%dir%\RayFireCar.exe" goto missing
start "" /D "%dir%" "%dir%\RayFireCar.exe" -force-d3d11 -logFile "%dir%\RayFireCar-player.log" -screen-fullscreen 0 -screen-width 1280 -screen-height 720
exit /b %ERRORLEVEL%
:missing
echo Build first: FirstRun-Unity.cmd -CarDemo
pause
exit /b 1
