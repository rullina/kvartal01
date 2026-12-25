# Niva damage in C# (U-52)

The rullina/kvartal01 port covers `scripts/vehicles/niva/damage.gd` and `effects.gd`, plus the headlight and license plate mounts that follow dents in `niva_visual.gd` (`DamageMount`). U-51 already handles wheel toe after impact in `Chassis.cs`.

## Ported logic

`unity/Kvartal01/Assets/Kvartal/Vehicles/Niva/` uses C# 9 without UnityEngine. The asmdef sets `noEngineReferences`.

| C# | Godot | Behavior |
|---|---|---|
| `NivaDamage` | `damage.gd` | `ApplyImpact`, `Update`, `ResetDamage` and `GetState` handle per-vertex dents and paint scuffs, cracked and broken windows, headlight lenses, sagging and detached mirrors and bumpers, loose doors and tailgate, and a debris pool (8 pieces, 6 s). |
| `NivaEffects` | `effects.gd` | Engine wear from frontal impacts, smoke under the hood (particle count, color, wind drift), spark count and suspension bottoming via `OnBottomed` |
| `DamageMount`, `MountSet` | `niva_visual.gd` (`_bind_damage_mount`, `update_damage_mounts`) | Headlights, taillights and plates follow the four nearest panel vertices. |
| `PanelSurface.Build` | `_index_deformable_meshes` | Select deformable surfaces (bumpers, `niva_bodyshell`, grille and chassis front) and calculate front-end weights. |
| `Parts.cs` | — | Host interfaces `IPanelPart`, `IGlassPart`, `IMovablePart`, `IHingePart`, `INivaHost`, `IMountSink` and `ISparkSink` |
| `Xf.cs` | — | `Basis`, `Xf`, `Aabb` and `G` use Godot math, with float32 vectors, double scalars and the engine's order of operations. |

Thresholds are unchanged. Ignore impacts below 0.85 m/s of impulse per unit mass, using at least 300 kg. Limit displacement to 0.43 m for the body and bumpers and 0.29 m for doors and tailgate. The cabin resists deformation. The windshield stays in place and switches to the laminated glass state.

## Verification

```
cd unity/Kvartal01/Tests~/Niva && dotnet run -c Release
```

Expected output is `[niva_cs] checks=19439 failures=0`. The reference uses the original `damage.gd` and `effects.gd` with the unmodified `niva_v2.glb` model. `tests/niva_damage_trace.tscn` runs 60 steps in two configurations, a 1210 kg car at the origin and a rotated, translated 1500 kg car. Cases cover rig impacts F1–F4, front-end seams, the energy threshold, sliding, cabin, headlight, windshield, side and rear windows, bumpers, mirrors, doors and tailgate (including ticks and an open tailgate), engine, underbody and resets.

```
godot --headless --fixed-fps 60 --path . res://tests/niva_damage_trace.tscn -- --out=unity/Kvartal01/Tests~/Niva/golden
```

The export writes `niva_golden.json` (0.5 MB) and `niva_rig.bin` (0.5 MB of original vertices, front-end weights and panel colors). Two successive exports matched byte for byte.

After each step C# checks the impact result, window and part signals, glass state, strength, visibility and material, detached parts and their tilt, hinges, lenses, deformed vertices (count, sum and largest displacements), paint color byte for byte, headlight and plate mount positions, engine wear, smoke and sparks. Tolerances are 1e-4 for dent depth and 1e-5 for vertices and transforms. C# computes mount bindings independently and compares indices and weights with Godot.

## Unity adapter requirements pending at this stage

- Build `NivaRig` by name from `ShellFrame`, `FrontBumper`, `RearBumper`, `DoorL`, `DoorR`, `Tailgate`, `Window*` glass, mirrors and `HeadlampLens*` lenses. Read original panel vertices and mesh attributes with `Mesh.GetVertices` and color and UV buffers, combined or separate. The adapter chooses how to supply `Attributes`/`Stride`/`ColorOffset`. Call `PanelSurface.Build` per surface. If the mesh lacks vertex colors, fill them with white and enable `vertexColors` in the material before the call.
- Each bumper is a single node serving as both panel and attachment. Put the **same object** in `Panels` and `Movables` or a hidden bumper will keep deforming.
- In `IPanelPart.Upload`, write vertices and colors back to the mesh with `Mesh.SetVertices` and `SetColors` or `MeshData`.
- Keep Godot axes (−Z forward) in the model. Convert axes in the Unity host wrapper as in U-51.
- In `INivaHost.SpawnDebris`, create a Rigidbody with a mesh copy and box collider. Move the plate with the bumper. Use `Random` in the host for initial velocity and rotation. The model has no randomness. Use particles for `SpawnGlassShards` and `ISparkSink`. The host creates spiderweb crack and laminated glass materials. `SetLook` switches them.
- On body contacts (`BodyContact` from `IChassisBody`), call `NivaDamage.ApplyImpact` and `NivaEffects.OnImpact`. Call `Update(dt, speed)` every physics step.

## Limitations

The host must generate the procedural spiderweb crack image (`_build_cracked_glass_material`, 256×256), which the port excludes. Unity, Windows, GPU and FPS were untested. Headless Godot omits spark and shard particles. The numerical comparison still verified counters and thresholds.
