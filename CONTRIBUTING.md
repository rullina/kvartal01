# Contribute to Kvartal 01

Use one branch per workstream and submit changes through a PR. See [agent rules](AGENTS.md) and [account setup](docs/team/SETUP.md).

## Avoid duplicate work

- Before claiming a task, check its ID in [Atlas Live](https://rullina.github.io/kvartal01/), the board, recent PRs including drafts, and branches. Compare files and intended outcomes even if titles differ.
- If an active PR covers the work, continue it only after an explicit handoff from the person responsible. Until then, take independent work. Mark old entries “current status unconfirmed.” Someone may be working locally even without a PR.
- Include the task link, branch or PR, exact SHA, checks run, environment, outstanding checks and next step in each handoff. Passing CI alone never establishes acceptance.
- Recommend both a model and an effort level for the remaining work in the prompt and handoff. See [assignment rules](AGENTS.md#github-tasks).

## Submit a change

```sh
git fetch origin main
# Use the assigned base instead of origin/main if the task specifies one.
git switch -c school/door-physics origin/main     # <workstream>/<task>
# Edit and test, then stage only files for this task.
git commit -m "school: let a burst of fire break down doors"
git push -u origin school/door-physics
# Open a PR into main. GitHub fills in the template.
```

Find Unity code and tests in the [project map](PROJECT.md) and stage status on the [board](docs/unity-board.md).

## Before opening a PR

- Run each affected scene or adapter from its standard entry point. Test logic with .NET and check import and builds in Unity or GameCI. See [Unity CI](docs/unity/ci.md).
- Check changed links and commands in documentation. See [archived checks](https://github.com/rullina/kvartal01/blob/archive/godot/docs/agents/godot.md#проверки).

## Merge

The owner preapproved squash merges of current and future PRs in `rullina/kvartal01` into `main` once CI passes on the latest commit and GitHub confirms no conflicts. Follow the [agent-specific merge rules](AGENTS.md#git). Only the owner decides the story. All changes to `main` require a PR.

## Large files

Git accepts files up to 50 MB here. Agree on Git LFS or external storage first for larger assets. You may store and publish builds, assets and recordings wherever appropriate. Follow license terms and preserve attribution in `credits/`.
