#!/bin/sh
# Эталонные векторы таблица и выбор клипов из Godot для C#-порта (U-30).
#   sh tools/unity-clips/export_clips.sh [выходной.json]
# Нужны godot 4.6.2 в PATH и импортированный проект.
set -eu
cd "$(dirname "$0")/../.."
out="${1:-tests/vectors/clips.json}"
log=$(mktemp)
trap 'rm -f "$log"' EXIT
status=0
timeout 300 godot --headless --path . --audio-driver Dummy --fixed-fps 60 \
    res://tools/unity-clips/export_clips.tscn -- "--dest=$out" >"$log" 2>&1 || status=$?
tail -n 5 "$log"
if grep -Eqi 'SCRIPT ERROR|Parse Error|Failed to load script' "$log"; then
    echo "export_clips: ошибки скриптов" >&2; cat "$log" >&2; exit 1
fi
[ "$status" -eq 0 ] || { echo "export_clips: godot завершился с кодом $status" >&2; exit 1; }
[ -s "$out" ] || { echo "export_clips: нет $out" >&2; exit 1; }
echo "export_clips: OK → $out"
