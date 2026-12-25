# Unity adapter for police vehicles and helicopters (U-53)

The adapter connects the pure C# logic in `Kvartal.Vehicles.Police` (`PoliceCar`, `PoliceHeli`, `BezierPath`, `ICarEnvironment`, `IHeliEnvironment`) to Unity 6 (URP) and `Kvartal.Contracts`.

## Components

- `unity/Kvartal01/Assets/Kvartal/Vehicles/Police/Kvartal.Vehicles.Police.asmdef` defines the logic assembly (`noEngineReferences: true`, references `Kvartal.Contracts`).
- `unity/Kvartal01/Assets/Kvartal/Vehicles/PoliceUnity/Kvartal.Vehicles.Police.Unity.asmdef` defines the Unity adapter assembly.
- `PoliceAxes.cs` converts between Godot (right-handed, `−Z` forward) and Unity (left-handed, `+Z` forward). It maps Euler angles `(rx, ry, rz) → (−rx, −ry, +rz)` for `PoliceCar` and `PoliceHeli.Rotation` and uses `CollisionLayers` (`World = 8`, `Hitbox = 9`, `Vehicle = 10`, `Debris = 12`).
- `UnityPoliceEffects.cs` defines `IPoliceCarEffectsSink`, `IPoliceHeliEffectsSink` (including `OnHeliShot` for flash, audio and heat), `IPoliceBallisticsSink` and `UnityPoliceGroundProbe`. The probe implements `ICarEnvironment` using `Physics.Raycast` on `WorldMask` or a `GroundSampler` delegate.
- `UnityPoliceCarBehaviour.cs` (`MonoBehaviour`, `IBulletTarget`, `ISurface` with `IsVehicle = true` and `SurfaceMeta = "metal"`) wraps `PoliceCar` (`"uaz"` / `"swat"`). It synchronizes position (`SwayY`/`WreckHop`), rotation (`Yaw`, `Pitch`, `WreckPitch`, `WreckRoll`), wheel rotation (`WheelSpin`), door opening (`DoorAngle`) and flashing lights (`RedPhase`, `LightPulse`). Lights switch off after an explosion.
- `UnityPoliceCarHitbox.cs` (`MonoBehaviour`, `IBulletTarget`, `ISurface` on the `Hitbox` layer) lets the car collider use child zones (`0 = engine`, `1 = body`, `2..3 = wheel`). It passes `ShapeIndex` to `UnityPoliceCarBehaviour`.
- `UnityPoliceHeliBehaviour.cs` (`MonoBehaviour`, `IHeliEnvironment`) wraps `PoliceHeli` (`"police"` EC135 / `"gunship"` Mi-35). It spins the main and tail rotors via `Rpm`/`TailSpin`, controls the searchlight via `SearchOn`/`SearchAim` and `searchLightLookOffsetEuler`, and aims the turret via `AimGun` and `gunLookOffsetEuler`. It sends shots to `IPoliceBallisticsSink` and forwards `Heli.Shot` to `IPoliceHeliEffectsSink.OnHeliShot`.
- `UnityPoliceSceneSink.cs` provides an optional `MonoBehaviour` implementing `IPoliceCarEffectsSink`, `IPoliceHeliEffectsSink` and `IPoliceBallisticsSink` with standard `ParticleSystem`, `AudioSource` and HUD, camera and ballistics delegates.
- `UnityPoliceHeliHitbox.cs` (`MonoBehaviour`, `IBulletTarget`, `ISurface` on the `Hitbox` layer) sets `BulletHitInfo.Zone` (`"body"`, `"engine"` ×1.5, `"tail"` ×2.0, `"boom"`, `"wing"`) and passes the hit to `UnityPoliceHeliBehaviour.OnBullet`.

## Tests

The eight adapter unit tests in `unity/Kvartal01/Tests~/PoliceUnity/` use minimal `UnityEngine` stubs.

- The UAZ follows a Bézier path, spins its wheels, arrives and opens its doors. Three engine hits (`ShapeIndex = 0`) trigger an explosion, wreck bounce and light shutdown.
- SWAT armor deflects small arms fire (`CarFx.ArmorSpark`) without damage. The vehicle explodes only on `Explode(force: true)`.
- Tests cover the child car hitbox (`UnityPoliceCarHitbox`), forwarding `Heli.Shot` to `OnHeliShot` (`MuzzleHeat`, `PlayFar`, `PlayReport`) and the offsets `gunLookOffsetEuler` / `searchLightLookOffsetEuler`.
- EC135 checks cover `UnityPoliceHeliHitbox` multipliers (`engine` ×1.5, `tail` ×2.0), smoke and fire stages, the fall (`Crash`), impact (`Wreck`), rotor movement and searchlight aim.
- Mi-35 (`gunship`) checks cover invulnerability with an armor hint (`Message`), automatic and manual fire (`FireManualUnity` → `IPoliceBallisticsSink`) and camera shake from rotor wash (`Shake`).

All 25 existing logic tests in `unity/tests/Kvartal.Police.Tests` against `tests/vectors/police.json` passed unchanged.
