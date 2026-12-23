# Направления работы (streams)

Пути ниже относятся к исходной игре Godot. Для активной версии на Unity см. [карту проекта](../../PROJECT.md).

Игра делится на направления. Каждое — отдельная папка кода и ассетов, поэтому несколько человек (и несколько ИИ-аккаунтов) могут работать одновременно и почти не конфликтуют.

| Направление | Метка | Папки | Что внутри | Файл статуса |
|---|---|---|---|---|
| Люди | `people` | `scripts/actors/`, `scenes/actors/`, `assets/characters/` | Модели Rocketbox, актёры, толпа, полиция, ИИ | [people.md](people.md) |
| Анимации | `anim` | `assets/characters/anims/`, `scripts/actors/tools/` | Боевые и смертные анимации, ретаргет | [anim.md](anim.md) |
| Тела | `bodies` | `scripts/actors/body_manager.gd`, `ragdoll_freezer.gd`, `actor_pool.gd`, `gore.gd`, `tests/bodies*` | Кучи трупов, регдоллы, пул актёров | [bodies.md](bodies.md) |
| Техника | `vehicles` | `scripts/vehicles/`, `scenes/vehicles/`, `assets/vehicles/`, `scripts/fx/` | Машины, вертолёты, взрывы | [vehicles.md](vehicles.md) |
| Школа | `school` | `scripts/school/`, `scenes/school/` | Интерьер, разрушаемые стены, люк, оборона | [school.md](school.md) |
| Свет | `light` | `scripts/light/`, `assets/env/`, `scripts/district/sky_cycle.gd` | Небо, дымка, тонмаппинг, лучи | [light.md](light.md) |
| Карта | `map` | `scripts/district/`, `scenes/district/` | Район, здания, навигация | [map.md](map.md) |
| Ярик | `yarik` | `scripts/yarik/`, `scripts/story/yarik.gd` | Пистолет, ИИ лидера, действия в катсценах | [yarik.md](yarik.md) |
| Сюжет | `story` | `scripts/arrival/`, `scripts/story/`, `SCENARIO.md`, `Yarik-32.md` | Пролог, реплики, выбор, финал | [story.md](story.md) |
| Звук | `sound` | `scripts/sound/`, `audio/` | Шины, эмиттеры, дождь, голоса | [sound.md](sound.md) |
| Оружие | `weapons` | `scripts/weapons/`, `assets/characters/weapons/` | Винтовки, пулемёт, РПГ, вид от первого лица | [weapons.md](weapons.md) |
| Ядро | `core` | `project.godot`, `scripts/game.gd`, `player.gd`, `hud.gd`, `ballistics.gd`, `loading.gd`, `quality.gd`, `scenes/game.tscn`, `tools/`, `.github/` | Склейка всего, игрок, баллистика | [core.md](core.md) |

## Правила, чтобы не мешать друг другу

1. Работай в папках своего направления. Нужна правка в чужой папке или в ядре — сделай её минимальной и отдельным коммитом, а в PR напиши в разделе «Какие общие файлы тронуты».
2. Одну сцену `.tscn` в один момент правит один человек. Сцены — текст, но при слиянии конфликты в них трудно разбирать. Если нужна новая сцена — делай свою, а не меняй `scenes/game.tscn`.
3. Новый функционал подключай в ядре одной-двумя строками (хук), а вся логика живёт в своей папке.
4. Статус направления — в его файле здесь (`docs/streams/<метка>.md`), а не в корневом `STATE.md`: так параллельные PR не конфликтуют. Корневой `STATE.md` — журнал изменений по сборкам, его обновляет тот, кто делает релиз.
5. Каждый PR привязан к одному направлению. Метка направления ставится на PR и на задачу.
