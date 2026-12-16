#!/bin/sh
# Снимки ключевых точек и замеры без видеокарты: xvfb + программный Vulkan (mesa lavapipe).
#   sh tools/shots.sh [папка] [--only=id1,id2] [--list]
# Нужны: godot 4.6.2 в PATH, импортированный проект, пакеты xvfb и mesa-vulkan-drivers.
# Результат: <папка>/<id>.png (1024x576), <папка>/metrics.json, <папка>/log.txt.
# Точки описаны в tests/shots/*.gd, см. раздел «Снимки» в AGENTS.md.
set -eu
cd "$(dirname "$0")/.."
out="${1:-/tmp/shots}"
[ $# -gt 0 ] && shift
mkdir -p "$out"
rm -f "$out"/*.png "$out/metrics.json"
export VK_ICD_FILENAMES="${VK_ICD_FILENAMES:-/usr/share/vulkan/icd.d/lvp_icd.json}"
status=0
# --fixed-fps: время в игре идёт по шагам, дождь и частицы повторяются от запуска к запуску
timeout 1800 xvfb-run -a -s "-screen 0 1280x720x24" \
    godot --path . --resolution 1024x576 --fixed-fps 60 --audio-driver Dummy \
    tests/shots.tscn -- --shots="$out" --quality=3 --nomouse "$@" >"$out/log.txt" 2>&1 || status=$?
tail -n 40 "$out/log.txt"
if grep -Eqi 'SCRIPT ERROR|Parse Error|Failed to load script' "$out/log.txt"; then
    echo "shots: ошибки скриптов, см. $out/log.txt" >&2
    exit 1
fi
[ "$status" -eq 0 ] || { echo "shots: godot завершился с кодом $status" >&2; exit 1; }
case " $* " in *" --list "*) exit 0 ;; esac
[ -f "$out/metrics.json" ] || { echo "shots: нет metrics.json" >&2; exit 1; }
echo "shots: OK → $out"
