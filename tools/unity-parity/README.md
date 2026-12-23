# Паритетный стенд Godot ↔ Unity (задача U-03)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Задача U-03 из `docs/unity/parity-table.md`. Таблица тестов: [docs/unity/test-map.md](../../docs/unity/test-map.md).

## Что здесь

| Файл | Назначение | Проверено |
|---|---|---|
| `points.json` | 17 точек снимков (поза, `yaw`/`pitch`, `look_at`, FOV, `k`, `settle`, описание `prep`), собраны вручную по `tests/shots/*.gd`. У `roof_night` позиции нет (берётся из маркера `RoofSpawn`), у `fire_203_collapse` `look_at` — заглушка до прогона `prep` | сверка id и состава: `check_parity.py` |
| `export_points.sh`, `.gd`, `.tscn` | Headless-выгрузка поз из Godot в `points.exported.json`. С `--with-prep` запускает подготовку точек по порядку и читает позы после неё. | Godot 4.6.2 под Linux |
| `check_parity.py` | Сверка `test-map.md` и `points.json` с сохранённым эталоном `tests/reference/parity.json` |
| `compare.py`, `test_compare.py` | Пары кадров Godot, Unity и разница (`*_pair.jpg`), доля изменённых пикселей, яркость, нагрузка, `comment.md` для PR (нужен ImageMagick) | `test_compare.py` на синтетических кадрах: 3 теста OK |
| `Run-Parity.ps1` | Одна команда на Windows для подготовки кадров Godot, сборки и запуска Unity-раннера и сравнения | выбор файла точек в PowerShell 7 под Linux с заглушками Editor и плеера |
| `unity/Kvartal01/Assets/Kvartal/Parity/` | `Kvartal.Parity`: раннер плеера, модели JSON, математика камер, `IParityHooks`, Editor-сборка, EditMode-тесты | модели JSON и позы камер проверены на заглушках Unity из репозитория |

## Формат точки и перевод координат

