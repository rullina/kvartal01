@echo off
setlocal EnableExtensions DisableDelayedExpansion

:menu
echo(
echo Kvartal 01 - standalone demos
echo   1. Courtyard - bench, materials and light
echo   2. Niva - driving range
echo   0. Exit
"%SystemRoot%\System32\choice.exe" /C 120 /N /M "Select [1, 2, 0]: "
if errorlevel 4 goto choice_failed
if errorlevel 3 goto done
if errorlevel 2 goto niva
if errorlevel 1 goto courtyard
goto done

:courtyard
if not exist "%~dp0Courtyard\Courtyard.exe" goto missing_courtyard
pushd "%~dp0Courtyard" || goto missing_courtyard
start "" /wait ".\Courtyard.exe"
goto player_closed

:niva
if not exist "%~dp0Niva\NivaPilot.exe" goto missing_niva
pushd "%~dp0Niva" || goto missing_niva
start "" /wait ".\NivaPilot.exe"
goto player_closed

:player_closed
set "player_status=%errorlevel%"
popd
if not "%player_status%"=="0" echo Player exited with code %player_status%.
goto menu

:missing_courtyard
echo Cannot open Courtyard\Courtyard.exe. Extract the complete ZIP first.
goto menu

:missing_niva
echo Cannot open Niva\NivaPilot.exe. Extract the complete ZIP first.
goto menu

:choice_failed
echo Cannot read the menu selection.
endlocal
exit /b 1

:done
endlocal
exit /b 0
