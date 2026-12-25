# Coordination and delivery

[Project map](../../PROJECT.md) · [Rules](../../AGENTS.md)

## Project messages

[Owner authorization](https://github.com/rullina/kvartal01/issues/203#issuecomment-7922142306) covers messages on the owner’s behalf for assigned work in rullina/kvartal01 only. This includes Atlas entries, task creation and clarification, issue and PR comments, delivery notices, and board updates. Respect service rules, granted access, privacy, and delivery limits.

## Atlas Live

Every worker independently maintains [journal #203](https://github.com/rullina/kvartal01/issues/203). Take the task URL from the prompt and the [exact worker name](../../AGENTS.md#chat-identity) from this chat.

1. Read the task. For claims and status records read only [Atlas Live](../map/UPDATE.md#atlas-live) in UPDATE.md, including its subsections. Use exact markers, fields and message IDs with English prose. Report conflicts or missing write access. Never claim an unposted update.
2. Process the full journal programmatically; show only relevant events and active overlaps. Check task and area availability. Before work post a claim using the issue number or protocol code for work without an issue. Put worker name, task, model, current step, and assigned node if any on following lines. Confirm first active claim. Stop on conflict.
3. Add a comment for each change. Keep code and worker name in every record. Log the specific action at each stage. Before waiting for the owner, state what to do and where to reply. Record external blockers with reasons. On reply or resolution immediately resume with the new step.
4. Link the open PR by number. Before ending log completion with result or withdrawal if canceled. Include an owner action on completion only if one remains. Never record owner acceptance.
5. Verify the Atlas entry. After handoff check worker, status, active streams, PR, and handoff. If the previous worker remains, review work log warnings and correct the claim. Put idea IDs like I-13 in the task title. Reserve the node field for plan IDs or M0–M4 on issue claims. Exclude personal links, keys, and correspondence.

Use the protocol’s short task, handoff, and summary messages between chats. Open linked material by code and follow intake instructions. State owner actions plainly. Log only actual work, including authorized subagent work. Omit model selection methods. A draft alone changes no status.

## Delivery

Bundle each delivery in one ZIP, even a single file. Include reports, measurements, and patches. Upload to GitHub Releases in `rullina/assets`, verify download, and share one link with its SHA-256. For teams record both in the agreed journal, issue, or release notes accessible to the lead. If upload is unavailable, attach the ZIP in chat with hash and reason for manual transfer.

## Tools

Use appropriate integrations. If a new MCP server would help, name it, explain the step and benefit, and suggest connection. Stay within granted access. Consider unused integrations too, such as Blender MCP for geometry and scene checks.

## Checks

- Logic: run relevant .NET tests.
- Changed scenes and adapters: exercise them in their normal environment.
- Imports and builds: [Unity or GameCI](../unity/ci.md).
- Player experience: [FPS](../fps-rules.md) and [audit](../fps-audit.md).
- After each migration stage update [your board entry](#unity-board).

## Assignments

When asked to create a GitHub issue include goal, edit boundaries, inputs, acceptance criteria, checks, [rules](../../AGENTS.md), and node ID if known. Return the issue link. The owner names the recipient in their chat. Use [package delivery](../map/UPDATE.md) for actual files. A continuation prompt alone requires no ZIP.

Prompts, issues, handoffs, archives and copyable blocks may name only the previous worker; in a transfer the agent field identifies the sender. Omit the next name, placeholders and name request: the recipient asks in their own chat.

Specify recommended model and effort in every assignment and handoff, including the continuation prompt. Reassess by remaining work, including older handoffs without recommendations.

- Sol Medium — clear local task and check.
- Sol High — substantial execution, clear plan, several checks.
- Astra High — hard design choices or coordinated changes across repositories.
- Other families — comparable capability and supported effort or review depth.

## Unity board

After each migration stage update or add your entry in `kvartal-board-state` in [unity-board.html](../unity-board.html). Set `status`, `done`, `verified` including gaps, `next` or blocker, `updated` date, and `result` link if available. Change others’ entries only to synchronize verified facts. If read-only or another worker owns the board, deliver `BOARD-UPDATE.md` with results for the coordinator to verify and apply.

## Map

For [map](../map/kvartal01-map.html) updates follow [UPDATE.md](../map/UPDATE.md). Edit `docs/map/data.py`, run `python3 docs/map/build.py`, capture PNG, and commit. For ideas, wishes, limits, and references edit [ideas.json](../map/ideas.json), run the same build then `python3 docs/map/build.py --check`. This refreshes map, catalog, and Markdown.

## Git

Follow [branch and merge rules](../../AGENTS.md#git). Keep one direction per PR. With write access create, commit, push to your branch, and open a PR into main. Prefer small, frequent PRs. Standing owner authorization applies across chats and branch updates. Squash your PR after CI passes on the latest commit and GitHub confirms no conflicts. Check the current base, diff, required reviews and task-specific evidence. Green unrelated checks cannot satisfy a required test. Stop on missing evidence, conflicts or unresolved blockers. Recheck every head or base change, pin the verified head SHA and confirm the merge on main. Never auto-merge others’ PRs or [new Unity direction PRs](../unity/MASTER-PROMPT.md).

- Use `area/task`, e.g. `school/door-physics`. Prefix short English commits with the area. Never push directly to main, rewrite shared history, or force-push another worker’s branch.
- Keep Unity `.meta` with resources. Avoid unnecessary large files. Maximum 50 MB each. Keep engine and generated caches and raw paid FBX outside Git.
- Builds may go to Git, GitHub Releases, CI artifacts or external storage. In the manual Unity workflow `save_zip=true` or `release=true` saves the ZIP to a draft release only. Do not upload builds with licensed content as artifacts or publish them from CI.

## Windows builds

Use `unity.yml` and the GameCI summary. See [CI](../unity/ci.md) and [local build and acceptance](../unity/courtyard-niva-demo.md). Storage: [Git](#git).
