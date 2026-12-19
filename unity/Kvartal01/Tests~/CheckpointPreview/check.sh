#!/usr/bin/env sh
set -eu
here=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
work=$(mktemp -d)
# Both the build output and the simulated normal/preview saves belong to this test.
trap 'rm -rf -- "$work"' EXIT
dotnet build --nologo "$here/Kvartal.CheckpointPreview.Check.csproj" -c Release -o "$work/bin"
cd "$work"
: > .kvartal-checkpoint-preview-test
for mode in empty save restore overwrite restore-start corrupt; do
    dotnet "$work/bin/Kvartal.CheckpointPreview.Check.dll" "$mode"
done
