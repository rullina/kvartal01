#!/usr/bin/env python3
"""Проверки build_status.py: разбор, деление «проверено / не проверено», сборка на искусственных данных и на настоящих файлах репозитория.
Запуск: python3 tools/unity-status/test_status.py"""
import json
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_status as b  # noqa: E402

fails = 0


def check(ok, label):
    global fails
    if not ok:
        fails += 1
        print("[check] FAIL " + label)


# --- разбор номеров задач
check(b.entry_tasks({"id": "sounddsp", "label": "U-71, U-72 · Claude (поток Boo)"}) == ["U-71", "U-72"], "два номера в подписи")
check(b.entry_tasks({"id": "u01", "label": "U-01 · Claude"}) == ["U-01"], "один номер")
check(b.entry_tasks({"id": "gemini", "label": "Gemini Pro"}) == [], "запись без задачи")
check(b.entry_tasks({"id": "u00a", "label": "U-00a · Claude"}) == ["U-00a"], "номер с буквой")

# --- деление verified
ok, no = b.split_verified("dotnet run: failures=0. Не проверено: Unity, Windows. Unity не запускался; звук не проверялся.")
check(ok == "dotnet run: failures=0.", "проверено: " + ok)
check("Unity, Windows" in no and "не запускался" in no and "не проверялся" in no, "не проверено: " + no)
ok, no = b.split_verified("Только чтение кода. Windows не запускались.")
check(ok == "Только чтение кода." and no == "Windows не запускались.", "чтение и Windows")
ok, no = b.split_verified("Числа 0–50 км/ч 5,03 с совпали. Они в допуске.")
check(no == "" and "5,03 с" in ok, "число с запятой не режет предложение")
check(b.split_verified("") == ("", ""), "пусто")

# --- пути и PR
e = {"detail": "Код в unity/Kvartal01/Assets/Kvartal/Sound/ и docs/unity/audio-architecture.md.", "done": "", "result": "https://github.com/rullina/kvartal01/tree/x/unity/Kvartal01/Assets/Kvartal/Core/State", "status": "Слито, PR #5"}
paths = b.unity_paths(e)
check("unity/Kvartal01/Assets/Kvartal/Sound/" in paths, "путь Sound")
check("docs/unity/audio-architecture.md" in paths, "документ")
check("unity/Kvartal01/Assets/Kvartal/Core/State" in paths, "путь из ссылки на ветку")
check(not any(p.startswith("unity/audio") for p in paths), "docs/unity/… не принимается за unity/…")
check(b.pr_numbers({"status": "PR #5", "result": "https://github.com/x/y/pull/7"}) == [7, 5] or sorted(b.pr_numbers({"status": "PR #5", "result": "https://github.com/x/y/pull/7"})) == [5, 7], "номера PR")

# --- разбор таблицы задач
md = """### Волна 1. Тест

| id | Название | Вход | Выход | Критерий приёмки | Зависит от |
|---|---|---|---|---|---|
| U-10 | Ядро | `scripts/core/*`, `game.gd` | выход | критерий | U-00 |
| U-11 | Игрок | `scripts/player.gd` | выход | критерий | U-00 |

### Волна 2. Другая

| id | Название | Вход | Выход | Критерий приёмки | Зависит от |
|---|---|---|---|---|---|
| U-20 | Район | `scripts/district/*` | выход | критерий | U-01 |
"""
tasks = b.parse_tasks(md)
check(list(tasks) == ["U-10", "U-11", "U-20"], "задачи: " + str(list(tasks)))
check(tasks["U-20"]["wave"] == "Волна 2. Другая" and tasks["U-10"]["godot"] == ["scripts/core/*", "game.gd"], "волна и вход")

# --- состояние и сборка
prs = {"fetched": "2026-01-01T00:00Z", "prs": [
    {"number": 1, "title": "unity: ядро (U-10)", "state": "closed", "draft": False, "merged": True, "head": "unity/core"},
    {"number": 2, "title": "unity: игрок (U-11)", "state": "open", "draft": True, "merged": False, "head": "unity/player"}]}
board = [
    {"id": "u10", "label": "U-10 · Claude", "status": "Черновик PR #1", "verified": "dotnet test: 3 из 3. Unity не запускался.", "next": "Адаптер", "updated": "2026-01-01"},
    {"id": "mentor", "label": "Ментор", "status": "Документы", "verified": "Только чтение."},
]
with tempfile.TemporaryDirectory() as d:
    text = b.render(board, tasks, prs, Path(d))
check("| **U-10** Ядро |" in text and "слит в main" in text, "U-10 слит")
check("PR открыт" in text and "[#2](" in text and "черновик" in text, "U-11 черновик")
check("не начато" in text, "U-20 не начато")
check("dotnet test: 3 из 3." in text and "Unity не запускался." in text, "проверено и не проверено разведены")
check("U-10: на доске «Черновик PR #1», а PR #1 слит" in text, "расхождение статуса найдено")
check("Записи на доске без номера задачи" in text and "Ментор" in text, "запись без номера в отдельной таблице")
check("U-20 Район" in text.split("## Не начато")[1], "U-20 в «не начато»")
check(b.render(board, tasks, prs, Path(".")) == b.render(board, tasks, prs, Path(".")), "детерминированность")

# Одна карточка или PR могут одновременно называть родителя и несколько его подэтапов.
stages = {"U-01": {}, "U-01c": {}}
importer = {"id": "u01b-importer", "label": "U-01 и U-01b", "status": "импортёр"}
explicit = {"id": "u-01c", "label": "U-01c", "status": "своя строка"}
unlisted = {"id": "u99b", "label": "U-99b"}
stage_prs = {"prs": [
    {"number": 7, "title": "U-01a, U-01b и U-01", "state": "open", "merged": False},
    {"number": 8, "title": "U-01c", "state": "open", "merged": False},
]}
rows, _, unknown = b.collect([importer, explicit, unlisted], stages, stage_prs)
check(b.entry_tasks({"id": "u01b-importer"}) == ["U-01b"], "номер подэтапа только в id")
check(rows[0]["status"] == ["импортёр"] and [p["number"] for p in rows[0]["prs"]] == [7],
      "карточка и PR попадают в строку родителя по одному разу")
check(rows[1]["status"] == ["своя строка"] and [p["number"] for p in rows[1]["prs"]] == [8],
      "явная строка подэтапа имеет приоритет")
check(unknown == [("U-99b", unlisted)], "неизвестное семейство видно в диагностике")

# --- настоящие файлы репозитория
real = b.build()
tasks_real = b.parse_tasks(b.PARITY.read_text(encoding="utf-8"))
check(len(tasks_real) >= 30, f"в parity-table.md {len(tasks_real)} задач")
check(all(t in real for t in tasks_real), "в таблице есть все задачи parity-table.md")
check(real == b.build(), "сборка на настоящих данных детерминирована")
board_real = b.parse_board(b.BOARD.read_text(encoding="utf-8"))
check(len({e["id"] for e in board_real}) == len(board_real), "id записей доски уникальны")
_, _, unknown = b.collect(board_real, tasks_real, b.load_prs())
for t, e in unknown:
    check(False, f"запись доски {e['id']}: задачи {t} нет в parity-table.md")

print(f"[unity_status] failures={fails}")
sys.exit(1 if fails else 0)
