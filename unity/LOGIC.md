# C# logic port by module

> Godot commands and source paths refer to the [archive branch](https://github.com/rullina/kvartal01/tree/archive/godot). See [Unity reference checks](../tests/reference/README.md).

[Main Unity project](README.md) · [Project map](../PROJECT.md)

These notes record individual porting stages. Each status applies at the time of writing. Check current behavior against the code and commands against the [.NET workflow](../.github/workflows/dotnet.yml). Start examples at the repository root.

## Kvartal.Contracts (U-00a, shared contracts)

`unity/Kvartal01/Assets/Kvartal/Contracts/` provides `Vec3`, hit and damage interfaces, the `GameEvents` bus, `Services.Sfx/Ballistics/Settings/Objectives` facades and Godot-to-Unity layer mapping. See [docs/unity/contracts.md](../docs/unity/contracts.md) and [docs/unity/layers.md](../docs/unity/layers.md).

```
cd unity/Kvartal01/Tests~/Contracts && dotnet test
```

## Stubs~ (U-00b, UnityEngine stubs)

`unity/Stubs~/UnityEngine` supplies minimal `UnityEngine`/`UnityEditor` APIs. `unity/Stubs~/AdapterCheck` builds and tests adapters without Unity. See [unity/Stubs~/README.md](Stubs~/README.md) for coverage and limits.

```
cd unity/Stubs~/AdapterCheck && dotnet test
```

## Kvartal.Story (U-80 and U-13 subtitle logic)

Ports `scripts/story/cutscenes/{timeline,overlay,skip_hold}.gd` and `Yarik.say` from `scripts/story/yarik.gd`. Targets `netstandard2.1` and C# 9, compatible with Unity 6.

| C# | Godot | Behavior |
|---|---|---|
| `Timeline` | `timeline.gd` | Shared `Tick(dt)` clock (Unity `FixedUpdate`), `At/During/Shot/Line/Sound/Play/AdvanceTo/Skip/Cancel/Prompt`, event order, final segment sample and skipping without firing pending events |
| `SkipHold` | `skip_hold.gd` | Hold Space for 0.85 s to skip. A shorter press triggers `Tapped`. Auto-repeat and presses before the prompt appears do not count. |
| `StoryOverlay` | `overlay.gd` (state) | Timed subtitle, objective and prompt |
| `OverlayLayout` | `overlay.gd._draw` (layout) | UI scale, letterbox bars and panels for subtitles, prompts and objectives |
| `SpeechService` | `Yarik.say/stop_speech` | Play the recording if available. Always show subtitles. Without a recording, allow 1 s plus 0.06 s per character. |

**Owner rules.** Only the owner records Yarik’s voice. Never synthesize it. If no recording exists, `IVoiceOutput.Play` returns `null` and only subtitles remain. Pass lines from `lines.gd`/`story.gd` unchanged.

### Unity adapter work outstanding at this stage

- Implement `ITimelineHost` as in `timeline.gd` `play()`/`_finish()`. In `Begin()` lock the player, hide the HUD, make the scene camera current and return a snapshot. In `End(snapshot)` restore everything. Implement `SetCamera(eye, focus, fov)` with `look_at`.
- Connect `ISfx` and `IVoiceOutput` to sound and `audio/voice/yarik_*` recordings.
- Route Space to `HandleKey(StoryKey.Space, …)`, E to `StoryKey.Interact` and focus loss to `FocusLost()`.
- Draw `StoryOverlay` and `OverlayLayout` using uGUI/TMP. Use TMP for text measurement.
- U-81 and U-82 still needed to port staging (`story.gd`, `lines.gd`), `yarik_actions` and `core/route.gd`.

### Checks

```
cd unity && dotnet test Kvartal.Story.Tests
```

Tests port `tests/timeline.gd` and separately check event order, duration boundaries, skip and cancel, subtitles without recordings and layout. Unity and Windows were untested.

## Kvartal.Core.State (U-10, core logic)

`unity/Kvartal01/Assets/Kvartal/Core/State/` has an `asmdef` without engine references. Tests live in `unity/Kvartal01/Tests~/CoreState/`. The port covers `scripts/core/*` except `damage.gd` (U-12).

| C# | Godot | Behavior |
|---|---|---|
| `Settings`, `ConfigFile`, `K` | `settings.gd` | View and volume settings, physical keys compatible with the Russian layout, swapping occupied bindings, Godot ConfigFile format for `settings.cfg` and Godot key codes |
| `CheckpointData`, `CheckpointStore` | `snapshot.gd` (data), `checkpoint_store.gd` | Chapter slot, validation of all fields, SHA-256 prefix, temporary file write and readback verification. **The custom binary format cannot read Godot slots.** |
| `Objectives`, `ObjectiveMarker` | `objectives.gd` | Labeled objective, pause visibility, panel margin and marker geometry (diamond or edge arrow) |
| `Route` | `route.gd` | Objectives based on player location, story and school sequence, plus waypoint arrival events |
| `Chapter` | `chapter.gd` | Statistics (wall time, distance, damage, deaths), checkpoints, retry, continue and result |
| `MenuFlow` | `menu.gd`, key capture from `settings_panel.gd` | Screen state machine, Esc, B, pause that freezes the world and key binding |

Outstanding Unity work included Bootstrap and `Game.unity`, uGUI menus and settings, the loading screen, `quality.gd`, `warmup.gd`, world snapshots, keyboard input and audio buses (`IAudioMixer`). `Snapshot.capture/restore` uses nodes, so the adapter implements `IChapterWorld`. The `K` codes came from Godot 4 documentation and were unverified in Godot itself.

```
cd unity/Kvartal01/Tests~/CoreState && dotnet test
```

### Kvartal.Story/Arrival (U-81)

`unity/Kvartal.Story/Arrival/` ports the Niva opening sequence from `scripts/arrival/{prologue,lines,cases}.gd` without nodes. See [docs/unity/prologue-port.md](../docs/unity/prologue-port.md) for details and adapter work.

| C# | Godot | Behavior |
|---|---|---|
| `PrologueFlow` | `prologue.gd` | DRIVE → PARK → BOOT → LIFT → ROOM → REPLY → EVAC → HATCH → CLIMB → RADIO → LIVE → LATER, manual and timed transitions, R and F2, dialogue windows, subtitles, prompt text, audio and scene events |
| `ArrivalLines`, `Cue` | `lines.gd` | 21 lines with unchanged wording and delivery |
| `CaseLift` | `cases.gd.lift` | Case lifting phases and `fence`, `land` and `metal` sounds |

Run `cd unity && dotnet test Kvartal.Story.Tests` (`PrologueFlowTests`). Compare lines and transition times against `tests/golden/prologue_lines.json`, captured by `tests/prologue_dump.gd` in Godot.

## Kvartal.Core/Ballistics (U-12)

Ports `scripts/ballistics.gd`, `core/damage.gd` and damage handling from `actor.gd`/`player.gd`. See `unity/Kvartal01/Assets/Kvartal/Core/Ballistics/`, tests in `unity/tests/Kvartal.Core.Tests` and Godot vectors in `tests/vectors/ballistics.json`. [docs/unity/ballistics-port.md](../docs/unity/ballistics-port.md) covers tolerances and outstanding work.

```
dotnet test unity/tests/Kvartal.Core.Tests
godot --headless --fixed-fps 60 --path . tests/ballistics_vectors.tscn   # check vectors in the game
```

## Kvartal.SoundDsp (U-71 and U-72)

Ports audio logic for cars, the helicopter, weather, footsteps and hit cues (`scripts/sound/**`), plus the Godot random number generator. See [docs/unity/sound-port.md](../docs/unity/sound-port.md) for scope and gaps and `tests/vectors/sound.json` for Godot vectors.

```
dotnet test unity/Kvartal.SoundDsp.Tests
sh tools/unity-sound/export_vectors.sh   # re-export vectors from Godot 4.6.2
```

## Kvartal.Doors (U-25)

Ports `door_leaf.gd`, `door_use.gd`, the hatch and its lid shield as state machines. See [docs/unity/doors-port.md](../docs/unity/doors-port.md) for scope and unverified behavior and `tests/vectors/doors.json` for Godot vectors.

```
dotnet test unity/Kvartal.Doors.Tests
sh tools/unity-doors/export_vectors.sh   # re-export vectors from Godot 4.6.2
```

## Kvartal.Crowd (U-33 and U-30)

Covers opening gestures and extras (`arrival/gestures.gd`, `audience.gd`), seated pose, running guests, room alarms and Rocketbox clip selection for actors, the player body and the crowd. Logic lives in `Assets/Kvartal/Actors/Crowd/Logic`. The Unity adapter was pending (see the handoff in docs). See [docs/unity/crowd-port.md](../docs/unity/crowd-port.md) and [clip-table.md](../docs/unity/clip-table.md) for coverage, clips and gaps. Godot vectors are in `tests/vectors/crowd.json` and `tests/vectors/clips.json`.

```
dotnet test unity/Kvartal.Crowd.Tests
python3 tools/unity-clips/clip_table.py check     # clip table and broken references
python3 tools/unity-clips/gen_cs.py --check       # Generated/*.g.cs matches the export
sh tools/unity-clips/export_crowd.sh              # re-export edge cases from Godot 4.6.2
sh tools/unity-clips/export_clips.sh
```

## Kvartal.School.Destruction (U-23, destruction logic)

`unity/Kvartal01/Assets/Kvartal/School/Destruction/` has an engine-independent `asmdef`. Tests live in `unity/Kvartal01/Tests~/Destruction/`. This ports **Godot behavior at the time**. Version 2 in `docs/destruction-spec.md` is outside scope.

| C# | Godot | Behavior |
|---|---|---|
| `SchoolWall` | `dwall.gd` | Roughly 0.5 m cells aligned to openings, `Blast`, `Bullet` (damage fractions by source), `Scorch`/`DropScorched` (fire), `SupportsPoint`, bottom/top/end support, chunks up to 24 cells and 5×5, rectangular collision merging and shader `CustomData` |
| `DebrisFactory`, `DebrisBudget`, `ChunkSpec` | `School.spawn_debris/spawn_chunk/_track` | Debris and chunk mass, velocity and impulse, 260-body cap, freezing slow bodies after 9 s |
| `GlassPane` | `glass.gd` | Glass breaks once. Specifies shard direction, particles and floor shards. |
| `BarricadeDesk` | `barricade_desk.gd` | 330 HP, splinters, 6 boards on break and removal from the `cover` group |
| `BlastField` | `School.blast/apply_blast` | Affected walls, windows and objects, plus furniture impulses |
| `WorldBreaker` | `world_breaker.gd` | Health and blast radius for benches, crates, blocks and fences, plus fence breaches |

Godot `cell.gd` describes a camera and a mock-up of a car breaching a wall. That scene is separate from wall cells and excluded here. `IRandom` replaces `randf()` without reproducing Godot’s sequence. Compare bounds and deterministic behavior (support, islands and merging).

Outstanding Unity work included cell rendering (MultiMesh and shader), boxes and bodies, particles, sound, frame timing at 260 bodies and stages 2–4 of `destruction-spec.md`.

```
cd unity/Kvartal01/Tests~/Destruction && dotnet test
```

## Kvartal.World.District (U-20, district data and random numbers)

`unity/Kvartal01/Assets/Kvartal/World/District/` has an engine-independent `asmdef`. Tests live in `unity/Kvartal01/Tests~/District/`. The first stage covers district **data** from `scripts/district/{blocks_data,house_colors}.gd` and house color selection. Ground, road, stadium, lamps and trees follow in U-20.

| File | Purpose |
|---|---|
| `DistrictBlocksData.cs` | 132 houses in `BLOCKS` order with wall and roof colors. **Generated by a Godot script. Never edit by hand.** |
| `Data/district_data.json` | Same table, district `rnd()` sequence (seed 5245) and reference from the real `district.gd` with generator state after each construction stage and colors for each house |
| `DistrictRng` | District `rnd()`/`range_f`/`pick` use the linear congruential generator `s = (s·1664525 + 1013904223) & 0xffffffff`. This custom generator is independent of Godot’s RNG and reproduces exactly. |
| `HousePlanner` | Ports `house()`/`_houses()` color selection with exact draw counts. A regular house uses 3 draws. A panel building uses 4 plus one per balcony railing. |
| `DistrictStages` | District `_ready()` stage order determines every color. |

**Preserve the order and numbers.** `district.gd` writes `rng_marks` after each stage and `house_log` per house. Adding or removing a `rnd()` call or reordering `BLOCKS` or stages fails both Godot and C# checks.

After district or data changes, regenerate files with Godot 4.6.2 and an imported project.

```
godot --headless --path . -s tools/unity-export/district/export_district.gd -- --write
```

Godot CI (`tools/ci-smoke.sh`) uses `... -- --check`. Use `--data-only` to skip building the district. Run the C# check below.

```
cd unity/Kvartal01/Tests~/District && dotnet test
```

### District geometry (U-20 continued)

`DistrictBuilder*.cs` ports these parts of `district.gd`.

- `GroundAndRoads` builds 2400×2400 ground, 9 roads and paths, and crossing markings.
- `Stadium` builds the pitch, markings, goals with nets, flags and pull-up bars.
- `Yard` adds benches, flower beds and 2900 grass placement attempts.
- `Trees` makes 395 placement attempts across the district for trees and bushes.
- `CoverProps` adds team benches, two stands, a scoreboard and containers.
- `Lamps` adds street and wall lights and floodlights.

`IDistrictSink` receives mesh instances, ground planes, `Solid`, `Cover`, models, labels and lamps. `RecordingSink` records everything for tests and the adapter. `Math3.cs` implements Godot math without the engine (Euler YXZ basis, quaternion arc for cylinders and `looking_at`).

`tools/unity-export/district/export_geometry.gd` creates `Data/district_geometry.json` by tracing the real `district.gd` (`trace_on` records `Batcher.add`, `solid`, `cover_body` and stage markers). `Tests~/District/GeometryTests.cs` compares instance counts, the hash of the mesh|material|shadow sequence, sums of 20 values, full sampled instances, ground planes, collisions, cover, lamps with every child, leaf card vertices and `rnd()` state after each stage. Float32 tolerance is `1e-4 + 1e-5·|v|`.

After district changes, refresh the reference with `godot --headless --path . -s tools/unity-export/district/export_geometry.gd -- --write` and `export_district.gd -- --write`. Godot runs `--check` in `ci-smoke.sh`.

- Still outside the port for U-20 and other stages were the school, Block B, fences, house geometry, poles and wires, cars, fire escape and roofs.
- The Unity adapter needs Godot meshes (`BoxMesh`, 8-sided cylinders, 7×4 and 12×7 spheres), shader materials, bench and container models, `Label3D`, an 850×0.5×850 ground body and `StandSteps`.
- Unity, Windows and asset-free mode (`assets_ok = false`) were untested. Box substitutes for models and sphere substitutes for leaf cards were ported without a reference for that mode.
- Unity house and district geometry, the adapter and measurements remained pending. After stages `poles` through `roof_props`, `rnd()` state depends on whether car models loaded (`assets_ok`). The reference used an imported project.

## Yarik (U-82)

`Kvartal.Story/Yarik/` ports `yarik_actions.gd`, `yarik_leader.gd` and `yarik_lid.gd`, covering coroutines, actions, route guidance and the hatch shield. See [`docs/unity/yarik-port.md`](../docs/unity/yarik-port.md) for scope, adapter interfaces and gaps. Compare against the Godot trace `tests/golden/yarik_golden.json`. Regenerate with `godot --headless --fixed-fps 60 --path . res://tests/yarik_trace.tscn -- --out=tests/golden`. Unity was untested.

## Niva damage (U-52)

`Kvartal01/Assets/Kvartal/Vehicles/Niva/` ports `damage.gd`, `effects.gd` and headlight and license plate mounts. See [`docs/unity/niva-damage-port.md`](../docs/unity/niva-damage-port.md) for scope, adapter interfaces and gaps. Run `cd unity/Kvartal01/Tests~/Niva && dotnet run -c Release`. Generate the reference with `godot --headless --fixed-fps 60 --path . res://tests/niva_damage_trace.tscn -- --out=unity/Kvartal01/Tests~/Niva/golden`. Unity was untested.

## Kvartal.Weapons (U-40)

Player weapon logic from `scripts/weapons/{weapon,ammo,ak,pm,mg,rifle,rpg}.gd` excludes models, hands, particles and sound. See `unity/Kvartal01/Assets/Kvartal/Weapons/`, tests in `unity/tests/Kvartal.Weapons.Tests`, Godot vectors in `tests/vectors/weapons.json` and [docs/unity/weapons-port.md](../docs/unity/weapons-port.md).

```
dotnet test unity/tests/Kvartal.Weapons.Tests
godot --headless --fixed-fps 60 --path . tests/weapons_vectors.tscn      # check vectors in the game
```

## Kvartal.Core.Controls (U-10, Input System adapter)

`unity/Kvartal01/Assets/Kvartal/Core/Controls/` maps physical Input System keys to `K` codes (Russian layout), tracks held actions via `Settings` bindings, pauses through `Time.timeScale` and implements `IMenuHost` for Unity. Run `dotnet test` in `unity/Kvartal01/Tests~/CoreInput`. The Unity portion uses stubs. See [docs/unity/controls-adapter.md](../docs/unity/controls-adapter.md) for scope and unverified behavior.

## Kvartal.Vehicles.Police (U-53)

Police car and helicopter logic from `scripts/vehicles/{vehicle,heli,heli_hitbox}.gd` excludes models, lighting, sound and particles. See `unity/Kvartal01/Assets/Kvartal/Vehicles/Police/`, tests in `unity/tests/Kvartal.Police.Tests`, Godot vectors in `tests/vectors/police.json` and [docs/unity/police-port.md](../docs/unity/police-port.md).

```
dotnet test unity/tests/Kvartal.Police.Tests
godot --headless --fixed-fps 60 --path . tests/police_vectors.tscn      # check vectors in the game
```
