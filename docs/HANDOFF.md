# Kvartal 01 Unity handoff

> Migration history. For current state and next tasks use the [roadmap](ROADMAP.md).

> Godot commands and source paths refer to the [archive branch](https://github.com/rullina/kvartal01/tree/archive/godot). See [reference checks in Unity](../tests/reference/README.md).

For an isolated fix, choose the affected area in the [project map](../PROJECT.md). Use this guide to continue the migration.

Bring the gameplay experience and suitable assets to Unity. The first playable slice combines the daylight courtyard, walking and driving the Niva. See the [repository](https://github.com/rullina/kvartal01), [courtyard and Niva build and acceptance guide](unity/courtyard-niva-demo.md), [project rules](../AGENTS.md) and [original game reference](https://github.com/rullina/kvartal01/blob/archive/godot/docs/archive/HANDOFF-32.md).

When handing over a team, preserve [all assignments](../AGENTS.md#assigned-work), even before a worker claims them. If blocked, tell the owner and wait for a reassignment decision. Continue independent work.

## Scope on 19 December

The Unity sandbox combines the courtyard, driveway, placeholder school with adult test NPCs, Niva damage physics and free departure. The story after entering the classroom, evacuation, Yarik’s loudspeaker announcement and scripted police arrival belong to the old scenario. [Roadmap](ROADMAP.md) · [Atlas](map/kvartal01-map.html) · [Ideas](map/ideas.md) · [19 December roadmap](https://github.com/rullina/kvartal01/blob/c6a9727/docs/ROADMAP.md)

The owner ran F1 and saw the officer jump to another position after falling. [#161](https://github.com/rullina/kvartal01/pull/161) and [#162](https://github.com/rullina/kvartal01/pull/162) brought grip, D2 and U-30 fixes into [#160](https://github.com/rullina/kvartal01/pull/160).

## Where to start

1. Follow [AGENTS.md](../AGENTS.md). Check the [roadmap](ROADMAP.md) when choosing the next stage.
2. Check the [Unity board](unity-board.md) for the stage. For the Atlas, follow the [update procedure](map/UPDATE.md).
3. Use the [migration table](unity/status.md) and [legacy task descriptions](unity/parity-table.md) only to compare with the original. Verify each feature against the branch code and tests. Run `python3 tools/unity-status/build_status.py` to generate the table. Add `--refresh-prs` to update the PR snapshot.
4. Check availability and claim the work in [Atlas Live #203](https://github.com/rullina/kvartal01/issues/203). For earlier assignments, check relevant discussions in [Claude coordination #14](https://github.com/rullina/kvartal01/issues/14), [#58](https://github.com/rullina/kvartal01/issues/58), [#59](https://github.com/rullina/kvartal01/issues/59) and [Gemini streams #79](https://github.com/rullina/kvartal01/issues/79).
5. Start from the assigned base or, if unspecified, fresh `main`. Follow the [branch and PR rules](../AGENTS.md#git) and [update your board entry](agents/work.md#unity-board). If another worker manages the board, give them `BOARD-UPDATE.md`.
6. Recommend a [model and effort](../AGENTS.md#github-tasks) based on the remaining work. The handoff and ZIP may name the previous worker. The owner [names the recipient in the new chat](../AGENTS.md#chat-identity).

<a id="ассеты-тестовые-стенды-и-сборки"></a>
## Assets, test rigs and builds

The owner stores and tests assets in [rullina/assets](https://github.com/rullina/assets) and prepares experimental scenes, tests and builds there. Reuse existing materials and results for test rigs where appropriate. Look for builds in [Releases](https://github.com/rullina/assets/releases) and Actions artifacts. See [Physics Lab and its checks](https://github.com/rullina/assets/blob/main/docs/physics-lab.md).

Start with the desired effect. Prepare an [HTML showcase](unity/MASTER-PROMPT.md#present) with a recommendation, embedded examples and a visual comparison of each candidate’s strengths and weaknesses. The owner decides whether to build a test rig after viewing it. See [selection rules](../AGENTS.md#assets).

## Verify the migration

Test logic in `unity/…/Tests~` with .NET 8. [GameCI](unity/ci.md) checks Unity import, EditMode and Win64 builds. It runs the shared demo Player under Wine. Report Windows desktop launch, physical input, FPS and sound only from separate acceptance tests. Use the old Godot vectors to compare mechanics.

## Workstream snapshot

Logic means pure C# tested against Godot vectors. Adapter means the Unity MonoBehaviour layer. At this stage adapters were pending or compiled only against UnityEngine stubs (`unity/Stubs~`).

| Area | State | Verified | Unverified | Next |
|---|---|---|---|---|
| Framework and rendering (U-00, U-00c) | `unity/Kvartal01` (Unity 6000.3.30f1, default URP), `Kvartal.Contracts`, stubs, `FirstRun-Unity.cmd` | Roslyn compilation with Unity API, .NET tests | Actual Unity import and build, URP vs HDRP on RTX 3060 | Run `FirstRun-Unity.cmd` on PC ([first-run.md](unity/first-run.md), [render-bench.md](unity/render-bench.md)). Choose URP or HDRP from measurements |
| Room 203 and route (Codex) | Merged #6 and #9. Board records owner’s manual Win64 acceptance | TS-01…05 in PhysX on RTX 3060 | Full route on other hardware | Integrate the route ([ROUTE.md](../tools/unity203/ROUTE.md)) |
| World export and import (U-01, U-20, U-21) | Byte-reproducible Godot export, importer, district data, sky math | Headless Godot, .NET | Full Unity import, sky, rays and frames | Import the full export. Add district and Volume adapters ([world-importer.md](unity/world-importer.md), [sky-cycle-port.md](unity/sky-cycle-port.md)) |
| Shaders (U-20…U-22) | 9 `.gdshader` files ported to URP HLSL, parameter table documented | .NET, glslang | Appearance, Forward+, FPS | Compare U-03 frames on PC, SSAO ([env-shaders.md](unity/env-shaders.md)). Gemini stream 2, issue #79 |
| School (U-23, U-24, U-25) | Destruction, fire, door and hatch logic, PhysX fracture data | .NET, Godot vectors | PhysX, frame time with 260 bodies, RayFire | SchoolWall, fire and door adapters, S1 measurement ([fire-port.md](unity/fire-port.md), [fracture-data.md](unity/fracture-data.md), [doors-port.md](unity/doors-port.md)) |
| Player, core and HUD (U-10…U-13) | Core and player logic, input adapter, footsteps in progress (#87), subtitle logic | .NET, comparison with `player.gd` | Movement feel, Russian keyboard layout, Input System | HUD and camera adapters, issues [#58](https://github.com/rullina/kvartal01/issues/58), [#59](https://github.com/rullina/kvartal01/issues/59) |
| Weapons and ballistics (U-12, U-40, U-41) | Ballistics and weapon logic. U-41 player body pending | Headless Godot and .NET matched within 2e-5 | Unity, aim, Raycast layers | Adapters (#59), port `weapons/body.gd` |
| People and AI (U-30…U-33) | AI, crowds, bodies, Rocketbox clip and joint tables | .NET, Godot vectors | Humanoid retargeting, Animator, 172 actors, PhysX ragdoll | Crowd adapter and Animator (PR #84 in progress), NavMesh ([navigation.md](unity/navigation.md), [crowd-port.md](unity/crowd-port.md)) |
| Vehicles (U-50…U-53) | Chassis, Niva damage, police and helicopter logic. U-50 visuals pending | Bench met chassis targets including 0–50 in 5.03 s | Jolt vs PhysX, wheels and appearance | Rigidbody and NivaRig adapters, U-50 model port |
| Effects and sound (U-60, U-70…U-72) | Effect parameters, audio buses, car, helicopter and weather DSP | .NET, Godot comparison | Listening, AudioMixer, particles | ParticleSystem and AudioMixer adapters. Owner checks by ear |
| Story, Yarik and prologue (U-80…U-83) | Timeline, subtitles, Yarik, prologue and free entry. U-83 school sequence and combat pending | .NET, verbatim dialogue | Unity, Windows, visuals | Connect to shared scene, Yarik adapters, U-83 |
| Infrastructure (U-02, U-03, U-90, U-91) | Asset pipeline, parity harness, `status.md`, Unity CI | Python, actionlint, Unity stub | Real CI run (license secret required), parity captures, Rocketbox in Unity | Run U-03 captures and Unity job once secret is available |
| Phase 3 cloth | Room 203 curtain data and `IClothProvider` with stubs | Data matched Godot export | Actual cloth | Pilot the curtain after package selection. Owner decides on purchase |

## Decisions and checks for the owner (Boo)

- See [#66](https://github.com/rullina/kvartal01/issues/66) for outstanding decisions and confirmations.
- Run `FirstRun-Unity.cmd` and its `-Bench` mode on PC. Optional `-Publish` puts the report on `unity/first-run-<timestamp>`.
- Confirm or reject URP, decide whether to buy Obi, Magica and RayFire ([estimated at about $332](unity/physics-cloth.md)), and record Yarik’s voice.
- Only the owner assesses [sound by ear, FPS, control feel and appearance](unity/test-map.md).

## Restrictions

Do not change dialogue or story, synthesize Yarik’s voice, disable subtitles or soften his language. Do not add the crowd massacre scene without an owner decision. Never push directly to `main`, force-push to others’ branches or commit files over 50 MB. Leave `tools/unity203/` alone unless the task requires it.
