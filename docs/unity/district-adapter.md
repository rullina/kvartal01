# Unity district adapter (U-20 data and geometry)

https://github.com/rullina/kvartal01

- Adapter in `unity/Kvartal01/Assets/Kvartal/World/DistrictUnity/` (`Kvartal.World.District.Unity.asmdef`).
- `UnityEngine` stub tests in `unity/Kvartal01/Tests~/DistrictUnity/`.

Keep `DistrictUnity` beside `District`, following `Core/StateUnity` and `School/DestructionUnity`. The reference parity tests in `Tests~/District` compile `World/District/**/*.cs` without `UnityEngine` dependencies.

## Adapter components

**`DistrictAxes.cs`** converts coordinates between Godot (`-Z`) and Unity (`+Z`), decomposes `Xf` into TRS (`Vector3`, `Quaternion`, `Vector3`) and produces `Matrix4x4`. It handles angles with `YawRadToUnity`, colors from `Rgba` to `Color` and the `Kvartal.World` layer (8).

**`UnityDistrictSink.cs`** implements `IDistrictSink`.

- Group instances by `(MeshKind, MatKind, shadow)` in `DistrictInstanceBatch`. Split matrices, colors and `customData` into groups of at most 511 instances for a standard `Graphics.RenderMeshInstanced` call with nonuniform scaling.
- Create `GroundPlanes` with an `OnGroundPlaneCreated` hook for the ground shader.
- Create static `Solid` colliders (center `y0 + h/2`, rotation `-a`) and `Cover` objects. Apply `CoverMovedZ` with the Z sign change.
- Place `CoverModel` requests (bench, container), `Signs` and `Lamps` (Spot/Point `Light`, `Bulb_*` bulbs and pole colliders).

**`UnityDistrictBuilderBehaviour.cs`** provides a `MonoBehaviour` that runs the 6 ported stages (`ground`, `stadium`, `yard`, `trees`, `cover_props`, `lamps`) using RNG markers from `district_data.json` and exposes `DistrictBlocksData.All`.

To integrate the scene, pass RNG markers and plans to `BuildAll`, draw the batches and configure visuals for ground, bulbs, cover and signs.

## Recorded checks and limits

Local checks covered compilation and `dotnet test` on Linux (.NET 8) with minimal `UnityEngine` stubs, loading the actual `district_data.json` and updated `district_geometry.json` (commit `7d80c8b`, stabilized floodlight rounding in PR #78), `Tests~/District` regression tests and `gen_meta.py --check`.

**Untested** on Windows, in the Unity 6 Editor (`.asmdef` compilation, `Graphics.RenderMeshInstanced`, URP materials and shaders, actual Spot/Point `Light` shadows), on a GPU and with headphones. FPS was unverified.
