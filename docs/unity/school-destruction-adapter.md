# School destruction in Unity (U-23 and `IFractureProvider`)

https://github.com/rullina/kvartal01

- Adapter in `unity/Kvartal01/Assets/Kvartal/School/DestructionUnity/` (`Kvartal.School.Destruction.Unity.asmdef`).
- `UnityEngine` stub tests in `unity/Kvartal01/Tests~/DestructionUnity/`.

Keep `DestructionUnity` beside `Destruction`, as with `Core/StateUnity` and `Core/State`. The logic tests in `Tests~/Destruction` compile `School/Destruction/**/*.cs` without `UnityEngine` dependencies.

## Adapter components

- **`DestructionAxes.cs`** converts coordinates between Godot (`-Z`) and Unity (`+Z`), `Basis3` to `Quaternion`, angular velocities and layers `Kvartal.World` (8) and `Kvartal.Debris` (12). It defines material ID constants from `School/Fracture/Data/*.json` (`brick_exterior`, `partition`, `glass_window`, `wood_furniture`, `barricade_desk`).
- **`UnityDebrisManager.cs`** defines `IDestructionEffectsSink` for dust, glass shards, splinters, sounds and `FractureEvent` events. `UnityDebrisManager` is a `MonoBehaviour` implementing `ISchoolHost`.
  - It spawns `Rigidbody` and `BoxCollider` components for individual fragments (`SpawnDebris`), compound wall chunks (`SpawnChunk`), barricade boards (`SpawnBoard`) and `FracturePiece` objects from `IFractureProvider`. Chunks with `Area >= 0.45` m² use the `World` layer. Smaller chunks use `Debris`.
  - It enforces `DebrisBudget` at 260 bodies, removing the oldest first. After 9 s it freezes bodies moving at `< 0.3` m/s with `isKinematic = true`.
- **`UnitySchoolDestructionCoordinator.cs`** coordinates blasts via `BlastField.ApplyBlast` and optionally `WorldBreaker.ApplyBlast`. It breaks walls, shatters windows within shockwave range and unfreezes and pushes furniture (`PropKick`).

The following three behaviors each implement `MonoBehaviour`, `IBulletTarget` and `ISurface`.

- **`UnitySchoolWallBehaviour.cs`** reuses and rebuilds `BoxCollider` components from merged `CollisionRects` on `SchoolWall.CellsChanged`. It builds a `WallCellInstance` array with shader `CustomData` for chips and soot. If connected, `IFractureProvider` supplies stages and events for the cell at the impact point. The adapter forwards them to `IDestructionEffectsSink`.
- **`UnityGlassPaneBehaviour.cs`** shatters glass on any hit in either profile or without a provider, per [#91](https://github.com/rullina/kvartal01/pull/91). It reports the stage change and sends `GlassShatter` and world-space triangles for floor shards to `IDestructionEffectsSink`.
- **`UnityBarricadeDeskBehaviour.cs`** applies an impulse to the `Rigidbody` via `AddForceAtPosition` and dispatches splinters and sounds, including `IFractureProvider` events. On breakup it clears `IsCover` and spawns 6 boards.

## Recorded checks and limits

Local checks covered compilation and `dotnet test` on Linux (.NET 8) with minimal `UnityEngine` stubs, `Tests~/Destruction` and `Tests~/Fracture` regressions and `gen_meta.py --check`.

**Untested** on Windows, in the Unity 6 Editor (`.asmdef` compilation, PhysX `BoxCollider`/`Rigidbody` behavior and wall shader instancing), on a GPU and with headphones. FPS was unverified.
