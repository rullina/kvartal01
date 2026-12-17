#!/usr/bin/env python3
"""Сводка одного задания ci.yml. Читает журнал ci-common.sh, не запускает Godot."""
import argparse
import html
import json
import os
from pathlib import Path
import re
import shlex
import time

NAMES = {
    "download": "Загрузка Godot", "checksum": "SHA-256 архива",
    "unpack": "Распаковка", "install": "Установка",
    "import": "Импорт", "smoke": "Быстрые тесты", "regression": "Полная регрессия",
}
STATUS = {
    "passed": "успех", "failed": "сбой", "timeout": "таймаут", "interrupted": "прерван",
    "incomplete": "неполные данные", "not_run": "не запускался",
}
REASONS = {
    "exit": "ненулевой код процесса", "marker": "найден признак ошибки",
    "http": "загрузка не завершилась ответом HTTP 200",
    "missing": "нет ожидаемой строки", "tee": "сбой записи лога", "timeout": "исчерпан лимит",
}
ANSI = re.compile(r"\x1b\[[0-?]*[ -/]*[@-~]")
FAILURE = re.compile(r"SCRIPT ERROR|Parse Error|Failed to load script|\[check\] FAIL|"
                     r"\b(?:failures|errors)=[1-9]\d*|Segmentation fault|FATAL", re.I)
ERROR = re.compile(r"ERROR:|\bFAIL(?:ED)?\b|^(?:curl|unzip|install|timeout):|^HTTP (?!200$)\d{3}$|"
                   r"timed? ?out|killed|terminated|aborted|not found|no such file", re.I)
SENSITIVE = re.compile(r"""(?:(?<!unexpected )token|authorization|password|secret(?:_key)?|api[_-]?key)['"]?\s*[:=]|"""
                       r"bearer |gh[pousr]_|github_pat_|https?://[^/\s]*@|[?&]\w+=|::add-mask::", re.I)


def clean(text):
    text = ANSI.sub("", text).strip()
    if SENSITIVE.search(text):
        return "[строка скрыта]"
    return "".join(c for c in text if c.isprintable())


def scan_log(path, expected):
    # Ошибки разбора часто идут после сотен некритичных ERROR при импорте.
    primary, other = [], []
    last = version = observed = ""
    tag = re.match(r"\[[\w-]+\]|\w+=", expected)
    found = location = False
    try:
        stream = path.open(encoding="utf-8", errors="replace")
    except OSError:
        return [], "лог отсутствует", version
    with stream:
        for line in stream:
            text = ANSI.sub("", line).strip()
            if not text:
                continue
            last = text
            if not version:
                match = re.search(r"Godot Engine v([0-9][\w.-]*)", text)
                if match:
                    version = match[1]
            found |= expected in text
            if tag and tag[0] in text:
                observed = clean(text)[:240]
            important = FAILURE.search(text)
            if important or (location and text.startswith("at:")):
                target = primary
            elif ERROR.search(text):
                target = other
            else:
                location = False
                continue
            location = bool(important)
            if len(target) < 8:
                value = clean(text)[:240]
                if value not in target:
                    target.append(value)
    note = ""
    if not last:
        note = "лог пуст"
    elif path.stem in ("smoke", "regression") and last != "OK":
        note = "нет финального OK"
    elif not found:
        note = REASONS["missing"]
        if observed and observed not in primary and observed not in other:
            primary.append(observed)
    elif not line.endswith("\n"):
        note = "последняя строка оборвана"
    return (primary + other)[:8], note, version


def record(folder, name, now):
    start, end, log = (folder / f"{name}.{ext}" for ext in ("start", "end", "log"))
    item = dict(name=name, status="not_run", seconds=None, code=None, result=None,
                command="", expected="", reason="", errors=[])
    if not any(path.exists() for path in (start, end, log)):
        return item
    item["status"] = "incomplete"
    try:
        # В .start последним идёт NUL, в .end — перевод строки.
        stamp, expected, *args, tail = start.read_text(errors="replace").split("\0")
        began = float(stamp)
        if tail or not args or not 0 < began <= now:
            raise ValueError
        item.update(expected=clean(expected), command=clean(shlex.join(args)))
    except (OSError, ValueError):
        item["reason"] = "нет полной записи о начале"
        began = None

    errors, note, version = scan_log(log, item["expected"])
    if name == "import" and version:
        item["version"] = version
    try:
        data = end.read_text()
        stamp, code, result, why = data.split()
        if why == "budget" and not start.exists():
            item.update(status="not_run", result=124, reason="исчерпан лимит до старта")
            return item
        finished, code, result = float(stamp), int(code), int(result)
        if not data.endswith("\n") or not 0 < finished <= now or (began and finished < began):
            raise ValueError
        item.update(code=code, result=result)
        if code == 124 or why == "timeout":
            item["status"] = "timeout"
        elif code in (130, 137, 143):
            item["status"] = "interrupted"
        elif result or code:
            item["status"] = "failed"
        elif began and (not note or (name in ("download", "unpack", "install") and note == "лог пуст")):
            item["status"] = "passed"
        if why != "ok":
            item["reason"] = REASONS.get(why, "сбой")
    except (OSError, ValueError):
        finished = now
        if began:
            item.update(status="interrupted" if not end.exists() else "incomplete",
                        reason="нет полной записи о завершении")
    if began:
        item["seconds"] = round(finished - began, 3)
    if item["status"] != "passed":
        item["errors"] = errors
        if note and note != item["reason"]:
            item["reason"] = ", ".join(filter(None, (item["reason"], note)))
    elif name == "download":
        # При успешном повторе curl сохраняет ошибки предыдущих попыток в stderr.
        item["retry_errors"] = [s for s in errors if re.match(r"curl: \(\d+\)", s)]
    return item


