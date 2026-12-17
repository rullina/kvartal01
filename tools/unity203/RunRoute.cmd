@echo off
powershell.exe -NoProfile -File "%~dp0RunRoute.ps1" %*
set "result=%errorlevel%"
pause
exit /b %result%
