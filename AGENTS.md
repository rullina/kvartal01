# Kvartal 01

Work in [rullina/kvartal01](https://github.com/rullina/kvartal01), Unity project `unity/Kvartal01`. Leave `archive/godot` untouched.

## AI-optimized English

**Mode MIXED**

Accept any input language. Use natural Russian for the owner, including questions, approvals, updates, reports, HTML and infographic labels or captions, even in Git. Avoid duplicate translations.

Write story, dialogue, subtitles, lore, in-world names and narrative direction in Russian. Keep Unity, physics, architecture and implementation in English. Preserve approved lines and voice decisions. Apply this split by subject to research, searches, tools, agents, prompts, handoffs, docs, reviews and GitHub writing. Use concise English for shared technical rules and Git metadata.

Keep local names, addresses and terms verbatim, including in searches and GitHub. Never translate or transliterate them. Preserve quotes, commands, paths, identifiers, machine values and localization. Keep permissions, conditions, exceptions, exact values, evidence, uncertainty, checks and stop rules intact. Preserve dialogue, subtitles, UI, player-facing and third-party material unless explicitly targeted.

Open [the writing skill](.agents/skills/ai-optimized-english/SKILL.md) only for writing or revising rules, skills, prompts or long docs, at most once per task.

## Website access

On a failed source, verify URL, content and error or HTTP status. Distinguish DNS, TLS, timeout, outage, rate limits, sign-in, registration and network restrictions. Compare authorized sessions and, if permitted, routes with and without VPN or proxy. Respect retry delays. Retry safely after meaningful changes. Never bypass controls or blindly resubmit. Network changes and new accounts require permission.

If blocked, promptly report the page, symptoms, attempts, known cause or uncertainty and impact. Request only the needed action (sign-in, registration, CAPTCHA or network switch). Continue independent work with other reliable sources. Recheck the original after the fix. Claim access only on verified content.

## Start

Use [PROJECT.md](PROJECT.md) for unfamiliar paths, [roadmap](docs/ROADMAP.md) for milestones and system status, [design](docs/DESIGN.md) for game decisions, [handoff](docs/HANDOFF.md) for migration history and [references](tests/reference/README.md) for parity. Read only the relevant section.

## Owner decisions

Build one game. Put features into the game build; a test scene only answers a question, then its result moves into the game or the scene goes. Follow the [foundation rules](docs/ROADMAP.md#foundation).

Personal desktop game. Keep keys, correspondence and personal links internal. Refer to repositories by name or link; omit type and visibility. Give Gemini direct links.

Only the owner approves story and voices Yarik. Preserve dialogue intensity and subtitles. No child victims at school. The crowd and machine gun scene requires an owner decision. Before working on story, voice or assets read [creative and asset terms](docs/agents/assets.md).

## Git

Branch `area/task` from a verified base: fresh `origin/main` or the specified one. Never push directly to main, rewrite shared history or force-push another worker's branch. The owner authorizes squash merges of your own current and future PRs into `main` without reconfirmation once CI passes on the latest commit and GitHub confirms no conflicts. Never auto-merge another worker's PR or a [new Unity direction PR](docs/unity/MASTER-PROMPT.md). Before committing or merging follow [Git](docs/agents/work.md#git).

## Checks

Only the owner can accept a result. Before finishing a change follow [Checks](docs/agents/work.md#checks). In PRs and replies name the environment and separate tested from skipped. Group unaffected Windows, FPS, real sound and graphics checks in one line. Explain missing required evidence.

## Delivery

For files follow [Delivery](docs/agents/work.md#delivery). Verify the ZIP in `rullina/assets` and share its SHA-256.

## GitHub tasks

Every assignment and handoff, continuation prompts included, gives model and effort. Follow [Assignments](docs/agents/work.md#assignments).

## Assigned work

Work alone unless the owner explicitly requests subagents for this task in this chat. Prior prompts, files, issues and handoffs grant no permission. If authorized, keep the current model unless specified.

Never duplicate or take over assigned work, even in part, without explicit owner approval for that task. Urgency, delay and simplicity change nothing. Report blockers, await reassignment and continue independent work.

## Assets

Use [asset-search](.agents/skills/asset-search/SKILL.md) and [selection rules](docs/agents/assets.md#selection). Search authorizes neither purchases nor game edits. Record the source of ported material in `credits/`.

## Desktop only

Build and test games, apps, sites and HTML reports on desktop with keyboard, mouse and desktop browser. Exclude phone and tablet layouts, optimization, builds, emulation and tests, including CI.

## Skills

Open only matching repository skills and their required references. Prefer these paths over installed duplicates. Reuse evidence for the same revision and conditions. Use permitted alternatives if unavailable. A skill grants no authority.

- Unexplained bug, regression or unexpected failure after the relevant check — [systematic-debugging](.agents/skills/systematic-debugging/SKILL.md).
- Failing PR checks on the current head — [gh-fix-ci](.agents/skills/gh-fix-ci/SKILL.md).
- Repeatable browser workflow without suitable tests — [playwright](.agents/skills/playwright/SKILL.md).
- Resume one task in another chat on request — [task-handoff](.agents/skills/task-handoff/SKILL.md). Drafting opens no chat.
- Live editor, Unity tests or Play Mode — [unity-pipeline](.agents/skills/unity-pipeline/SKILL.md).
- Stutter with profiler capture — [analyze-profiler-captures](.agents/skills/analyze-profiler-captures/SKILL.md). PhysX collision, trigger or raycast defect — [fix-3d-physics-collisions](.agents/skills/fix-3d-physics-collisions/SKILL.md). Start with the specialist. Skip duplicate diagnosis.
- Only on request — [project-audit](.agents/skills/project-audit/SKILL.md), [Foundation](.agents/skills/fundament/SKILL.md), [Research](.agents/skills/research/SKILL.md) (also when Foundation requires it), [Benchmark](.agents/skills/poligon/SKILL.md).
- [Unity connection and skill sources](docs/agents/skills.md), [README](README.md).

## Tools

Use suitable integrations within granted access. If useful, suggest connecting a new MCP server by name, step and benefit.

## Code navigation and chat handoff

Choose tools without prompting the owner. Use direct search for simple lookups. When available and worthwhile, use Serena for exact definitions, cross-file references and refactoring, and Graphify for dependencies across modules. Check the graph against this checkout and local changes. Build or refresh it locally outside the worktree only if worth the cost. Verify important links in source. If tools are missing or results incomplete, use source, compiler checks or tests.

For unfinished work, prepare a handoff when conflicting or lost context risks mistakes or repeated work, or a change of phase or responsibility would benefit from a fresh chat. Length alone is insufficient. This is a standing request to draft with [task-handoff](.agents/skills/task-handoff/SKILL.md). Include the goal, decisions, constraints, verified revision and changes, checks, gaps and next permitted step. Flag anything inaccessible to the recipient. Omit secrets and private data.

Show the draft here, explain the benefit and offer the switch once. Continue authorized work here. Creating a new chat, sending context or moving work requires explicit owner approval. After a refusal, reconsider only if circumstances materially change.
