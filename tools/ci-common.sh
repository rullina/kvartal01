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
    verbose=$1
    shift
    case_no=0
    only_case=
    matched=no
    if [ "$#" -gt 0 ]; then
        if [ "$#" -ne 2 ] || [ "$1" != --case ] || [ -z "$2" ]; then
            echo "Использование: sh $0 [--case НОМЕР]" >&2
            exit 2
        fi
        only_case=$2
    fi
    if [ -z "${GODOT_CI_DIR:-}" ]; then
        log=$(mktemp)
        trap 'rm -f "$log"' EXIT
    fi
}

finish_cases() {
    if [ -n "$only_case" ] && [ "$matched" = no ]; then
        echo "Нет такого теста. Допустимые номера от 1 до $case_no." >&2
        exit 2
    fi
    echo 'OK'
}

run_case() {
    case_no=$((case_no + 1))
    if [ -n "$only_case" ] && [ "$only_case" != "$case_no" ]; then
        return 0
    fi
    matched=yes
    expected=$1
    shift
    echo ">>> $*"
    set -- godot --headless --fixed-fps 60 --quit-after 4600 "$@"
    if [ -n "${GODOT_CI_DIR:-}" ]; then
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
    if [ -n "$only_case" ]; then
        echo "Тест $case_no: код Godot $code, проверка $result, ожидалось $expected" >&2
    fi
    if [ "$result" -ne 0 ]; then
        cat "$log"
        exit 1
    fi
    if [ "$verbose" = yes ]; then
        print_case_summary
    fi
}
