@echo off
setlocal
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Start-RayFireCar.ps1" %*
if errorlevel 1 (
    echo.
    echo Build or launch failed. See the message above.
    pause
    exit /b 1
)
exit /b 0
