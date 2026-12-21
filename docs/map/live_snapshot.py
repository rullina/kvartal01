#!/usr/bin/env python3
"""Build the read-only data file for the main Atlas from the existing GitHub sources."""

import json
import subprocess
import sys
from datetime import datetime, timezone
from pathlib import Path


REPO = "repos/rullina/kvartal01"
JOURNAL_ROLES = {"OWNER", "MEMBER", "COLLABORATOR"}


def github_rows(path, query=".[]", *, paginate=True):
    command = ["gh", "api", f"{REPO}/{path}", "--jq", query]
    if paginate:
        command.append("--paginate")
    result = subprocess.run(command, check=True, stdout=subprocess.PIPE, encoding="utf-8")
    return [json.loads(line) for line in result.stdout.splitlines()]


def fields(row, *keys):
    return {key: row[key] for key in keys}


def collect_snapshot():
    entries = []
    for comment in github_rows("issues/203/comments?per_page=100"):
        user = comment.get("user") or {}
        if (comment["author_association"] in JOURNAL_ROLES and user.get("type") == "User"
                and (comment.get("body") or "").strip().startswith("АТЛАС ")):
            entries.append({**fields(comment, "id", "body", "created_at", "author_association"),
                            "user": fields(user, "login", "type")})

    pulls = []
    for pull in github_rows("pulls?state=all&sort=updated&direction=desc&per_page=100"):
        pulls.append({**fields(pull, "number", "state", "title", "draft", "merged_at", "updated_at"),
                      "head": fields(pull["head"], "ref", "sha"),
                      "user": {"login": (pull.get("user") or {}).get("login", "ghost")}})

    runs = [fields(run, "id", "head_sha", "head_branch", "workflow_id", "status", "conclusion")
            for run in github_rows("actions/runs?event=pull_request&per_page=100",
                                   ".workflow_runs[]", paginate=False)]
    return {"version": 1, "entries": entries, "pulls": pulls, "runs": runs}


def write_snapshot(target, snapshot):
    if target.exists():
        previous = json.loads(target.read_text(encoding="utf-8"))
        previous.pop("updatedAt", None)
        if previous == snapshot:
            return

    snapshot["updatedAt"] = datetime.now(timezone.utc).isoformat(timespec="seconds")
    content = json.dumps(snapshot, ensure_ascii=False, separators=(",", ":"))
    temporary = target.with_suffix(".tmp")
    temporary.write_text(content + "\n", encoding="utf-8")
    temporary.replace(target)


if __name__ == "__main__":
    write_snapshot(Path(sys.argv[1]), collect_snapshot())
