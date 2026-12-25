#!/bin/sh
# Run Unity in Docker (game-ci unityci/editor) with sh tools/unity-ci/run.sh <import|test|build> <project> [output-directory]
# Run at the repository root with Docker and license variables set (see container.sh). UNITY_DOCKER_IMAGE overrides the default based on ProjectVersion.txt.
# Local Linux example — UNITY_LICENSE="$(cat Unity_lic.ulf)" sh tools/unity-ci/run.sh import unity/Kvartal01
set -eu
mode=${1:?import|test|build}; project=${2:?project directory}; out=${3:-unity-out/$(basename "$project")}
root=${KV_ROOT:-$PWD}   # Run at the repository root.
if [ -z "${UNITY_DOCKER_IMAGE:-}" ]; then
    ver=$(sed -n 's/^m_EditorVersion: *//p' "$root/$project/ProjectSettings/ProjectVersion.txt" | head -n 1)
    [ -n "$ver" ] || { echo "No Unity version in $project/ProjectSettings/ProjectVersion.txt"; exit 2; }
    # game-ci tags use ubuntu-<version>-<component>-<image-version>. windows-mono supports import, tests and Win64 builds.
    UNITY_DOCKER_IMAGE="unityci/editor:ubuntu-$ver-windows-mono-4.0.0"
fi
echo "Image: $UNITY_DOCKER_IMAGE"
mkdir -p "$root/$out"
exec docker run --rm -v "$root:/work" -w /work \
    -e UNITY_LICENSE -e UNITY_SERIAL -e UNITY_EMAIL -e UNITY_PASSWORD -e KV_NAME \
    "$UNITY_DOCKER_IMAGE" sh "/work/${KV_CI_DIR:-tools/unity-ci}/container.sh" "$mode" "/work/$project" "/work/$out"
