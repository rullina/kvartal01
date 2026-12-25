#!/bin/sh
# Run the pipeline in sequence. Output goes to tools/unity-assets/out/ or $1.
# Export Godot clips only after project import and with GODOT set to the Godot 4.6.2 executable.
#   GODOT=/path/godot sh tools/unity-assets/run_all.sh
set -e
cd "$(dirname "$0")"
OUT=${1:-"$(pwd)/out"}
python3 report.py --out "$OUT" --strict
python3 channels.py --out "$OUT"
python3 glb_report.py --out "$OUT" --strict
python3 rocketbox.py --out "$OUT"
if [ -n "${GODOT:-}" ]; then
    archive=${KVARTAL_GODOT_ARCHIVE:?Set KVARTAL_GODOT_ARCHIVE to a checkout of archive/godot}
    test -f "$archive/project.godot" || { echo "No project.godot in $archive" >&2; exit 1; }
    (cd ../.. && timeout 600 "$GODOT" --headless --path "$archive" -s res://tools/unity-assets/godot/export_clips.gd -- --out="$OUT/clips")
else
    echo "GODOT не задан: клипы не выгружены"
fi
