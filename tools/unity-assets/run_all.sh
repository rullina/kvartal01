#!/bin/sh
# Все скрипты конвейера подряд. Результат: tools/unity-assets/out/ (или $1).
# Клипы из Godot — только если задан GODOT (путь к godot 4.6.2) и проект импортирован:
#   GODOT=/путь/godot sh tools/unity-assets/run_all.sh
set -e
cd "$(dirname "$0")"
OUT=${1:-"$(pwd)/out"}
python3 report.py --out "$OUT" --strict
python3 channels.py --out "$OUT"
python3 glb_report.py --out "$OUT" --strict
python3 rocketbox.py --out "$OUT"
if [ -n "${GODOT:-}" ]; then
    (cd ../.. && timeout 600 "$GODOT" --headless --path . -s res://tools/unity-assets/godot/export_clips.gd -- --out="$OUT/clips")
else
    echo "GODOT не задан: клипы не выгружены"
fi
