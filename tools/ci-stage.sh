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
    elif [[ $name == import && $GITHUB_JOB == smoke ]] && grep -Eiq 'SCRIPT ERROR|Parse Error' "$prefix.log"; then
        result=1
        reason=marker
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
        run_stage download curl -fsSL -o godot.zip "https://github.com/godotengine/godot/releases/download/${GODOT_VERSION}-stable/$file.zip"
        run_stage unpack unzip -q godot.zip
        run_stage install sudo install -m755 "$file" /usr/local/bin/godot
        rm godot.zip
        ;;
    import) run_stage import godot --headless --path . --import ;;
    smoke) run_stage smoke sh tools/ci-smoke.sh ;;
    regression) run_stage regression sh tools/regression.sh ;;
    *) echo "Ожидается setup, import, smoke или regression" >&2; exit 2 ;;
esac
