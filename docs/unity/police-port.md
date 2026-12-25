# Police vehicle and helicopter logic (U-53)

PR #42 in rullina/kvartal01 completed the code and tests. The Unity adapter was still pending at that stage.

## Source mapping

| Godot | C# (`unity/Kvartal01/Assets/Kvartal/Vehicles/Police/`) |
| --- | --- |
| `scripts/vehicles/vehicle.gd` | `PoliceCar`, `CarSpec`, `BezierPath` |
| `scripts/vehicles/heli.gd` | `PoliceHeli`, `HeliSpec`, `HeliBurst`, `RoutePoint` |
| `scripts/vehicles/heli_hitbox.gd` | Pass the zone in `BulletHitInfo.Zone` to `PoliceHeli.OnBullet`. |
| `VehFx.ground_y`, `player` group, `Ballistics.fire`, gun muzzle and aiming | `IHeliEnvironment`, `ICarEnvironment` (`Contracts.cs`) |

The core uses Godot axes (−Z forward). Flip Z at the Unity boundary with `UnityAxes` from Kvartal.Contracts. Helicopter `Yaw` uses the three.js convention. The node's `Rotation` is `(−Tilt, Yaw + π, −Bank)`.

## Integration

- Call `car.Step(dt)` and `heli.Step(dt)` from `FixedUpdate`. Godot used `_physics_process` at 60 Hz.
- For cars use `new PoliceCar("uaz"|"swat", random, env)`, `DrivePath(points, cruise)`, `Park` and `BulletHit(info)` (wire to `IBulletTarget`). Events are `Arrived`, `Exploded`, `EngineDamaged` and `Effect`.
- For helicopters use `new PoliceHeli("police"|"gunship", random, env)`, `FlyPath`, `HoverAt`, `Engage`, `Approach` and `FireManual`. Call `OnBullet(info)` from the hitbox with the zone in `info.Zone`. Events are `Destroyed`, `Crashed`, `Arrived`, `Damaged`, `Message`, `Effect`, `Shot` and `Shake`.
- The adapter must supply models, hitboxes, a ground ray, the target and its eye position, gun aim, muzzle position and `Fire` in `BulletSimulator`. Map car shape indices through `CarSpec.ShapeZones`. The helicopter hitbox sets `info.Zone` and calls `OnBullet`.
- Drive flashing lights, searchlights, rotors (`Rpm`, `TailSpin`), sound, debris, wreck fires and tracers from state and events (`RedPhase`, `LightPulse`, `SearchAim`, `MuzzleHeat`, `Shot`).

## Verification

`godot --headless --fixed-fps 60 --path . tests/police_vectors.tscn [-- --write]` runs the original `vehicle.gd` and `heli.gd` and exports every fifth tick to `tests/vectors/police.json` in write mode. `dotnet test unity/tests/Kvartal.Police.Tests` replays every tick and compares samples within 2e-5.

The 25 tests cover baked `Curve3D` length and points, three driving routes, repeated hits on UAZ and SWAT vehicles, wreck bounce, waypoint flight, orbit, attack run, burst fire, hovering, the police helicopter's fall and gunship armor.

The vectors exclude random outcomes (`rnd_*` keys) for burst spread, pauses, sideslip direction and the sign of roll on impact. Tests use a fixed `IRandom` sequence to check bounds and formulas, including rotor wash that is invisible in Godot.

## Original behavior retained

- `_drive` reads `prev_speed` after updating speed. Since `decel` is always 0, the nose never dips under braking.
- The gunship has infinite health, represented by −1 in the vectors.

## Outside PR #42

- Unity, Windows, visuals, sound and frame time were untested.
- `HeliShot` and `Effect` describe what to show. The adapter renders tracers, sparks and explosions.
- Model-specific adapter work includes `unload_points`, `engine_point`, charred materials, debris (`VehDebris`) and searchlight tracking (`_aim_search`).
- The port includes `Approach` and manual fire (`FireManual`). Only formulas were checked for these two methods. They have no reference vectors.