def collect(folder, job, now):
    stages = [record(folder, name, now) for name in ("download", "checksum", "unpack", "install", "import", job)]
    tests = {p.stem for p in folder.glob("case-*.*") if re.fullmatch(r"case-\d+", p.stem)}
    cases = [record(folder, name, now) for name in sorted(tests)]
    for stage, key in [(stages[-2], "IMPORT_OUTCOME"), (stages[-1], "TESTS_OUTCOME")]:
        outcome = os.getenv(key)
        if stage["status"] == "not_run" and not stage["reason"] and outcome and outcome != "skipped":
            stage.update(status="incomplete", reason=f"GitHub: {outcome}, нет записи этапа")
    if cases and stages[-1]["status"] in ("timeout", "interrupted"):
        if cases[-1]["status"] == "interrupted" and cases[-1]["code"] is None:
            cases[-1]["status"] = stages[-1]["status"]
    # Команда повтора зависит только от задания и номера в наборе на том же SHA.
    if stages[-2]["status"] != "not_run":
        stages[-2]["replay"] = f"bash tools/ci-replay.sh {job} import"
    for case in cases:
        number = int(case["name"].split("-")[1])
        if number > 0:
            case["replay"] = f"bash tools/ci-replay.sh {job} {number}"
    full = {"true": True, "false": False}.get(os.getenv("FULL"))
    return dict(job=job, sha=os.getenv("GITHUB_SHA", "неизвестен"),
                godot=stages[-2].get("version"), requested=os.getenv("GODOT_VERSION", "неизвестна"),
                setup=os.getenv("SETUP_OUTCOME"), cache=os.getenv("CACHE_OUTCOME"),
                full=full, stages=stages, cases=cases)


def title(row):
    if row["name"] in NAMES:
        return NAMES[row["name"]]
    scene = re.search(r"tests/[\w./-]+", row["command"])
    number = int(row["name"].split("-")[1])
    return f"Тест {number}" + (f" · {scene[0]}" if scene else "")


def markdown(report):
    job = report["job"]
    version = report["godot"] or f'{report["requested"]} (задано, версия не подтверждена)'
    lines = [f"## Godot · {NAMES[job]}", f'Godot `{version}` · SHA `{report["sha"]}`', ""]
    recovered = report["stages"][0].get("retry_errors")
    if recovered:
        lines += ["Загрузка Godot удалась после повтора.", "<pre>" + html.escape("\n".join(recovered)) + "</pre>", ""]
    for key, label in (("setup", "Подготовка Godot"), ("cache", "Кэш импорта")):
        if report[key] in ("failure", "cancelled"):
            outcome = "сбой" if report[key] == "failure" else "отмена"
            lines += [f'**{label} — {outcome}**', ""]
    failed_cases = [case for case in report["cases"] if case["status"] != "passed"]
    for row in report["stages"] + failed_cases:
        if row["status"] == "passed" or (row["status"] == "not_run" and not row["reason"]):
            continue
        if row["name"] == job and failed_cases:
            continue
        lines += [f'### {title(row)} · {STATUS[row["status"]]}', row["reason"], ""]
        if row.get("replay"):
            lines += ["Повтор с проверкой CI из корня проекта на указанном SHA",
                      f'<pre>{html.escape(row["replay"])}</pre>']
        elif row["command"]:
            lines += ["Повтор из корня проекта", f'<pre>{html.escape(row["command"])}</pre>']
        if row["expected"]:
            lines += [f'Ожидалось <code>{html.escape(row["expected"])}</code>']
        if row["errors"]:
            lines += ["<pre>" + html.escape("\n".join(row["errors"])) + "</pre>"]
        lines.append("")
    for group in ("stages", "cases"):
        rows = report[group]
        if not rows:
            continue
        if group == "cases":
            lines += ["<details>", f"<summary>Запущено тестов — {len(rows)}</summary>", ""]
        lines += ["| Этап | Статус | Секунды | Код процесса | Код проверки | Команда |",
                  "|---|---|---:|---:|---:|---|"]
        for row in rows:
            values = [str(row[k]) if row[k] is not None else "—" for k in ("seconds", "code", "result")]
            command = html.escape(row["command"]).replace("|", "&#124;")
            cell = f"<code>{command}</code>" if command else "—"
            if row.get("replay"):
                cell += f'<br>Повтор с проверкой CI — <code>{html.escape(row["replay"])}</code>'
            lines.append(f'| {title(row)} | {STATUS[row["status"]]} | {" | ".join(values)} | {cell} |')
        lines.append("")
        if group == "cases":
            lines += ["</details>", ""]
    if job == "smoke" and report["full"] is not None:
        if not report["full"]:
            lines.append("Полная регрессия не запускалась по условиям workflow.")
        elif report["stages"][-1]["result"] != 0:
            lines.append("Полная регрессия не запускалась из-за сбоя предыдущего задания.")
        else:
            lines.append("Полная регрессия — отдельное задание.")
    return "\n".join(lines) + "\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("job", choices=("smoke", "regression"))
    parser.add_argument("folder", type=Path)
    args = parser.parse_args()
    args.folder.mkdir(exist_ok=True, parents=True)
    data = collect(args.folder, args.job, time.time())
    (args.folder / "report.json").write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n")
    (args.folder / "report.md").write_text(markdown(data))


if __name__ == "__main__":
    main()
