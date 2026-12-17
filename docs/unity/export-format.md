# Формат выгрузки мира v2 (U-01)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Задача U-01 из `docs/unity/parity-table.md` (PR #13). Заявка: issue #14.

**Статус: в работе (черновик, ветка `unity/world-export`).** Ниже записка передачи для любой модели, которая подхватит работу.

## Записка передачи

- Сделано: ветка создана, Godot 4.6.2 скачан и ставится в `/usr/local/bin/godot` (в новой сессии: `curl -L https://github.com/godotengine/godot/releases/download/4.6.2-stable/Godot_v4.6.2-stable_linux.x86_64.zip`), импорт проекта запущен.
- Подход: общий обходчик дерева сцены (район + школа, как в `scripts/game.gd`), а не пересчёт геометрии. Пишет `world.json` (индекс) + бинарные части.
- Далее: см. чек-лист в описании PR.
