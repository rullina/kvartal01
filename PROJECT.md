# Квартал 01 · где работать

[Правила и сдача](AGENTS.md) · [Состояние переноса](docs/unity-board.html) · [Цели](docs/ROADMAP.md)

Основная разработка — Unity 6000.3.30f1, URP, настольный ПК. Текущий игровой контур — дневной двор, свободная ходьба, «Школа» со взрослыми NPC и поездка на Ниве. Состояние конкретной функции сверяй с кодом и проверками текущей ветки. Корневые `scripts/`, `scenes/`, `project.godot` относятся к архиву Godot 4.6.2, сборка 32.

## Найди свою область

Пути во второй колонке отсчитываются от [unity/Kvartal01/Assets/Kvartal/](unity/Kvartal01/Assets/Kvartal/). Выбери одну строку. Если имя файла в задании известно, начни сразу с него. Команды запускай от корня репозитория.

| Что меняется | Где искать | Что проверить сначала |
|---|---|---|
| Двор, вход в машину, камера и выход | `VisualDemo/Courtyard.unity`, `Vehicles/NivaPilot/NivaPilot.cs`, `DemoVehicleTests/` | [Пешком → машина → пешком](docs/unity/courtyard-niva-demo.md). Для свободного движения — `dotnet run -c Release --project unity/Kvartal01/Tests~/FreeRoam` |
| Повреждения Нивы | `Vehicles/Niva/NivaDamage.cs`, [чистая логика](docs/unity/niva-damage-port.md), [связь с Unity](docs/unity/niva-damage-adapter.md) | `dotnet run -c Release --project unity/Kvartal01/Tests~/Niva` |
| Игрок и состояние | `Core/Player/`, `Core/State/`, `Core/StateUnity/` | `dotnet test unity/Kvartal01/Tests~/Player` или `dotnet test unity/Kvartal01/Tests~/CoreState` |
| NPC и реакции | `Actors/`, `DemoReactions/`, [ИИ](docs/unity/ai-port.md) | Для ИИ — `dotnet run -c Release --project unity/Kvartal01/Tests~/AI`. Для I-13 см. [условия стенда](docs/unity/i13-team.md) |
| Школа, разрушения и район | `School/Destruction/`, `School/Fire/`, `World/District/` | `dotnet test unity/Kvartal01/Tests~/Destruction` или `dotnet test unity/Kvartal01/Tests~/District`. Для огня — `dotnet run -c Release --project unity/Kvartal01/Tests~/Fire` |
| Звук | `DemoAudio/`, `Sound/`, [аудиосистема](docs/unity/sound-port.md) | `dotnet run -c Release --project unity/Kvartal01/Tests~/Sound`. Для DSP — `dotnet test unity/Kvartal.SoundDsp.Tests` |
| Оружие, сценарии | `Weapons/`, `DemoPistol/`, `Story/` | `dotnet test unity/tests/Kvartal.Weapons.Tests` или `dotnet test unity/Kvartal.Story.Tests` |

Остальные команды бери из [проверок .NET](.github/workflows/dotnet.yml). Тест логики не подтверждает работу сцены. Если меняется поведение в игре, проверь соответствующую сцену или адаптер, [правила FPS](docs/fps-rules.md) и затронутые пункты [аудита](docs/fps-audit.md). Для импорта, сборки и Win64 см. [Unity CI](docs/unity/ci.md). Для первого запуска на ПК — [инструкция](START-HERE.md).

## Другие задачи

- **Атлас и идеи.** [Порядок обновления](docs/map/UPDATE.md). Правь [данные](docs/map/data.py) или [идеи](docs/map/ideas.json). Запусти `python docs/map/build.py`, затем `python docs/map/build.py --check`. Для карты сними PNG. Сгенерированный HTML обновляется сборкой.
- **Этап переноса.** [Передача Unity](docs/HANDOFF.md) даёт историю и ссылки, [доска](docs/unity-board.html) — статус. Для нового курса проверь [условия конкретной идеи](docs/unity/MASTER-PROMPT.md). Учитывай отдельное ограничение автоматического слияния таких PR.
- **Материалы.** [Поиск, сравнение и перенос](docs/agents/assets.md), [авторство](credits/), [банк ассетов](https://github.com/rullina/assets). Сценарные черновики — [SCENARIO.md](SCENARIO.md).
- **Исходная версия.** [Архивная передача](docs/archive/HANDOFF-32.md), [направления и статусы](docs/streams/README.md), [импорт, снимки и релиз](docs/agents/godot.md). Таблица направлений содержит пути Godot.
- **Сами инструкции.** Постоянные правила — [AGENTS.md](AGENTS.md). Для проверки всей структуры по запросу есть [«Ревизия проекта»](.agents/skills/project-audit/SKILL.md). При смене путей и команд обновляй соответствующую строку этой карты вместе с кодом.
