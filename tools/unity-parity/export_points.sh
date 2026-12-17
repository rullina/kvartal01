#!/bin/sh
# Экспорт точек снимков из Godot в JSON для Unity-раннера.
#   sh tools/unity-parity/export_points.sh [выходной.json] [--with-prep]
# Нужен godot 4.6.2 в PATH и импортированный проект. Окно не нужно (--headless), видеокарта не нужна.
# Результат по умолчанию: tools/unity-parity/points.exported.json (в Git не коммитится).
set -eu
cd "$(dirname "$0")/../.."
out="tools/unity-parity/points.exported.json"
extra=""
for a in "$@"; do
    case "$a" in
        --with-prep) extra="--with-prep" ;;
        *) out="$a" ;;
    esac
done
case "$out" in /*) ;; *) out="$PWD/$out" ;; esac
log=$(mktemp)
tmp=''
trap 'rm -f "$log" "$tmp"' EXIT
tmp=$(mktemp "$out.XXXXXX")
status=0
timeout 900 godot --headless --path . --fixed-fps 60 --audio-driver Dummy \
    res://tools/unity-parity/export_points.tscn -- --dest="$tmp" $extra >"$log" 2>&1 || status=$?
tail -n 5 "$log"
if grep -Eqi 'SCRIPT ERROR|Parse Error|Failed to load script' "$log"; then
    echo "export_points: ошибки скриптов" >&2
    cat "$log" >&2
    exit 1
fi
[ "$status" -eq 0 ] || { echo "export_points: godot завершился с кодом $status" >&2; exit 1; }
[ -s "$tmp" ] || { echo "export_points: нет данных для $out" >&2; exit 1; }
mv -fT "$tmp" "$out"
echo "export_points: OK → $out"
