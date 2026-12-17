# shellcheck shell=sh
# Общие функции для sh. Вне CI у набора тестов остаётся один временный лог.
# Сначала пишем команду и ожидаемую строку, затем отдельно результат.
# NUL сохраняет границы аргументов даже для пробелов и кавычек.
ci_start() {
    record=$1
    shift
    printf '%s\0' "$(date +%s.%N)" "$@" > "$record.start"
}

ci_finish() {
    # Время, код процесса, код проверки, причина.
    printf '%s %s %s %s\n' "$(date +%s.%N)" "$2" "$3" "$4" > "$1.end"
}

init_cases() {
    verbose=${1:-no}
    case_no=0
    if [ -z "${GODOT_CI_DIR:-}" ]; then
        log=$(mktemp)
        trap 'rm -f "$log"' EXIT
    fi
}

run_case() {
    expected=$1
    shift
    echo ">>> $*"
    set -- godot --headless --fixed-fps 60 --quit-after 4600 "$@"
    if [ -n "${GODOT_CI_DIR:-}" ]; then
        case_no=$((case_no + 1))
        prefix=$(printf '%s/case-%03d' "$GODOT_CI_DIR" "$case_no")
        log=$prefix.log
        ci_start "$prefix" "$expected" "$@"
    fi

    code=0
    "$@" >"$log" 2>&1 || code=$?
    result=0
    reason=ok
    if [ "$code" -ne 0 ]; then
        result=1
        reason="exit"
    elif grep -Eq 'SCRIPT ERROR|\[check\] FAIL|Failed to load script|Parse Error' "$log"; then
        result=1
        reason=marker
    elif ! grep -Fq "$expected" "$log"; then
        result=1
        reason=missing
    fi
    if [ -n "${GODOT_CI_DIR:-}" ]; then
        ci_finish "$prefix" "$code" "$result" "$reason"
    fi
    if [ "$result" -ne 0 ]; then
        cat "$log"
        exit 1
    fi
    if [ "$verbose" = yes ]; then
        print_case_summary
    fi
}
