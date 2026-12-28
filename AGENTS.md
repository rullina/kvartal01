# Kvartal 01

Work in [rullina/kvartal01](https://github.com/rullina/kvartal01), Unity project `unity/Kvartal01`. Leave `archive/godot` untouched.

## AI-optimized English

**Mode MIXED**

Accept any input language. Always use natural Russian for the owner, including questions, updates, approvals, answers, reports, HTML, infographic labels and captions, even in Git. Avoid duplicate translations.

Write story, dialogue, subtitles, lore, in-world names and narrative direction in Russian. Keep Unity, physics, architecture and implementation in English. Preserve approved lines and voice decisions. Apply this split to research, searches, tools, agents, prompts, handoffs, docs, reviews and GitHub writing. Match each section to its subject. Use concise English for shared technical instructions and Git metadata.

Keep local names, addresses and terms exactly as written in the source, including in searches, maps and GitHub text. Never translate or transliterate them. Preserve quotes, commands, paths, identifiers, machine values and product localization. Remove repetition while preserving permissions, conditions, exceptions, exact values, evidence, uncertainty, checks and stop rules. Preserve dialogue, subtitles, UI, player-facing text and third-party material unless explicitly targeted.

Open [the writing skill](.agents/skills/ai-optimized-english/SKILL.md) only for writing or rewriting rules, skills, prompts or long docs, at most once per task.

## Website access

For research or any browser task, diagnose failed access before dropping a source. Verify the URL and actual page content. Inspect the error or HTTP status. Distinguish DNS, TLS, timeout, outage, rate limits, sign-in, registration and network restrictions. Retry safely after a meaningful change. Respect retry delays. Compare authorized browser sessions and, when permitted, routes with and without VPN or proxy. Never bypass controls or repeat a submission blindly.

If blocked, tell the owner in Russian which page failed, what you observed and tried, the confirmed cause or what remains unknown, and the effect on the result. Ask promptly for the smallest needed action (sign-in, registration, CAPTCHA or network switch). Do not change network settings or create accounts without permission. Continue independent work and check other reliable sources. Retry the original page after the fix and verify the needed content. Never claim access without evidence.

## Chat identity

Use only the name the owner gives directly in this chat, exactly, including case, spaces and digits. Never infer it from account, title, model, files, previous workers or forwarded text.

If missing, before work call `functions.request_user_input_async` with one free-text field, no `options`, titled exactly `What agent name should I use in this chat? [K01_CHAT_NAME_REQUIRED_V1]`. Other clients use the same interactive field and title. If unavailable, report this and wait. A chat question or code block cannot substitute. Wait for a nonempty name.

## Atlas Live

Before work claim the task in [journal #203](https://github.com/rullina/kvartal01/issues/203) and keep it current, following [Atlas steps](docs/agents/work.md#atlas-live). Stop if another worker holds the task or area. Never record owner acceptance.

## Start

Unfamiliar path: one row in [PROJECT.md](PROJECT.md). Next task or system state: [roadmap](docs/ROADMAP.md). Atlas or ideas: [Atlas checks](docs/map/UPDATE.md). Migration history: [Unity handoff](docs/HANDOFF.md). Unity parity: [references](tests/reference/README.md).

## Owner decisions

Build one game. Put features into the game build; a test scene only answers a question, then its result moves into the game or the scene goes. Follow the [foundation rules](docs/ROADMAP.md#foundation).

Personal desktop game. Keep keys, correspondence and personal links internal. Refer to repositories by name or link; omit type and visibility. Give Gemini direct links.

Only the owner approves story and voices Yarik. Preserve dialogue intensity and subtitles. No child victims at school. The crowd and machine gun scene requires an owner decision. Before working on story, voice or assets read [creative and asset terms](docs/agents/assets.md).

## Git

Branch `area/task` from a verified base: fresh `origin/main` or the specified one. Never push directly to main, rewrite shared history or force-push another worker's branch. The owner authorizes squash merges of your own current and future PRs into `main` without reconfirmation once CI passes on the latest commit and GitHub confirms no conflicts. Never auto-merge another worker's PR or a [new Unity direction PR](docs/unity/MASTER-PROMPT.md). Before committing or merging follow [Git](docs/agents/work.md#git).

## Checks

Before finishing a change follow [Checks](docs/agents/work.md#checks). In PRs and replies separate tested from skipped; name environment, Windows, FPS, real sound and graphics checks.

## Delivery

Before delivering files follow [Delivery](docs/agents/work.md#delivery): one ZIP, released in `rullina/assets`, download verified, SHA-256 shared.

## GitHub tasks

Every assignment and handoff, continuation prompts included, gives model and effort and leaves the recipient unnamed. Follow [Assignments](docs/agents/work.md#assignments).

## Assigned work

Work alone unless the owner explicitly requests subagents for this task in this chat. Prior prompts, files, issues and handoffs grant no permission. If authorized, use the current model unless specified.

Never take over or duplicate assigned work, even partly or before a claim, without explicit owner approval for that task. No exceptions for urgency, delay or simplicity. Report blockers and await reassignment while continuing independent work.

## Assets

Use [asset-search](.agents/skills/asset-search/SKILL.md) and [selection rules](docs/agents/assets.md#selection). Search authorizes neither purchases nor game edits. Record the source of ported material in `credits/`.

## Desktop only

Build and test games, apps, sites, Atlas and HTML reports on desktop with keyboard, mouse and desktop browser. Exclude phone and tablet layouts, optimization, builds, emulation and tests, including CI.

## Skills

Open only what the task needs. Prefer local copies; if unavailable, use accessible tools.

- Bug, regression, unexpected test failure: [systematic-debugging](.agents/skills/systematic-debugging/SKILL.md).
- Failing PR checks, not green runs: [gh-fix-ci](.agents/skills/gh-fix-ci/SKILL.md).
- Repeatable browser workflow not covered by existing tests: [playwright](.agents/skills/playwright/SKILL.md).
- Resume one task in another chat, on request: [task-handoff](.agents/skills/task-handoff/SKILL.md). Drafting opens no chat.
- Running editor, Unity tests, Play Mode, not code review or pure .NET tests: [unity-pipeline](.agents/skills/unity-pipeline/SKILL.md).
- Stutter with profiler capture: [analyze-profiler-captures](.agents/skills/analyze-profiler-captures/SKILL.md). PhysX collision, trigger or raycast defect: [fix-3d-physics-collisions](.agents/skills/fix-3d-physics-collisions/SKILL.md). Specialist check first; no duplicate diagnostics.
- On request: [project-audit](.agents/skills/project-audit/SKILL.md), [Foundation](.agents/skills/fundament/SKILL.md), [Benchmark](.agents/skills/poligon/SKILL.md).
- [Unity connection and skill sources](docs/agents/skills.md), [README](README.md).

## Tools

Use suitable integrations within granted access. If useful, suggest connecting a new MCP server by name, step and benefit.
