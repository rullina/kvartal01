#!/usr/bin/env python3
"""Сверка паритетного стенда с Godot-репозиторием (без Godot и Unity, только Python 3).

  python3 tools/unity-parity/check_parity.py [--points tools/unity-parity/points.json]

Проверяет:
  1. Каждая строка run_case из tools/regression.sh и tools/ci-smoke.sh есть в docs/unity/test-map.md
     (по паре «ожидаемая строка + аргументы»), и наоборот: лишних строк в таблице нет.
  2. Столбец «Smoke» в таблице совпадает с реальным составом ci-smoke.sh.
  3. points.json содержит ровно те "id", что объявлены в tests/shots/*.gd, у каждой точки есть
     позиция (pos или resolve.pos), у точки без look_at — mode=player.
Код возврата 0 — всё сходится, 1 — расхождения (печатаются списком)."""
import argparse
import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
RUN = re.compile(r"^run_case\s+'([^']*)'\s*(.*?)\s*$")


def run_cases(path):
    rows = []
    with open(os.path.join(ROOT, path), encoding="utf-8") as f:
        for line in f:
            m = RUN.match(line)
            if m:
                rows.append((m.group(1), m.group(2) or "—"))
    return rows


def map_rows(path):
    """Строки таблицы: | № | Smoke | `ожидание` | `аргументы` | ... """
    rows = []
    with open(os.path.join(ROOT, path), encoding="utf-8") as f:
        for line in f:
            if not re.match(r"^\| [RS]\d+ \|", line):
                continue
            cells = [c.strip() for c in line.strip().strip("|").split(" | ")]
            if len(cells) < 9:
                continue
            strip = lambda s: s.strip("`")
            rows.append({"no": cells[0], "smoke": cells[1] == "да", "expected": strip(cells[2]), "args": strip(cells[3])})
    return rows


def shot_ids():
    ids = []
    d = os.path.join(ROOT, "tests", "shots")
    for name in sorted(os.listdir(d)):
        if name.endswith(".gd"):
            with open(os.path.join(d, name), encoding="utf-8") as f:
                ids += re.findall(r'"id":\s*"([a-z0-9_]+)"', f.read())
    return ids


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--points", default=os.path.join(ROOT, "tools", "unity-parity", "points.json"))
    ap.add_argument("--map", default="docs/unity/test-map.md")
    a = ap.parse_args()
    errors = []

    reg = run_cases("tools/regression.sh")
    smoke = run_cases("tools/ci-smoke.sh")
    table = map_rows(a.map)
    table_keys = [(r["expected"], r["args"]) for r in table]
    all_cases = list(reg) + [c for c in smoke if c not in reg]
    for c in all_cases:
        if c not in table_keys:
            errors.append("нет в %s: %s %s" % (a.map, c[0], c[1]))
    for k in table_keys:
        if k not in all_cases:
            errors.append("лишняя строка в %s: %s %s" % (a.map, k[0], k[1]))
    if len(set(table_keys)) != len(table_keys):
        # две строки bodies с разными аргументами различаются аргументами, полные дубли — ошибка
        errors.append("в таблице есть полностью повторяющиеся строки")
    for r in table:
        key = (r["expected"], r["args"])
        if r["smoke"] != (key in smoke):
            errors.append("%s: столбец Smoke не совпадает с ci-smoke.sh" % r["no"])

    with open(a.points, encoding="utf-8") as f:
        doc = json.load(f)
    pts = doc["points"]
    want = shot_ids()
    got = [p["id"] for p in pts]
    for i in want:
        if i not in got:
            errors.append("точки %s нет в points.json" % i)
    for i in got:
        if i not in want:
            errors.append("точка %s есть в points.json, но не в tests/shots/*.gd" % i)
    if len(set(got)) != len(got):
        errors.append("повторяются id точек в points.json")
    for p in pts:
        has_pos = p.get("pos") is not None or (p.get("resolve") or {}).get("pos")
        if not has_pos:
            errors.append("точка %s без позиции" % p["id"])
        if p.get("mode") not in ("player", "free"):
            errors.append("точка %s: mode должен быть player или free" % p["id"])
        if p.get("mode") == "free" and p.get("look_at") is None:
            errors.append("точка %s: mode=free требует look_at" % p["id"])

    if errors:
        print("check_parity: %d расхождений" % len(errors))
        for e in errors:
            print("  -", e)
        return 1
    print("check_parity: OK — %d строк тестов (smoke %d), %d точек снимков" % (len(all_cases), len(smoke), len(pts)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
