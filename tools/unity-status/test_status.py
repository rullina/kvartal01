#!/usr/bin/env python3
"""Test build_status.py parsing, verification status splitting and assembly with synthetic and real repository data.
Run python3 tools/unity-status/test_status.py"""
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


# --- Parse task numbers
check(b.entry_tasks({"id": "sounddsp", "label": "U-71, U-72 · Claude (поток Boo)"}) == ["U-71", "U-72"], "two task numbers in label")
check(b.entry_tasks({"id": "u01", "label": "U-01 · Claude"}) == ["U-01"], "single task")
check(b.entry_tasks({"id": "gemini", "label": "Gemini Pro"}) == [], "entry without task")
check(b.entry_tasks({"id": "u00a", "label": "U-00a · Claude"}) == ["U-00a"], "subtask suffix")

# --- Split verified
ok, no = b.split_verified("dotnet run: failures=0. Не проверено: Unity, Windows. Unity не запускался; звук не проверялся.")
check(ok == "dotnet run: failures=0.", "reported checks: " + ok)
check("Unity, Windows" in no and "не запускался" in no and "не проверялся" in no, "unchecked: " + no)
ok, no = b.split_verified("Только чтение кода. Windows не запускались.")
check(ok == "Только чтение кода." and no == "Windows не запускались.", "review and Windows")
ok, no = b.split_verified("Числа 0–50 км/ч 5,03 с совпали. Они в допуске.")
check(no == "" and "5,03 с" in ok, "decimal comma is not a sentence boundary")
check(b.split_verified("") == ("", ""), "empty input")

for gap in ("Not checked: Unity.", "FPS untested.", "Windows hasn't been tested.", "Unity did not run.",
            "Graphics were not yet verified.", "Comparison still pending.", "ZIP never arrived.", "Skipped Windows.", "Unity never launched.",
            "Unity не сверялась.", "Звук не проверен.", "Не запускалось в Unity."):
    check(b.split_verified("Linux passed. " + gap) == ("Linux passed.", gap), "gap: " + gap)
check(b.split_verified("Linux passed; audio not checked.") == ("Linux passed", "audio not checked."),
      "lowercase gap after semicolon")
check(b.split_verified("5.03 s at 0–50 km/h. No errors.") == ("5.03 s at 0–50 km/h. No errors.", ""),
      "decimal point and negative finding")
check(b.split_verified("Unity was tested. No new requests while idle.")[1] == "", "valid negative observation")

# --- Paths and PRs
e = {"detail": "Code in unity/Kvartal01/Assets/Kvartal/Sound/ and docs/unity/audio-architecture.md.", "done": "", "result": "https://github.com/rullina/kvartal01/tree/x/unity/Kvartal01/Assets/Kvartal/Core/State", "status": "Merged, PR #5"}
paths = b.unity_paths(e)
check("unity/Kvartal01/Assets/Kvartal/Sound/" in paths, "Sound path")
check("docs/unity/audio-architecture.md" in paths, "document")
check("unity/Kvartal01/Assets/Kvartal/Core/State" in paths, "path from branch URL")
check(not any(p.startswith("unity/audio") for p in paths), "docs/unity/… is distinct from unity/…")
check(b.pr_numbers({"status": "PR #5", "result": "https://github.com/x/y/pull/7"}) == [7, 5] or sorted(b.pr_numbers({"status": "PR #5", "result": "https://github.com/x/y/pull/7"})) == [5, 7], "PR numbers")

# --- Parse the task table
md = """### Wave 1. Test

| id | Name | Input | Output | Acceptance criterion | Depends on |
|---|---|---|---|---|---|
| U-10 | Core | `scripts/core/*`, `game.gd` | output | criterion | U-00 |
| U-11 | Player | `scripts/player.gd` | output | criterion | U-00 |

### Wave 2. Other

| id | Name | Input | Output | Acceptance criterion | Depends on |
|---|---|---|---|---|---|
| U-20 | District | `scripts/district/*` | output | criterion | U-01 |
"""
tasks = b.parse_tasks(md)
check(list(tasks) == ["U-10", "U-11", "U-20"], "tasks: " + str(list(tasks)))
check(tasks["U-20"]["wave"] == "Wave 2. Other" and tasks["U-10"]["godot"] == ["scripts/core/*", "game.gd"], "wave and inputs")

# --- State and assembly
prs = {"fetched": "2026-01-01T00:00Z", "prs": [
    {"number": 1, "title": "unity: ядро (U-10)", "state": "closed", "draft": False, "merged": True, "head": "unity/core"},
    {"number": 2, "title": "unity: игрок (U-11)", "state": "open", "draft": True, "merged": False, "head": "unity/player"}]}
board = [
    {"id": "u10", "label": "U-10 · Claude", "status": "Draft PR #1", "verified": "dotnet test: 3 of 3. Unity was not run.", "next": "Adapter", "updated": "2026-01-01"},
    {"id": "mentor", "label": "Mentor", "status": "Documents", "verified": "Read only."},
]
with tempfile.TemporaryDirectory() as d:
    text = b.render(board, tasks, prs, Path(d))
