# Эталоны для проверок Unity

Для работы достаточно `main`. Открывай проект `unity/Kvartal01`. Запуск старого движка не требуется.

- `scripts/` содержит текстовые образцы для тестов района, управления, анимаций, штор, сценариев и разрушений.
- `assets/` и шейдеры в `scripts/` задают параметры материалов. Тесты сверяют их с HLSL и таблицей C#.
- `parity.json` хранит ожидаемые результаты и аргументы из `tools/ci-smoke.sh` и `tools/regression.sh` и 17 идентификаторов из `tests/shots/`. Их использует `tools/unity-parity/check_parity.py`.
- Готовые данные для .NET лежат в `tests/vectors/` и `tests/golden/`.

Источник — [ветка archive/godot](https://github.com/rullina/kvartal01/tree/archive/godot), [коммит 85414f0](https://github.com/rullina/kvartal01/tree/85414f0968d64612cda87f8b70aae4a21064368a). Для каждого файла `.txt` исходный путь получается удалением префикса `tests/reference/` и окончания `.txt`.

## Повторная выгрузка

Старые инструкции с путями `scripts/`, `scenes/`, `project.godot`, команды Godot и исходные экспортёры относятся к архивной ветке. Для повторной выгрузки создай отдельную рабочую папку рядом с основной копией.

```sh
git fetch origin refs/heads/archive/godot
git worktree add --detach ../kvartal01-godot 85414f0968d64612cda87f8b70aae4a21064368a
```

В архивной папке следуй [инструкции по запуску](https://github.com/rullina/kvartal01/blob/archive/godot/docs/archive/README-32.md). Полученные данные переноси выборочно и сверяй с сохранёнными. Для сравнения кадров передай в `Run-Parity.ps1` готовые кадры через `-GodotShots` или абсолютный путь к архиву через `-GodotProject`. Для выгрузки клипов в `run_all.sh` укажи абсолютный путь в `KVARTAL_GODOT_ARCHIVE`.
