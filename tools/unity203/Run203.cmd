@echo off
powershell.exe -NoProfile -File "%~dp0Run203.ps1" %*
set "result=%errorlevel%"
pause
exit /b %result%
