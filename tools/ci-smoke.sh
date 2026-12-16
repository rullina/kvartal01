#!/bin/sh
# Быстрая проверка для PR: несколько коротких тестов из tools/regression.sh.
# Полный набор — tools/regression.sh (ночью и после слияния в main).
set -eu
cd "$(dirname "$0")/.."
log=$(mktemp)
trap 'rm -f "$log"' EXIT
run_case() {
    expected="$1"
    shift
    echo ">>> $*"
    if ! godot --headless --fixed-fps 60 --quit-after 4600 "$@" >"$log" 2>&1 ||
        grep -Eq 'SCRIPT ERROR|\[check\] FAIL|Failed to load script|Parse Error' "$log" ||
        ! grep -Fq "$expected" "$log"; then
        cat "$log"
        exit 1
    fi
}
run_case '[preferences] failures=0' tests/preferences.tscn
run_case '[feedback] failures=0' tests/feedback.tscn -- --nomouse
run_case '[layout] failures=0' tests/layout.tscn -- --nomouse
run_case '[fire_sim] failures=0' --script tests/fire_sim.gd
run_case '[school_fire] failures=0' tests/school_fire.tscn
run_case '[verify] failures=0' tests/fire_verify.tscn
run_case '[joints] models=21 errors=0' tests/joints.tscn
run_case '[furniture] failures=0' tests/furniture.tscn
run_case '[school_nav] failures=0' tests/school_nav.tscn
run_case '[gaps] failures=0' tests/furniture_gaps.tscn
run_case '[destruction] failures=0' tests/destruction.tscn
run_case '[bounds] failures=0' tests/bounds.tscn -- --nomouse
echo 'OK'
