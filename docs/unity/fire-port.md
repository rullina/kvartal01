# Fire and smoke in C# (U-24)

rullina/kvartal01 · U-24 in `docs/unity/parity-table.md` · PR #20

## Simulation

`unity/Kvartal01/Assets/Kvartal/School/Fire/` uses C# 9 without UnityEngine (asmdef with `noEngineReferences`). Keep Godot coordinates (Y up) inside the simulation. Flip Z at the Unity host boundary.

| C# | Godot | Behavior |
|---|---|---|
| `FireGrid` | `fire_grid.gd` | Combustible cells and fire spread in 0.2 s steps. Allow up to 40 burning non-ceiling cells and 14 burning ceiling cells. The 448-cell warm limit counts burning cells too. |
| `SmokeFlow`, `SmokeModel` | `smoke_flow.gd`, smoke logic in `fire_fx.gd` | Smoke layer per room, exchange through openings, drafts and decay |
| `FireSim` | `school_fire.gd` | Original step order of blast, draft, heat rising to ceiling, tick, smoke |
| `FireExposure<T>` | `exposure.gd` | Fire intensity at a point, player and actor damage, burning bodies and smoke screen |
| `FireDamage`, `FireFloor` | `fire_damage.gd`, `fire_floor.gd` | Charring, 29 s of slab heating, protected routes and floor collapse |
| `OrderedSet`, `Geo`, `Rect2` | — | Godot Dictionary insertion order and Godot math (float32 vectors) |

## Checks

Requires the .NET 8 SDK.

```
cd unity/Kvartal01/Tests~/Fire && dotnet run -c Release
```

Tests cover every check from `tests/fire_sim.gd` plus smoke, fire exposure, slabs and holes.

The original report describes a `tests/fire_trace.gd` capture of `tests/golden/*.json` in the actual Godot school (12,502 cells, 23 rooms). The checked-in `tests/golden/fire_fixture.json` contains 4,282 cells and 23 rooms. Regenerate in the Godot archive with `godot --headless --fixed-fps 60 tests/fire_trace.tscn -- --out=tests/golden`.

Both 225-step scenarios use a blast in room 203. The second adds a broken window. Counts of burning, ceiling and warm cells and ignition order matched exactly. Recorded differences were at most 1e-8 for smoke and 1e-4 for fuel and temperature sums. The tests require smoke error <1e-6 and fuel and temperature sum errors <1e-3. The trace confines heat transfer to each room. In play, the host supplies a physics ray between rooms.

## Unity host requirements

The wrapper was still pending at this stage.

1. Build cells as in `school_fire._ready` for floor tiles (1.25 m spacing, linoleum and parquet), ceiling finish, wall faces (`FINISH`), furniture tops, fuel containers and curtains.
2. Supply physics rays for `FireSim.BlastVisible` and `CrossRoomClear` on layer 1, excluding the cell’s own surface.
3. On `FireSim.CellStepped`, damage surfaces (`FireDamage.Loss`, `ScorchPerStep`) and drop debris. For holes use `FireDamage.UpdateSlab` and `FireFloor.Collapse`, then `FireSim.DropCeiling`.
4. Drive effects from simulation state. Use fog layers from `SmokeModel.Depth` and `Density`, 12 pooled flame sources, at most 4 lights and flames coming out of windows. `fire_windows.gd`, `fire_plume.gd` and `flame.gdshader` remained unported.
5. Then capture `fire_203_floor/ceiling/door/collapse` and `fire_window_out` and measure frame time on a real GPU.

## Limits

The cloud session did not run Unity. Effects, flame shader, lights, fog and interaction with actual player and NPC nodes remained unported. The comparison covered numerical results only.
