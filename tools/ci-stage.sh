#!/usr/bin/env bash
# Обёртка вокруг команд из ci.yml. Временные файлы остаются на раннере.
set -eu
cd "$(dirname "$0")/.."
source tools/ci-common.sh
export GODOT_CI_DIR="${RUNNER_TEMP:?}/godot-ci"
mkdir -p "$GODOT_CI_DIR"

run_stage() {
    local name=$1
    shift
    local prefix="$GODOT_CI_DIR/$name" raw result reason=ok
    # Оставляем время на отчёт до жёсткого лимита задания, даже если Godot завис.
    local remaining=$((deadline - $(date +%s)))
    if (( remaining <= 0 )); then
        ci_finish "$prefix" - 124 budget
        return 124
    fi
    ci_start "$prefix" '' "$@"
    set +e
    timeout --kill-after=15s "${remaining}s" "$@" 2>&1 | tee "$prefix.log"
    local codes=("${PIPESTATUS[@]}")
    set -e
    raw=${codes[0]}
    result=$raw
    if (( raw == 124 )) || { (( raw == 137 )) && (( $(date +%s) >= deadline )); }; then
        reason="timeout"
    elif (( raw != 0 )); then
        reason="exit"
    elif (( codes[1] != 0 )); then
        result=${codes[1]}
        reason="tee"
    elif [[ $name == download ]] && ! grep -Fxq 'HTTP 200' "$prefix.log"; then
        # curl 8.14.1 может вернуть 0, если Retry-After превышает --retry-max-time.
        result=22
        reason=http
    elif [[ $name == import && $GITHUB_JOB == smoke ]] && grep -Eiq 'SCRIPT ERROR|Parse Error' "$prefix.log"; then
        result=1
        reason=marker
        echo "Импорт: код Godot 0, проверка 1 (SCRIPT ERROR или Parse Error)" >&2
    fi
    ci_finish "$prefix" "$raw" "$result" "$reason"
    return "$result"
}

# Все этапы одного задания делят один бюджет, включая ожидание кэша.
if [[ ! -f $GODOT_CI_DIR/deadline ]]; then
    minutes=60
    if [[ $GITHUB_JOB == regression ]]; then minutes=240; fi
    echo "$(( $(date +%s) + (minutes - 2) * 60 ))" > "$GODOT_CI_DIR/deadline"
fi
deadline=$(cat "$GODOT_CI_DIR/deadline")
case "$1" in
    setup)
        file="Godot_v${GODOT_VERSION}-stable_linux.x86_64"
        # curl повторяет временные ошибки (в том числе HTTP 504), но не 403/404.
        run_stage download curl -fL --no-progress-meter --proto-redir '=https' \
            --connect-timeout 15 --max-time 180 --retry 2 --retry-max-time 120 \
            --retry-connrefused --remove-on-error --write-out 'HTTP %{response_code}\n' -o godot.zip \
            "https://github.com/godotengine/godot/releases/download/${GODOT_VERSION}-stable/$file.zip"
        trap 'rm -f godot.zip' EXIT
        run_stage checksum sha256sum --strict --check tools/godot-linux.sha256
        run_stage unpack unzip -q godot.zip
        run_stage install sudo install -m755 "$file" /usr/local/bin/godot
        ;;
    import) run_stage import godot --headless --path . --import ;;
    smoke) run_stage smoke sh tools/ci-smoke.sh "${@:2}" ;;
    regression) run_stage regression sh tools/regression.sh "${@:2}" ;;
    *) echo "Ожидается setup, import, smoke или regression" >&2; exit 2 ;;
esac
