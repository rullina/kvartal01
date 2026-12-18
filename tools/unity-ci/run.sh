#!/bin/sh
# Запускает Unity в Docker (образ game-ci unityci/editor): sh tools/unity-ci/run.sh <import|test|build> <проект> [каталог-результатов]
# Запускать из корня репозитория. Нужны docker и одна из лицензий в окружении (см. container.sh). Образ: UNITY_DOCKER_IMAGE, иначе по версии из ProjectVersion.txt.
# Пример (локально, Linux): UNITY_LICENSE="$(cat Unity_lic.ulf)" sh tools/unity-ci/run.sh import unity/Kvartal01
set -eu
mode=${1:?import|test|build}; project=${2:?каталог проекта}; out=${3:-unity-out/$(basename "$project")}
root=${KV_ROOT:-$PWD}   # запускать из корня репозитория
if [ -z "${UNITY_DOCKER_IMAGE:-}" ]; then
    ver=$(sed -n 's/^m_EditorVersion: *//p' "$root/$project/ProjectSettings/ProjectVersion.txt" | head -n 1)
    [ -n "$ver" ] || { echo "Нет версии Unity в $project/ProjectSettings/ProjectVersion.txt"; exit 2; }
    # Формат тега у game-ci: ubuntu-<версия>-<компонент>-<версия образа>; windows-mono умеет и импорт, и тесты, и Win64
    UNITY_DOCKER_IMAGE="unityci/editor:ubuntu-$ver-windows-mono-4.0.0"
fi
echo "Образ: $UNITY_DOCKER_IMAGE"
mkdir -p "$root/$out"
exec docker run --rm -v "$root:/work" -w /work \
    -e UNITY_LICENSE -e UNITY_SERIAL -e UNITY_EMAIL -e UNITY_PASSWORD -e KV_NAME \
    "$UNITY_DOCKER_IMAGE" sh "/work/${KV_CI_DIR:-tools/unity-ci}/container.sh" "$mode" "/work/$project" "/work/$out"
