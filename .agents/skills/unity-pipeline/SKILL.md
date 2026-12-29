---
name: unity-pipeline
description: "Control a live Unity Editor or development Player, run tests or capture views through com.unity.pipeline. Skip static review."
---

# Unity Pipeline

## Targeting the Editor

Match the project root, `ProjectSettings/ProjectVersion.txt`, `Packages/packages-lock.json` and `unity pipeline editors --json`. For Kvartal 01 follow [project targeting](../../../docs/agents/skills.md#unity). Use the verified `UNITY_PROJECT_PATH`, run from the target root or pass `--project-path <project>`. Each MPPM clone is a separate project. Do not scan by port, PID or instance unless requested. Explicitly select a dev Player with `--runtime <name>` or `--runtime-path <port-file>`. Editor access grants no Player access.

Check `unity status --until-ready` and `unity command editor status`. For missing tools see [Unity CLI](../unity-cli/SKILL.md). Install or upgrade packages only within granted scope. A pending load may need a refresh. Stop on ambiguous target, Safe Mode, unsaved work at risk or a blocking dialog. If status itself times out, check for a dialog before retrying. Report the blocker without dismissing it.

## Edit and verify

- Before changes preserve a rollback point, current scene, Play Mode, auto-tick and console baseline. Do not stash others’ work, clear the console or expose tokens. Check effects before changing a shared session. Use `unity command --query <term>` or `unity command <group>` for installed commands.
- For compilation run `unity command script recompile`. Poll `unity command script recompile_status --id <id>` when supported. Allow for domain reload. Verify `completed` or `up_to_date` without failure. Investigate superseded requests, compilation errors and unrelated failures separately. Old assemblies cannot verify a failed build.
- Run affected tests, e.g. `unity command test run --mode editor --filter MyFixture.MyTest`. For Play Mode, all, long or reload-prone runs use `--async-tests true` and poll `unity command test status`. Verify intended tests ran and inspect failures and skips. A started job is not a pass.
- Exit 2 means invalid arguments. Correct the call. For exit 6 inspect the reported failure and target readiness before retrying. On timeout verify whether work continues before resubmitting.
- Reproduce runtime faults in the affected mode. For output, inspect actual behavior, not just saved fields. Verify `unity command console status`, `groundTruth.consoleErrors` and `compilationFailed`. Inspect errors with `unity command console get --level error`. Follow project-specific evidence requirements.
- Restore settings, mode and overrides, remove temporary probes and stop only instances you launched for the task when finished. Preserve user sessions. Report results, gaps, remaining files or side effects and necessary owner decisions.

## Topic map

Read just the relevant [operation](references/operations.md) for method reload, script files, scene changes, multiplayer or capture. For package behavior use the matching `Documentation~` under `Library/PackageCache/com.unity.pipeline@*`, embedded package or manifest file path. Otherwise use the [package documentation](https://docs.unity3d.com/Packages/com.unity.pipeline@<VERSION>/) for the locked major.minor. Check version-dependent commands and failures there.

- Connection or Runtime — `connectivity.md` or `runtime-setup.md`. Method reload — `method-reload.md`.
- Under `commands/` use `build-and-compilation.md`, `scripts.md`, `editor-lifecycle-and-observability.md`, `runtime.md`, `wait.md`, `capture.md` or the affected content type. For MPPM use `multiplayer-play-mode.md`, for roles `multiplayer-roles.md`.
