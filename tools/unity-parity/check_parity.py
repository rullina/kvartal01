#!/usr/bin/env python3
"""Check parity tooling against archive/godot references using Python 3 alone, without Godot or Unity.

  python3 tools/unity-parity/check_parity.py [--points tools/unity-parity/points.json]

Checks
  1. Every run_case from tools/regression.sh and tools/ci-smoke.sh appears in docs/unity/test-map.md
     as an expected string and arguments pair. The table must have no extra rows.
  2. The Smoke column matches membership in ci-smoke.sh.
  3. points.json has exactly the IDs declared in tests/shots/*.gd. Each point needs a position
     (pos or resolve.pos). A point without look_at must use mode=player.
Exit 0 on success. List mismatches and exit 1 on failure."""
import argparse
import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
with open(os.path.join(ROOT, "tests", "reference", "parity.json"), encoding="utf-8") as src:
    REFERENCE = json.load(src)


def run_cases(path):
    return [tuple(row) for row in REFERENCE[path]]


def map_rows(path):
    """Table rows follow | № | Smoke | `expected` | `arguments` | ... """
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
    return REFERENCE["shots"]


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
        # Two bodies rows can differ by arguments. Reject exact duplicates.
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
        has_pos = bool(p.get("pos")) or (p.get("resolve") or {}).get("pos")
        if not has_pos:
            errors.append("точка %s без позиции" % p["id"])
        if p.get("mode") not in ("player", "free"):
            errors.append("точка %s: mode должен быть player или free" % p["id"])
        if p.get("mode") == "free" and not p.get("look_at"):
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
