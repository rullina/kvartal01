# Changes and delivery

## Checks

- Documentation or instructions — verify changed links and commands. Test affected tooling.
- Logic — run the affected .NET tests. Exercise changed scenes and adapters in their normal environment.
- Imports and builds — [Unity or GameCI](../unity/ci.md). For a Windows build see [local checks](../unity/courtyard-niva-demo.md).
- Player experience — check affected visuals, controls and real sound. For performance use the [FPS rules](../fps-rules.md) and [audit](../fps-audit.md). Distinguish measurements from owner acceptance.

## Git

Follow the [branch and merge rules](../../AGENTS.md#git). Use a short English commit prefixed by area. Push your branch and open a PR. Verify the base, diff, CI on the current head, task-specific evidence and required reviews. Wait for GitHub to confirm no conflicts. Resolve blockers first. Recheck affected evidence if head or base changes. Pin the verified head SHA for the squash merge and confirm the result on main.

Keep Unity `.meta` files with their resources. Limit each file to 50 MB. Keep generated caches and raw paid FBX out of Git.

## Delivery

For requested file transfers, bundle the files in one ZIP on GitHub Releases in `rullina/assets`. Verify the download and share its link and SHA-256. If upload fails, give the ZIP, hash and reason in chat. A PR, answer or continuation prompt alone requires no separate archive.

Builds may use Git, Releases, CI artifacts or external storage. In manual `unity.yml` runs, `save_zip=true` retains the ZIP and `release=true` publishes a prerelease.

## Project messages

The owner authorizes task creation, clarification, issue and PR comments and delivery notices for requested work in `rullina/kvartal01` only. Respect service rules, access, privacy and delivery limits. For a requested task, state the goal, relevant inputs, boundaries and acceptance checks. Return its link.
