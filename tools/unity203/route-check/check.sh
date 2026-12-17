#!/bin/sh
# Linux x86_64. Isolated test, no dependency in the Unity player or editor.
set -eu
cd "$(dirname "$0")"
test "$(uname -sm)" = "Linux x86_64" || { echo "Use RunRoute.ps1 on Windows" >&2; exit 1; }
(cd ../../.. && sha256sum --quiet -c tools/unity203/route-check/inputs.sha256)
mkdir -p .native
native=.native/libmagicphysx.so
# NuGet 1.0.0 contains the managed binding only. Pin the matching upstream binary.
if ! test -f "$native"; then
    curl -fsSL --retry 3 --max-time 180 -o "$native.part" \
        https://raw.githubusercontent.com/Cysharp/MagicPhysX/c320362da782c9f5815d77b78bd7980acf40e7d3/src/MagicPhysX/runtimes/linux-x64/native/libmagicphysx.so
    mv "$native.part" "$native"
fi
echo "865c88fcff9d09cbbaf6dd4a243e68c494d399560f91cf3dd90cf2e540981e7c  $native" | sha256sum -c -
dotnet run --project RouteCheck.csproj -c Release
