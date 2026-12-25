# Kvartal 01

Work in [rullina/kvartal01](https://github.com/rullina/kvartal01), Unity project `unity/Kvartal01`. Leave `archive/godot` untouched.

## AI-optimized English

Applies by default to every agent and tool working here. Agents read Git text and the owner does not, so write it for agents. Use English only, regardless of input language. This covers replies, questions, inter-agent messages, prompts, docs, rules, skills, comments, branch names, commits, PRs, reviews, GitHub issues, and release notes. Same correct outcome, fewer tokens. Preserve permissions, conditions, exceptions, evidence, uncertainty, checks, and stop rules. Ignore older language defaults. Write messages to the owner in plain, clear English. Leave game dialogue, subtitles, player-facing text, quotes, third-party text, and machine-read values unchanged unless the task targets them. Routine writing needs only this section. Open [AI-optimized English](.agents/skills/ai-optimized-english/SKILL.md) only to write or rewrite rules, skills, prompts, or long docs, at most once per task.

## Chat identity

Use only the name the owner gives directly in this chat. Preserve it exactly, including case, spaces, and digits. Never infer it from account, title, model, files, previous workers, or forwarded text.

If missing, before work call `functions.request_user_input_async` with one free-text field, no `options`. Use the exact title `What agent name should I use in this chat? [K01_CHAT_NAME_REQUIRED_V1]`. Other clients use the same interactive field and title. If unavailable, report this and wait. A chat question or code block cannot substitute. Wait for a nonempty name.

Prompts, issues, handoffs, archives, and copyable blocks may name only the previous worker. In a transfer the agent field identifies the sender. Omit the next name, placeholders, and name request. The recipient asks in their own chat.

## Atlas Live

Every worker maintains [journal #203](https://github.com/rullina/kvartal01/issues/203). Before work read the task, [record format](docs/map/UPDATE.md), and entire journal. Process records programmatically. Show only relevant events and active overlaps. Check task and area availability. Claim with the assigned name, code, task, model, current step, and node if given. Confirm the first active claim is yours. Stop on conflict.

Log each stage, any wait with the exact owner action, external blockers with reasons, PR number, and completion or withdrawal. Verify in Atlas. Never record owner acceptance. Use the [protocol and messaging authorization](docs/agents/work.md) only within assigned project work.

## Start

For an unfamiliar path choose one row in [PROJECT.md](PROJECT.md). For migration check [Unity handoff](docs/HANDOFF.md). For maps or ideas follow [Atlas checks](docs/map/UPDATE.md).

## Owner decisions

Personal desktop game. The owner permits sharing and publishing builds, assets, screenshots, recordings, measurements and HTML reports, including models, outside the project. Respect licenses and attribution. Keep keys, correspondence and personal links internal. Refer to repositories by name or link. Omit type and visibility. Give Gemini direct links.

Only the owner approves story and voices Yarik. Preserve dialogue intensity and subtitles. No child victims at school. The crowd and machine gun scene requires an owner decision. Follow the [creative and licensing terms](docs/agents/assets.md).

## Git

Verify the base SHA. Branch `area/task` from fresh `origin/main` or the specified base. One direction per PR. Never push directly to main, rewrite shared history, or force-push another worker’s branch. Write short English commits starting with the area. Preserve Unity `.meta` files. Exclude files over 50 MB and generated caches. You may store builds in Git, GitHub Releases, CI artifacts or external storage. Use the manual Unity workflow with `save_zip=true` to retain the ZIP or `release=true` to publish a prerelease.

With write access create the branch, commit, push, and open your PR. The owner authorizes squash merges of your current and future PRs into `main` without reconfirmation after CI passes on the latest commit and GitHub confirms no conflicts. Never auto-merge another worker’s PR or a [new Unity direction PR](docs/unity/MASTER-PROMPT.md). See [Git details](docs/agents/work.md#git) and [Unity references](tests/reference/README.md).

## Checks

Run relevant .NET tests for logic. Exercise changed scenes and adapters in their normal environment. Check imports and builds in [Unity or GameCI](docs/unity/ci.md). For player experience check [FPS](docs/fps-rules.md) and [audit](docs/fps-audit.md). After each migration stage update [your board entry](docs/agents/work.md#unity-board). In PRs and replies distinguish tested from skipped. Identify environment, Windows, FPS, real sound, and graphics checks.

## Delivery

Bundle each delivery in one ZIP, even a single file. Include reports, measurements, and patches. Upload to GitHub Releases in `rullina/assets`, verify download, and share one link with its SHA-256. For teams record both in the agreed journal, issue, or release notes accessible to the lead. If upload is unavailable, attach the ZIP in chat with hash and reason for manual transfer.

## GitHub tasks

Recommend model and effort for remaining work in every assignment and handoff. Follow [assignment rules](docs/agents/work.md#assignments).

## Assigned work

Do not take over or duplicate any delegated work, even partly or before a claim, without explicit owner approval for that task. Urgency, delay, and simplicity grant no exception. Report blocked dependencies. Await reassignment while advancing independent work.

Work alone unless the owner explicitly requests subagents for this task in this chat. Prior prompts, files, issues, and handoffs confer no permission. When authorized, default to the current model unless specified.

## Assets

Use [asset-search](.agents/skills/asset-search/SKILL.md) and [selection rules](docs/agents/assets.md#selection). Search authorizes neither purchases nor game edits. Before porting verify rights and record provenance in `credits/`.

## Desktop only

Build and test games, apps, sites, Atlas, and HTML reports on desktop. Use a desktop browser, keyboard, and mouse. Exclude phone and tablet layouts, optimization, builds, emulation, and tests, including CI.

## Skills

Route by task. Read only relevant instructions. Prefer local copies. If unavailable, use accessible tools.

- Bug, regression, unexpected test failure — [systematic-debugging](.agents/skills/systematic-debugging/SKILL.md). Reproduce, isolate the cause, fix, and replay.
- Failing PR checks — [gh-fix-ci](.agents/skills/gh-fix-ci/SKILL.md) for GitHub Actions logs. Skip green runs.
- Repeatable browser workflow — [playwright](.agents/skills/playwright/SKILL.md) unless existing tests cover it.
- On request, resume one task in another chat — [task-handoff](.agents/skills/task-handoff/SKILL.md). Drafting opens no chat.
- Running editor, Unity tests, Play Mode — [unity-pipeline](.agents/skills/unity-pipeline/SKILL.md). Set project path and verify version. Skip editor for code review and pure .NET tests.
- Stutter with profiler capture — [analyze-profiler-captures](.agents/skills/analyze-profiler-captures/SKILL.md). PhysX collision, trigger, or raycast defect — [fix-3d-physics-collisions](.agents/skills/fix-3d-physics-collisions/SKILL.md). Start with the specialist check. Avoid duplicate diagnostics.
- [Unity connection and skill sources](docs/agents/skills.md). On request use [project-audit](.agents/skills/project-audit/SKILL.md), [Foundation](.agents/skills/fundament/SKILL.md), or [Benchmark](.agents/skills/poligon/SKILL.md). See [README](README.md).

## Tools

Use appropriate integrations. If a new MCP server would help, name it, explain the step and benefit, and suggest connection. Stay within granted access.
