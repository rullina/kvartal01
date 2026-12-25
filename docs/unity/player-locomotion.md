# U-11 · Player movement, stances and camera height

> Godot commands and source paths refer to the [archive branch](https://github.com/rullina/kvartal01/tree/archive/godot). See [Unity reference checks](../../tests/reference/README.md).

The first U-11 stage in `rullina/kvartal01` ports player movement to `Kvartal.Core.Player`. See [scripts/player.gd](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/player.gd), [metrics §2](../fps-rules.md#2-project-metrics), the [parity table](parity-table.md) and [issue #47](https://github.com/rullina/kvartal01/issues/47).

## Adapter calls

- Pass game and real time steps in seconds to `PlayerLocomotion.Tick`. At `time_scale = 0.25`, the game step is a quarter of the real step. Stance smoothing uses real time. Speed, gravity and camera bob use game time.
- `PlayerInput` uses Godot coordinates. Forward is −Z, right is +X and yaw is in radians around +Y. Aiming sets speed to 2.15 m/s. Running interpolates between 3.48 and 6 m/s using `runCap`. Apply crouch and prone multipliers afterward.
- `IPlayerEnvironment` reports ground support before movement and checks upward clearance for the supplied capsule from foot level. Update crouch before prone. `Move` applies the final capsule and returns kinematic velocity and ground support after collisions. Bob and the next tick use this velocity, like `CharacterBody3D.velocity` after `move_and_slide()`.
- Send `ToggleProne` once per press. Scripts can set `ProneWanted` directly. When returning control, pass the current jump button state to `BlockHeldJump`. Release a held button before jumping. Jump requires `crouch < 0.5` and `prone < 0.3` after the stance update.
- `EyeHeight(bobEnabled)` returns height above the feet. Base eye heights are 1.59 m standing, 1.01 m crouching and 0.41 m prone. The standing capsule is 0.58 m across and 1.74 m tall. The adapter centers it at half its current height.

## Reproduce the comparison

[Reference commit](https://github.com/rullina/kvartal01/commit/dddb3f90195744da48c6f63495b0625ea96a5901) `dddb3f90195744da48c6f63495b0625ea96a5901` on `main` in `rullina/kvartal01` used Linux x86_64, Godot `4.6.2.stable.official.71f334935`, Jolt and 60 Hz. The SHA-256 of `scripts/player.gd` was `9e4f0d8e4662111cbcc2914daa5b120b07ebf1e666be3239a47a67efb5211d97`.

The original PR ran these commands from the branch root with Godot 4.6.2 and .NET SDK 8 on `PATH`.

```sh
git diff --exit-code dddb3f90195744da48c6f63495b0625ea96a5901 -- project.godot scripts/ assets/ audio/
timeout 30m godot --headless --path . --import
trace="$(mktemp --suffix=.json)"
timeout 120s godot --headless --fixed-fps 60 --path . tests/player_locomotion_trace.tscn -- "--out=$trace"
KVARTAL_PLAYER_TRACE="$trace" dotnet test 'unity/Kvartal01/Tests~/Player' --logger 'console;verbosity=detailed'
dotnet test 'unity/Kvartal01/Tests~/Player'
```

The harness runs the real `Player` and sends key presses via `Settings.held()`. A subclass records velocity on entry to `_step_up`, then immediately calls the original method. Static Godot bodies form the floor, wall and ceiling. Each tick records the `move_and_slide()` result and both camera heights. C# replays the inputs, compares commanded velocity, stances, capsule and camera, and takes recorded motion results from the test environment. Its clearance check uses the harness ceiling geometry.

Four scenarios span 697 ticks. They cover walking and braking, diagonal movement with nonzero yaw, normal and capped running, aim priority, stance changes and ceiling clearance, slow motion, jumping after releasing Space, acceleration and braking in midair, velocity against a wall and camera bob on and off. Per-frame absolute tolerance is `2e-5` for each velocity component in m/s, dimensions and heights in meters, and stance factors. Booleans must match exactly. `dotnet.yml` checks the saved `Tests~/Player/player_locomotion.json` reference.

Two Godot runs produced byte-identical traces. All 10 C# tests passed against both fresh and saved traces. Maximum per-frame deviation was `2.384e-7`.

Stage 2 covered step-up, ladders, look and the adapter. Traversal of room 203 in the shared scene and Unity verification remained open.

## Stage 2 · Step-up, ladders, look and adapter ([PR #71](https://github.com/rullina/kvartal01/pull/71))

See `StepUp.cs`, `LadderClimb.cs`, `PlayerView.cs` and changes to `PlayerLocomotion.cs` and `PlayerEnvironment.cs` in `unity/Kvartal01/Assets/Kvartal/Core/Player/`.

- **Step-up.** `StepUp.TryStep` follows `_step_up`. Require ground support, `velocity.y ≤ 0.5`, prone ≤ 0.2 and desired speed ≥ 0.3. The stage notes count five probes. The implementation makes up to four `IStepProbe.TestMove(offset, motion, maxCollisions)` calls before raising the player. Probe 0.2 m forward (normal `y ≤ 0.7`), 0.3 m up, forward over the ledge, then 0.3 m down (normal `y ≥ 0.7`, rise ≥ 0.02 m). Apply `Raise(rise + 0.004)` and `StepEase −= rise`. The camera catches up at 2.6 m/s in `PlayerLocomotion.Process`. Without `StepProbe`, step-up is disabled.
- **Ladders.** `LadderClimb.Tick` starts on W when facing a ladder (`dot > 0.3`). Climb at 2.3 m/s along the ladder axis, exit onto the roof over 0.55 s with a 0.35 m arc and emit rung events (`RungDue`). Connect via `PlayerLocomotion.Ladders` (`ILadderEnvironment`). Players cannot go prone on ladders. `InHatch` disables movement.
- **Look.** `PlayerView` handles mouse input (`0.00212 · sensitivity · view_scale`), arrow yaw and pitch (1.54 and 1.25 rad/s), zoom in and out (6.6 and 10 per second), pitch limits −1.46 to 1.43, FOV (`VerticalFov`), damage and blast shake, and `LookAt`. `WeaponViewAngle(zoom)` sets the weapon angle. Health stays in `Kvartal.Core.Ballistics.PlayerHealth`. The adapter calls `View.Hurt` on damage.
- **Audio events.** `FootstepDue` fires every 1.8 m running or 1.42 m walking, with longer intervals when prone. `LandedHard` requires a fall faster than 3 m/s. `RungDue` signals a rung.
- **Footstep audio.** `Adapter/PlayerFootsteps` routes events to `Services.Sfx.Play`. Cast 1.2 m down from 0.3 m above the feet. Use `BulletSurface` on the collider or parent, falling back to the object name. `FootstepsMix` selects the clip and volume. Play `land` at −4 dB and `rung0/1` at −6 dB. Stub checks ran without a listening test.
- **Unity adapter.** In `Core/Player/Adapter`, `PlayerAdapter` handles input and core logic in `FixedUpdate`, mouse and camera in `Update`. `UnityPlayerWorld` uses `CharacterController`, `Physics.CapsuleCast`, 0.3 m ground snap, slopes up to 50° and Z conversion. `PlayerLadder` supplies the zone and points. `IPlayerInputSource` and `LegacyPlayerInput` support the legacy Input Manager with mouse axis sensitivity 1. Use `PlayerAdapter.SetTimeScale` for slow motion and `LayerMasks.PlayerMove` from Contracts for collisions.

### Reproduce stage 2

```sh
trace="$(mktemp --suffix=.json)"
timeout 300s godot --headless --fixed-fps 60 --path . tests/player_step_ladder_trace.tscn -- "--out=$trace"
KVARTAL_STEP_TRACE="$trace" dotnet test 'unity/Kvartal01/Tests~/Player'
dotnet test 'unity/Kvartal01/Tests~/Player'                 # saved player_step_ladder.json trace
dotnet test unity/Stubs~/AdapterCheck                       # adapter against stubs
```

The harness (`tests/player_step_ladder_trace.gd`) runs the real `player.gd` and records the following cases.

- Step-up records every `test_move` call. A mismatch between the instrumented copy of `_step_up` and the original fails the harness. The 8 scenarios cover 0.12 and 0.28 m ledges, running, a 0.4 m wall, a 0.25 m threshold 0.1 m thick, a 20° slope, a low ceiling and prone movement.
- The 4 ladder scenarios cover climbing and exiting, climbing and descending, facing away and disabling controls.
- Look frames cover arrows, zoom (weapon stub from 62° to 20°), slow motion, damage, explosions and falling.

Two runs produced byte-identical JSON across 1933 frames. The `player.gd` SHA-256 stayed the same (`9e4f0d8e…`). C# replays inputs, supplies recorded probe responses and checks call order and arguments. Tolerance was 2e-5 (2e-4 for FOV). Maximum deviation was 4e-6.

### Outstanding checks and ports

- The adapter compiled and ran against stubs only (`unity/Stubs~`). Neither Unity Editor nor Windows ran.
- PhysX `CapsuleCast` and `CharacterController` results differ from Jolt in edge normals, distances and safety margins. Check step-up, ground snap and movement feel in room 203. At this stage `step_up`, `prone`, `bounds` and `reach` tests existed only in Godot.
- Headless Godot does not capture the mouse, so there is no mouse reference. A unit test checks the formula.
- The stage listed furniture pushing (`furniture_physics.push`), adapter integration of `Engine.time_scale` through `SetTimeScale` and migration from the legacy Input Manager to Input System as pending.
