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
| `Kvartal.Sound`, `Kvartal.Story`, `Kvartal.SoundDsp`, `School/*`, `Vehicles/Drive`, `Parity`, `Doors`, `Fx`, `World` | свои `Vec3`/`V3` и интерфейсы. Звук: `Sound.ISfx`/`ISoundHandle` и `Story.ISfx` заменить на `ISfxService`/`Contracts.ISoundHandle`; остальное по необходимости, отдельными PR |

## Сборка Unity-кода в CI (U-00b)

Файлы с `UnityEngine` (`UnityAxes`, `UnityBulletWorld`, `Parity/*`) собираются в `dotnet` против заглушек из `unity/Stubs~/` (см. [README](../../unity/Stubs~/README.md)), тесты `unity/Stubs~/AdapterCheck`. Это проверка сборки и логики на подставных данных, не замена Unity.
