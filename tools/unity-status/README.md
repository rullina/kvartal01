# tools/unity-status (U-90)

Generate `docs/unity/status.md` to map migration tasks from Godot to Unity and separate recorded checks from gaps.

```
python3 tools/unity-status/build_status.py               # Rebuild docs/unity/status.md
python3 tools/unity-status/build_status.py --refresh-prs # Refresh the PR snapshot first (requires gh)
python3 tools/unity-status/build_status.py --check       # Exit 1 if status.md is stale
python3 tools/unity-status/test_status.py                # Test the generator
```

The generator reads `kvartal-board-state` in `docs/unity-board.html`, the task tables in section 7 of `docs/unity/parity-table.md`, the `prs.json` snapshot and the repository tree. Only `--refresh-prs` uses the network.

## How the report assigns evidence

- Match board entries by `U-xx` in their label or task ID. Associate PRs by task number in the title and PR numbers in the entry.
- Use a subtask row such as `U-01b` for its card and PRs when present. Otherwise use the parent row (`U-01`). If neither exists, report the unknown number.
- Use one sentence per result in `verified`. Start gaps with “Not checked”, “Not run” or “Unverified”. The parser also recognizes legacy Russian negatives. It splits sentences and semicolon-separated clauses, then lists explicit gaps separately from reported checks. It runs no tests and cannot interpret arbitrary prose.
- Flag discrepancies such as a merged PR whose card still says draft or in review.
- In `dotnet.yml`, CI tests the script and adds the table to the run summary. A stale `status.md` produces a warning without failing the run because board and PR updates can overlap.

To add a task, create a row in section 7 of `parity-table.md` and a board entry with `U-xx` in `label`. Entries without task numbers appear in a separate table.
