#!/usr/bin/env bash
# Supplemental Linux ELF run; this is not the required Win64 run.
set -euo pipefail
if (( $# != 2 )); then echo "Usage: $0 OPEN_SDK_DIR NEW_OUTPUT_DIR" >&2; exit 2; fi
here=$(cd "$(dirname "$0")" && pwd -P); repo=$(realpath "$here/../../..")
sdk=$(realpath "$1"); out=$(realpath -m "$2")
case "$out" in "$repo"|"$repo"/*) echo 'Output must be outside the checkout' >&2; exit 2;; esac
[[ ! -e "$out" ]] || { echo 'Output directory already exists' >&2; exit 2; }
lib="$sdk/SDK/bin/linux/libdelirium_room.so"
echo "f47f53e7645f243ef4d6be73a65a642dcc106317332bd70d34ae5ced6f47c75b  $lib" | sha256sum -c -
mkdir -p "$out"
dotnet build "$here/Boundary.csproj" -c Release -o "$out/bin" --artifacts-path "$out/build" "-p:NUnitRoot=${NUNIT_ROOT:-}"
cp "$lib" "$sdk/LICENSE" "$sdk/CREDITS.md" "$out/bin"
dotnet "$out/bin/Boundary.dll" --managed > "$out/managed.log"
for i in 1 2; do
  mkdir "$out/run$i"; cd "$out/run$i"
  dotnet "$out/bin/Boundary.dll" --boundary > boundary.log
  dotnet "$out/bin/Boundary.dll" --suite --test=Kvartal.I13.Tests.DuoOpenTests --workers=0 --result=nunit.xml > nunit.log
  python3 -c 'import xml.etree.ElementTree as t; a=t.parse("nunit.xml").getroot().attrib; assert a["result"]=="Passed" and a["passed"]=="4" and a["total"]=="4", a'
done
for f in centres.csv rejection-steps.csv; do cmp "$out/run1/$f" "$out/run2/$f"; sha256sum "$out/run1/$f"; done
echo "PASS (Linux only); evidence: $out"
