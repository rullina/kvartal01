# Перенос логики на C# · справочник по модулям

> Команды Godot и пути к его исходникам относятся к [архивной ветке](https://github.com/rullina/kvartal01/tree/archive/godot). [Как проверить эталоны в Unity](../tests/reference/README.md).

[Основной проект Unity](README.md) · [Карта проекта](../PROJECT.md)

Ниже сохранены записи этапов переноса. Отметки о готовности относятся ко времени записи. Сверяй текущее состояние с кодом, а команды — с [проверками .NET](../.github/workflows/dotnet.yml). Стартовый каталог для примеров — корень репозитория.

## Kvartal.Contracts (U-00a, общие контракты)

`unity/Kvartal01/Assets/Kvartal/Contracts/`: `Vec3`, интерфейсы попаданий и урона, шина `GameEvents`, фасады `Services.Sfx/Ballistics/Settings/Objectives`, карта слоёв Godot→Unity. Описание: [docs/unity/contracts.md](../docs/unity/contracts.md), слои: [docs/unity/layers.md](../docs/unity/layers.md).

```
cd unity/Kvartal01/Tests~/Contracts && dotnet test
```

## Stubs~ (U-00b, заглушки UnityEngine)

`unity/Stubs~/UnityEngine` (минимальные `UnityEngine`/`UnityEditor`) и `unity/Stubs~/AdapterCheck` (адаптеры собираются и проверяются без Unity). Что умеют и не умеют: [unity/Stubs~/README.md](Stubs~/README.md).

```
cd unity/Stubs~/AdapterCheck && dotnet test
```

## Kvartal.Story (задачи U-80 и логика субтитров из U-13)

Порт `scripts/story/cutscenes/{timeline,overlay,skip_hold}.gd` и `Yarik.say` из `scripts/story/yarik.gd`. Целевая сборка `netstandard2.1`, C# 9 (подходит Unity 6).

| C# | Godot | Что |
|---|---|---|
| `Timeline` | `timeline.gd` | Общие часы `Tick(dt)` (в Unity из `FixedUpdate`), `At/During/Shot/Line/Sound/Play/AdvanceTo/Skip/Cancel/Prompt`, порядок событий, последняя выборка отрезка, пропуск без отложенных событий |
| `SkipHold` | `skip_hold.gd` | Удержание пробела 0,85 с пропускает, короткое нажатие даёт `Tapped`, автоповтор и нажатие до показа не считаются |
| `StoryOverlay` | `overlay.gd` (состояние) | Субтитр с таймером, цель, подсказка |
| `OverlayLayout` | `overlay.gd._draw` (раскладка) | Масштаб интерфейса, чёрные полосы, плашки субтитра, подсказки и цели |
| `SpeechService` | `Yarik.say/stop_speech` | Запись голоса, если она есть, и субтитр всегда; без записи `1 + 0,06 с` на символ |

**Правила владельца.** Голос Ярика записывает владелец, синтетику не подставляем: `IVoiceOutput.Play` возвращает `null`, если записи нет, и остаются только субтитры. Реплики приходят строками из `lines.gd`/`story.gd` без изменения текста.

### Что должен сделать Unity-адаптер (не сделано)

- `ITimelineHost`: `Begin()` (запереть игрока, спрятать HUD, камера сцены текущая, вернуть снимок), `End(snapshot)` (вернуть всё как было), `SetCamera(eye, focus, fov)` с `look_at`. Аналог кода `play()`/`_finish()` из `timeline.gd`.
- `ISfx`, `IVoiceOutput`: звук и записи голоса `audio/voice/yarik_*`.
- Ввод: пробел → `HandleKey(StoryKey.Space, …)`, E → `StoryKey.Interact`, потеря фокуса → `FocusLost()`.
- Рисование: uGUI/TMP по `StoryOverlay` и `OverlayLayout` (размер текста мерит TMP).
- Не портировано: сами постановки (`story.gd`, `lines.gd`), `yarik_actions` и маршрут `core/route.gd`: это U-81, U-82.

### Проверка

```
cd unity && dotnet test Kvartal.Story.Tests
```

Тесты: порт сценария `tests/timeline.gd` и отдельные проверки порядка событий, крайних случаев длительности, пропуска/отмены, субтитров без записи голоса, раскладки. В Unity и на Windows не запускалось.

## Kvartal.Core.State (U-10, логика ядра)

Каталог `unity/Kvartal01/Assets/Kvartal/Core/State/` (`asmdef` без ссылок на движок), тесты `unity/Kvartal01/Tests~/CoreState/`. Порт `scripts/core/*` (кроме `damage.gd`, это U-12):

| C# | Godot | Что |
|---|---|---|
| `Settings`, `ConfigFile`, `K` | `settings.gd` | Настройки обзора и громкости, физические клавиши (работают в русской раскладке), обмен занятых клавиш, `settings.cfg` в формате ConfigFile Godot, коды клавиш как в Godot |
| `CheckpointData`, `CheckpointStore` | `snapshot.gd` (данные), `checkpoint_store.gd` | Слот главы, полная проверка полей, SHA-256 перед данными, запись через временный файл с обратной проверкой. **Формат байтов свой**: слоты Godot не читаются |
| `Objectives`, `ObjectiveMarker` | `objectives.gd` | Цель с подписью, видимость при паузе, отступ плашки, геометрия маркера (ромб или стрелка на краю) |
| `Route` | `route.gd` | Цели по месту игрока, сюжету и эпизоду школы, события «точка достигнута» |
| `Chapter` | `chapter.gd` | Статистика (время по реальным часам, путь, урон, смерти), контрольные точки, повтор и продолжение, итог |
| `MenuFlow` | `menu.gd`, захват клавиши из `settings_panel.gd` | Автомат экранов, Esc, B, пауза замораживает мир, привязка клавиш |

Не сделано (нужен Unity): Bootstrap и `Game.unity`, меню и панель настроек в uGUI, экран загрузки, `quality.gd` и `warmup.gd`, снимок мира (`Snapshot.capture/restore` работает с узлами: адаптер реализует `IChapterWorld`), ввод с клавиатуры, звуковые шины (`IAudioMixer`). Значения кодов клавиш `K` набраны по документации Godot 4 и в самом Godot не сверялись.

```
cd unity/Kvartal01/Tests~/CoreState && dotnet test
```

### Kvartal.Story/Arrival (задача U-81)

Порт последовательности вступления «Нива» из `scripts/arrival/{prologue,lines,cases}.gd` без узлов: `unity/Kvartal.Story/Arrival/`. Описание и что остаётся адаптеру: [docs/unity/prologue-port.md](../docs/unity/prologue-port.md).

| C# | Godot | Что |
|---|---|---|
| `PrologueFlow` | `prologue.gd` | такты DRIVE → PARK → BOOT → LIFT → ROOM → REPLY → EVAC → HATCH → CLIMB → RADIO → LIVE → LATER, ручные и по часам переходы, R и F2, окна реплик, субтитры, тексты подсказок, события звука и сцены |
| `ArrivalLines`, `Cue` | `lines.gd` | 21 реплика без изменений текста и подачи |
| `CaseLift` | `cases.gd.lift` | фазы подъёма кофров и звуки `fence`, `land`, `metal` |

Проверка: `cd unity && dotnet test Kvartal.Story.Tests` (`PrologueFlowTests`). Реплики и времена переходов сверяются со снимком Godot `tests/golden/prologue_lines.json` (его снимает `tests/prologue_dump.gd`).

## Kvartal.Core/Ballistics (задача U-12)

Порт `scripts/ballistics.gd`, `core/damage.gd` и приёма урона из `actor.gd`/`player.gd`. Код в `unity/Kvartal01/Assets/Kvartal/Core/Ballistics/`, тесты в `unity/tests/Kvartal.Core.Tests`, векторы из Godot в `tests/vectors/ballistics.json`. Описание, допуски и список недоделанного: [docs/unity/ballistics-port.md](../docs/unity/ballistics-port.md).

```
dotnet test unity/tests/Kvartal.Core.Tests
godot --headless --fixed-fps 60 --path . tests/ballistics_vectors.tscn   # сверка векторов в игре
```

## Kvartal.SoundDsp (задачи U-71 и U-72)

Порт логики звука машин, вертолёта, погоды, шагов и сигналов попадания (`scripts/sound/**`) и генератора случайных чисел Godot. Описание и список непортированного: [docs/unity/sound-port.md](../docs/unity/sound-port.md). Векторы из Godot: `tests/vectors/sound.json`.

```
dotnet test unity/Kvartal.SoundDsp.Tests
sh tools/unity-sound/export_vectors.sh   # перевыгрузить векторы из Godot 4.6.2
```

## Kvartal.Doors (задача U-25)

Порт `door_leaf.gd`, `door_use.gd`, люка и щита крышки как конечных автоматов. Описание и список непроверенного: [docs/unity/doors-port.md](../docs/unity/doors-port.md). Векторы из Godot: `tests/vectors/doors.json`.

```
dotnet test unity/Kvartal.Doors.Tests
sh tools/unity-doors/export_vectors.sh   # перевыгрузить векторы из Godot 4.6.2
```

## Kvartal.Crowd (задачи U-33 и U-30)

Жесты и массовка вступления (`arrival/gestures.gd`, `audience.gd`), поза посадки, бег гостей и тревога по комнатам, выбор клипов Rocketbox актёром, телом игрока и толпой. Логика лежит в `Assets/Kvartal/Actors/Crowd/Logic`, адаптер Unity ещё не сделан (см. handoff в docs). Описание, таблица клипов и список непроверенного: [docs/unity/crowd-port.md](../docs/unity/crowd-port.md), [clip-table.md](../docs/unity/clip-table.md). Векторы из Godot: `tests/vectors/crowd.json`, `tests/vectors/clips.json`.

```
dotnet test unity/Kvartal.Crowd.Tests
python3 tools/unity-clips/clip_table.py check     # таблица клипов и потерянные ссылки
python3 tools/unity-clips/gen_cs.py --check       # Generated/*.g.cs совпадают с выгрузкой
sh tools/unity-clips/export_crowd.sh              # перевыгрузить крайние данные из Godot 4.6.2
sh tools/unity-clips/export_clips.sh
```

## Kvartal.School.Destruction (U-23, логика разрушения)

Каталог `unity/Kvartal01/Assets/Kvartal/School/Destruction/` (`asmdef` без движка), тесты `unity/Kvartal01/Tests~/Destruction/`. Порт **текущего** поведения Godot (не v2 из `docs/destruction-spec.md`):

| C# | Godot | Что |
|---|---|---|
| `SchoolWall` | `dwall.gd` | Сетка ячеек ~0,5 м по линиям проёмов, `Blast`, `Bullet` (доли прочности по источникам), `Scorch`/`DropScorched` (огонь), `SupportsPoint`, опора по низу/верху/торцам, куски до 24 ячеек и 5×5, склейка коллизии в прямоугольники, `CustomData` для шейдера |
| `DebrisFactory`, `DebrisBudget`, `ChunkSpec` | `School.spawn_debris/spawn_chunk/_track` | Параметры обломков и кусков (масса, скорость, толчок), лимит 260 тел, заморозка медленных через 9 с |
| `GlassPane` | `glass.gd` | Стекло бьётся один раз, направление осколков, описание частиц и осколков на полу |
| `BarricadeDesk` | `barricade_desk.gd` | 330 прочности, щепки, 6 досок при поломке, выход из группы «cover» |
| `BlastField` | `School.blast/apply_blast` | Какие стены, окна и предметы затронуты, импульсы мебели |
| `WorldBreaker` | `world_breaker.gd` | Лавки, ящики, блоки, заборы: прочность, радиус взрыва, проломы забора |

`cell.gd` в Godot — не ячейка стены, а камера и макет пролома стены автомобилем (сцена); здесь не портирован. `IRandom` заменяет `randf()`: числа Godot не воспроизводятся, сверка по границам и по детерминированным частям (опора, острова, склейка).

Не сделано (нужен Unity): рендер ячеек (MultiMesh, шейдер), боксы и тела, частицы, звук, замер кадра на 260 телах, этапы 2–4 из `destruction-spec.md`.

```
cd unity/Kvartal01/Tests~/Destruction && dotnet test
```

## Kvartal.World.District (U-20, данные района и случайные числа)

Каталог `unity/Kvartal01/Assets/Kvartal/World/District/` (`asmdef` без движка), тесты `unity/Kvartal01/Tests~/District/`. Это **данные** района из `scripts/district/{blocks_data,house_colors}.gd` и выбор цветов домов; геометрия района (земля, дорога, стадион, фонари, деревья) остаётся в U-20 дальше.

| Файл | Что |
|---|---|
| `DistrictBlocksData.cs` | 132 дома в порядке `BLOCKS` с цветами стены и крыши. **Создаётся Godot-скриптом**, руками не править |
| `Data/district_data.json` | Та же таблица, ряд `rnd()` района (сид 5245) и эталон от настоящего `district.gd`: состояние генератора после каждого этапа построения и выбор цветов каждого дома |
| `DistrictRng` | `rnd()`/`range_f`/`pick` района: линейный конгруэнтный генератор `s = (s·1664525 + 1013904223) & 0xffffffff`. Не генератор Godot, поэтому воспроизводится точно |
| `HousePlanner` | Порт выбора цветов `house()`/`_houses()` с точным расходом чисел (3 на обычный дом; панельный: 4 и по одному на перила каждого балкона) |
| `DistrictStages` | Порядок этапов `_ready()` района, от него зависят все цвета |

**Порядок и числа не должны меняться.** `district.gd` пишет `rng_marks` (состояние после каждого этапа) и `house_log` (по дому). Если кто-то вставит или уберёт вызов `rnd()` или поменяет порядок `BLOCKS`/этапов, Godot-проверка и тесты C# падают.

Обновить файлы после правки данных или района (нужны Godot 4.6.2 и импортированный проект):
```
godot --headless --path . -s tools/unity-export/district/export_district.gd -- --write
```
Проверка в Godot (CI, `tools/ci-smoke.sh`): `... -- --check` (`--data-only` без построения района). Проверка C#:
```
cd unity/Kvartal01/Tests~/District && dotnet test
```
### Геометрия района (U-20, продолжение)

Порт участков `district.gd` в `DistrictBuilder*.cs`: `GroundAndRoads` (земля 2400×2400, 9 дорог и тропинок, разметка перехода), `Stadium` (поле, разметка, ворота с сеткой, флажки, турники), `Yard` (скамейки, клумбы, 2900 попыток газона), `Trees` (деревья, кусты, 395 попыток по району), `CoverProps` (скамейки запасных, две трибуны, табло, контейнеры), `Lamps` (уличные, настенные, прожекторы). Всё идёт в `IDistrictSink` (экземпляр меша, плоскость земли, `Solid`, `Cover`, модель, надпись, фонарь); `RecordingSink` запоминает всё для тестов и для адаптера. Математика Godot без движка: `Math3.cs` (базис Euler YXZ, дуга Quaternion для цилиндров, `looking_at`).

Эталон: `Data/district_geometry.json`, пишет `tools/unity-export/district/export_geometry.gd` с трассировкой настоящего `district.gd` (`trace_on`: `Batcher.add`, `solid`, `cover_body`, метки этапов). Сверка (`Tests~/District/GeometryTests.cs`): число экземпляров, хэш последовательности «меш|материал|тень», суммы 20 чисел, выборка экземпляров целиком, плоскости земли, коллизии, укрытия, фонари со всеми детьми, вершины листовой карты, состояние `rnd()` после каждого этапа. Допуск float32: `1e-4 + 1e-5·|v|`.

Обновить эталон после правки района: `godot --headless --path . -s tools/unity-export/district/export_geometry.gd -- --write` (и `export_district.gd -- --write`). Проверка в Godot идёт в `ci-smoke.sh` (`--check`).

Не портировано (остаётся в U-20 и других): школа, блок Б, заборы, геометрия домов, столбы и провода, машины, пожарная лестница, крыши. Адаптеру Unity: меши Godot (`BoxMesh`, цилиндр на 8 граней, сферы 7×4 и 12×7), материалы-шейдеры, модели скамейки и контейнера, `Label3D`, тело земли 850×0,5×850, `StandSteps`. Не проверено: Unity, Windows, режим без ассетов (`assets_ok = false`: боксы вместо моделей и шаров вместо листовых карт портированы, но эталона для него нет).

Не сделано: геометрия домов и района в Unity, адаптер, замеры. Состояние `rnd()` после этапов `poles`…`roof_props` зависит от того, загрузились ли модели машин (`assets_ok`): эталон снят на импортированном проекте.

## Yarik (U-82)

Порт `yarik_actions.gd`, `yarik_leader.gd`, `yarik_lid.gd` в `Kvartal.Story/Yarik/`: корутины, действия, ведущий по маршруту, щит люка. Описание, интерфейсы для адаптера и что не портировано: [`docs/unity/yarik-port.md`](../docs/unity/yarik-port.md). Сверка с Godot по золотой трассе `tests/golden/yarik_golden.json`; пересоздать: `godot --headless --fixed-fps 60 --path . res://tests/yarik_trace.tscn -- --out=tests/golden`. Unity не запускалось.

## Повреждения Нивы (U-52)

Порт `damage.gd`, `effects.gd` и креплений фар и номеров в `Kvartal01/Assets/Kvartal/Vehicles/Niva/`. Описание, интерфейсы для адаптера и что не сделано: [`docs/unity/niva-damage-port.md`](../docs/unity/niva-damage-port.md). Проверка: `cd unity/Kvartal01/Tests~/Niva && dotnet run -c Release`. Эталон: `godot --headless --fixed-fps 60 --path . res://tests/niva_damage_trace.tscn -- --out=unity/Kvartal01/Tests~/Niva/golden`. Unity не запускалось.
## Kvartal.Weapons (задача U-40)

Логика оружия игрока: `scripts/weapons/{weapon,ammo,ak,pm,mg,rifle,rpg}.gd` без моделей, рук, частиц и звука. Код в `unity/Kvartal01/Assets/Kvartal/Weapons/`, тесты в `unity/tests/Kvartal.Weapons.Tests`, векторы Godot в `tests/vectors/weapons.json`. Описание: [docs/unity/weapons-port.md](../docs/unity/weapons-port.md).

```
dotnet test unity/tests/Kvartal.Weapons.Tests
godot --headless --fixed-fps 60 --path . tests/weapons_vectors.tscn      # сверка векторов в игре
```

## Kvartal.Core.Controls (U-10, адаптер к Input System)

Каталог `unity/Kvartal01/Assets/Kvartal/Core/Controls/`: физические клавиши Input System → коды `K` (русская раскладка), удержание действий по привязкам `Settings`, пауза через `Time.timeScale`, `IMenuHost` для Unity. Тесты `unity/Kvartal01/Tests~/CoreInput` (`dotnet test`, Unity-часть против заглушек). Описание и что не проверено: [docs/unity/controls-adapter.md](../docs/unity/controls-adapter.md).

## Kvartal.Vehicles.Police (задача U-53)

Логика полицейских машин и вертолётов: `scripts/vehicles/{vehicle,heli,heli_hitbox}.gd` без моделей, света, звука и частиц. Код в `unity/Kvartal01/Assets/Kvartal/Vehicles/Police/`, тесты в `unity/tests/Kvartal.Police.Tests`, векторы Godot в `tests/vectors/police.json`. Описание: [docs/unity/police-port.md](../docs/unity/police-port.md).

```
dotnet test unity/tests/Kvartal.Police.Tests
godot --headless --fixed-fps 60 --path . tests/police_vectors.tscn      # сверка векторов в игре
```
