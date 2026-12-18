# 01‑B · Передача двора 00, 06, 03 и 04

[rullina/kvartal01 · PR #156](https://github.com/rullina/kvartal01/pull/156) · [вход #144](https://github.com/rullina/kvartal01/tree/610c445122d4c872122ee41a1b73efd75d447bba) · [изменения 01‑B](https://github.com/rullina/kvartal01/compare/610c445122d4c872122ee41a1b73efd75d447bba...unity/demo-01-yard) · [источники и версии](../../credits/demo-yard.md)

[Сравнение кадров и результаты заезда](evidence/demo-yard/README.md)

**Для интегратора 06.** Ветка PR содержит модуль и тесты. Проверочный плеер с подключённым двором собирается отдельно. До приёмки оставить PR черновиком.

## Включение в F1

1. На основе #144 взять [DemoYard](../../unity/Kvartal01/Assets/Kvartal/DemoYard) целиком с соседним `DemoYard.meta` и [credits](../../credits/demo-yard.md). Нужна обычная копия игры со штатными `assets/env/tex`, `VisualDemo` и `Environment/Steps01_13`. Unity 6000.3.30f1, URP 17.3.0, Input System 1.14.2, Win64 Mono.
2. В `Vehicles/NivaPilot/Editor/Kvartal.Vehicles.NivaPilot.Editor.asmdef` 06 добавляет ссылку `"Kvartal.DemoYard.Editor"` в `references`. В [NivaPilotBuild.CreateScene](../../unity/Kvartal01/Assets/Kvartal/Vehicles/NivaPilot/Editor/NivaPilotBuild.cs) после `session.AddComponent<NivaPilotSmoke>();`, перед выбором пути и `SaveScene`, вставляет блок ниже. Штатный `AssetDatabase.SaveAssets()` оставить.
3. Передать остальным модулям `yard.Find("Target")`, `yard.Find("Pane")` и другие точки. Держать модули персонажа, мишени и стекла отдельными. После изменения моделей перестроить двор из нового корня #144.

```csharp
if (courtyard)
{
    var yard = Kvartal.DemoYard.Editor.DemoYardBuilder.Install(course.transform, carObject.transform);
    // Здесь 06 передаёт точки модулям 03 и 04.
}
```

Передайте корень Нивы вторым аргументом при первой установке. Он нужен только для контактной тени. Вызов с одним аргументом создаёт двор без этой тени. Повторный вызов возвращает уже созданный корень.

Без вставки в генераторе запускается исходный двор #144. Общий генератор, сцены, управление, Нива, камера и настройки проекта в PR #156 сохранены. Служебный каталог `YardReview` из проверочной ветки и старый `YardReviewBuild.cs` в F1 не переносить.

## Точки и проходы

Координаты в метрах от корня двора, Y вверх. Вперёд по локальной +Z. Поворот вокруг Y в градусах. Размеры даны по локальным X × Y × Z. Это проектные зоны для проверки в PhysX.

| Transform | X, Y, Z | Y° | Свободная зона и назначение |
|---|---|---:|---|
| Stop | 1.394, 0, 6.358 | 8.93 | 2.30 × 2.10 × 4.40. Проекция остановки из исходного заезда на асфальт. Без телепорта |
| FiringLine | −1.90, 0, 9.10 | 93 | 1.20 × 2.10 × 1.20. Глаза на высоте 1.62 |
| Target | 2.10, 0, 11.19 | −117.6 | 1.80 × 2.55 × 0.34. Для 03 щит 1.70 × 2.40 × 0.20, центр локально (0, 1.25, 0) |
| SwatStart | 6.90, 0, 10.15 | −97 | 1.20 × 2.10 × 1.20. Ноги персонажа 04 |
| Cover | 6.78, 0, 6.86 | −76 | 1.00 × 2.10 × 1.00. Позиция за баком и блоками |
| Pane | 7.55, 0.90, 4.00 | −90 | Низ рамы по оси окна. В кладке 1.64 × 1.94, резерв глубины 0.12 |

**04.** Центр стекла (7.55, 1.80, 4.00). Ширина 1.50, высота 1.80, обвязка 0.06. Наружный размер 1.62 × 1.92, зазор по 0.01. Для SandboxWindow с отсчётом от Pane пол на −0.90. Ориентировать лицом к −X. Не ставить сплошную стену или второй коллайдер в проёме. Стекло, раму, осколки и персонажа создаёт 04.

**Маршрут.** Старт игрока (−5.60, 0.035, −8.95), Нивы (0, 0.01, −9). Слева идти на FiringLine, справа обойти нос через (3.10, 0, 9.10). Путь SwatStart → Cover прямой. Сразу при выходе центр кадра занимает дверь Нивы. Для обзора нужно отступить и повернуть голову к северному торцу. Автоповорот камеры не добавлен.

## Геометрия и замена ресурсов

- `DemoYardBuilder.cs` меняет отделку существующего асфальта 16.8 × 24.8, газона, бортов, вазонов и разметки. Сохраняет их физику и скамейку. Добавляет приподнятый на 0.14 м тротуар, кладку с проёмом, заднюю стену, козырёк, бак, блоки и фонарь. Простые BoxCollider на слое World. Отдельного пола, камеры и солнца нет.
- `YardSurface.cs` проставляет BulletSurface при Awake. Асфальт на проезде, камень на тротуаре, дерево на скамейке, бетон на бортах и блоках, кирпич и металл на посту, металл на баке. Не дублировать маркировку при интеграции.
- `Neighbourhood.cs` размещает фасады с балконами, подъезды, гараж, теплотрассу, подстанцию, навес, выбивалку и растительность из исходного двора. Дальние корпуса и ограда ПО-2 за бортами декоративные. Пять групп деревьев используют одну сетку. При сборке отсеиваются 19 оторванных плоскостей листвы, исходный OBJ сохранён. `YardMesh.cs` объединяет секции по материалу в пределах здания. При замене контейнеров сверить имена материалов, от которых берутся габариты коллайдеров.
- `YardArt.cs`, `RoadWear.cs`, `DaylightSky.shader` задают палитру, масштаб UV, нормали, следы колёс и ремонта, небо, отражение и настройки единственного солнца. Результаты импорта в `DemoYard/Generated` пересоздаются, в Git их не добавлять.
- `YardContact.cs` и `Contact.shader` затемняют асфальт под кузовом и четырьмя шинами. Это два треугольника без коллайдера. Положение берётся у кузова в LateUpdate. Размеры рассчитаны на ровный двор и колёсную базу 2,20 м. Если меняется машина или рельеф, перепроверить привязку.

## Как повторить проверку

В отдельной копии rullina/kvartal01 указать в `UNITY` путь к редактору. Для EditMode достаточно ветки PR. Чтобы проверить плеер с окружением и получить все 12 кадров, взять проверочную ревизию из [отчёта](evidence/demo-yard/README.md). Для штатного заезда в F1 выполнить «Включение в F1». Команды запускаются из корня проекта. Тесты обращаются к закрытым методам `BuildCourtyard` и `LightCourse` из #144. При их переименовании обновить вызовы в тестах.

```bash
python3 tools/unity-ci/check_repo.py guard
python3 tools/unity-ci/test_check_repo.py
python3 tools/unity-status/build_status.py --check
"$UNITY" -batchmode -nographics -projectPath "$PWD/unity/Kvartal01" -runTests -testPlatform EditMode -testFilter Kvartal.DemoYard.Tests -testResults "$PWD/yard.xml" -logFile "$PWD/yard-tests.log"
"$UNITY" -batchmode -nographics -quit -projectPath "$PWD/unity/Kvartal01" -buildTarget Win64 -executeMethod Kvartal.Vehicles.Pilot.Editor.NivaPilotBuild.BuildCourtyardWin64 -kvRouteSource "$(git rev-parse HEAD)" -logFile "$PWD/yard-build.log"
```

[CourtyardPlacementTests](../../unity/Kvartal01/Assets/Kvartal/DemoYard/Tests/CourtyardPlacementTests.cs) вызывают настоящий генератор #144, дважды устанавливают модуль, сохраняют и открывают временную сцену. Десять случаев проверяют ресурсы, зоны, пол, слои, траекторию машины и камеры, оба пути от припаркованной Нивы, обзор, проход за укрытие, проём, листву и привязку контактной тени. Для игрового прогона после подключения 06 искать `KV-YARD INSTALL` в журнале сборщика. Сам по себе `KV-PLAYABLE PASS` подтверждает только маршрут.

В проверочной ревизии запустить собранный плеер, передав ему тот же SHA, что и при сборке. Команды для Linux с Wine и Xvfb приведены ниже. Для штатного запуска на Windows без искусственного ввода использовать [инструкцию общей демки](courtyard-niva-demo.md).

```bash
sha=$(git rev-parse HEAD)
report=$(mktemp -d)
echo "$report"
export WINEPREFIX="$report/wine" WINEDEBUG=-all LIBGL_ALWAYS_SOFTWARE=1
win_report="Z:${report//\//\\}"
(cd unity/Kvartal01/Build/Win64 && xvfb-run -a -s '-screen 0 1280x800x24' wine ./Kvartal01.exe \
  -force-d3d11 -screen-fullscreen 0 -screen-width 1024 -screen-height 720 \
  -logFile "$win_report\\player.log" -nivaCheck "$win_report" -nivaRevision "$sha")
grep -E '^KV-(YARD |PLAYABLE |NIVA PASS)' "$report/player.log"
```

Сопоставить строки `KV-YARD PASS`, `KV-PLAYABLE PASS` и `KV-NIVA PASS` с [протоколом](evidence/demo-yard/README.md). Для каждого имени кадра соединить фрагменты `KV-YARD-JPG <имя> <смещение> <base64>` в порядке числовых смещений, начиная с нуля. Длина строки до декодирования должна совпасть с `size` в `KV-YARD photo`. Декодировать Base64 в JPEG без пересохранения.

<details>
<summary>Извлечь кадры из player.log проверочной сборки</summary>

```bash
python3 - "$report" <<'PY'
import base64, pathlib, re, sys
report = pathlib.Path(sys.argv[1])
log = (report / 'player.log').read_text(encoding='utf-8', errors='replace')
sizes = dict(re.findall(r'KV-YARD photo=(\w+).*? size=(\d+)', log))
chunks = {name: {} for name in sizes}
for name, offset, part in re.findall(r'KV-YARD-JPG (\w+) (\d+) ([A-Za-z0-9+/=]+)', log):
    chunks[name][int(offset)] = part
for name, size in sizes.items():
    buf = bytearray()
    for pos, part in sorted(chunks[name].items()):
        if pos != len(buf):
            raise ValueError((name, pos, len(buf)))
        buf.extend(part.encode('ascii'))
    if len(buf) != int(size):
        raise ValueError((name, size, len(buf)))
    (report / (name + '.jpg')).write_bytes(base64.b64decode(buf, validate=True))
if len(sizes) != 12:
    raise ValueError(f'Кадров {len(sizes)} из 12')
PY
```

</details>
