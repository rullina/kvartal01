#!/bin/sh
# Быстрая проверка для PR: несколько коротких тестов из tools/regression.sh.
# Полный набор — tools/regression.sh (ночью и после слияния в main).
set -eu
cd "$(dirname "$0")/.."
. tools/ci-common.sh
init_cases no "$@"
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
run_case '[district_data] failures=0' --script tools/unity-export/district/export_district.gd -- --check
run_case '[district_geometry] failures=0' --script tools/unity-export/district/export_geometry.gd -- --check
run_case '[navigation] failures=0' --script tools/unity-export/navigation/export_navigation.gd -- --check
finish_cases
