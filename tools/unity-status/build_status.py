#!/usr/bin/env python3
"""Build the U-90 Unity migration table by task, Godot source, Unity implementation and verification status.

Read local sources without network access
  docs/unity-board.html          kvartal-board-state block with status, work completed, verification and next steps
  docs/unity/parity-table.md     section 7 with U-xx tasks and their input Godot files
  tools/unity-status/prs.json    PR snapshot (--refresh-prs requires gh)
  Repository tree               check whether unity/... paths on the board exist on main

Generate docs/unity/status.md. Never edit it by hand.

  python3 tools/unity-status/build_status.py            Write docs/unity/status.md
  python3 tools/unity-status/build_status.py --check    Exit 1 if status.md is stale
  python3 tools/unity-status/build_status.py --refresh-prs   Refresh the PR snapshot via gh api
"""
import argparse
import json
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BOARD = ROOT / "docs" / "unity-board.html"
PARITY = ROOT / "docs" / "unity" / "parity-table.md"
PRS = ROOT / "tools" / "unity-status" / "prs.json"
OUT = ROOT / "docs" / "unity" / "status.md"
REPO = "rullina/kvartal01"
REPO_URL = "https://github.com/" + REPO

TASK_RE = re.compile(r"(?<![a-z0-9])U-\d{2}[a-z]?(?![a-z0-9])", re.I | re.ASCII)
STALE_STATUS_RE = re.compile(r"[Чч]ерновик|на проверке|PR открыт|, PR$|PR\s*$")
NOT_CHECKED_RE = re.compile(r"[Нн]е\s+(?:проверен\w*|проверял\w*|запускал\w*|запуска\w*|сверял\w*)")
UNITY_PATH_RE = re.compile(r"(?<!docs/)unity/Kvartal[A-Za-z0-9_.~/\-]*")
DOC_RE = re.compile(r"docs/unity/[A-Za-z0-9_\-]+\.md")


# ----------------------------------------------------------------------------- Parsing

def parse_board(html):
    m = re.search(r'<script type="application/json" id="kvartal-board-state">(.*?)</script>', html, re.S)
    if not m:
        raise SystemExit("в docs/unity-board.html нет блока kvartal-board-state")
    return json.loads(m.group(1))


def parse_tasks(md):
    """Section 7 rows use | U-xx | Name | Input | Output | Criterion | Depends on |."""
    tasks = {}
    wave = ""
    for line in md.splitlines():
        if line.startswith("### "):
            wave = line[4:].strip()
            continue
        m = re.match(r"\|\s*(U-\d{2}[a-z]?)\s*\|", line)
        if not m or not wave:
            continue
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        if len(cells) < 6:
            continue
        tid = cells[0]
        inputs = re.findall(r"`([^`]+)`", cells[2])
        tasks[tid] = {
            "id": tid, "name": cells[1], "wave": wave,
            "godot": [p for p in inputs if "/" in p or p.endswith((".gd", ".tscn", ".gdshader", ".md", ".tres"))],
            "needs": cells[5],
        }
    return tasks


def task_numbers(text):
    return list(dict.fromkeys("U-" + match[2:].lower() for match in TASK_RE.findall(text)))


def entry_tasks(entry):
    """Extract task numbers from the card label and ID (u01b-importer or u-01b-importer)."""
    card_id = re.sub(r"^u(?=\d{2})", "U-", entry["id"], flags=re.I)
    return task_numbers(entry.get("label", "") + " " + card_id)


def table_tasks(numbers, tasks):
    """Use a subtask’s own row when present. Otherwise use its parent if known."""
    resolved = []
    for number in numbers:
        parent = number[:-1]
        if number not in tasks and number[-1].isalpha() and parent in tasks:
            number = parent
        if number not in resolved:
            resolved.append(number)
    return resolved


def split_verified(text):
    """Split verified into checked and unchecked statements at sentence boundaries."""
    ok, no = [], []
    for s in re.split(r"(?<=[.;])\s+(?=[А-ЯA-Z])", (text or "").strip()):
        s = s.strip().rstrip(";")
        if not s:
            continue
        (no if NOT_CHECKED_RE.search(s) else ok).append(s)
    return " ".join(ok), " ".join(no)