Единицы и оси как в формате 1 из `tools/unity203/FORMAT.md` (PR #9): `S = diag(1, 1, −1)`, позиции `(x, y, −z)`; игрок `Quaternion.Euler(−pitch°, −yaw°, 0)`, камера выше ног на `eye_height = 1,59`; свободная камера `LookRotation(S·(look_at − pos))`. FOV вертикальный. Для игрока он рассчитывается по пропорциям кадра 1024×576 через `Settings.vertical_fov` и при штатных настройках равен 62,1974°. Для свободной камеры по умолчанию 70°. Режим `player` — ноги в `pos`, `free` — камера в `pos`. Пустые значения в JSON — `[]`, `0.0`, `{}`, без `null` (Unity `JsonUtility` его плохо читает).

`k` — время суток для `sky.set_time(k)` (небо на снимке заморожено). Оба режима экспорта сохраняют `prep.id` и `prep.note` из `points.json` по ID точки. Unity передаёт эти данные в `IParityHooks.Prep` и пишет в `metrics.json`, какая подготовка не выполнена. Флаг `prep_resolved` показывает, что Godot вызвал подготовку при выгрузке позы. Версия движка в выгрузке записана в `godot_version`, параметры камеры игрока лежат на верхнем уровне JSON.

## Как выгрузить точки в Godot 4.6.2

Следующий блок выполняется целиком в [отдельной архивной копии](../../tests/reference/README.md). В основной ветке для проверки сохранённых данных запусти `python3 tools/unity-parity/check_parity.py`.

```sh
godot --headless --path . --import
mkdir -p tools/unity-parity/out
sh tools/unity-parity/export_points.sh tools/unity-parity/out/plain.json
sh tools/unity-parity/export_points.sh --with-prep
sh tools/unity-parity/export_points.sh tools/unity-parity/out/prep-repeat.json --with-prep
cmp tools/unity-parity/points.exported.json tools/unity-parity/out/prep-repeat.json
python3 tools/unity-parity/check_parity.py --points tools/unity-parity/out/plain.json
python3 tools/unity-parity/check_parity.py --points tools/unity-parity/points.exported.json
```

При запуске без имени файла выгрузка сохраняется в `tools/unity-parity/points.exported.json`. Позиция `roof_night` читается из `RoofSpawn` в обоих режимах. Для `fire_203_collapse` запускайте `--with-prep`, чтобы камера смотрела на центр отверстия в полу. Обычная выгрузка сохраняет исходную цель камеры из `tests/shots/zz_school_fire.gd`.

Проверка на Godot 4.6.2 под Linux от `108041d` дала 17 точек в каждом файле и девять записей `prep`. `check_parity.py --points` подтвердил состав точек и 54 строки карты тестов, из них 15 smoke. Два запуска с `--with-prep` дали побайтно одинаковый JSON.

| Точка | `pos` в осях Godot | Ориентация и вертикальный FOV |
|---|---|---|
| `room_203` | `(-5.28, 4.43, 9.04)` | `yaw=0.65`, `pitch=0.055`, 62,1974° |
| `corridor_night` | `(-20, 4.4, 4)` | `yaw=-1.5708`, `pitch=0`, 62,1974° |
| `yard_morning` | `(30, 3.2, 31)` | `look_at=(-5, 4, 14)`, 70°, `k=1` |
| `roof_night` | `(-18.5, 8.853, -4.5)` | `RoofSpawn` + 0,05 м по Y, `yaw=1.5708`, `pitch=-0.05`, 62,1974° |
| `fire_203_collapse` | `(-6.9, 6, 7.2)` | `look_at=(-2.4, 4.4, 11.9871)` после prep, 75°. Исходная цель `(-2.4, 4.4, 9.8)` |

Раннер на C#-заглушках обработал оба файла целиком и передал в `IParityHooks.Prep` все девять ID и описаний. `compare.py` прочитал экспорт и собрал пары синтетических PNG в порядке выгрузки.

## Как получить пару кадров одной командой (когда будет Unity-проект U-00 и мир U-01)

```powershell
.\tools\unity-parity\Run-Parity.ps1 -GodotProject ..\kvartal01-godot  # room_203, corridor_night, yard_morning
.\tools\unity-parity\Run-Parity.ps1 -Only beams_night -GodotShots C:\путь\к\кадрам-CI
```

`Run-Parity.ps1` передаёт один и тот же файл раннеру и `compare.py`. Параметр `-Points` имеет приоритет, и отсутствующий явно указанный файл останавливает запуск. Без `-Points` скрипт ищет рядом `points.exported.json` схемы 1 с уникальными ID, позами камер и данными `prep` из штатного набора. При несовместимой выгрузке он предупреждает и берёт `points.json`. При отсутствии выгрузки сразу используется `points.json`.

Результат: `parity-out\Run-<время>\report\comment.md` и `*_pair.jpg` (Godot | Unity | разница). Параметры и порог: `compare.py --help` в шапке файла. Это сравнение разных движков: нулевой разницы не будет, число ловит грубые расхождения (ракурс, свет), решает человек по картинкам.

## Метрики Unity

`metrics.json` Unity-раннера использует те же ключи, что `tests/shots.gd`: `ms`, `draws`, `prims`, `mem_mb`. Счётчики берутся из `ProfilerRecorder` («Draw Calls Count», «Triangles Count») и доступны только в Development Build; имена счётчиков не проверены. Видеопамять не сравниваем (в Godot и Unity она считается по-разному).

## Что осталось (не входит в этот PR)

- CI-job со smoke-набором Unity в batchmode: нужен Unity-проект (U-00), лицензия в секретах и U-91.
- Запуск Unity Editor, сборка и запуск Win64, визуальная сверка кадров Godot и Unity. В этом подэтапе сравнение проверялось на синтетических PNG.
- Перенос `IParityHooks` в `Kvartal.Contracts` после U-00; `.meta` для `Assets/Kvartal` и `Assets/` создаёт U-00 (здесь лежат только `.meta` папки `Parity`).
