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
# Keep legacy cards readable while new cards use English.
STALE_STATUS_RE = re.compile(
    r"черновик|черновой PR|на проверке|PR открыт|\b(?:draft|in review|under review|open PR|PR (?:is )?open)\b|PR\s*$",
    re.I,
)
NOT_CHECKED_RE = re.compile(
    r"\bне\s+(?:проверен\w*|проверял\w*|запускал\w*|запуска\w*|сверял\w*|подтвержден\w*|зафиксирован\w*)"
    r"|\b(?:unverified|unchecked|untested|unconfirmed|unrecorded|unrun|skipped|pending|never arrived)\b"
    r"|\b(?:not|never|\w+n['’]t)\s+(?:yet\s+|been\s+)*(?:check(?:ed)?|test(?:ed)?|run|launch(?:ed)?|"
    r"verif(?:y|ied)|compar(?:e|ed)|confirm(?:ed)?|record(?:ed)?|validat(?:e|ed)|compil(?:e|ed))\b",
    re.I,
)
UNITY_PATH_RE = re.compile(r"(?<!docs/)unity/Kvartal[A-Za-z0-9_.~/\-]*")
DOC_RE = re.compile(r"docs/unity/[A-Za-z0-9_\-]+\.md")


# ----------------------------------------------------------------------------- Parsing

def parse_board(html):
    m = re.search(r'<script type="application/json" id="kvartal-board-state">(.*?)</script>', html, re.S)
    if not m:
        raise SystemExit("Missing kvartal-board-state in docs/unity-board.html")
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
    for s in re.split(r"(?<=;)\s+|(?<=\.)\s+(?=[А-ЯЁA-Z]|not\b|unverified\b|untested\b|unchecked\b)", (text or "").strip()):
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
        return "merged"
    if pr["state"] == "closed":
        return "closed"
    return "draft" if pr.get("draft") else "open"


def refresh_prs():
    out, page = [], 1
    while True:
        r = subprocess.run(["gh", "api", f"repos/{REPO}/pulls?state=all&per_page=100&page={page}"],
                           capture_output=True, text=True)
        if r.returncode != 0:
            raise SystemExit("gh api failed: " + r.stderr.strip())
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
    print(f"Saved {len(out)} PRs at {fetched}")


# ----------------------------------------------------------------------------- Assembly

def esc(s):
    return (s or "").replace("|", "\\|").replace("\n", " ").strip()


def next_step(entry):
    """Show current editor commands in the report without editing the original board."""
    text = entry["next"]
    if entry.get("id") == "u02-assets":
        text = text.replace("“Проверить аватары Rocketbox”", "“Kvartal/Assets/Check Rocketbox Avatars”")
        text = text.replace("“Проверить покой скелета”", "“Kvartal/Assets/Compare Rest Poses (Godot vs Unity)”")
    return text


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
                nexts.append(next_step(e))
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
        return "merged into main"
    if any(p["state"] == "open" for p in plist):
        return "open PR"
    if entries:
        return "on board, no PR"
    return "not started"


def pr_cell(plist):
    return ", ".join(f"[#{p['number']}]({REPO_URL}/pull/{p['number']}) {pr_state(p)}" for p in plist) or "none"


def unity_cell(r):
    if not r["paths"]:
        return "none"
    shown = []
    for p in r["paths"][:3]:
        mark = "in main" if p in r["in_main"] else "missing from main"
        shown.append(f"`{p}` ({mark})")
    more = len(r["paths"]) - 3
    return "<br>".join(shown) + (f"<br>{more} more" if more > 0 else "")


def godot_cell(t):
    g = t["godot"]
    if not g:
        return "—"
    shown = [f"`{p}`" for p in g[:4]]
    return "<br>".join(shown) + (f"<br>{len(g) - 4} more" if len(g) > 4 else "")


