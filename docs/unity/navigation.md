# District and school navigation (U-32)

[rullina/kvartal01](https://github.com/rullina/kvartal01) · [Issue #60](https://github.com/rullina/kvartal01/issues/60) · [AI logic](ai-port.md)

## Export reference meshes

From the project root in the Godot 4.6.2 archive, run `godot --headless --path . --import` first. The first command below updates three JSON files. The second rebuilds the data and compares it byte for byte with the files. Checking is the default without a flag.

```sh
godot --headless --path . --script tools/unity-export/navigation/export_navigation.gd -- --write
godot --headless --path . --script tools/unity-export/navigation/export_navigation.gd -- --check
```

Each file in `unity/Kvartal01/Assets/Kvartal/Actors/Navigation/Data/` is self-contained. The script fails on a mismatch, a missing mesh or a file size of **50,000,000 bytes or more**. The archive’s `tools/ci-smoke.sh` and `tools/regression.sh` include this check.

| JSON | Source | Cell size | Agent radius |
|---|---|---|---|
| district_nav | assets/env/district_nav.tres, intact fence | 0.25 m | 0.5 m |
| district_nav_open | assets/env/district_nav_open.tres, open breach | 0.25 m | 0.5 m |
| school_nav | School/Nav from scenes/school/school_interior.tscn immediately after SchoolNav.bake_from | 0.1 m | 0.3 m |

Version 1 uses Godot coordinates in meters. `vertices` stores X, Y, Z triples. For each convex polygon, read the next count from `sizes` and consume that many zero-based indices from `indices`. Other fields are `id`, `cellSize`, `cellHeight`, `agentRadius`, `agentHeight`, `agentClimb` and `agentSlope` (degrees).

## Integrate with Unity

In `Kvartal.Actors.Navigation`, call `NavigationSnapshot.Read(textAsset.text).CreateMesh()` to overlay the reference on the level. Reading checks the version and map name. Mesh creation validates vertices and indices, converts coordinates through `UnityAxes` (flips Z) and triangulates faces. Release the Mesh with `Object.Destroy` after comparison.

For movement, bake a Unity NavMesh from level colliders. Baking from the reference would narrow passages by the agent radius a second time. Use separate district and school agent types per the [porting table](parity-table.md).

- Use one district agent type for both fence states. Enable only one state at a time and switch before `Crowd.OpenBreach()`.
- The school snapshot represents the intact building. After destruction, rebuild from the current geometry.

### Actor lifecycle

1. Select the appropriate `NavMeshAgent` type on the prefab. For each `IPoliceSpawner.Take` or `ICrowdSpawner.CreateCivilian` result, create one `new NavMeshActor(agent, kind)` with `kind` set to `police`, `swat` or `civilian`. Pass it to the existing `PoliceAI` or `Crowd`. `Warp` requires an active agent and matching mesh. Placement failure throws an exception.
2. `TakeCover` and `RunTo` pass the target to `SetDestination`. Running speed is 3.3 m/s, fleeing speed 5.4 m/s and stopping distance 0.45 m, from `scripts/actors/actor.gd`. `HasGoal` stays true during path calculation. A partial path takes the agent as far as it can go. A missing map or immediate command rejection triggers `RouteRejected`. A computed `PathInvalid` clears the goal. **A cleared goal does not prove arrival.**
3. Report falls and recovery with `SetPosture(down, rising)`. Connect `Aiming`, `Shooting`, `Panicking` and `Released` handlers to the prefab. Call `Free()` on removal. The adapter handles AI commands only. It creates no characters, weapons or sounds.

## Checks

Run the .NET commands on main and the Godot command in the archive.

```sh
dotnet test unity/Stubs~/AdapterCheck
dotnet run -c Release --project unity/Kvartal01/Tests~/AI
godot --headless --fixed-fps 60 --path . res://tests/school_nav.tscn
```

AdapterCheck stubs supply pathfinding results. Tests read all three files and check face orientation after conversion. Traversal over shared triangle edges connects the school entrance to seven points on two floors from `tests/school_nav.gd`. Separate scenarios exercise the actual C# police and crowd code. `school_nav.tscn` checks routes and rebuilding after a breach in Godot.

**PC check still required.** In Unity 6 test the entrance → main stairs → room 203 route, the exit from the back stairs and the map switch when the fence breaks. Use the school points in `tests/school_nav.gd` with Z flipped. Verify the agent stays on the correct floor and the path is complete (`PathComplete`). Check movement, narrow doorways and mesh updates after destruction.
