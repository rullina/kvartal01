# Kvartal.Contracts (U-00a)

Ported modules share interfaces and data through `unity/Kvartal01/Assets/Kvartal/Contracts/` (C# 9). The core is engine-independent. The assembly permits Unity references for the axis adapter. Run `dotnet test unity/Kvartal01/Tests~/Contracts`. The U-00 owner maintains the contracts. Other contributors submit small PRs.

| File | Contract | Godot source |
|---|---|---|
| `Vec3.cs` | Shared float vector in Godot axes (forward −Z). `UnityAxes.ToCore/ToUnity` flips Z. | `Vector3` |
| `Surfaces.cs` | `ISurface` (surface tag and vehicle flag), `SurfaceKinds.ForImpact` | `surface` metadata, `vehicle` group |
| `Hits.cs` | `IBulletTarget`, `IBulletCollider`, `BulletHitInfo`, `RayHit` | `bullet_hit(info)` and the `info` dictionary |
| `Damage.cs` | `IDamageable`, `DamageInfo`, `IBlastable`, `IFlammable`, `IActor`, `ICover`, `IPositionSource` | `damage()`, `apply_blast()`, `apply_fire()`, `cover` group |
| `Events.cs` | `EventBus`, static `GameEvents` and 24 event types | Cross-module signals |
| `Services.cs` | `ISfxService`, `IBallisticsService`, `ISettingsService`, `IObjectivesService`, `Services.Install/Reset` and fallback implementations | Autoloads `Sfx`, `Ballistics`, `Settings` and `Objectives` |
| `Layers.cs` | `CollisionLayers`, `LayerMasks` and `LayerMatrix` | [Collision layers](layers.md) |
| `UnityAxes.cs` | Axis conversion in Unity only | |

## Use the contracts

- Keep module-local events as C# `event` members. Publish Godot signals consumed by other modules through `GameEvents`. For each new event, add a `readonly struct` to `Events.cs` and a row here.
- Replace `Sfx.play("x")` with `Services.Sfx.Play("x")`. Before installation, fallback services keep sound silent and settings at defaults, including subtitles on. `Bootstrap` (U-10) installs the implementations via `Services.Install(...)`. In tests call `Services.Reset()` and `GameEvents.Reset()`.
- Avoid numeric layer literals. Use `CollisionLayers.World`, `LayerMasks.Bullet` and `CollisionLayers.ToUnityMask(...)`.
- For Yarik's voice, `ISfxService.Voice` returns `null` if a recording is missing. The owner forbids substituting synthesized speech.

## Port integration status

| Module | Integration |
|---|---|
| `Core/Ballistics`, `Weapons` | Use `Vec3`, `IBulletTarget`, `IBulletCollider`, `BulletHitInfo` and `RayHit` from Contracts. `BallisticsService` implements `IBallisticsService` and publishes `ShotFired` and `HitLanded`. |
| `Core/State` | `Settings` implements `ISettingsService` with properties replacing fields and `Held` using `IsKeyDown`. `Objectives` explicitly implements `IObjectivesService` and converts objectives via `ToContract`/`FromContract`. Core retains its own `Vec3` with conversion at the boundary. |
| `Actors/AI` | Contracts `Vec3` replaces local `V3` throughout. `ICover` replaces `ICoverPoint`. |
| `Kvartal.Sound` | Removed duplicate `V3`, `ISfx`, `ISoundHandle` and `ISoundAnchor`. `SfxRouting` uses Contracts `Vec3` and `SurfaceKinds`. `Sfx.cs` retains only `ISfxClipBank : ISfxService` for `ClipNames`/`GetClip`. |
| `Kvartal.Story` | Removed duplicate `Vec3`, `ISfx`, `ISoundHandle` and `BulletHit`. `Timeline`, `YarikActions` and `LidShield` use `ISfxService`, `ISoundHandle`, `Vec3`, `IBulletTarget` and `ISurface`. `Timeline` and `SpeechService` publish `TimelineFinished` and `Spoken` respectively through `GameEvents`. |
| `Kvartal.SoundDsp` | Removed duplicate `Vec3`. `Vec.cs` retains only `Vec4`. `ISurfaceNode` extends `ISurface`. `SurfaceTables` and `FootstepsMix` use `SurfaceKinds`. |
| `Kvartal.Doors` | Removed duplicate `Math3.Vec3`. `DoorLeaf` implements `ISurface` (`SurfaceKinds.Wood`) and accepts `BulletHitInfo`. `SolidLayer`/`GhostLayer` map to `CollisionLayers.World`/`DoorGhost`. |
| `Kvartal.Crowd` | Removed duplicate `V3`. `Vec.cs` retains `V2`, `RectXZ`, `Quat` and `GdMath`. `Kvartal.Crowd.asmdef` references `Kvartal.Contracts`. `AudienceData.Escape`, `HeadPose`, `ClipSelector.BodyPick` and `WaveScheduler.HearShot` use `Contracts.Vec3`. |
| `School/Destruction` | Removed duplicate `Vec3` (`Geometry.cs`) and `BulletInfo` (`SchoolWall.cs`). `SchoolWall` and `GlassPane` implement `ISurface` and `IBulletTarget`. `BarricadeDesk` implements both plus `ICover`. `WorldBreaker` uses `SurfaceKinds` from `Kvartal.Contracts`. |
| `World/Light` | Removed duplicate `V3` from `Math3.cs`, retaining `Rgba` and `Mathd`. `DayEveningProfile` and `SkyCycleModel` use `Kvartal.Contracts.Vec3`. |
| `School/Fire` | `FireSim` implements `IBlastable`. `FireExposure` returns `DamageInfo` (`DamageKind.Fire`) and integrates with `IFlammable`. `Geo.ToContract`/`FromContract` convert between `System.Numerics.Vector3` and `Contracts.Vec3`. |
| `Vehicles/Drive` | `Chassis` implements `ISurface` (`SurfaceKinds.Car`, `IsVehicle = true`). Local `RayHit` became `GroundRayHit` with `ToContract()`. Layers use `CollisionLayers.Vehicle` and `LayerMasks.WorldAndVehicle`. `Mathf.ToContract`/`FromContract` convert between `System.Numerics.Vector3` and `Contracts.Vec3`. |
| `Vehicles/Niva` | `NivaDamage` implements `ISurface` (`SurfaceKinds.Car`, `IsVehicle = true`). `GlassStateChanged` uses `Contracts.Vec3`. `BodyCollisionLayer`/`DebrisCollisionMask` use `CollisionLayers.Vehicle`/`LayerMasks.WorldOnly`. Added `SurfaceForPart`, `G.ToContract`/`FromContract` and contract overloads of `ApplyImpact`, `OnImpact` and `OnBottomed`. |
| `Fx` | `FxLib` and `DebrisModel` use `CollisionLayers`/`LayerMasks`. `CamShake` reads `ISettingsService.Shake` via `Services.Settings`. `ExplosionSpec` integrates with `IBlastable` and `ISfxService`. Added `FxLib.ToContract`/`FromContract` and `Vec3` overloads in `DebrisModel` and `PlacedBurst`. |
| `World/District` | Keep `V3` in `double` for bit-exact procedural geometry. Convert at the boundary via `V3.ToContract`/`FromContract` and `Xf.OriginContract`. `DistrictCollision` uses `CollisionLayers.World`/`LayerMasks.WorldOnly`. `RecordingSink.CoverItem : ICover` uses `Radius = 0.9` and accounts for offsets in `EffectiveCoverPosition`. `RecordingSink.SolidItem : ISurface`. |
| `Core/Player` | `PlayerLocomotion` uses `CollisionLayers.Player`, `LayerMasks.PlayerMove` and `PlayerMoveWithCrowd`. Added `ToContract`/`FromContract`, `VelocityContract` and `EyeHeight(ISettingsService)`. `PlayerView` uses `ISettingsService` (`Shake`/`Fov`), `DamageInfo` and `Contracts.Vec3` (`LookAt`, `CameraRotationContract`). |
| `Actors/Bodies` | `BodyManager.Layer`/`WorldMask` use `CollisionLayers.Bit(Debris)`/`LayerMasks.WorldAndVehicle`. Added `ToContract`/`FromContract`, `WakeAt`/`Blast` contract overloads, `Gore.SurfaceKind` (`SurfaceKinds.Flesh`) and `Gore.BasisUp(Vec3)`. |
| `School/Fracture` | `MaterialDef` explicitly implements `ISurface` and remains compatible with `JsonUtility`. `FractureCatalog.Validate()` checks `impact_surface` against `SurfaceKinds`. `FractureLayers` uses `CollisionLayers`/`LayerMasks`. Added factories from `BulletHitInfo`/`Blast`/`Fire`, `Vec3` conversion and `DispatchSounds(ISfxService)`. |
| `Cloth` | `CurtainProfile` implements `IPositionSource`. Added `WindowCenterContract`, `PanelCenterContract`, `TintContract`, `*UnityAxes` conversions and `Validate()`. `IClothProvider.cs` adds the reference definitions for `CurtainStylePreset` and `CurtainTearSpec` using `Vec3`. |
| `Core/Controls` | `ActionState` connects to `ISettingsService.Held` via `BindToSettings()`/`UnbindFromSettings()` and exposes `MoveInputContract()` (`Contracts.Vec3`). `PauseHost.ShouldShowObjectives(IObjectivesService)` follows `menu.gd`. |
| `World`, `World.Runtime` | `Conv.UnityLayer`/`UnityLayerMask` delegate to `CollisionLayers`. `Conv.ParseSurfaceMeta` parses a JSON surface tag. `BodyRec` and `WorldTag` implement `ISurface`. `MarkerRec` implements `IPositionSource`. Added `Pose.OriginContract` and `Trs.PositionContract`. |
| `Parity`, `Bench`, `Bootstrap` | Engine-dependent assemblies (`noEngineReferences: false`), checked in Unity 6 Editor or `Stubs~/AdapterCheck`. Zero pure C# modules remain without `Kvartal.Contracts`. |

## CI compilation of Unity code (U-00b)

.NET compiles files that use `UnityEngine` (`UnityAxes`, `UnityBulletWorld` and `Parity/*`) against `unity/Stubs~/`. See the [stub README](../../unity/Stubs~/README.md). Tests in `unity/Stubs~/AdapterCheck` check compilation and logic with simulated inputs. Unity behavior still needs separate verification.