def render(board, tasks, prs, repo_root=ROOT):
    rows, orphans, unknown = collect(board, tasks, prs, repo_root)
    last = max([e.get("updated", "") or "" for e in board] or [""])
    states = {}
    for r in rows:
        states[r["state"]] = states.get(r["state"], 0) + 1
    L = []
    L.append("# Unity migration status")
    L.append("")
    L.append(f"[{REPO}]({REPO_URL}) · **Do not edit this generated file by hand.** Run `python3 tools/unity-status/build_status.py` to update it.")
    L.append("")
    L.append(f"The [board](../unity-board.html) (`kvartal-board-state`, last update {last or 'unknown'}) supplies progress. "
             "[Section 7 of the parity table](parity-table.md) supplies tasks and Godot inputs. "
             "Path checks use the local repository tree. "
             f"PR states come from `tools/unity-status/prs.json` ({prs['fetched'] or 'date unknown'}). "
             "The snapshot may lag behind main. Use `--refresh-prs` to refresh it.")
    L.append("")
    L.append("**Reading the evidence.** The script separates explicit gaps such as “not tested” or “not run” "
             "from other statements in each contributor’s `verified` field. It runs no checks itself. "
             "Treat Windows, GPU, FPS and headphone audio as unverified unless the owner confirms them.")
    L.append("")
    total = len(rows)
    L.append("## Summary")
    L.append("")
    counts = ", ".join(f"{v} {k}" for k, v in sorted(states.items(), key=lambda kv: -kv[1]))
    L.append(f"{total} tasks in `parity-table.md`. {counts}.")
    unity_checked = sum(1 for r in rows if any("Unity" in s for s in r["ok"]))
    L.append("")
    L.append("No tasks report Unity checks. Cloud checks used dotnet 8 and headless Godot 4.6.2 without Unity." if unity_checked == 0
             else "Some reported checks mention Unity. Read those rows to see what actually ran.")
    L.append("")
    cur = None
    for i, r in enumerate(rows):
        t = tasks[r["task"]]
        if t["wave"] != cur:
            cur = t["wave"]
            L.append(f"## {cur}")
            L.append("")
            L.append("| Task | Godot input | Unity | State | PR | Reported checks | Unverified | Next |")
            L.append("|---|---|---|---|---|---|---|---|")
        name = f"**{r['task']}** {esc(t['name'])}"
        L.append("| " + " | ".join([
            name, godot_cell(t), unity_cell(r),
            r["state"] + (f"<br>Board · {esc(' · '.join(r['status']))}" if r["status"] else ""),
            pr_cell(r["prs"]),
            esc(" ".join(r["ok"])) or "—",
            esc(" ".join(r["no"])) or ("Anything outside the reported checks" if r["ok"] else "—"),
            esc(" ".join(r["next"])) or "—",
        ]) + " |")
        if i == len(rows) - 1 or tasks[rows[i + 1]["task"]]["wave"] != cur:
            L.append("")
    if orphans:
        L.append("## Board entries without a task number")
        L.append("")
        L.append("| Entry | Status | Reported checks | Unverified |")
        L.append("|---|---|---|---|")
        for e in orphans:
            o, n = split_verified(e.get("verified", ""))
            L.append(f"| {esc(e.get('label'))} (`{e['id']}`) | {esc(e.get('status'))} | {esc(o) or '—'} | {esc(n) or '—'} |")
        L.append("")
    if unknown:
        L.append("## Board tasks missing from parity-table.md")
        L.append("")
        for t, e in unknown:
            L.append(f"- {t} · `{e['id']}` ({esc(e.get('label'))})")
        L.append("")
    stale = [r for r in rows if r["state"] == "merged into main" and any(STALE_STATUS_RE.search(x) for x in r["status"])]
    L.append("## Merged PRs with stale board entries")
    L.append("")
    if stale:
        for r in stale:
            merged = ", ".join(f"#{p['number']}" for p in r["prs"] if p["merged"])
            L.append(f"- {r['task']} · Update “{esc(' · '.join(r['status']))}” on the board. Merged PRs include {merged}.")
    else:
        L.append("None.")
    L.append("")
    nostart = [r["task"] for r in rows if not r["has_entry"] and not r["prs"]]
    L.append("## Not started (no board entry or PR)")
    L.append("")
    L.append(", ".join(f"{t} {esc(tasks[t]['name'])}" for t in nostart) if nostart else "All tasks have started.")
    L.append("")
    L.append("## Owner-only checks")
    L.append("")
    L.append("Assess audio by ear (steps, buses, muffling, voice), movement and camera feel, FPS on the RTX 3060, "
             "Windows build and behavior, visual fidelity and weapon recoil. See [`test-map.md`](test-map.md).")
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
    ap.add_argument("--check", action="store_true", help="exit 1 if docs/unity/status.md is stale")
    ap.add_argument("--refresh-prs", action="store_true", help="refresh tools/unity-status/prs.json via gh api")
    ap.add_argument("--out", help="write to another file")
    a = ap.parse_args()
    if a.refresh_prs:
        refresh_prs()
    text = build()
    if not text.endswith("\n"):
        text += "\n"
    if a.check:
        cur = OUT.read_text(encoding="utf-8") if OUT.exists() else ""
        if cur != text:
            print("Stale docs/unity/status.md. Run python3 tools/unity-status/build_status.py")
            return 1
        print("docs/unity/status.md is current")
        return 0
    target = Path(a.out) if a.out else OUT
    target.write_text(text, encoding="utf-8")
    print(f"Wrote {target.relative_to(ROOT) if target.is_relative_to(ROOT) else target}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
