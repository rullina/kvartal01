# Unity CI and Windows builds

The [Unity workflow](../../.github/workflows/unity.yml) builds [rullina/kvartal01](https://github.com/rullina/kvartal01). See [Actions runs](https://github.com/rullina/kvartal01/actions/workflows/unity.yml).

## Get a build for your PC

For the first shared demo, follow the [courtyard and Niva guide](courtyard-niva-demo.md) to build locally, verify the SHA and launch without arguments. To download a ZIP, enable `save_zip` or `release` on a manual build.

1. Open a successful Unity run for the target branch. Verify the source SHA in the summary. Manual runs can use different branches for the workflow and game.
2. Sign in to GitHub. Click “Download Win64 ZIP” in the summary or select `Kvartal01-unity-<branch>-<SHA>-win` under Artifacts. Retention is 14 days.
3. Extract the entire ZIP into one folder and open `Kvartal01.exe`. Keep `UnityPlayer.dll`, `Kvartal01_Data` and `MonoBleedingEdge` beside it. Check the build result in `build.txt`.

The shared demo starts in `CourtyardNiva`. Older branches use the first enabled scene in Build Settings. The `unity/playable-sandbox` test scene supports `Kvartal01.exe -kvSandboxCheck`.

The Win64 archive from [run #135](https://github.com/rullina/kvartal01/actions/runs/50294052535) used standard GameCI at `522b829`. Its only scene, `Boot.unity`, has a `Main Camera` and a directional light. The camera faces empty space, so the player shows a solid color. For the playable route use [CourtyardNiva on main](courtyard-niva-demo.md), added in [PR #160](https://github.com/rullina/kvartal01/pull/160).

## Triggers and outputs

- Every PR, push to main and manual run checks file sizes, excluded directories and metadata with [tools/unity-ci](../../tools/unity-ci/).
- GameCI runs on pushes to main and same-repository PRs affecting `unity/`, `tools/unity*` or the workflow itself. PR and main runs split the main project into three parallel jobs: `tests` (EditMode), `player` (Win64 Mono URP build, Wine route, Yarik) and `m4` (same build, two M4 runs). All three must pass. Manual runs keep one job. Test XML is retained for seven days. The pilot at `tools/unity203/Unity` has no scenes in Build Settings, so it checks import only.
- Planning pins the source SHA. CI scripts come from the workflow revision. Before upload, CI checks Unity success, the EXE, libraries and data. GitHub packages the directory once, excluding Unity debug folders.
- Automatic Unity checks create no release. On manual builds, `save_zip=true` saves the player as an artifact. `release=true` also saves the ZIP and updates the prerelease `unity-dev-<branch>` or `unity-main-latest` for main. In the separate [Courtyard workflow](../../.github/workflows/visual-demo.yml), `capture=true` saves the player and Windows captures.

## Manual builds

For older game branches, run the current workflow from `main` and set `branch` to the target branch or full SHA. For the shared demo in PR #144, use its own workflow.

```sh
gh workflow run unity.yml -R rullina/kvartal01 --ref main -f branch=unity/first-playable-courtyard-niva -f build=true -f save_zip=true
```

Use `gameci=true` to build only the main project. A full run includes EditMode tests and, for the shared demo, a Win64 route under Wine on Linux. For checks without a build, disable fast mode and set `build=false`.

## Licensing and diagnostics

The [first run](https://github.com/rullina/kvartal01/actions/runs/50192838848) and [repeat](https://github.com/rullina/kvartal01/actions/runs/50193673888) built Win64 at `f41bfe8` and returned the Unity Personal license. Automated GameCI jobs use the same activation method.

- For Unity Personal, set GitHub Actions secrets `UNITY_EMAIL` and `UNITY_PASSWORD` for a Unity ID with an active license. When both are set, CI excludes the old `UNITY_LICENSE`. Eligible paid licenses also support `UNITY_SERIAL`.
- Without the pair, GameCI can use `UNITY_LICENSE`. A GitHub-hosted runner [rejected a machine-bound .ulf from another PC](https://github.com/rullina/kvartal01/actions/runs/50191442855/job/154789678925). Never commit credentials or license files.
- Fork PRs run only Unity file checks. Missing activation data produces a skip notice on PRs and fails main and manual runs. Use secrets only with trusted code.
- Pinned versions are Unity Builder 6.0.1, Test Runner 4.4.1 and GameCI CLI v0.1.83. Override the default `unityci/editor:ubuntu-<version>-windows-mono-4.0.0` image with `UNITY_DOCKER_IMAGE`. See [GameCI activation](https://game.ci/docs/github/activation/) and [Unity Personal](https://docs.unity.com/en-us/hub/manage-license).

For local Docker diagnostics with a compatible .ulf or serial activation, run `sh tools/unity-ci/run.sh import unity/Kvartal01`. Check controls on native Windows and assess sound and FPS on the PC.

## Manual labs

The game build contains only CourtyardNiva. For the lab player, run **Unity** with `build=true`, choose `labs` and leave other switches off. Select `reaction` (mannequin), `officer` (impact and keyboard entry), `duel` (capture and controls), `zvezda` (84 trials and Duo) or `all`.

```sh
gh workflow run unity.yml -R rullina/kvartal01 --ref main -f labs=all
```

The manual job builds `Build/Labs/Win64/Kvartal01.exe` and runs the selected checks under Wine. It cannot publish or save a game ZIP. The FPS stand and DemoCompare keep their own workflows.

For local checks use **Kvartal → Build labs (Win64)**. Launch the lab player with `-kvReactionDemo`, `-kvOfficerLab` or `-kvDuel`. With no flags the lab player opens the courtyard, also the duel exit destination. The Zvezda checks stage native libraries in a disposable copy on CI.
