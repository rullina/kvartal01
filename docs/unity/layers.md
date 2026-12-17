# Слои коллизий: Godot → Unity

Источник: `collision_layer`/`collision_mask` в `scripts/**` (поиск по репозиторию на 2026-12-17). Код: `unity/Kvartal01/Assets/Kvartal/Contracts/Layers.cs`, тесты `unity/Kvartal01/Tests~/Contracts/LayerTests.cs`.

**Правило перевода.** Номер слоя Unity = номер слоя Godot + 7 (встроенные слои Unity 0..7 не трогаем). Маска Godot (биты) сдвигается влево на 8. Номера слоёв Godot — как в Инспекторе (с 1); в коде они пишутся битами (`1 << (N-1)`).

| Слой Godot | Бит в коде Godot | Слой Unity | Имя в TagManager | Что это | Где задаётся |
|---|---|---|---|---|---|
| 1 | `1` | 8 | `Kvartal.World` | мир: стены, пол, двери, мебель, лавки | `district.gd`, `dwall.gd`, `school.gd`, `furnish.gd`, `door_leaf.gd` |
| 2 | `2` | 9 | `Kvartal.Hitbox` | хитбоксы живых (PhysicalBone) в покое: только лучи | `actor.gd` (`pb.collision_layer = 2`) |
| 3 | `4` | 10 | `Kvartal.Vehicle` | техника | `vehicle.gd`, `chassis.gd`, `fx_lib.gd` (`LAYER_VEHICLE`) |
| 4 | `8` | 11 | `Kvartal.Player` | игрок, щит спецназа | `player.gd` (`1 << 3`), `swat_shield.gd` |
| 5 | `16` | 12 | `Kvartal.Debris` | рэгдолл, трупы, обломки, выпавшее оружие | `body_manager.gd` (`LAYER`), `fx/debris.gd`, `weapon_prop.gd`, `school.gd` (`1 << 4`) |
| 10 | `1 << 9` | 17 | `Kvartal.DoorGhost` | распахнутая створка двери: не толкает, но луч F её находит | `door_leaf.gd` (`GHOST_LAYER`) |
| 21 | `1 << 20` | 28 | `Kvartal.MovementCapsule` | капсулы движения толпы; пуля их не берёт | `guest.gd` (`CROWD`), `ballistics.gd` |

Слои 6–9, 11–20, 22–24 не заняты. Не используем слои Godot выше 24: в Unity 7 + 24 = 31 (последний).

## Маски, которые встречаются в коде

| Имя в `LayerMasks` | Значение Godot | Откуда |
|---|---|---|
| `WorldOnly`, `Navigation` | 1 | `school_nav.gd`, `make_scene.gd`, `sound.gd` (`WORLD_MASK`) |
| `WorldAndVehicle`, `PlayerMove`, `Ragdoll`, `VehicleDebris` | 1 \| 4 | `player.gd` (`1 \| (1 << 2)`), `body_manager.gd` (`WORLD_MASK`), `fx/debris.gd` |
| `Bullet` | все биты, кроме `1 << 20` | `ballistics.gd`: `q.collision_mask &= ~(1 << 20)` |
| `CrowdWalk` | 1 \| 4 \| `1 << 20` | `guest.gd` (`WALK_MASK`) |
| `PlayerMoveWithCrowd` | 1 \| 4 \| `1 << 20` | `free_roam.gd`: `player.collision_mask \|= 1 << 20` |
| `SchoolDebris` | 1 \| 16 | `school.gd`: `rb.collision_mask = 1 \| (1 << 4)` |

В Unity для лучей и запросов использовать `CollisionLayers.ToUnityMask(LayerMasks.X)`. Маска «все слои игры, кроме капсул» получается автоматически (старшие биты Godot отбрасываются).

## Матрица столкновений (Edit → Project Settings → Physics)

В Godot столкновение есть, если маска одного объекта содержит слой другого. Матрица Unity симметрична, поэтому взято объединение. Включить ровно эти пары (в коде `LayerMatrix.CollidingPairs`), остальные выключить:

| | World | Hitbox | Vehicle | Player | Debris | MovementCapsule |
|---|:-:|:-:|:-:|:-:|:-:|:-:|
| **World** | да | | да | да | да | да |
| **Hitbox** | | | да | | | |
| **Vehicle** | да | да | да | да | да | да |
| **Player** | да | | да | | | да |
| **Debris** | да | | да | | да | |
| **MovementCapsule** | да | | да | да | | да |

Откуда пары: игрок (`player.gd`) с миром и техникой; шасси (`chassis.gd`, `collision_mask = 1 | 2 | 4 | 16`) с миром, хитбоксами, техникой, обломками; рэгдолл (`actor.gd` `_start_ragdoll`) с миром и техникой, обломки школы (`school.gd`) с миром и между собой, мебель с обломками (`furnish.gd`), толпа (`guest.gd`) с миром, техникой и собой, игрок с толпой (`free_roam.gd`).

## Чего не знаем

- Часть слоёв в Godot задаётся для `Area3D`-триггеров: `Ladder` (маска 8 = игрок) и `BreachTrigger` (маска 4 = техника). В Unity это `Trigger`-коллайдеры на слоях Player и Vehicle, отдельной пары в матрице не требуют (триггеры видят объекты по слою; `Physics.queriesHitTriggers` включить для лучей пули, как `collide_with_areas` в Godot).
- Щит спецназа (`swat_shield.gd`) стоит на слое 4 с маской 0: физически он ни с кем не сталкивается, это цель для лучей. Если в Unity его надо сделать препятствием для игрока, нужна отдельная пара: решать при переносе U-40.
- Матрицу в самом Unity не включали (проекта ещё нет, U-00 общий). Проверено чтением кода и тестами `LayerTests`.
