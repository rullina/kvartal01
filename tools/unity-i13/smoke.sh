#!/bin/bash
set -eu
checker="$PWD/tools/unity-i13/check.py"
dir=$(mktemp -d "$RUNNER_TEMP/zvezda-player.XXXXXX")
cp -R "${2:-$1/Build/Win64}/." "$dir/"
chmod u+w "$dir"
rustup target add x86_64-pc-windows-gnu
python3 tools/unity-i13/native.py "$dir" "$RUNNER_TEMP/zvezda-src"
cd "$dir"
export WINEPREFIX="$RUNNER_TEMP/wine-zvezda" WINEDEBUG=-all LIBGL_ALWAYS_SOFTWARE=1 WINEDLLOVERRIDES="mscoree,mshtml="
for mode in probe pairs; do
    timeout 420s xvfb-run -a -s '-screen 0 960x540x24' wine Kvartal01.exe -force-d3d11 -screen-fullscreen 0 -screen-width 640 -screen-height 360 -kvI13 "-$mode" -logFile "$mode.log" || { tail -60 "$mode.log"; exit 1; }
    grep '^I13 ' "$mode.log"
done
grep -q 'I13 COMPLETE 84' pairs.log
test "$(wc -l < Runs/pairs.csv)" -eq 85
python3 "$checker" Runs/pairs.csv
timeout 180s xvfb-run -a -s '-screen 0 960x540x24' wine Kvartal01.exe -force-d3d11 -screen-fullscreen 0 -screen-width 640 -screen-height 360 -kvDuo -duoCheck -logFile duo.log || { tail -60 duo.log; exit 1; }
grep '^DUO ' duo.log
python3 "$(dirname "$checker")/duo-check.py" duo.log
