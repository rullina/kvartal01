#!/bin/sh
# Эталонные векторы звука из Godot для C#-порта (U-71, U-72).
#   sh tools/unity-sound/export_vectors.sh [выходной.json]
# Нужны godot 4.6.2 в PATH и импортированный проект (звуки читаются как ресурсы).
set -eu
cd "$(dirname "$0")/../.."
out="${1:-unity/Kvartal.SoundDsp.Tests/vectors.json}"
log=$(mktemp)
trap 'rm -f "$log"' EXIT
status=0
timeout 300 godot --headless --path . --audio-driver Dummy --fixed-fps 60 \
    --script res://tools/unity-sound/export_vectors.gd -- "--dest=$out" >"$log" 2>&1 || status=$?
tail -n 5 "$log"
if grep -Eqi 'SCRIPT ERROR|Parse Error|Failed to load script' "$log"; then
    echo "export_vectors: ошибки скриптов" >&2; cat "$log" >&2; exit 1
fi
[ "$status" -eq 0 ] || { echo "export_vectors: godot завершился с кодом $status" >&2; exit 1; }
[ -s "$out" ] || { echo "export_vectors: нет $out" >&2; exit 1; }
echo "export_vectors: OK → $out"
