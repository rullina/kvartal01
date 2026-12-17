#!/bin/sh
# Две выгрузки мира подряд должны совпасть побайтно (U-01).
# Использование: sh tools/unity-export/world/check_repro.sh [scope] [папка]   (scope: world|district|school)
# Нужны Godot 4.6.2 в PATH и импортированный проект.
set -e
SCOPE="${1:-world}"
BASE="${2:-/tmp/world-export-check}"
cd "$(dirname "$0")/../../.."
rm -rf "$BASE"
for run in a b; do
  timeout 1800 godot --headless --path . -s tools/unity-export/world/export_world.gd -- --out="$BASE/$run" --scope="$SCOPE" 2>&1 | grep -iE "export_world|SCRIPT ERROR|Parse Error" || true
done
if diff -r "$BASE/a" "$BASE/b" >/dev/null; then
  echo "OK: выгрузки совпали побайтно"
  (cd "$BASE/a" && ls -l && sha256sum *)
else
  echo "FAIL: выгрузки различаются"; diff -rq "$BASE/a" "$BASE/b"; exit 1
fi
