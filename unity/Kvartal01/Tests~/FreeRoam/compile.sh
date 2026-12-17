#!/usr/bin/env bash
# API compatibility only. Use Unity 6000.3.30f1 Editor/Data/Managed, not project binaries.
set -euo pipefail
managed=${1:?Pass Editor/Data/Managed}
assets="$(cd "$(dirname "$0")/../../Assets/Kvartal" && pwd)"
sdk=$(dotnet --list-sdks | sed -nE 's#^(8\.[0-9.]+) \[(.*)\]$#\2/\1#p' | tail -1)
out=$(mktemp -d)
trap 'rm -f "$out"/{Contracts,State,Arrival,View,Tests}.dll; rmdir "$out"' EXIT
compiler=(dotnet "$sdk/Roslyn/bincore/csc.dll" -nologo -noconfig -nostdlib -target:library -langversion:9 -warnaserror)
for f in "$sdk"/../../packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1/*.dll; do compiler+=("-r:$f"); done
src="$assets/Story/FreeRoam"
"${compiler[@]}" -out:"$out/Contracts.dll" "$assets"/Contracts/*.cs
compiler+=("-r:$out/Contracts.dll")
"${compiler[@]}" -out:"$out/State.dll" "$assets"/Core/State/*.cs
compiler+=("-r:$out/State.dll")
"${compiler[@]}" -out:"$out/Arrival.dll" "$src"/*.cs
while IFS= read -r -d '' f; do compiler+=("-r:$f"); done < <(find "$managed" -name 'UnityEngine.*Module.dll' -print0)
"${compiler[@]}" -r:"$out/Arrival.dll" -out:"$out/View.dll" "$src"/Unity/*.cs
echo "PASS Contracts + State + Arrival + Unity view (Roslyn C# 9, .NET Standard 2.1)"
if [[ -n ${2:-} ]]; then
    while IFS= read -r -d '' f; do compiler+=("-r:$f"); done < <(find "$managed" -name 'UnityEditor.*Module.dll' -print0)
    "${compiler[@]}" -r:"$out/Arrival.dll" -r:"$out/View.dll" -r:"$2" -out:"$out/Tests.dll" "$src"/Unity/Tests/*.cs
    echo "PASS EditMode test compilation (no execution)"
fi
