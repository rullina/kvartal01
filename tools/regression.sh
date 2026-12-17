#!/bin/sh
# Из корня исходников, после импорта. Аудио и окно для этих тестов не нужны.
set -eu
cd "$(dirname "$0")/.."
. tools/ci-common.sh
print_case_summary() {
    grep -E '^\[(preferences|feedback|layout|checkpoint|chapter|arrival-test|free-roam|pause|check|school_nav|falltest|joints|furniture|door_open|destruction|classrooms|story|integration|episode|quality|bounds|reload|breach|reach|outdoor|bodies|bodies_school|defense|events|handover|bounce|ads_sens|hit_feedback|ballistics_vectors|weapons_vectors|police_vectors|gaps|step_up|footsteps|district_data|district_geometry|navigation)\]' "$log" || true
    grep -E 'WARNING:|ERROR:' "$log" || true
}
init_cases yes "$@"
run_case '[preferences] failures=0' tests/preferences.tscn
run_case '[feedback] failures=0' tests/feedback.tscn -- --nomouse
run_case '[layout] failures=0' tests/layout.tscn -- --nomouse
run_case '[checkpoint] failures=0' tests/checkpoint.tscn -- --nomouse
run_case '[chapter] failures=0' --fixed-fps 30 -s res://tests/chapter_flow.gd -- --menu --nomouse --noload --skip-drive
run_case '[arrival-test] failures=0' --fixed-fps 30 -s res://tests/arrival.gd -- --arrival --rollcall --nomouse --skip-check
run_case '[free-roam] failures=0' --fixed-fps 30 -s res://tests/free_roam.gd -- --arrival --nomouse --noload --skip-check
run_case '[joints] models=21 errors=0' tests/joints.tscn
run_case '[furniture] failures=0' tests/furniture.tscn
run_case '[school_nav] failures=0' tests/school_nav.tscn
run_case '[gaps] failures=0' tests/furniture_gaps.tscn
run_case '[door_open] failures=0' tests/door_open.tscn
run_case '[destruction] failures=0' tests/destruction.tscn
run_case '[classrooms] failures=0' tests/classrooms.tscn -- --nomouse
run_case '[check] OK stand clear' tests/routes.tscn -- --nomouse
run_case '[episode] failures=0' tests/episode.tscn -- --nomouse
run_case '[pause] failures=0' tests/pause.tscn -- --nomouse
run_case '[quality] failures=0' tests/quality.tscn -- --nomouse
run_case '[bounds] failures=0' tests/bounds.tscn -- --nomouse
run_case '[district_data] failures=0' --script tools/unity-export/district/export_district.gd -- --check
run_case '[district_geometry] failures=0' --script tools/unity-export/district/export_geometry.gd -- --check
run_case '[reload] failures=0' tests/reload.tscn -- --nomouse
run_case '[breach] failures=0' tests/breach_walk.tscn -- --nomouse
run_case '[reach] failures=0' tests/reach.tscn -- --nomouse
run_case '[outdoor] failures=0' tests/reach_outdoor.tscn -- --nomouse
run_case '[stress] OK' tests/stress.tscn -- --nomouse --school
run_case '[bodies] failures=0' tests/bodies.tscn -- --n=60 --rate=6
run_case '[bodies] failures=0' tests/bodies.tscn -- --n=40 --rate=6 --inpile
run_case '[bodies_school] failures=0' tests/bodies_school.tscn -- --nomouse --n=40
run_case '[bounce] failures=0' tests/bounce.tscn
# До 40 + 45 с на маршруты, 360 с на волны, восстановление и округление таймеров.
# При 60 кадрах/с даём тесту 500 с, чтобы он сам проверил завершение.
run_case '[defense] failures=0' tests/defense.tscn --quit-after 30000 -- --nomouse
run_case '[events] failures=0' tests/strafe_events.tscn --quit-after 9000 -- --nomouse
run_case '[handover] failures=0' tests/handover.tscn -- --nomouse
run_case '[prone] failures=0' tests/prone.tscn -- --nomouse
run_case '[step_up] failures=0' tests/step_up.tscn -- --nomouse
run_case '[footsteps] failures=0' tests/footsteps.tscn -- --nomouse
run_case '[integration] failures=0' tests/integration.tscn -- --nomouse
run_case '[weapon_fx] failures=0' tests/weapon_fx.tscn -- --nomouse
run_case '[ads_sens] failures=0' --script tests/ads_sens.gd
run_case '[hit_feedback] failures=0' tests/hit_feedback.tscn -- --nomouse
run_case '[ballistics_vectors] failures=0' --fixed-fps 60 tests/ballistics_vectors.tscn
run_case '[weapons_vectors] failures=0' --fixed-fps 60 tests/weapons_vectors.tscn
run_case '[police_vectors] failures=0' --fixed-fps 60 tests/police_vectors.tscn
run_case '[ammo] failures=0' tests/ammo.tscn -- --nomouse
run_case '[body] failures=0' tests/body.tscn -- --nomouse
run_case '[check] OK cut timer cancelled' tests/integration.tscn -- --cut --nomouse
run_case '[falltest] ground=83 air_skipped=10 fell=0' -- --falltest
run_case 'phase=wave2' -- --give --police --wave2 --stat --quit=1200
run_case '[story] wave1' -- --give --police --stat --quit=600
# сборка 20: катсцены нет, после --police сразу идёт wave1, затем wave2 по команде
run_case '[story] heli2' -- --finale --crash --stat --quit=2650
run_case '[navigation] failures=0' --script tools/unity-export/navigation/export_navigation.gd -- --check
finish_cases
