@echo off
call "%~dp0Start-RayFireCar.cmd" -Check %*
if errorlevel 1 exit /b 1
pause