def unity_paths(entry):
    text = " ".join(str(entry.get(k, "")) for k in ("detail", "done", "result", "next"))
    paths = []
    for p in UNITY_PATH_RE.findall(text) + DOC_RE.findall(text):
        p = p.rstrip(".,:;")
        # Also accept paths from branch links (…/tree/<branch>/unity/…).
        if p not in paths:
            paths.append(p)
    return paths


def pr_numbers(entry):
    text = " ".join(str(entry.get(k, "")) for k in ("status", "result", "detail", "done"))
    nums = []
    for n in re.findall(r"/pull/(\d+)|PR\s*#(\d+)", text):
        v = int(n[0] or n[1])
        if v not in nums:
            nums.append(v)
    return nums


# ----------------------------------------------------------------------------- PR

def load_prs():
    if not PRS.exists():
        return {"fetched": "", "prs": []}
    return json.loads(PRS.read_text(encoding="utf-8"))


def pr_state(pr):
    if pr.get("merged"):
        return "слит"
    if pr["state"] == "closed":
        return "закрыт"
    return "черновик" if pr.get("draft") else "открыт"


def refresh_prs():
    out, page = [], 1
    while True:
        r = subprocess.run(["gh", "api", f"repos/{REPO}/pulls?state=all&per_page=100&page={page}"],
                           capture_output=True, text=True)
        if r.returncode != 0:
            raise SystemExit("gh api не сработал: " + r.stderr.strip())
        chunk = json.loads(r.stdout)
        for p in chunk:
            out.append({"number": p["number"], "title": p["title"], "state": p["state"],
                        "draft": bool(p.get("draft")), "merged": bool(p.get("merged_at")),
                        "head": p["head"]["ref"]})
        if len(chunk) < 100:
            break
        page += 1
    out.sort(key=lambda p: p["number"])
    fetched = subprocess.run(["date", "-u", "+%Y-%m-%dT%H:%MZ"], capture_output=True, text=True).stdout.strip()
    PRS.write_text(json.dumps({"fetched": fetched, "prs": out}, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    print(f"снимок PR: {len(out)} шт., {fetched}")


# ----------------------------------------------------------------------------- Assembly

def esc(s):
    return (s or "").replace("|", "\\|").replace("\n", " ").strip()


def short(s, n=300):
    s = esc(s)
    return s if len(s) <= n else s[: n - 1].rstrip() + "…"


def collect(board, tasks, prs, repo_root=ROOT):
    """Return task rows and a list of notes."""
    by_task = {t: [] for t in tasks}
    orphans, unknown = [], []
    for e in board:
        ids = entry_tasks(e)
        if not ids:
            if "verified" in e or "done" in e:
                orphans.append(e)
            continue
        for t in table_tasks(ids, tasks):
            if t in by_task:
                by_task[t].append(e)
            else:
                unknown.append((t, e))
    pr_by_num = {p["number"]: p for p in prs["prs"]}
    pr_by_task = {t: [] for t in tasks}
    for p in prs["prs"]:
        for t in table_tasks(task_numbers(p["title"]), tasks):
            if t in pr_by_task and p["number"] not in [x["number"] for x in pr_by_task[t]]:
                pr_by_task[t].append(p)
    rows = []
    for tid, t in tasks.items():
        entries = by_task[tid]
        plist = list(pr_by_task[tid])
        for e in entries:
            for n in pr_numbers(e):
                if n in pr_by_num and n not in [x["number"] for x in plist]:
                    plist.append(pr_by_num[n])
        plist.sort(key=lambda p: p["number"])
        ok, no, status, paths, nexts, updated = [], [], [], [], [], ""
        for e in entries:
            o, n = split_verified(e.get("verified", ""))
            if o:
                ok.append(o)
            if n:
                no.append(n)
            if e.get("status"):
                status.append(e["status"])
            for p in unity_paths(e):
                if p not in paths:
                    paths.append(p)
            if e.get("next"):
                nexts.append(e["next"])
            updated = max(updated, e.get("updated", "") or "")
        in_main = [p for p in paths if (repo_root / p).exists()]
        state = derive_state(entries, plist)
        rows.append({
            "task": tid, "state": state, "status": status, "prs": plist, "ok": ok, "no": no,
            "paths": paths, "in_main": in_main, "next": nexts, "updated": updated,
            "has_entry": bool(entries),
        })
    return rows, orphans, unknown


def derive_state(entries, plist):
    if any(p["merged"] for p in plist):
        return "слит в main"
    if any(p["state"] == "open" for p in plist):
        return "PR открыт"
    if entries:
        return "на доске, PR нет"
    return "не начато"


def pr_cell(plist):
    return ", ".join(f"[#{p['number']}]({REPO_URL}/pull/{p['number']}) {pr_state(p)}" for p in plist) or "нет"


def unity_cell(r):
    if not r["paths"]:
        return "нет"
    shown = []
    for p in r["paths"][:3]:
        mark = "в main" if p in r["in_main"] else "не в main"
        shown.append(f"`{p}` ({mark})")
    more = len(r["paths"]) - 3
    return "<br>".join(shown) + (f"<br>и ещё {more}" if more > 0 else "")


def godot_cell(t):
    g = t["godot"]
    if not g:
        return "—"
    shown = [f"`{p}`" for p in g[:4]]
    return "<br>".join(shown) + (f"<br>и ещё {len(g) - 4}" if len(g) > 4 else "")


def render(board, tasks, prs, repo_root=ROOT):
    rows, orphans, unknown = collect(board, tasks, prs, repo_root)
    last = max([e.get("updated", "") or "" for e in board] or [""])
    states = {}
    for r in rows:
        states[r["state"]] = states.get(r["state"], 0) + 1
    L = []
    L.append("# Статус переноса на Unity: задача → Godot → Unity → проверено / не проверено")
    L.append("")
    L.append(f"Репозиторий: [{REPO}]({REPO_URL}). **Файл собран скриптом, руками не править:** `python3 tools/unity-status/build_status.py`.")
    L.append("")
    L.append("Источники: запись каждой задачи на доске [`docs/unity-board.html`](../unity-board.html) (блок `kvartal-board-state`), список задач и их вход из [`parity-table.md`](parity-table.md) (раздел 7), "
             f"снимок PR `tools/unity-status/prs.json` (на {prs['fetched'] or 'дату не записана'}; обновляется `--refresh-prs`), наличие путей `unity/…` в дереве репозитория. "
             f"Последнее обновление записей на доске: {last or 'нет данных'}.")
    L.append("")
    L.append("**Как читать.** «Проверено» и «не проверено» берутся из поля `verified` записи на доске: предложения со словами «не проверено / не запускался» идут во второй столбец, остальные в первый. Записал это исполнитель задачи, скрипт ничего не проверяет сам. "
             "Windows, видеокарта, FPS и звук в наушниках по умолчанию не проверены нигде, пока владелец не скажет иное. Состояние «слит в main» берётся из снимка PR, он может отстать.")
    L.append("")
    total = len(rows)
    L.append("## Сводка")
    L.append("")
    L.append(f"Задач в `parity-table.md`: {total}. " + "; ".join(f"{k}: {v}" for k, v in sorted(states.items(), key=lambda kv: -kv[1])) + ".")
    unity_checked = sum(1 for r in rows if any("Unity" in s for s in r["ok"]))
    L.append("")
    L.append("В Unity не запускалась ни одна задача: в облаке Unity нет, все проверки идут на dotnet 8 и Godot 4.6.2 headless." if unity_checked == 0
             else "Есть задачи, где в «проверено» упомянут Unity; проверьте их строки.")
    L.append("")
    cur = None
    for i, r in enumerate(rows):
        t = tasks[r["task"]]
        if t["wave"] != cur:
            cur = t["wave"]
            L.append(f"## {cur}")
            L.append("")
            L.append("| Задача | Godot (вход) | Unity | Состояние | PR | Проверено | Не проверено | Дальше |")
            L.append("|---|---|---|---|---|---|---|---|")
        name = f"**{r['task']}** {esc(t['name'])}"
        L.append("| " + " | ".join([
            name, godot_cell(t), unity_cell(r),
            r["state"] + (f"<br>доска: {short('; '.join(r['status']), 120)}" if r["status"] else ""),
            pr_cell(r["prs"]),
            short(" ".join(r["ok"]), 420) or "—",
            short(" ".join(r["no"]), 320) or ("всё, что не названо в «проверено»" if r["ok"] else "—"),
            short(" ".join(r["next"]), 200) or "—",
        ]) + " |")
        if i == len(rows) - 1 or tasks[rows[i + 1]["task"]]["wave"] != cur:
            L.append("")
    if orphans:
        L.append("## Записи на доске без номера задачи")
        L.append("")
        L.append("| Запись | Статус | Проверено | Не проверено |")
        L.append("|---|---|---|---|")
        for e in orphans:
            o, n = split_verified(e.get("verified", ""))
            L.append(f"| {esc(e.get('label'))} (`{e['id']}`) | {esc(e.get('status'))} | {short(o, 200) or '—'} | {short(n, 200) or '—'} |")
        L.append("")
    if unknown:
        L.append("## Номера задач на доске, которых нет в parity-table.md")
        L.append("")
        for t, e in unknown:
            L.append(f"- {t}: запись `{e['id']}` ({esc(e.get('label'))})")
        L.append("")
    stale = [r for r in rows if r["state"] == "слит в main" and any(STALE_STATUS_RE.search(x) for x in r["status"])]
    L.append("## Расхождения: PR слит, а на доске статус прежний")
    L.append("")
    if stale:
        for r in stale:
            L.append(f"- {r['task']}: на доске «{esc('; '.join(r['status']))}», а PR {', '.join('#%d' % p['number'] for p in r['prs'] if p['merged'])} слит. Нужно обновить запись.")
    else:
        L.append("Нет.")
    L.append("")
    nostart = [r["task"] for r in rows if not r["has_entry"] and not r["prs"]]
    L.append("## Не начато (нет ни записи на доске, ни PR)")
    L.append("")
    L.append(", ".join(f"{t} {esc(tasks[t]['name'])}" for t in nostart) if nostart else "Все задачи начаты.")
    L.append("")
    L.append("## Что может проверить только владелец")
    L.append("")
    L.append("Слух (шаги, шины, глушение, голос), ощущение движения и камеры, FPS на RTX 3060, сборка и поведение на Windows, художественное сходство кадров, отдача оружия. Подробнее: [`test-map.md`](test-map.md).")
    L.append("")
    return "\n".join(L)


def build(repo_root=ROOT):
    board = parse_board((repo_root / "docs" / "unity-board.html").read_text(encoding="utf-8"))
    tasks = parse_tasks((repo_root / "docs" / "unity" / "parity-table.md").read_text(encoding="utf-8"))
    prs_path = repo_root / "tools" / "unity-status" / "prs.json"
    prs = json.loads(prs_path.read_text(encoding="utf-8")) if prs_path.exists() else {"fetched": "", "prs": []}
    return render(board, tasks, prs, repo_root)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--check", action="store_true", help="код 1, если docs/unity/status.md устарел")
    ap.add_argument("--refresh-prs", action="store_true", help="обновить tools/unity-status/prs.json через gh api")
    ap.add_argument("--out", help="записать в другой файл")
    a = ap.parse_args()
    if a.refresh_prs:
        refresh_prs()
    text = build()
    if not text.endswith("\n"):
        text += "\n"
    if a.check:
        cur = OUT.read_text(encoding="utf-8") if OUT.exists() else ""
        if cur != text:
            print("docs/unity/status.md устарел: python3 tools/unity-status/build_status.py")
            return 1
        print("docs/unity/status.md актуален")
        return 0
    target = Path(a.out) if a.out else OUT
    target.write_text(text, encoding="utf-8")
    print(f"записано {target.relative_to(ROOT) if target.is_relative_to(ROOT) else target}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
