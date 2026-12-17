# Паритетный стенд Godot ↔ Unity (задача U-03)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Задача U-03 из `docs/unity/parity-table.md`. Таблица тестов: [docs/unity/test-map.md](../../docs/unity/test-map.md).

**Честно о статусе.** Всё написано без запуска Godot и Unity (в облаке их нет). Проверено только то, что запускается на Python и ImageMagick: `check_parity.py` и `test_compare.py`. C# разобран синтаксическим парсером (ошибок разбора нет), но не компилировался в Unity; `ParityMathTests` не запускались. Windows, видеокарта, FPS и звук не проверены. Пороги сравнения предложены мной.

## Что здесь

| Файл | Назначение | Проверено |
|---|---|---|
| `points.json` | 17 точек снимков (поза, `yaw`/`pitch`, `look_at`, FOV, `k`, `settle`, описание `prep`), собраны вручную по `tests/shots/*.gd`. У `roof_night` позиции нет (берётся из маркера `RoofSpawn`), у `fire_203_collapse` `look_at` — заглушка до прогона `prep` | сверка id и состава: `check_parity.py` |
| `export_points.sh`, `.gd`, `.tscn` | Godot headless: точная выгрузка точек в `points.exported.json` (с `--with-prep` запускает `prep` каждой точки и читает позы после) | не запускалось |
| `check_parity.py` | `regression.sh`, `ci-smoke.sh` и `tests/shots/*.gd` против `test-map.md` и `points.json` (только Python 3) | запускается, ловит пропуск строки |
| `compare.py`, `test_compare.py` | Пары кадров Godot, Unity и разница (`*_pair.jpg`), доля изменённых пикселей, яркость, нагрузка, `comment.md` для PR (нужен ImageMagick) | `test_compare.py` на синтетических кадрах: 3 теста OK |
| `Run-Parity.ps1` | Одна команда на Windows: Godot-кадры, сборка и запуск Unity-раннера, сравнение | не запускалось |
| `unity/Kvartal01/Assets/Kvartal/Parity/` | `Kvartal.Parity`: раннер плеера, модели JSON, математика камер, `IParityHooks`, Editor-сборка, EditMode-тесты | синтаксис разобран, в Unity не собирался |

## Формат точки и перевод координат

Единицы и оси как в формате 1 из `tools/unity203/FORMAT.md` (PR #9): `S = diag(1, 1, −1)`, позиции `(x, y, −z)`; игрок `Quaternion.Euler(−pitch°, −yaw°, 0)`, камера выше ног на `eye_height = 1,59`; свободная камера `LookRotation(S·(look_at − pos))`; FOV вертикальный (игрок 62,205°, свободная 70° по умолчанию). Режим `player` — ноги в `pos`, `free` — камера в `pos`. Пустые значения в JSON — `[]`, `0.0`, `{}`, без `null` (Unity `JsonUtility` его плохо читает).

`k` — время суток для `sky.set_time(k)` (небо на снимке заморожено). Подготовка сцены точки (`prep`: свет в школе, двери входа, огонь, вертолёт) описана словами; в Unity её повторяет мир через `IParityHooks.Prep`. Пока мира нет, раннер снимает кадр как есть и пишет в `metrics.json`, что не повторил.

## Как получить пару кадров одной командой (когда будет Unity-проект U-00 и мир U-01)

```powershell
.\tools\unity-parity\Run-Parity.ps1                      # room_203, corridor_night, yard_morning
.\tools\unity-parity\Run-Parity.ps1 -Only beams_night -GodotShots C:\путь\к\кадрам-CI
```

Результат: `parity-out\Run-<время>\report\comment.md` и `*_pair.jpg` (Godot | Unity | разница). Параметры и порог: `compare.py --help` в шапке файла. Это сравнение разных движков: нулевой разницы не будет, число ловит грубые расхождения (ракурс, свет), решает человек по картинкам.

## Метрики Unity

`metrics.json` Unity-раннера использует те же ключи, что `tests/shots.gd`: `ms`, `draws`, `prims`, `mem_mb`. Счётчики берутся из `ProfilerRecorder` («Draw Calls Count», «Triangles Count») и доступны только в Development Build; имена счётчиков не проверены. Видеопамять не сравниваем (в Godot и Unity она считается по-разному).

## Что осталось (не входит в этот PR)

- CI-job со smoke-набором Unity в batchmode: нужен Unity-проект (U-00), лицензия в секретах и U-91.
- Реальный прогон экспорта (`export_points.sh --with-prep`) и замена `points.json` результатом, когда у владельца или в CI будет Godot 4.6.2.
- Перенос `IParityHooks` в `Kvartal.Contracts` после U-00; `.meta` для `Assets/Kvartal` и `Assets/` создаёт U-00 (здесь лежат только `.meta` папки `Parity`).
- Файлы `.uid` для `export_points.gd` создаст Godot при первом импорте; их надо закоммитить.
