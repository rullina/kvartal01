# Kvartal 01

Work in [rullina/kvartal01](https://github.com/rullina/kvartal01), Unity project `unity/Kvartal01`. Leave `archive/godot` untouched.

## AI-optimized English

**Mode MIXED**

Any input language. Use natural Russian without duplicate translations for all owner communication, including approvals, reports, HTML and infographic captions, even in Git.

Write story, dialogue, subtitles, lore, in-world names and narrative direction in Russian. Keep Unity, physics, architecture and implementation in English. Preserve approved lines and voice decisions. Match prompts, research, tools, agents, handoffs, docs and GitHub writing to their subject. Use natural English for shared rules and Git metadata.

Keep local names, addresses and terms verbatim even in searches, maps and GitHub. Preserve quotes, commands, paths, identifiers, data and localization. Retain authority, conditions, exceptions, values, evidence, uncertainty, checks and stop rules. Protect dialogue, subtitles, UI, player-facing and third-party material unless targeted.

Apply these language choices even to one-off notes. Write new material for the reader's task. Update only what was requested and check affected dependencies. Preserve what the source says and what it leaves open.

For English translations, change only the language by default. Preserve every detail, example, nuance and degree of certainty. Shorten or summarize only on explicit request. Check for omissions and additions against the source.

Use the [writing skill](.agents/skills/ai-optimized-english/SKILL.md) for AI-optimized English, translations, writing standards, reusable instructions and consequential edits. If the profile has the same skill, use the project copy once.

## Website access

Verify actual content. On failure follow the [access checks](.agents/access.md) before dropping a source. Never bypass controls. Network changes and new accounts require permission.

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

Prefer the local skill. Reuse matching evidence. Use permitted alternatives and report gaps. Skills grant no authority.

- Live editor or Player checks — [Unity](.agents/skills/unity-pipeline/SKILL.md). [CLI](.agents/skills/unity-cli/SKILL.md) for setup or connection only.
- [PhysX](.agents/skills/fix-3d-physics-collisions/SKILL.md) or [profiler captures](.agents/skills/analyze-profiler-captures/SKILL.md) first where relevant. [Debugging](.agents/skills/systematic-debugging/SKILL.md) optional for unresolved causes.
- Failing PR checks — [Actions](.agents/skills/gh-fix-ci/SKILL.md). Repeatable gaps in existing tests — [browser](.agents/skills/playwright/SKILL.md).
- On request — [Foundation](.agents/skills/fundament/SKILL.md), [audit](.agents/skills/project-audit/SKILL.md), [benchmark](.agents/skills/poligon/SKILL.md). [Research](.agents/skills/research/SKILL.md) on request or when evidence could change a Foundation decision.

[Unity connection and skill sources](docs/agents/skills.md) · [README](README.md)

## Code navigation and chat handoff

Search directly for simple lookups. Use [Serena for references or Graphify for dependencies](.agents/NAV.md) when useful. On request, at risk of context loss or at a major transition, draft [one continuation](.agents/skills/task-handoff/SKILL.md) and offer a switch. Continue here until the owner approves. Use authorized integrations. Suggest a new MCP server only for a concrete benefit.
