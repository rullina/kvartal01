# Doors, hatch and interaction in C# (U-25)

rullina/kvartal01 · `unity/Kvartal.Doors` (netstandard2.1, C# 9, no UnityEngine, warnings as errors) · `unity/Kvartal.Doors.Tests` (xunit, net8.0)

## Ported behavior

| C# | Godot | Behavior |
|---|---|---|
| `DoorLeaf` | `scripts/school/door_leaf.gd` | `Make` creates an edge-hinged leaf of width w−0.04 and height h−0.03. `Toggle`, `OpenNow` and `CloseNow` control it. A full 105° swing takes 0.8 s to open and 0.65 s to close with smootherstep easing. After interruption, scale duration to the remaining angle with a 0.2 s minimum. The open stationary leaf uses the ghost layer. `Blocked` prevents closing on the player. Also ported `WalkerAhead`, `BulletHit` (30 damage, 6 splinters) and `KnockOut` (linear and angular velocity of the detached leaf). |
| `DoorUse` | `scripts/school/door_use.gd` | Player prompt and action within 2.2 m. Scan walkers every 0.12 s at speeds of 0.5–12 m/s, looking 1.15 m ahead. NPCs can open doors. |
| `Hatch`, `LidShield`, `LidBurst` | `hatch.gd`, `yarik_lid.gd`, burst rules from `hatch_scene.gd` | Roof hatch dimensions, top point, descent path, lid motion (BACK/EASE_OUT tween to open, QUAD to close, metallic sound at the end), removal and reset. The lid acts as a shield that responds to hits and a kick. The burst at the lid fires 26 shots at 26 per second. |

The Unity adapter handles scene dependencies (colliders, physics layers, meshes, particles, sound and camera shake). `IDoorHost` provides `Play`, `Chips` and `Shake`. `IRandom` supplies randomness.

## Godot comparison

In the Godot archive, `sh tools/unity-doors/export_vectors.sh` runs the actual Godot 4.6.2 scripts headlessly and writes `tests/vectors/doors.json`. Two consecutive exports matched byte for byte. C# tests replay the same inputs with tolerances of 1e-9 for double and 1e-5 for float32.

Checks covered the following cases.

- Dimensions and matrices after `Make`, about 1,030 frames of swing (angle, layers, `is_open`, `is_moving`, `t`), an interrupted swing and `open_now`/`close_now`.
- A grid of 2,400 `walker_ahead` cases and `DoorUse` scans with walking, stationary, excessively fast and dead actors.
- Hits, `hp` and linear and angular velocities after the leaf breaks free.
- Hatch dimensions and descent path, lid tween frames, shield, lid removal and reset.

Each Godot `CPUParticles3D` consumes one 32-bit value from the global random generator. Six such draws precede the knockout call to `randf_range`. The test `Host` reproduces them. This has no effect on Unity gameplay.

## Limits

- Unity was unavailable in the cloud session. Scene, colliders, layers, meshes, particles, sound, Windows, GPU and FPS remained untested.
- `LidBurst` checks covered count, rate and random draw order only. There were no Godot vectors for these shots. The `LidShield` oscillation was derived manually from the script.
- Only the burst from the `hatch_scene.gd` timeline was ported.
