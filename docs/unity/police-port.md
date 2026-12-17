# Перенос логики полиции и вертолётов (U-53)

Статус: код и тесты готовы, Unity-адаптера нет. Репозиторий: rullina/kvartal01, PR #42.

## Что где

| Godot | C# (`unity/Kvartal01/Assets/Kvartal/Vehicles/Police/`) |
| --- | --- |
| `scripts/vehicles/vehicle.gd` | `PoliceCar`, `CarSpec`, `BezierPath` |
| `scripts/vehicles/heli.gd` | `PoliceHeli`, `HeliSpec`, `HeliBurst`, `RoutePoint` |
| `scripts/vehicles/heli_hitbox.gd` | зона приходит в `BulletHitInfo.Zone`, дальше `PoliceHeli.OnBullet` |
| `VehFx.ground_y`, группа `player`, `Ballistics.fire`, дуло и наводка пушки | `IHeliEnvironment`, `ICarEnvironment` (`Contracts.cs`) |

Ядро в осях Godot (вперёд −Z). Z меняется на границе Unity (`UnityAxes` из Kvartal.Contracts). Курс вертолёта `Yaw` в системе three.js, поворот узла: `(−Tilt, Yaw + π, −Bank)` (свойство `Rotation`).

## Как пользоваться

- Шаг: `car.Step(dt)`, `heli.Step(dt)` из `FixedUpdate` (Godot считал в `_physics_process`, 60 Гц).
- Машина: `new PoliceCar("uaz"|"swat", random, env)`, `DrivePath(points, cruise)`, `Park`, `BulletHit(info)` (подключить к `IBulletTarget`), события `Arrived`, `Exploded`, `EngineDamaged`, `Effect`.
- Вертолёт: `new PoliceHeli("police"|"gunship", random, env)`, `FlyPath`, `HoverAt`, `Engage`, `Approach`, `FireManual`, `OnBullet(info)` из хитбокса (зона в `info.Zone`), события `Destroyed`, `Crashed`, `Arrived`, `Damaged`, `Message`, `Effect`, `Shot`, `Shake`.
- Что должен дать адаптер: модели и хитбоксы (индекс формы машины → зона через `CarSpec.ShapeZones`; хитбокс вертолёта пишет `info.Zone` и зовёт `OnBullet`), луч на землю, цель и её глаза, наводку пушки и положение дула, `Fire` в `BulletSimulator`.
- Свет мигалок, прожекторы, винты (`Rpm`, `TailSpin`), звук, осколки, огонь остова, трассеры: из состояния и событий (`RedPhase`, `LightPulse`, `SearchAim`, `MuzzleHeat`, `Shot`).

## Как проверено

`godot --headless --fixed-fps 60 --path . tests/police_vectors.tscn [-- --write]` гонит настоящие `vehicle.gd` и `heli.gd` и пишет `tests/vectors/police.json` (каждый 5-й такт). `dotnet test unity/tests/Kvartal.Police.Tests` проходит все такты и сверяет выборку до 2e-5: запечённая кривая `Curve3D` (длина, точки), езда трёх путей, серии попаданий по УАЗу и SWAT, подброс остова, полёт по точкам, орбита, заход, очередь, висение, падение полицейского вертолёта, броня ударного. Всего 25 тестов.

Случайное в векторах не участвует (ключи `rnd_*`): разброс очереди, паузы, сторона скольжения, знак крена при ударе. Тесты берут `IRandom` с заданным рядом и проверяют границы и формулы (в том числе поток от винта, которого в Godot не видно).

## Что сохранено как в оригинале (не чинилось)

- `prev_speed` в `_drive` берётся после обновления скорости, поэтому клевок носом при торможении не работает (`decel` всегда 0).
- У ударного вертолёта здоровье бесконечно; в векторах оно записано как −1.

## Не сделано и не проверено

- Unity, Windows, вид, звук и время кадра не запускались.
- `HeliShot` и `Effect` описывают, что показать, но трассер, искры и взрыв рисует адаптер.
- `unload_points`, `engine_point`, обугливание материалов, осколки (`VehDebris`) и слежение прожектора (`_aim_search`) относятся к моделям и остаются адаптеру.
- Подлёт `Approach` и ручной огонь `FireManual` портированы, но векторов на них нет (проверены формулами).
