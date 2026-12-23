# Формат выгрузки мира v2 (U-01)

> Команды Godot и пути к его исходникам относятся к [архивной ветке](https://github.com/rullina/kvartal01/tree/archive/godot). [Как проверить эталоны в Unity](../../tests/reference/README.md).

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Задача U-01 из [parity-table.md](parity-table.md) (заявка в issue #14, PR #15). Формат 1 (статический срез кабинета 203, `tools/unity203/FORMAT.md` в ветке `unity/room203`, PR #6) не менялся и не затронут: v2 записывает тот же набор данных по всему миру и хранит ту же раскладку вершины (48 байт) и поз (12 чисел), поэтому импортёр кабинета 203 можно переиспользовать.

**Статус: Godot-сторона сделана и проверена; импортёр Unity написан (PR #39, [world-importer.md](world-importer.md)): разбор проверен dotnet-тестами, Unity-часть в Unity не запускалась (в облаке редактора нет).** Согласовано владельцем только то, что в `docs/ROADMAP.md`; выбор URP и подробности формата — предложено мной.

## Как выгрузить

Нужны Godot 4.6.2 и импортированный проект (`godot --headless --path . --import`). Из корня репозитория:

```sh
timeout 1800 godot --headless --path . -s tools/unity-export/world/export_world.gd -- --out=/tmp/world
python3 tools/unity-export/world/verify_export.py /tmp/world      # проверка файлов без Godot и Unity
sh tools/unity-export/world/check_repro.sh world                  # две выгрузки подряд, diff -r
```

Аргументы после `--`: `--out=ПАПКА` (обязателен), `--scope=world|district|school` (по умолчанию `world`: район и школа, как в `scripts/game.gd`, школьная оболочка района скрыта через `hide_school_shell()`), `--k=0.0` (время суток для света района, 0 ночь … 1 утро; время неба заморожено), `--part-mib=32` (предел одной части, строго меньше 50). Скрипт строит район и школу теми же сценами, что игра, ждёт два физических кадра и обходит дерево узлов. Ничего не пересчитывает сам. Случайность при построении мира задана сидами (`rng_seed` у `district.gd`, `rng.seed = 1105` у школы), повторяемость подтверждена прогонами ниже.

Рендер не нужен: headless-режим отдаёт массивы мешей, ничего больше не требуется. Выгрузка мира занимает около 8 секунд после импорта.

## Состав выгрузки

| Файл | Содержание |
|---|---|
| `world.json` | UTF-8, ключи отсортированы, числа с полной точностью. Индекс: материалы, меши, узлы, тела, свет, маркеры, надписи, эффекты, окружение, ассеты. |
| `mesh_NNN.bin` | Части с вершинами и индексами мешей. Меш целиком лежит в одной части. |
| `inst_NNN.bin` | Части с экземплярами `MultiMesh` (по 80 байт). |
| `tex/*.png` | Только текстуры без файла в репозитории (встроены в glb); имя — sha256 пикселей и размер. |

Все числа little-endian. Каждая часть строго меньше 50 МиБ; если один меш больше предела, он получает свою часть. Размеры и sha256 частей лежат в `partsMesh` и `partsInst`.

### Меши

`meshes[i] = {id, part, surfaces:[{vertices, indices, offset}], mats:[id…], aabb}`. С байта `offset` части `mesh_<part>.bin` идут `vertices` вершин по 48 байт (12 float32: позиция XYZ, нормаль XYZ, UV, RGBA; как в формате 1), затем `indices` индексов uint32. Тройки индексов задают треугольники. Нет нормали — нули, нет цвета — белый, нет индексов — подряд 0…n−1. `mats` — материал поверхности меша по умолчанию (−1 нет). Одинаковое содержимое — один `id` (сравнение по sha256).

### Материалы

`materials[id]`, одинаковые по содержимому склеены. Два вида:

- `type: "standard"`: `albedo`, `albedoTex`, `normalTex`, `roughTex`, `metalTex`, `emissionTex`, `rough`, `metal`, `specular`, `emissionOn/emission/emissionEnergy`, `transparency`, `cull` (0 back, 1 front, 2 disabled — как в Godot `BaseMaterial3D.CullMode`; значения Godot записаны как есть), `shading`, `unshaded`, `vertexColorAlbedo`, `uvScale`, `uvOffset`.
- `type: "shader"`: `shader` (путь `.gdshader`), `params` (все заданные параметры; текстуры в виде `{"tex": путь}`, цвета как `[r,g,b,a]`), `instanceUniforms` (имена `instance uniform` шейдера), `renderPriority`. Шейдеры переписываются в Shader Graph (задачи U-20…U-22), формат даёт им точные входные параметры.

Текстура задана строкой: путь `res://…` (файл лежит в репозитории, перечислен в `assets` с размером и sha256), `embedded:tex/….png` (встроена, лежит в выгрузке) или `gradient:N` (запись в `gradients`: размер, заливка, точки и цвета `Gradient`).

### Узлы (`nodes`)

- `kind: "mesh"` (`MeshInstance3D`): `mesh`, `mats` (материал на поверхность с учётом `material_override` и `surface_override`), `pose`, `shadow`, `visible`, `visBegin/visEnd` (дальность видимости, 0 — без предела), `layers`, `groups`, `meta` (простые значения), `instParams` (значения `instance uniform`, например `tint`, `kind` у земли).
- `kind: "multimesh"` (`MultiMeshInstance3D`): то же, плюс `count`, `useColor`, `useCustom`, `instPart`, `instOffset`. В `inst_<instPart>.bin` с байта `instOffset` идут `count` записей по 20 float32: позиция O (3), столбцы базиса X, Y, Z (9), цвет RGBA (4), custom RGBA (4). Трансформ экземпляра локальный относительно `pose` узла. У разрушаемых стен школы выбитые и проёмные ячейки имеют нулевой масштаб и остаются в массиве, чтобы индекс ячейки `j*nu+i` не сдвигался; custom хранит `(outward.x, exterior, outward.z, cut+soot)`.

`scope` в каждой записи — `district` или `school`. `path` — путь узла относительно корня сцены (`District`, `School`), служит ключом. Скрытые узлы (оболочка школы в `world`) выгружены с `visible:false`.

### Физика (`bodies`)

Каждое тело: `path`, `type` (`static|rigid|character|animatable|area|bone`), `pose`, `layer`, `mask` (исходные битовые маски Godot), `enabled` (false у тел с `process_mode = disabled`), `visible`, `mass`, `frozen`, `groups`, `meta`, `shapes`. Форма: `pose` (мировой) и `local`, `disabled`, `type`: `box` (`size`, полный), `sphere`/`capsule`/`cylinder` (`radius`, `height`), `convex` (`points`), `trimesh` (`mesh` — id меша, одна поверхность, только позиции), `plane` (`normal`, `d`). Для составных тел используй `local` напрямую: пересчёт `inverse(bodyPose)·pose` в float сдвигает контакт (вывод из формата 1). Соответствие слоёв Godot и Unity — таблица «Физика» из формата 1; полная карта слоёв 1, 2, 3, 4, 5, 21 снимается задачей U-00.

### Остальное

- `lights`: `omni|spot|directional`, `pose`, `color`, `energy`, `indirect`, `range`, `attenuation`, `angle`, `angleAttenuation`, `shadow`, `volFog`, `cullMask`, `bake`, `visible`, `meta` (у ламп школы есть `hall`). Свет зависит от `--k` и уровня света школы (`set_lights(0.3)` по умолчанию в игре).
- `markers`: все `Marker3D` с `name`, `path`, `pose`, `groups` (`PlayerSpawn`, `RoofSpawn`, `RiflePickup`, маршруты `PoliceStop*/P*`, `HeliPath*`, маркеры школы `SchoolEntrance`, `HatchTop`, `GymCenter`…). Имена `P0…Pn` повторяются в разных путях; ключ — `path`.
- `labels`: `Label3D` (текст, размер шрифта, `pixel`, цвет, `pose`).
- `effects`: `fog_volume` (пыль школы), `GPUParticles3D` (дождь: `amount`, `lifetime`, `visibilityAabb`, `mesh`). Unity строит их сам.
- `environments`: параметры `Environment` неба района (тонмаппинг, SSAO, glow, туман, объёмный туман, коррекция) и id материала неба. Для задачи U-21.
- `assets`: все файлы `res://…`, на которые ссылаются материалы (размер, sha256). Файлы не копируются: импортёр берёт их из репозитория.
- `unsupported`: что скрипт увидел, но не выгрузил (пусто для текущего мира).
- `skyK`, `source` (SHA коммита, из которого сделана выгрузка), `version: 2`, `vertexStride: 48`, `instFloats: 20`.

## Координаты и преобразование в Unity

В файлах всё так, как в Godot: метры, +Y вверх, вперёд −Z, трансформы мировые. Массив `pose` — 12 чисел: начало O, затем столбцы X, Y, Z базиса B. Для Unity по формату 1 используется `S = diag(1, 1, −1)`: позиции, вершины и нормали → `S·v`, базис → `S·B·S`, UV → `(u, 1−v)`, порядок индексов не менять (отражение Z и clockwise Godot даёт clockwise Unity). Вертикальный FOV 62,2053°, камеры в выгрузку не входят (см. `tests/shots/*.gd` и U-03).

## Размеры и воспроизводимость (проверено)

Godot 4.6.2, линукс-контейнер без видеокарты, коммит с этим PR:

| Объём | Меши | Треугольники | Узлы | Тела | Свет | Экземпляров MultiMesh | `mesh_*.bin` | `inst_*.bin` |
|---|---|---|---|---|---|---|---|---|
| `world` | 168 | 114 998 | 1 674 | 536 | 49 | 39 974 | 11,25 МиБ (1 часть) | 3,05 МиБ (1 часть) |
| `school` | 77 | 92 682 | 627 | 467 | 22 | 12 657 | 9,49 МиБ | 0,97 МиБ |
| `district` (оболочка школы видна) | 92 | 22 328 | 1 049 | 70 | 27 | 27 317 | 1,76 МиБ | 2,08 МиБ |

Всё вместе с `world.json` (около 2 МБ) выходит около 17 МБ (`world`): каждая часть много меньше 50 МиБ, поэтому в Git результат не кладём (файлы лежат в `/tmp`, генерируются за секунды; хранить как артефакт CI или генерировать на ПК). Деление на части проверено с `--part-mib=3`: получилось 2+2 части, `verify_export.py` сообщил OK.

`check_repro.sh` для `world`, `district` и `school`: две выгрузки подряд совпали побайтно (`diff -r`). Расхождение, которое нашлось и убрано: время неба `k` менялось на последних битах от длительности кадров (теперь `sky.freeze` и `set_time`).

## Что не проверено и что дальше

- Unity не запускался. Импортёр C# (`Kvartal.World/Editor/WorldImporter`) написан, но в Unity не запускался. Совпадение кабинета 203 с эталоном #6 надо проверить уже в Unity: данные кабинета лежат внутри `school`, но формат 1 обрезает коридор и комнату, а v2 выгружает всё здание.
- Сравнение с срезом формата 1 по числам (треугольники комнаты 203, боксы) не делалось, так как `slice.json` из #6 в репозиторий не слит.
- Не выгружаются: актёры, машины, вертолёты (они спавнятся скриптами в игре, а не входят в статический мир), навмеш (`district_nav*.tres` и `school_nav` пересобираются в Unity), звук, динамика пожара и разрушений.
- Шейдеры `.gdshader` не конвертируются: формат даёт параметры, Shader Graph пишется в U-20…U-22.
