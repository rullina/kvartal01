# Niva damage adapter for Unity (U-52)

In https://github.com/rullina/kvartal01, the adapter lives in `unity/Kvartal01/Assets/Kvartal/Vehicles/NivaUnity/` (`Kvartal.Vehicles.Niva.Unity.asmdef`). Tests in `unity/Kvartal01/Tests~/NivaUnity/` use `UnityEngine` stubs.

`NivaUnity` sits alongside `Niva` to stay outside the `Vehicles/Niva/**/*.cs` glob in `Tests~/Niva`.

## Components

- **`NivaAxes.cs`** converts between Godot (`-Z` forward) and Unity (`+Z` forward), maps `Basis`/`Xf` to and from `Transform`, uses `RotationXRad` to leave an open tailgate alone and maps layers `Kvartal.Vehicle` (10) and `Kvartal.Debris` (12).
- **`UnityNivaParts.cs`** wraps and binds parts.
  - `UnityNivaPart` implements `INivaPart`. `UnityNivaPanelPart` combines `IPanelPart`, `IMovablePart` and `IHingePart`. For each bumper, put the same object in `Panels` and `Movables` as required by `docs/unity/niva-damage-port.md`. `UnityNivaGlassPart` implements `IGlassPart` and switches between `Original`, `Cracked` and `Laminated`. `UnityNivaMountPart` implements `IMountPart` for headlights, taillights and plates.
  - `UnityNivaRigHelper.BuildPanelSetup` reads `Mesh.vertices` and `Mesh.colors32`, filling missing colors with white. It builds `PanelSurface` and registers the `Mesh` for writeback in `IPanelPart.Upload` (`SetVertices`, `SetColors`, `RecalculateNormals`, `RecalculateBounds`).
  - `UnityNivaRigHelper.AutoBindFromMap` binds parts by name in `NivaRig`. Supply readable mesh instances for deformable panels via `surfaceProvider`.
- **`UnityNivaDamageBehaviour.cs`** defines a `MonoBehaviour` implementing `INivaHost` and `ISparkSink`.
  - It connects `NivaDamage`, `NivaEffects`, `MountSet` and `INivaEffectsSink`.
  - It handles impacts in Unity coordinates (`ApplyImpactUnity`), suspension bottoming (`OnBottomedUnity`), physics steps (`StepPhysics` / `FixedUpdate`) and reset (`ResetAll`).
  - It creates and releases physical debris (`Rigidbody` + `BoxCollider` on `Kvartal.Debris`, up to 8 pieces, 6 s lifetime). Subscribe to `OnDebrisSpawned` to add a model to the debris and transfer the plate. Calling `Bind` again resets the previous car's state. Destroying the component frees remaining debris.

In the prefab, route chassis contact events to `ApplyImpactUnity` and connect `INivaEffectsSink`. Check detached part colliders at different orientations because `BoxCollider` takes its size from world-aligned `Renderer.bounds`.

## Verification limits

- Local checks covered compilation and `dotnet test` on Linux (.NET 8) with minimal `UnityEngine` stubs, the `Tests~/Niva` reference suite (19,439 checks) and `gen_meta.py --check`.
- **Untested** areas include Windows, the Unity 6 Editor (`.asmdef` compilation, real `Mesh` from `niva_v2.glb`, cracked and laminated glass materials, PhysX `Collision`, spark, smoke and shard particles), GPU, FPS and headphone audio.
