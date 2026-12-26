# Unity world importer (U-01b)

The [rullina/kvartal01](https://github.com/rullina/kvartal01) importer reads a [v2 world export](export-format.md) (U-01, PR #15) and builds the world in Unity. See issue #14 and PR #39.

**Original verification.** .NET tests covered parsing and conversion. The Unity code was written but the cloud environment had no editor to run it.

## Components

| Path | Responsibilities | Original checks |
|---|---|---|
| `unity/Kvartal01/Assets/Kvartal/World/*.cs` (`Kvartal.World`, independent of UnityEngine) | `MiniJson`, `WorldReader` (`world.json` to `WorldDoc`), `WorldPackage` (meshes, instances and `Validate()` like `verify_export.py`), `Conv` (Godot to Unity), `MaterialMapper`, `ColliderMapper`, `LightMapper` and `GradientBaker` | 41 .NET tests |
| `…/World/Runtime` (`Kvartal.World.Runtime`) | `WorldTag` (Godot path, scope, groups and metadata) and `InstancedMeshGroup` (replaces `MultiMeshInstance3D` with `Graphics.RenderMeshInstanced`) | Compilation only against Unity 2021.3 APIs (NuGet `UnityEngine.Modules`), with `UnityEditor` stubs |
| `…/World/Editor` (`Kvartal.World.Editor`) | `WorldImporter` and its editor window | Same compilation check, no Unity run |
| `unity/Kvartal01/Tests~/World` | Tests using `fixture/` (380 KB sliced from a real export by `tools/unity-export/world/slice_fixture.py`) | CI in `dotnet.yml` |

## Run the importer

1. Export from the archived Godot project as described in `export-format.md`. Run `godot --headless --path . -s tools/unity-export/world/export_world.gd -- --out=/tmp/world`.
2. From the Unity repository root, run `dotnet test unity/Kvartal01/Tests~/World`. To use the full export instead of the fixture, run `KVARTAL_WORLD_EXPORT=/tmp/world dotnet test unity/Kvartal01/Tests~/World`. The original full run parsed 168 meshes, 114,998 triangles and 39,974 instances without errors.
3. With U-00 setup and URP in place, import the exported world using `Kvartal → Мир → Импортировать выгрузку мира…` in Unity or the batch command below. Brackets mark optional arguments.

```sh
Unity -batchmode -quit -projectPath unity/Kvartal01 -executeMethod Kvartal.World.Editor.WorldImporter.ImportFromCommandLine -world-export /tmp/world [-repo-root ROOT] [-world-scope district|school]
```

Check the output excluded by `.gitignore` for `Assets/Generated/World/{Meshes,Materials,Textures,Collision}`, `KvartalWorld.prefab` and `import-report.txt`. Check the report for omissions.

## Conversion rules

- **Coordinates.** For `S = diag(1,1,−1)`, apply `S·v` to positions and normals and `V → 1−V` to texture coordinates. Preserve index order. Convert the node pose to `Trs`, carrying the determinant sign in X scale. Place nodes directly under `district` and `school` with world poses. `WorldTag.path` retains the Godot path.
- **Meshes.** Create one `Mesh` per `id` with a submesh per surface. Use 32-bit indices above 65,535 vertices and `RecalculateTangents` for tangents.
- **MultiMesh.** `InstancedMeshGroup` stores matrices, colors and custom data in arrays. Skip drawing zero-scale instances but keep their slots so destructible wall indices `j*nu+i` remain stable.
- **Standard materials.** Map `standard` to URP Lit/Unlit with `smoothness = 1−rough`. Convert Godot culling 0/1/2 to Unity `_Cull` 2/1/0. Map alpha/scissor/hash to Transparent or Alpha Clip. Correct UV tiling and offset for the V flip (`offsetY' = 1 − scaleY − offsetY`). Multiply emission color by energy. Copy `res://` textures from `repoRoot`, read `embedded:` from the export and bake `gradient:N` to PNG.
- **Shader materials.** The original importer used named gray-purple placeholders for `shader` materials (30 of 72) and retained parameters in `WorldDoc` for Shader Graph (U-20…U-22). The current mapper checks `GodotShaders.Find` for a port. Check the import report for missing shaders and fallbacks.
- **Bodies.** Use matching colliders for `box/sphere/capsule`, a 24-sided convex mesh for `cylinder`, a convex `MeshCollider` for `convex`, a `MeshCollider` on the exported mesh for `trimesh` and a 2000 × 1 × 2000 box below a `plane`. Map `rigid` to `Rigidbody` (kinematic when frozen), `animatable/character` to kinematic and `area` to a trigger. Deactivate objects with `enabled=false`. For a nonzero Godot layer mask add 8 to the zero-based index of the lowest set bit, capped at Unity layer 31. A zero mask maps to layer 0. Preserve original masks in `WorldTag`. U-00 owns the collision matrix.
- **Lights.** Map omni to Point, spot to Spot (`spotAngle = 2·angle`) and directional to Directional. The window's `energy → intensity` multiplier defaults to 1. Calibrate in U-03.
- **Markers and labels.** Use empty objects with `WorldTag` for marker groups including `PlayerSpawn`, `PoliceStop*` and `HeliPath*`. Use `TextMesh` for labels with approximate sizing.
- **Excluded from this import.** FogVolume, particles, `Environment` (U-21 and related tasks), actors, cars, navigation meshes and sound.

## Risks and next checks

The original checks left Unity, URP, actual import, GPU rendering, Windows and FPS unverified. Doubling `spot_angle` assumes Godot stores a cone half-angle. Reflecting Z changes handedness. Inspect normal maps in Unity to decide if the green channel needs inversion. URP Lit ignores vertex and per-instance colors, so some district materials may look different until Shader Graph support is in place. The label font `LegacyRuntime.ttf` is available in Unity 2022.2 and later.

1. With the U-00 Unity project, URP, layers and collision matrix configured, import a full export and inspect `import-report.txt`.
2. Compare room 203 with reference #6 and `tests/shots` frames (U-03).
3. For ground, glass and sky shaders (U-20…U-22), read per-instance parameters from `WorldTag.instanceParam*`.
