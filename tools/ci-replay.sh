#!/usr/bin/env bash
# Из корня checkout на SHA отчёта. Для теста сначала выполняем импорт того же задания.
set -eu
cd "$(dirname "$0")/.."
if [[ $# != 2 || ! $1 =~ ^(smoke|regression)$ || ! $2 =~ ^(import|[1-9][0-9]*)$ ]]; then
    echo "Использование: bash tools/ci-replay.sh smoke|regression import|НОМЕР" >&2
    exit 2
fi

# Отдельный бюджет времени и логи, даже при запуске внутри другого задания CI.
export GITHUB_JOB=$1
RUNNER_TEMP=$(mktemp -d)
export RUNNER_TEMP
trap 'rm -rf -- "$RUNNER_TEMP"' EXIT
bash tools/ci-stage.sh import
if [[ $2 != import ]]; then
    bash tools/ci-stage.sh "$1" --case "$2"
fi
