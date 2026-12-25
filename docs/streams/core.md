# Core

- [W-11 · M4 measurements](../unity/courtyard-niva-demo.md#w-11--время-кадра) for [rullina/kvartal01 #214](https://github.com/rullina/kvartal01/issues/214) separate walking, driving and two impacts in each run. Synthetic data verified peak detection and rejection of incomplete measurements. Windows FPS still needs measurement on the owner’s PC.

- Work on [rullina/kvartal01 #195](https://github.com/rullina/kvartal01/issues/195) saved the URP configuration and Player Settings, fixed opening the D1 test range in a clean clone and increased base look sensitivity by 50%.

- The M4 recheck in rullina/kvartal01 covered two runs in one Win64 process under Wine 9.0 with llvmpipe. Each run checked for increases in impulse and body deformation and confirmed that B reset the player, Niva and crate. Native Windows, FPS and sound checks remain open on the owner’s PC. [PR #169](https://github.com/rullina/kvartal01/pull/169) · [Test matrix and commands](../unity/courtyard-niva-demo.md#м4--два-прохода-песочницы)

- The [shared project in rullina/kvartal01 #52](https://github.com/rullina/kvartal01/pull/52) builds the Boot startup scene. [First run](../unity/first-run.md) covers .NET checks, Unity import, EditMode and Win64. Windows acceptance remains open. The route to room 203 is a separate project.

- [From the menu to room 203](../../tools/unity203/ROUTE.md) · [rullina/kvartal01 #9](https://github.com/rullina/kvartal01/pull/9) builds on the accepted [room 203](https://github.com/rullina/kvartal01/pull/6). Tests in Godot and separately with a PhysX 5 capsule covered the full ride and the two-step skip, both directly and via room 103. Pause, replay and resume were verified. Building and checking the route on Windows with `tools/unity203/RunRoute.ps1` remained open.
  At `55fb3dd`, Windows imported both scenes, built Win64 and launched it. At `daca219`, RT-05 and the first direct route to 203 passed, including replay and loading the stair checkpoint. In [PR #82](https://github.com/rullina/kvartal01/pull/82) the autoplayer now closes and opens door 103 from outside its swing arc. A Win64 rerun and separate visual check remain open.

- [Room 203 port](../../tools/unity203/RESULTS.md) from rullina/kvartal01 at 9ecc86c. Unity 6000.3.30f1 imported the scene and built Win64 Mono. TS-01…05 passed in PhysX on Windows with an RTX 3060. Fixes preserved texture names and stopped labels showing through surfaces. The owner confirmed manual acceptance of the room and corridor on Win64. Route #9 requires a separate check.

## U-11 · Player and camera

- `Kvartal.Core.Player` now handles movement, stances, jumping, the capsule and eye height with head bob. `dotnet.yml` checks C# against a trace from the actual `scripts/player.gd`. [Issue #47](https://github.com/rullina/kvartal01/issues/47) · [Commands, reference and tolerances](../unity/player-locomotion.md).
- Headless Godot 4.6.2 and .NET 8 on Linux covered 697 ticks across four scenarios. All 10 C# tests passed. Neither Unity nor Windows ran.
- Substage 2 ([PR #71](https://github.com/rullina/kvartal01/pull/71)) covered automatic step-up, stairs, look controls, zoom, FOV, shake and the Unity adapter (`Core/Player/Adapter`). Checks against the actual `player.gd` covered 1933 frames across 13 scenarios. The adapter compiled against stubs. Unity Editor, PhysX and Windows remain unverified.
- Next, verify in Unity and run room 203 traversal tests (`step_up`, `prone`, `bounds`, `reach`) in the shared scene.

## Unity status table

U-90 links subtasks to tasks in the parity table. Cards and PRs follow the same row selection rule. The U-01b importer has its own row. If a subtask lacks a row, use the parent task’s row. [Verification commands](../../tools/unity-status/README.md).

## U-03 · Exporting parity points

Godot 4.6.2 exported 17 points. Two `--with-prep` runs produced byte-identical output. `Run-Parity.ps1` picks up a compatible export with `prep` data. Frame checks in Unity Editor and Win64 remain open. [Commands and results](../../tools/unity-parity/README.md).

## U-10 · Unity state, objectives and menus

The step 3 adapter connects settings, chapters, save slots, objectives and uGUI menus to the C# core and pause support from #67. In `CourtyardNiva` (F1, I‑24), it binds Esc to pause and reads mouse sensitivity and master volume from `settings.cfg`. Bootstrap still needs chapters, objectives and the full set of settings. [U-10 adapter](../unity/core-state-adapter.md) · [Menu checks in F1](../unity/courtyard-niva-demo.md#пауза-и-настройки-i24)
