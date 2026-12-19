# Kvartal.Contracts (U-00a)

Общие интерфейсы и данные, которыми модули портов разговаривают друг с другом. Код: `unity/Kvartal01/Assets/Kvartal/Contracts/` (`asmdef` без движка, C# 9, проверяется `dotnet test unity/Kvartal01/Tests~/Contracts`). Правит владелец U-00, остальные присылают мелкие PR.

| Файл | Что | Godot-источник |
|---|---|---|
| `Vec3.cs` | общий вектор float в осях Godot (вперёд −Z). В Unity: `UnityAxes.ToCore/ToUnity` меняют знак Z | `Vector3` |
| `Surfaces.cs` | `ISurface` (метка поверхности, признак техники), `SurfaceKinds.ForImpact` | meta `surface`, группа `vehicle` |
| `Hits.cs` | `IBulletTarget`, `IBulletCollider`, `BulletHitInfo`, `RayHit` | `bullet_hit(info)`, словарь `info` |
| `Damage.cs` | `IDamageable`, `DamageInfo`, `IBlastable`, `IFlammable`, `IActor`, `ICover`, `IPositionSource` | `damage()`, `apply_blast()`, `apply_fire()`, группа `cover` |
| `Events.cs` | `EventBus`, статическая `GameEvents`, каталог событий (24) | сигналы между модулями |
| `Services.cs` | `ISfxService`, `IBallisticsService`, `ISettingsService`, `IObjectivesService`, `Services.Install/Reset`, пустые реализации | автозагрузки `Sfx`, `Ballistics`, `Settings`, `Objectives` |
| `Layers.cs` | `CollisionLayers`, `LayerMasks`, `LayerMatrix` | слои коллизий, см. [layers.md](layers.md) |
| `UnityAxes.cs` | перевод осей (только Unity) | |

## Как пользоваться

- **Событие модуля внутри себя** остаётся обычным C# `event`. В `GameEvents` публикуем то, что в Godot было сигналом, который слушают чужие модули (см. каталог в `Events.cs`). Новое событие: добавить `readonly struct` в `Events.cs` и строку в этот файл.
- **Автозагрузки.** Вместо `Sfx.play("x")` звать `Services.Sfx.Play("x")`. До установки реализации стоят пустые: звук молчит, настройки по умолчанию (субтитры включены). `Bootstrap` (U-10) ставит настоящие: `Services.Install(...)`. В тестах: `Services.Reset()`, `GameEvents.Reset()`.
- **Слои.** Никаких чисел в коде: `CollisionLayers.World`, `LayerMasks.Bullet`, `CollisionLayers.ToUnityMask(...)`.
- **Голос Ярика.** `ISfxService.Voice` возвращает `null`, если записи нет. Синтезированную речь не подставлять (правило владельца).

## Состояние переключения портов

| Модуль | Статус |
|---|---|
| `Core/Ballistics`, `Weapons` | переключены: `Vec3`, `IBulletTarget`, `IBulletCollider`, `BulletHitInfo`, `RayHit` из Contracts; `BallisticsService` реализует `IBallisticsService` и публикует `ShotFired`, `HitLanded` |
| `Core/State` | `Settings` реализует `ISettingsService` (поля стали свойствами, `Held` через `IsKeyDown`), `Objectives` реализует `IObjectivesService` (явно, цель переводится `ToContract`/`FromContract`). Свой `Vec3` ядра пока остаётся, перевод на границе |
| `Actors/AI` | свой `V3` убран, везде `Vec3` из Contracts; `ICoverPoint` заменён на `ICover` |
| `Kvartal.Sound` | переключён: дубли `V3`, `ISfx`, `ISoundHandle`, `ISoundAnchor` удалены; `SfxRouting` использует `Vec3` и `SurfaceKinds` из Contracts; в `Sfx.cs` оставлен только `ISfxClipBank : ISfxService` для `ClipNames`/`GetClip` |
| `Kvartal.Story` | переключён: дубли `Vec3`, `ISfx`, `ISoundHandle`, `BulletHit` удалены; `Timeline`/`YarikActions`/`LidShield` используют `ISfxService`, `ISoundHandle`, `Vec3`, `IBulletTarget`, `ISurface`; `Timeline` и `SpeechService` публикуют `TimelineFinished` и `Spoken` в `GameEvents` |
| `Kvartal.SoundDsp` | переключён: дубль `Vec3` удалён (`Vec.cs` держит только `Vec4`), `ISurfaceNode` наследует `ISurface`, таблицы `SurfaceTables` и `FootstepsMix` используют `SurfaceKinds` |
| `Kvartal.Doors` | переключён: дубль `Math3.Vec3` удалён, `DoorLeaf` реализует `ISurface` (`SurfaceKinds.Wood`) и принимает `BulletHitInfo`, слои `SolidLayer`/`GhostLayer` привязаны к `CollisionLayers.World`/`DoorGhost` |
| `Kvartal.Crowd` | переключён: дубль `V3` удалён (`Vec.cs` держит `V2`, `RectXZ`, `Quat`, `GdMath`), добавлен `Kvartal.Crowd.asmdef` со ссылкой на `Kvartal.Contracts`, `AudienceData.Escape`/`HeadPose`/`ClipSelector.BodyPick`/`WaveScheduler.HearShot` используют `Contracts.Vec3` |
| `School/Destruction` | переключён: дубли `Vec3` (`Geometry.cs`) и `BulletInfo` (`SchoolWall.cs`) удалены; `SchoolWall` (`ISurface`/`IBulletTarget`), `BarricadeDesk` (`ICover`/`ISurface`/`IBulletTarget`), `GlassPane` (`ISurface`/`IBulletTarget`) и `WorldBreaker` (`SurfaceKinds`) переведены на `Kvartal.Contracts` |
| `World/Light` | переключён: дубль `V3` удалён из `Math3.cs` (`Rgba` и `Mathd` сохранены), `DayEveningProfile` и `SkyCycleModel` используют `Kvartal.Contracts.Vec3` |
| `School/Fire` | переключён: `FireSim` реализует `IBlastable`, `FireExposure` отдаёт `DamageInfo` (`DamageKind.Fire`) и стыкуется с `IFlammable`, `Geo.ToContract`/`FromContract` держит границу `System.Numerics.Vector3` ↔ `Contracts.Vec3` |
| `Vehicles/Drive` | переключён: `Chassis` реализует `ISurface` (`SurfaceKinds.Car`, `IsVehicle = true`), локальный `RayHit` переименован в `GroundRayHit` с `ToContract()`, слои привязаны к `CollisionLayers.Vehicle` / `LayerMasks.WorldAndVehicle`, `Mathf.ToContract`/`FromContract` держит границу `System.Numerics.Vector3` ↔ `Contracts.Vec3` |
| `Vehicles/Niva` | переключён: `NivaDamage` реализует `ISurface` (`SurfaceKinds.Car`, `IsVehicle = true`), событие `GlassStateChanged` переведено на `Contracts.Vec3`, слои `BodyCollisionLayer`/`DebrisCollisionMask` привязаны к `CollisionLayers.Vehicle`/`LayerMasks.WorldOnly`, добавлены `SurfaceForPart`, `G.ToContract`/`FromContract` и контрактные перегрузки `ApplyImpact`/`OnImpact`/`OnBottomed` |
| `Fx` | переключён: слои `FxLib` и `DebrisModel` привязаны к `CollisionLayers`/`LayerMasks`, `CamShake` читает `ISettingsService.Shake`/`Services.Settings`, `ExplosionSpec` стыкуется с `IBlastable` и `ISfxService`, добавлены мост `FxLib.ToContract`/`FromContract` и перегрузки `Vec3` в `DebrisModel` и `PlacedBurst` |
| `World/District` | переключён на границе: `V3` оставлен в `double` для побитовой точности процедурной геометрии с мостом `V3.ToContract`/`FromContract` и `Xf.OriginContract`; `DistrictCollision` привязан к `CollisionLayers.World`/`LayerMasks.WorldOnly`, `RecordingSink.CoverItem : ICover` (`Radius = 0.9`, учёт сдвигов в `EffectiveCoverPosition`), `RecordingSink.SolidItem : ISurface` |
| `Core/Player` | переключён: `PlayerLocomotion` привязан к `CollisionLayers.Player`/`LayerMasks.PlayerMove`/`PlayerMoveWithCrowd`, добавлены мост `ToContract`/`FromContract`, `VelocityContract` и `EyeHeight(ISettingsService)`; `PlayerView` стыкуется с `ISettingsService` (`Shake`/`Fov`), `DamageInfo` и `Contracts.Vec3` (`LookAt`, `CameraRotationContract`) |
| `Actors/Bodies` | переключён: `BodyManager.Layer`/`WorldMask` привязаны к `CollisionLayers.Bit(Debris)`/`LayerMasks.WorldAndVehicle`, добавлены мост `ToContract`/`FromContract`, контрактные перегрузки `WakeAt`/`Blast` и `Gore.SurfaceKind` (`SurfaceKinds.Flesh`) / `Gore.BasisUp(Vec3)` |
| `School/Fracture` | переключён: `MaterialDef` явно реализует `ISurface` (совместимость с `JsonUtility` сохранена), `FractureCatalog.Validate()` сверяет `impact_surface` с `SurfaceKinds`, `FractureLayers` привязан к `CollisionLayers`/`LayerMasks`, добавлены фабрики из `BulletHitInfo`/`Blast`/`Fire`, мост `Vec3` и `DispatchSounds(ISfxService)` |
| `Cloth` | переключён: `CurtainProfile` реализует `IPositionSource`, добавлены `WindowCenterContract`/`PanelCenterContract`/`TintContract`, перевод осей `*UnityAxes` и `Validate()`, в `IClothProvider.cs` добавлены эталонные `CurtainStylePreset` и `CurtainTearSpec` на `Vec3` |
| `Core/Controls` | переключён: `ActionState` связывается с `ISettingsService.Held` через `BindToSettings()`/`UnbindFromSettings()` и отдаёт `MoveInputContract()` (`Contracts.Vec3`), `PauseHost.ShouldShowObjectives(IObjectivesService)` повторяет правило `menu.gd` |
| `World`, `World.Runtime` | переключён: `Conv.UnityLayer`/`UnityLayerMask` делегируют в `CollisionLayers`, `Conv.ParseSurfaceMeta` разбирает JSON-метку поверхности, `BodyRec` и `WorldTag` реализуют `ISurface`, `MarkerRec` реализует `IPositionSource`, добавлены `Pose.OriginContract` и `Trs.PositionContract` |
| `Parity`, `Bench`, `Bootstrap` | Unity-зависимые сборки (`noEngineReferences: false`, проверяются в Unity 6 Editor / `Stubs~/AdapterCheck`); чистых C#-модулей без `Kvartal.Contracts` не осталось (0) |

## Сборка Unity-кода в CI (U-00b)

Файлы с `UnityEngine` (`UnityAxes`, `UnityBulletWorld`, `Parity/*`) собираются в `dotnet` против заглушек из `unity/Stubs~/` (см. [README](../../unity/Stubs~/README.md)), тесты `unity/Stubs~/AdapterCheck`. Это проверка сборки и логики на подставных данных, не замена Unity.
