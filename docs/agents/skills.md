# Desktop skills

[Routing](../../AGENTS.md#skills) · [Skill directory](../../.agents/skills/)

Open the repository root in Codex. Personal installation is optional. Without a clone read only the relevant SKILL.md and required files. Reuse equivalent checks on the same revision.

## Unity

The main project pins `com.unity.pipeline` 1.2.0. Use the editor in ProjectVersion.txt and [Unity CLI](../../.agents/skills/unity-cli/SKILL.md). For authorized clean import use a short checkout path with `assets/characters` at the root. For live checks target the correct open project or open it within scope, wait for import and run PowerShell at the repository root. Skip startup for static review.

~~~powershell
$env:UNITY_PROJECT_PATH = (Resolve-Path unity/Kvartal01).Path
unity pipeline editors --json
unity command editor status
unity command console status
~~~

Verify path, version, readiness, and Safe Mode off. Inspect console errors. Never switch another worker’s scene, close their editor, or save their edits. Report editor checks and remaining player judgments separately.

## Browser and CI

Use existing browser tests first. On Windows, if needed check `playwright-cli.cmd --version` and use Chrome. If file URLs are blocked, temporarily serve only test files on `127.0.0.1`. Stop the server afterward. Use repository access with the integration or `gh`. Inspect only the failed job on the current head. Missing or pending checks leave CI unverified.

## Sources

- [Unity Technologies](https://github.com/Unity-Technologies/skills/tree/e1193de643289528359b5a59369f51e9ec9e2db5/skills) — unity-pipeline, unity-cli, analyze-profiler-captures, fix-3d-physics-collisions. The short CLI guide links to the full reference. Editor version moved to metadata for Codex compatibility. Retain Unity Companion License notices.
- [Superpowers](https://github.com/obra/superpowers/tree/522986dabe61efd8bee711a6ffe30df679cf6195/skills/systematic-debugging) — systematic-debugging, MIT.
- [OpenAI](https://github.com/openai/skills/tree/49f948faa9258a0c61caceaf225e179651397431/skills/.curated) — playwright with Windows launch instructions and gh-fix-ci, Apache 2.0. Notices retained. Trailing spaces normalized during import.


The Unity, browser, CI and debugging skills are local adaptations. Keep upstream notices and verify targets, authority and installed commands before applying examples.
