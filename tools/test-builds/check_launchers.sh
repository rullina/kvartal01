#!/bin/bash
# Start each new test-menu entry under Wine and wait for its log marker.
set -u
player="$1"
report="$2"
mkdir -p "$report"
export WINEPREFIX="${WINEPREFIX:-$report/wine}"
check() { # name, marker, player arguments...
    local name="$1" marker="$2" log="$report/$1.log" i
    shift 2
    xvfb-run -a -s '-screen 0 960x540x24' wine "$player" -force-d3d11 -screen-fullscreen 0 \
        -screen-width 640 -screen-height 360 "$@" -logFile "Z:${log//\//\\}" >/dev/null 2>&1 &
    local job=$!
    for i in $(seq 1 90); do
        grep -q "$marker" "$log" 2>/dev/null && break
        kill -0 "$job" 2>/dev/null || break
        sleep 2
    done
    sleep 8 # Catch an exception right after the marker.
    wineserver -k; wait "$job" 2>/dev/null
    if grep -q "$marker" "$log" && ! grep -qE '^[A-Za-z]*Exception|NullReferenceException' "$log"; then
        echo "PASS $name"
    else
        echo "FAIL $name"; tail -n 30 "$log"; return 1
    fi
}
failed=0
for mode in dusk parking aim guide sight search; do
    check "trial-$mode" "KV-TRIAL READY $mode" -kvTrial "$mode" || failed=1
done
check brain "KV-BRAIN READY" -kvBrainLab || failed=1
exit "$failed"
