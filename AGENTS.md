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

## Work

Use [PROJECT.md](PROJECT.md) to find code and tests, [DESIGN.md](docs/DESIGN.md) for game decisions, [reference checks](tests/reference/README.md) for parity. Read only what affects the task. Check the current branch, local edits and overlapping PRs before changing shared work. Preserve other changes. Do not take over an existing task without explicit owner approval. Report conflicts and continue independent work.

Work alone unless the owner explicitly requests subagents for this task in this chat. Use the same model unless specified. A file, issue or prior prompt grants no such permission.

## Owner decisions

Build one desktop game. Test scenes answer specific questions. Integrate the result into the game or remove the experiment. Keep the [shared physics, scale and damage rules](docs/DESIGN.md#foundation). Use desktop controls, browser and CI. Exclude phone and tablet work.

Personal desktop game. Keep keys, correspondence and personal links internal. Refer to repositories by name or link; omit type and visibility. Give Gemini direct links.

Only the owner approves story and voices Yarik. Preserve dialogue intensity and subtitles. No child victims at school. The crowd and machine gun scene requires an owner decision. Before working on story, voice or assets read [creative and asset terms](docs/agents/assets.md).

## Git

Branch `area/task` from fresh `origin/main` or the specified base. Open a PR for one change. No direct pushes to main, shared history rewrites or force pushes to others’ branches. The owner authorizes squash merging your own current and future PRs after the [merge checks](docs/agents/work.md#git). Never auto-merge another author’s PR or a [new Unity direction PR](docs/unity/MASTER-PROMPT.md).

## Checks

Run [checks for what changed](docs/agents/work.md#checks). Report the result, tested environment and material gaps. Only the owner can accept a result. Use [delivery instructions](docs/agents/work.md#delivery) for file transfers.

## Assets

Use [asset-search](.agents/skills/asset-search/SKILL.md) and [selection rules](docs/agents/assets.md#selection). Search authorizes neither purchases nor game edits. Record the source of ported material in `credits/`.

## Skills

Open only matching repository skills and their required references. Prefer these paths over installed duplicates. Reuse evidence for the same revision and conditions. Use permitted alternatives if unavailable. A skill grants no authority.

- Unexplained bug, regression or unexpected failure after the relevant check — [systematic-debugging](.agents/skills/systematic-debugging/SKILL.md).
- Failing PR checks on the current head — [gh-fix-ci](.agents/skills/gh-fix-ci/SKILL.md).
- Repeatable browser workflow without suitable tests — [playwright](.agents/skills/playwright/SKILL.md).
- Live editor, Unity tests or Play Mode — [unity-pipeline](.agents/skills/unity-pipeline/SKILL.md).
- Stutter with profiler capture — [analyze-profiler-captures](.agents/skills/analyze-profiler-captures/SKILL.md). PhysX collision, trigger or raycast defect — [fix-3d-physics-collisions](.agents/skills/fix-3d-physics-collisions/SKILL.md). Start with the specialist. Skip duplicate diagnosis.
- Only on request — [project-audit](.agents/skills/project-audit/SKILL.md), [Foundation](.agents/skills/fundament/SKILL.md), [Research](.agents/skills/research/SKILL.md) (also from Foundation when evidence could change the choice), [Benchmark](.agents/skills/poligon/SKILL.md).
- [Unity connection and skill sources](docs/agents/skills.md), [README](README.md).

## Code navigation and chat handoff

Search directly for simple lookups. Use [Serena for references or Graphify for dependencies](.agents/NAV.md) when useful. On request, at risk of context loss or at a major transition, draft [one continuation](.agents/skills/task-handoff/SKILL.md) and offer a switch. Continue here until the owner approves. Use authorized integrations. Suggest a new MCP server only for a concrete benefit.
