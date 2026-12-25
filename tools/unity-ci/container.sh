#!/bin/sh
# run.sh calls this inside unityci/editor to set up licensing before import, tests or a build.
# container.sh <import|test|build> <project-directory> <output-directory>
# Pass secrets via the environment. Set UNITY_LICENSE (.ulf contents) or all of UNITY_SERIAL, UNITY_EMAIL and UNITY_PASSWORD.
# Exit codes are 0 for success, 1 for project errors (compilation, tests, build), 3 for missing license and 4 for failed activation.
set -u
mode=${1:?mode}; project=${2:?project}; out=${3:?output directory}
mkdir -p "$out"
here=$(cd "$(dirname "$0")" && pwd)
UNITY=${UNITY_BIN:-unity-editor}
lic_serial=0

if [ -n "${UNITY_LICENSE:-}" ]; then
    d="$HOME/.local/share/unity3d/Unity"
    mkdir -p "$d"
    printf '%s' "$UNITY_LICENSE" > "$d/Unity_lic.ulf"
elif [ -n "${UNITY_SERIAL:-}" ] && [ -n "${UNITY_EMAIL:-}" ] && [ -n "${UNITY_PASSWORD:-}" ]; then
    lic_serial=1
    "$UNITY" -quit -batchmode -nographics -serial "$UNITY_SERIAL" -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" \
        -logFile "$out/activate.log" >/dev/null 2>&1
    # Check the log marker because the activation exit code is unreliable.
    if ! grep -q "Next license update check is after" "$out/activate.log"; then
        echo "License activation failed. See $out/activate.log"
        tail -n 20 "$out/activate.log" | sed 's/'"$UNITY_EMAIL"'/<email>/g'
        exit 4
    fi
else
    echo "Missing Unity license (UNITY_LICENSE or UNITY_SERIAL+UNITY_EMAIL+UNITY_PASSWORD)."
    exit 3
fi

return_license() {
    [ "$lic_serial" = 1 ] && "$UNITY" -quit -batchmode -nographics -returnlicense -logFile "$out/return.log" >/dev/null 2>&1
    return 0
}
injected=""
cleanup() {
    return_license
    if [ -n "$injected" ]; then rm -f "$injected" "$injected.meta"; rmdir "$project/Assets/Editor" 2>/dev/null; rm -f "$project/Assets/Editor.meta"; fi
}
trap cleanup EXIT

log="$out/$mode.log"
# Clear stale results so they cannot mask a failed rerun.
rm -f "$log" "$out/editmode.xml"; [ "$mode" = build ] && rm -rf "$out/win64"
common="-batchmode -nographics -projectPath $project -logFile $log"
rc=0
case "$mode" in
import)
    # shellcheck disable=SC2086
    "$UNITY" -quit $common >/dev/null 2>&1; rc=$?
    ;;
test)
    # Never combine -quit with -runTests. The editor exits when tests finish.
    # shellcheck disable=SC2086
    "$UNITY" -runTests -testPlatform EditMode -testResults "$out/editmode.xml" $common >/dev/null 2>&1; rc=$?
    ;;
build)
    mkdir -p "$project/Assets/Editor"
    injected="$project/Assets/Editor/KvartalCiBuild.cs"
    cp "$here/Editor/KvartalCiBuild.cs" "$injected"
    # shellcheck disable=SC2086
    "$UNITY" -quit $common -buildTarget Win64 -executeMethod Kvartal.Ci.CiBuild.BuildWin64 \
        -kvOut "$out/win64" -kvName "${KV_NAME:-Kvartal01}" >/dev/null 2>&1; rc=$?
    ;;
*)
    echo "Unknown mode: $mode"; exit 2 ;;
esac

# Check the log for compiler and license errors. Unity can return zero in batch mode even on failure.
bad=0
if [ -f "$log" ]; then
    if grep -qE "error CS[0-9]+|Scripts have compiler errors|Compilation failed|Aborting batchmode due to failure" "$log"; then
        echo "Compilation errors in log:"; grep -E "error CS[0-9]+" "$log" | sort -u | head -n 30; bad=1
    fi
    if grep -qiE "No valid Unity Editor license found|License activation failed|not licensed" "$log"; then
        echo "Unity rejected the license (see $log)"; bad=1
    fi
else
    echo "No log. Unity did not start."; bad=1
fi
if [ "$mode" = test ] && [ -f "$out/editmode.xml" ]; then
    grep -m1 -o '<test-run [^>]*>' "$out/editmode.xml" | grep -oE '(result|total|passed|failed|skipped)="[^"]*"' | tr '\n' ' '; echo
elif [ "$mode" = test ]; then
    echo "Missing editmode.xml. Tests did not run."; bad=1
fi
if [ "$mode" = build ] && [ ! -f "$out/win64/${KV_NAME:-Kvartal01}.exe" ]; then
    echo "No executable in $out/win64"; bad=1
fi
if [ "$rc" -ne 0 ] || [ "$bad" -ne 0 ]; then
    echo "Mode $mode: Unity exit code $rc. Last log lines:"; tail -n 40 "$log" 2>/dev/null
    exit 1
fi
echo "Mode $mode succeeded"
