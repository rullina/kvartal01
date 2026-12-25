# Vehicle chassis in C# (U-51)

See U-51 in `docs/unity/parity-table.md` in rullina/kvartal01.

## Ported logic

`unity/Kvartal01/Assets/Kvartal/Vehicles/Drive/` uses C# 9 without UnityEngine. The asmdef sets `noEngineReferences`.

| C# | Godot | Behavior |
|---|---|---|
| `Chassis` | `chassis.gd` | Pedals, steering, gearbox, clutch, 7 rays along the tire arc, suspension with bump stop, anti-roll bar, friction circle, wheel toe after impact, parking and sleep |
| `DriveSpec` | `spec.gd`, `niva.tres`, `uaz.tres` | Vehicle specifications via `DriveSpec.Niva()` and `DriveSpec.Uaz()` |
| `IChassisBody` | RigidBody3D | Mass, position, velocities, `ApplyForce`, `ApplyCentralForce`, sleep and freezing |
| `IGroundProbe` | `intersect_ray`, `surfaces.gd` | Raycast against ground and vehicles, surface under a point (dry, wet, grass, dirt) |
| `Mathf` | — | Godot math with float32 vectors and double scalars |

The model uses Godot axes (Y up, −Z forward). The Unity host wrapper converts axes.

## Verification

```
cd unity/Kvartal01/Tests~/Drive && dotnet run -c Release
```

The test rig (`RigidBodyStand`) replaces the engine. It computes the full inertia tensor from the same two boxes as the car body and uses gravity 9.8, angular damping 0.22 and level ground. At 60 Hz the results compare with `docs/streams/vehicles.md` as follows.

| Metric | Target (Godot, Jolt) | C# rig |
|---|---|---|
| 0–50 km/h | 5.03 s | 5.03 s |
| 50–0 | 11.36 m | 11.35 m |
| Turning radius | 4.51 m | 4.51 m |
| Slalom roll | 4.20° | 4.21° |
| Brake dive | 2.85° | 2.81° |

At 30 and 120 Hz respectively, acceleration took 5.03 / 5.01 s, braking took 11.35 / 11.33 m and turning radii were 4.66 / 4.44 m. All were within test tolerances.

Other `tests/drive_physics.gd` scenarios cover holding on a 0.14 rad slope, coasting downhill, taking the wheel without a velocity jump, an oblique impact changing toe only on the struck wheel, a 0.16 s pause between impact sounds and freezing when parked.

## Limitations

The rig uses neither Jolt nor PhysX. Curbs and steps, an oblique barrier impact with real contact impulses, landing from a drop and a fleet of 64 cars depend on the engine and await the PhysX wrapper. The port excluded the cabin, sound, body damage and headlights (`cabin.gd`, `seat.gd`, `view.gd`, `sound.gd`). Unity, Windows and physical GPU checks were skipped.
