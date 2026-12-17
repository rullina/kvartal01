# U-82: действия и ведущий Ярика на C# (репозиторий rullina/kvartal01)

Порт `scripts/yarik/yarik_actions.gd`, `yarik_leader.gd`, `yarik_lid.gd` в `unity/Kvartal.Story/Yarik/`. Чистая логика без `UnityEngine`, мир приходит через интерфейсы. Тексты реплик не менялись: «Держи!» и четыре зова ведущего («Сюда, быстрее!», «За мной!», «Не стой, давай!», «Бегом, бегом!») остались как в Godot.

## Правила владельца
- Голос Ярика записывает владелец. `IYarikBody.Say(voice, subtitle, seconds)` получает путь записи (пустой, если записи нет) и текст субтитра. Синтетики в коде нет, субтитры идут всегда.
- Резкость реплик не смягчена, сюжетные решения не принимались.

## Что портировано
| C# | Godot | Что |
|---|---|---|
| `Coroutine`, `Wait`, `Tweens`, `YMath` | `await`, `create_tween`, `move_toward` | Корутины над `IEnumerator`: `yield null` = следующий тик, `Wait` = секунды; линейные твины |
| `YarikActions` | `yarik_actions.gd` | `RunTo`, `HandOver`, `OpenHatch`, `CoverBehindHatch`, `DescendHatch`, `PushDesk`, `CoverBehind`, `GunDown`, `Lead`, `Flinch`, `Cancel`; новое действие прерывает прежнее |
| `YarikLeader` | `yarik_leader.gd` | Маршрут, скорость по отрыву игрока, зов, обход препятствий боком, пропуск застрявшего, остановка у окон со стрельбой и выбиванием стекла, `Duck` |
| `LidShield` | `yarik_lid.gd` | Щит-крышка люка: попадания, толчок, событие `Struck` |
| `Vec3` (общий файл, добавлены операторы и `Length/Dot/Cross/Normalized/WithY`) | `Vector3` | Только добавления, существующие члены не менялись |

## Что должен дать Unity-адаптер (не сделано)
Интерфейсы в `Yarik/Interfaces.cs`: `IYarikBody` (положение, поворот, внешняя скорость, приседание, позы руки, `Say`), `IYarikGun`, `IPlayerRef`, `IYarikWorld` (`GroundY`, `Blocked` лучом/капсулой), `IHatch`, `ICarryProp`, `IDesk`, `ICoverObject`, `IGlass`, `IThreatSource`, `IRandom`; звук через существующий `ISfx`. Игровой цикл зовёт `YarikActions.Tick(dt)` (и `Leader.Tick`) из `FixedUpdate`.

Не портировано: `yarik_gun.gd`, модель `yarik.gd`, `story.gd`, `world_link.gd`, `choice_panel.gd`, `hatch_scene.gd`.

## Сверка с Godot
Золотая трасса: `godot --headless --fixed-fps 60 --path . res://tests/yarik_trace.tscn -- --out=tests/golden` пишет `tests/golden/yarik_golden.json` (~70 КБ: матрицы переноса, точки люка и крыши, маршруты, 119 окон школы, две симуляции ведущего). `YarikGoldenTests` сверяет с ней C#: строки каждые 6 шагов в пределах 2e-3, шаги событий совпадают. Скаляры ведущего хранятся как `double` (в GDScript `float` двойной), векторы как `float`.

## Проверка
```
cd unity && dotnet test Kvartal.Story.Tests
```
Порт `tests/handover.gd` и части 4 `tests/yarik_school.gd`, поведенческие тесты ведущего, корутин, щита. Проверено: dotnet 8 на Linux, Godot 4.6.2 headless для трассы. Не проверено: Unity, Windows, видеокарта, FPS, звук; адаптера под Unity нет.
