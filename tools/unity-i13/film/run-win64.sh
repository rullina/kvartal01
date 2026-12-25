#!/usr/bin/env bash
# Run a separate Unity Windows player under Wine with fresh Runs.
set -euo pipefail

if [[ $# != 2 || ! "$2" =~ ^[0-9a-f]{40}$ ]]; then
    printf '%s\n' 'Использование: run-win64.sh /путь/к/Win64 SHA_сборки' >&2
    exit 2
fi
tools=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
cd -- "$1"
revision=$2
test -s Kvartal01.exe
grep -Fq "sha=$revision" build.txt
test -s arsa_c_abi.dll
test -s delirium_physics.dll
# mkdir rejects an existing Runs and prevents mixing output across builds.
mkdir -- Runs

export WINEDEBUG=-all WINEDLLOVERRIDES='mscoree,mshtml='
export LIBGL_ALWAYS_SOFTWARE="${LIBGL_ALWAYS_SOFTWARE:-1}"

run() {
    local log=$1
    shift
    timeout 35m xvfb-run -a -s '-screen 0 960x540x24' \
        wine Kvartal01.exe -force-d3d11 -screen-fullscreen 0 -screen-width 640 -screen-height 360 \
        -kvI13 "$@" -logFile "Runs/$log.log"
}

run probe -probe
grep -q '^I13 PROBE ARSA ' Runs/probe.log
grep -q '^I13 PROBE Open Delirium++ ' Runs/probe.log

run pairs-nofilm -pairs
grep -q '^I13 COMPLETE 84' Runs/pairs-nofilm.log
cp -- Runs/pairs.csv Runs/pairs-nofilm.csv
run pairs -pairs -film "-filmRevision=$revision"
grep -q '^I13 COMPLETE 84' Runs/pairs.log
run exchange -exchange "-filmRevision=$revision"
grep -q '^I13 EXCHANGE 2' Runs/exchange.log
run cars -carStudy
grep -q '^I13 STUDY 24' Runs/cars.log
cmp -- Runs/pairs-nofilm.csv Runs/pairs.csv
python3 "$tools/check.py" Runs/pairs.csv
python3 "$tools/check_cars.py" Runs
