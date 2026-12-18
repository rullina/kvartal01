@echo off
setlocal
set "project=%~dp0"
if not exist "%project%.git" set "project=D:\Unity\Projects\kvartal01\"
if not exist "%project%.git" goto missing_project

where git >nul 2>&1
if errorlevel 1 goto missing_git
pushd "%project%" || goto missing_project

set "rc=1"
echo Updating Kvartal 01 in "%CD%"
echo Current branch:
git symbolic-ref --quiet --short HEAD
if errorlevel 1 goto detached

git pull --ff-only --no-rebase --no-autostash origin
if errorlevel 1 goto pull_failed
echo Update complete.
set "rc=0"
goto finish

:detached
echo Select a Git branch in the project before updating.
goto finish

:pull_failed
echo Update stopped. Check the Git message above.

:finish
popd
pause
exit /b %rc%

:missing_project
echo Put this file in the Kvartal 01 folder that contains .git.
pause
exit /b 1

:missing_git
echo Git for Windows was not found in PATH.
pause
exit /b 1