check("| **U-10** Core |" in text and "merged into main" in text, "U-10 merged")
check("open PR" in text and "[#2](" in text and "draft" in text, "U-11 draft")
check("not started" in text, "U-20 not started")
check("| dotnet test: 3 of 3. | Unity was not run. |" in text, "checked and unchecked columns")
check("U-10 · Update “Draft PR #1” on the board. Merged PRs include #1" in text, "stale status")
check("Board entries without a task number" in text and "Mentor" in text, "separate table for entries without IDs")
check("U-20 District" in text.split("## Not started")[1], "U-20 listed as not started")
check(b.render(board, tasks, prs, Path(".")) == b.render(board, tasks, prs, Path(".")), "deterministic output")

# Long cards must preserve PR numbers, observed failures and limits on verification.
prefix = "Detail " * 65
observed = prefix + "Timeout at 24 of 30 points."
missing = prefix + "Comparison ZIP never arrived."
long_card = dict(board[0], status=prefix + "PR #126", verified=observed + " " + missing, next=prefix + "Retry.")
long_note = dict(board[1], verified=long_card["verified"])
long_report = b.render([long_card, long_note], tasks, prs)
check(long_report.count(f"| {observed} | {missing} |") == 2, "full evidence in both tables")
check(prefix + "PR #126" in long_report and prefix + "Retry." in long_report, "full status and next action")

# Legacy boards and English cards must associate the same tasks, gaps and stale PRs.
for status, verified in [
    ("Черновик PR #1", "dotnet test: 3 из 3. Unity не запускался."),
    ("Draft PR #1", "dotnet test: 3 of 3. Unity was not run."),
    ("На проверке", "dotnet test: 3 из 3. Не проверено: Unity."),
    ("In review", "dotnet test: 3 of 3. Not tested: Unity."),
    ("PR открыт", "dotnet test: 3 из 3. Unity не проверялась."),
    ("PR open", "dotnet test: 3 of 3. Unity remains unverified."),
]:
    cards = [dict(board[0], status=status, verified=verified)]
    encoded = '<script type="application/json" id="kvartal-board-state">' + json.dumps(cards) + '</script>'
    parsed = b.parse_board(encoded)
    check(parsed == cards, "board JSON round trip")
    rows, orphans, unknown = b.collect(parsed, tasks, prs)
    check(rows[0]["state"] == "merged into main" and not orphans and not unknown, "legacy task lookup")
    check(rows[0]["ok"][0].startswith("dotnet") and "Unity" not in rows[0]["ok"][0] and
          "Unity" in rows[0]["no"][0], "gap classification for " + status)
    check("U-10 · Update “" + status + "”" in b.render(parsed, tasks, prs), "stale " + status)
check(not b.STALE_STATUS_RE.search("Merged into main (PR #1)"), "current status")

# One card or PR can name a parent and several of its subtasks together.
stages = {"U-01": {}, "U-01c": {}}
importer = {"id": "u01b-importer", "label": "U-01 и U-01b", "status": "importer"}
explicit = {"id": "u-01c", "label": "U-01c", "status": "own row"}
unlisted = {"id": "u99b", "label": "U-99b"}
stage_prs = {"prs": [
    {"number": 7, "title": "U-01a, U-01b и U-01", "state": "open", "merged": False},
    {"number": 8, "title": "U-01c", "state": "open", "merged": False},
]}
rows, _, unknown = b.collect([importer, explicit, unlisted], stages, stage_prs)
check(b.entry_tasks({"id": "u01b-importer"}) == ["U-01b"], "subtask ID only")
check(rows[0]["status"] == ["importer"] and [p["number"] for p in rows[0]["prs"]] == [7],
      "card and PR appear once on parent row")
check(rows[1]["status"] == ["own row"] and [p["number"] for p in rows[1]["prs"]] == [8],
      "explicit subtask row takes precedence")
check(unknown == [("U-99b", unlisted)], "unknown family is reported")

# Only the legacy asset card needs its menu labels updated.
for card in ("u02-assets", "other"):
    check(b.next_step({"id": card, "next": "Keep this step."}) == "Keep this step.", "preserve other instructions")

# --- Real repository files
real = b.build()
check("Kvartal/Assets/Check Rocketbox Avatars" in real, "current avatar command")
check("Kvartal/Assets/Compare Rest Poses (Godot vs Unity)" in real, "current rest pose command")
tasks_real = b.parse_tasks(b.PARITY.read_text(encoding="utf-8"))
check(len(tasks_real) >= 30, f"{len(tasks_real)} tasks in parity-table.md")
check(all(t in real for t in tasks_real), "all parity-table.md tasks included")
check(real == b.build(), "deterministic build with repository data")
board_real = b.parse_board(b.BOARD.read_text(encoding="utf-8"))
check(len({e["id"] for e in board_real}) == len(board_real), "unique board IDs")
_, _, unknown = b.collect(board_real, tasks_real, b.load_prs())
for t, e in unknown:
    check(False, f"board entry {e['id']} lacks task {t} in parity-table.md")

print(f"[unity_status] failures={fails}")
sys.exit(1 if fails else 0)
