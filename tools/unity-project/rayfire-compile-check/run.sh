#!/bin/sh
# Достаёт исходники RayFire из .unitypackage во временную папку и собирает код пробы против UnityEngine 2021.3 (NuGet).
# Нужны tar, dotnet 8. Пакет не копируется в репозиторий. Результат: список ошибок, не относящихся к исходникам RayFire.
set -e
pkg="$1"
[ -f "$pkg" ] || { echo "Использование: sh run.sh путь/к/RayFire.unitypackage" >&2; exit 2; }
here="$(cd "$(dirname "$0")" && pwd)"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
mkdir -p "$tmp/x" "$tmp/src/rf"
tar -xzf "$pkg" -C "$tmp/x"
for d in "$tmp"/x/*/; do
  p="$(head -n1 "$d/pathname" 2>/dev/null || true)"
  case "$p" in
    */Editor/*) ;;
    Assets/RayFire/Scripts/*.cs) cp "$d/asset" "$tmp/src/rf/$(basename "$p")" ;;
    Assets/RayFire/Plugins/Win/x86_x64/RFUtilsNet.dll) cp "$d/asset" "$tmp/src/RFUtilsNet.dll" ;;
  esac
done
echo "файлов RayFire: $(ls "$tmp/src/rf" | wc -l)"
cd "$here"
dotnet build RayFireCheck.csproj -p:RayFireSrc="$tmp/src" -p:BaseIntermediateOutputPath="$tmp/obj/" -p:OutDir="$tmp/out/" 2>&1 | grep -E "error" | sort -u > "$tmp/errors.txt" || true
echo "--- ошибки не из исходников RayFire (ожидается пусто):"
grep -v "$tmp/src/rf/" "$tmp/errors.txt" || echo "(нет)"
echo "--- ошибки внутри исходников RayFire (ожидается 2, API 2022+):"
grep -c "$tmp/src/rf/" "$tmp/errors.txt" || true
