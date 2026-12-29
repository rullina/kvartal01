# Coordination and delivery

[Project map](../../PROJECT.md) · [Rules](../../AGENTS.md)

## Project messages

The owner authorizes project messages on their behalf for assigned work in `rullina/kvartal01` only. This covers task creation and clarification, issue and PR comments, delivery notices and board updates. Respect service rules, granted access, privacy and delivery limits.

## Delivery

Bundle each delivery in one ZIP, even a single file. Include reports, measurements, and patches. Upload to GitHub Releases in `rullina/assets`, verify download, and share one link with its SHA-256. For team deliveries, give the lead the link and hash. If upload is unavailable, attach the ZIP in chat with hash and reason for manual transfer.

## Tools

Use appropriate integrations. If a new MCP server would help, name it, explain the step and benefit, and suggest connection. Stay within granted access. Consider unused integrations too, such as Blender MCP for geometry and scene checks.

## Checks

- Logic: run relevant .NET tests.
- Changed scenes and adapters: exercise them in their normal environment.
- Imports and builds: [Unity or GameCI](../unity/ci.md).
- Player experience: [FPS](../fps-rules.md) and [audit](../fps-audit.md).
- After each migration stage update [your board entry](#unity-board).

## Assignments

For a requested GitHub task include goal, boundaries, inputs, acceptance criteria, checks and [rules](../../AGENTS.md). Return the issue link. Use [delivery](#delivery) for files. A continuation prompt alone requires no ZIP.

Specify recommended model and effort in every assignment and handoff, including the continuation prompt. Reassess by remaining work, including older handoffs without recommendations.

- Sol Medium — clear local task and check.
- Sol High — substantial execution, clear plan, several checks.
- Astra High — hard design choices or coordinated changes across repositories.
- Other families — comparable capability and supported effort or review depth.

## Unity board

After each migration stage update or add your entry in `kvartal-board-state` in [unity-board.html](../unity-board.html). Set `status`, `done`, `verified` including gaps, `next` or blocker, `updated` date, and `result` link if available. Change others’ entries only to synchronize verified facts. If read-only or another worker owns the board, deliver `BOARD-UPDATE.md` with results for the coordinator to verify and apply.

## Git

Follow [branch and merge rules](../../AGENTS.md#git). Keep one direction per PR. With write access create, commit, push to your branch, and open a PR into main. Prefer small, frequent PRs. Standing owner authorization applies across chats and branch updates. Squash your PR after CI passes on the latest commit and GitHub confirms no conflicts. Check the current base, diff, required reviews and task-specific evidence. Green unrelated checks cannot satisfy a required test. Stop on missing evidence, conflicts or unresolved blockers. Recheck every head or base change, pin the verified head SHA and confirm the merge on main. Never auto-merge others’ PRs or [new Unity direction PRs](../unity/MASTER-PROMPT.md).

- Use `area/task`, e.g. `school/door-physics`. Prefix short English commits with the area. Never push directly to main, rewrite shared history, or force-push another worker’s branch.
- Keep Unity `.meta` with resources. Avoid unnecessary large files. Maximum 50 MB each. Keep engine and generated caches and raw paid FBX outside Git.
- Builds may go to Git, GitHub Releases, CI artifacts or external storage. In the manual Unity workflow `save_zip=true` retains the ZIP and `release=true` publishes a prerelease.

## Windows builds

Use `unity.yml` and the GameCI summary. See [CI](../unity/ci.md) and [local build and acceptance](../unity/courtyard-niva-demo.md). Storage: [Git](#git).
