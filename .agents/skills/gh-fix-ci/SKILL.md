---
name: gh-fix-ci
description: "Diagnose failing GitHub Actions checks on a PR. Use existing explicit repair authority."
---

<!-- Locally adapted from OpenAI for the project workflow. -->

# Failing PR checks

Skip green runs. Use the specified repository and PR, otherwise resolve the current branch with `gh pr view --json number,url,headRefOid`. Confirm access with `gh auth status` or an authorized integration. Request sign-in only if needed.

Use the failing check and job log for that head. With `gh`, run `python "<skill-dir>/scripts/inspect_pr_checks.py" --repo . --pr <number-or-url> --max-lines 60 --context 10`. Add `--json` for structured output. The helper exits nonzero on failure, missing checks, pending checks (8) or inspection error. Use the target checkout and set `GH_HOST` for GitHub Enterprise. For offline helper tests run `python -B "<skill-dir>/scripts/test_inspector.py"`. Verify the actual check state, including pending or absent checks, before drawing conclusions.

If needed use `gh pr checks <pr> --json name,state,bucket,link,workflow` and `gh run view --job <job_id> --log-failed`. For a completed job in an unfinished run try `gh api repos/<owner>/<repo>/actions/jobs/<job_id>/logs`. If the CLI rejects terminal escapes, keep its safeguards and use the job view. Do not substitute a sibling job. For external providers report only the details URL. Never publish raw logs or secrets.

Give the failing check, run URL, minimal sanitized evidence or missing logs, and a focused plan. Apply fixes within explicit repair and PR authorization already granted. Ask only for missing permission. Run the relevant tests, then recheck the actual new head when available. Distinguish local success from CI.
