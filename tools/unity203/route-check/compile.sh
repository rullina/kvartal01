#!/usr/bin/env bash
# API compatibility only. No Unity import, scene execution or player build.
set -euo pipefail
managed=${1:?Pass the Unity 6000.3.30f1 Editor/Data/Managed directory}
assets="$(cd "$(dirname "$0")/../Unity/Assets" && pwd)"
sdk=$(dotnet --list-sdks | sed -nE 's#^(8\.[0-9.]+) \[(.*)\]$#\2/\1#p' | tail -1)
if [[ -z $sdk || ! -d $managed ]]; then
    echo "Expected .NET SDK 8 and Unity managed assemblies" >&2
    exit 1
fi
compiler="$sdk/Roslyn/bincore/csc.dll"
standard="$sdk/../../packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1"
out=$(mktemp -d)
trap 'rm -f "$out"/{Player,Runtime,Editor}.dll; rmdir "$out"' EXIT
flags=(-nologo -noconfig -nostdlib -target:library -langversion:9 -warn:4)
refs=()
editor=()
for file in "$standard"/*.dll; do refs+=("-r:$file"); done
while IFS= read -r -d '' file; do refs+=("-r:$file"); done < <(find "$managed" -name 'UnityEngine.*Module.dll' -print0)
while IFS= read -r -d '' file; do editor+=("-r:$file"); done < <(find "$managed" -name 'UnityEditor.*Module.dll' -print0)
code=("$assets"/*.cs "$assets"/Route/*.cs)
imports=("$assets"/Editor/*.cs "$assets"/Route/Editor/*.cs)
dotnet "$compiler" "${flags[@]}" "${refs[@]}" -define:UNITY_6000_0_OR_NEWER,UNITY_STANDALONE_WIN \
    -out:"$out/Player.dll" "${code[@]}"
flags+=(-define:UNITY_6000_0_OR_NEWER,UNITY_EDITOR)
dotnet "$compiler" "${flags[@]}" "${refs[@]}" "${editor[@]}" -out:"$out/Runtime.dll" "${code[@]}"
dotnet "$compiler" "${flags[@]}" "${refs[@]}" "${editor[@]}" -r:"$out/Runtime.dll" \
    -out:"$out/Editor.dll" "${imports[@]}"
echo 'PASS C# player + editor runtime + editor import (Roslyn, .NET Standard 2.1)'
