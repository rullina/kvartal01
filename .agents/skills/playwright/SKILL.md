---
name: playwright
description: "Automate repeatable desktop browser workflows from the terminal with Playwright CLI when existing checks do not cover them."
---

<!-- Locally adapted from OpenAI for the project workflow. -->

# Desktop browser checks

Use a matching existing test first. For CLI automation use desktop Chrome, synthetic data and an isolated session. Skip mobile emulation. Do not create test specs unless requested.

Use installed `playwright-cli` (`playwright-cli.cmd` on Windows). Otherwise check for `npx` and Bash before using `bash "<skill-dir>/scripts/playwright_cli.sh"`. The wrapper may download `@playwright/cli`. Respect installation and network permissions. If unavailable, use an authorized equivalent or report the missing prerequisite. No global install is required.

Open the target, `snapshot`, interact using a current ref such as `click e3` and verify the result. Refresh refs after navigation, layout changes, dialogs, tab switches or a stale ref. Do not guess IDs or bypass them with `eval` or `run-code`. Verify the destination and authority before submitting. Never resubmit on an unknown outcome.

Use `--headed` when visual inspection helps. For blocked file URLs serve only the fixture on loopback. Keep needed captures under `output/playwright/`, exclude secrets and report gaps. Stop any server or browser session you started.

[CLI commands](references/cli.md) · [Workflow troubleshooting](references/workflows.md)
