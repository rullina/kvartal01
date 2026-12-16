# Квартал 01 · Передача проекта (сборка 30)

Личная игра владельца (Boo), не для публикации. Общение с владельцем только на русском. Этот файл — полная передача новому ассистенту. Читай его целиком, потом STATE.md (список изменений по сборкам), TESTS.md, SCENARIO.md и cutscenes/kvartal_01_cutscenes_v2.md.

## Что это

Браузерная игра «Квартал 01» перенесена на Godot 4.6.2 (Forward+, Jolt Physics, GDScript). Сатира на местные мемы: ночной район, вертолёты, школа, Ярик (говорящая птица в синем спортивном костюме, лидер в духе «Капитана Прайса» из Call of Duty). Реплики и поступки вымышленные.

Текущий кусок игры: интро → выбор → бой на крыше (волны, вертолёты) → люк → школа: сцена у люка, забег по коридору под огнём Ми-35, передача винтовки, оборона школы от SWAT в 3 волны. Дальше конец макета («Конец обороны школы»). Финал со стадионом и Вихорьковым не сделан.

## Что в архиве

- `Kvartal01.exe` (kvartal-godot-30-win.zip): готовая Windows-сборка.
- `kvartal-godot-30-src.zip`: полный проект (без .godot и builds). Распаковать в новую папку, открыть project.godot в Godot 4.6.2.
- Сборка 12 (`kvartal-godot-12-*`) — исходная точка, неприкосновенна, лежит отдельно.
- STATE.md, TESTS.md, ASSETS-CREDITS.md, SCENARIO.md, cutscenes/kvartal_01_cutscenes_v2.md.

## Правила владельца (важно)

1. Жёсткость Ярика НЕ смягчать. Мат и грубые реплики — часть его харизмы. Не заменять «пидор разворачивается» и подобные строки. Тон — Call of Duty.
2. Реплики в SCENARIO.md и раскадровке — черновики, не утверждены. Озвучку владелец запишет сам.
3. В школе нет детей-жертв: только взрослые гражданские.
4. Вихорьков только в самом конце игры (не сделан).
5. Сцена тюрьмы убрана (ветка осталась только под ключом `--cell`).
6. Физика рэгдоллов должна быть живой: трупы разлетаются от попаданий и взрывов. Оптимизацию (менеджер тел) делать только за счёт количества и заморозки, не режа разлёт.
7. Любые бесплатные ассеты годятся независимо от лицензии (игра личная). Источники пишутся в credits/ и ASSETS-CREDITS.md.
8. Владелец может уйти на часы и просил «не спрашивать ни о чём»: решать самостоятельно, после каждого шага выпускать сборку и обновлять STATE.md.

## Управление

WASD, мышь; Shift бег; Ctrl/C присед; Z лечь; Пробел прыжок; ЛКМ огонь; ПКМ прицел; 1/2 оружие; Q замедление; B заново; Esc курсор; E действие (люк, передача винтовки, компьютеры); F9 песочница; F10 школьная демо-сцена; F11 качество графики (Авто → Макс → Высокое → Среднее → Низкое; Авто само снижает при FPS < 38). Отладка сюжета: F5 полиция, F6 волна 2, F7 финал, F8 падение вертолёта.

Ключи запуска после `--`: `--episode` (кампания у люка в фазе heli2), `--cell` (камера + пролом), `--finale`, `--sandbox --at=HatchTop`, `--quality=0..3`, `--noauto`, `--nomouse`, `--give`, `--police`, `--roof`, `--stat` и др. (список в scripts/game.gd).

## Устройство проекта

- scripts/game.gd — корень игры; scripts/story/ — фазы (intro → choice → play → wave1 → wave2 → heli1 → gap → heli2 → school), ярик (story/yarik.gd), передача винтовки `story._start_handover`, бит «Ложись!» `story._lie_down_beat`.
- scripts/school/ — школа: school.gd (геометрия, `School.CZ = 6.0`, этажи F1=0.6, F2=4.35, MID=2.475), furnish.gd (мебель), dwall.gd (разрушаемые стены из ячеек 0.5 м), glass.gd, curtain.gdshader; эпизод episode.gd (стадии none → descent → corridor → run → defense → end); hatch_scene.gd (люк), strafe.gd (забег под огнём Ми-35, лампы, толпа, ракета, двери door_leaf.gd), defense.gd (оборона), barricade_desk.gd, swat_shield.gd.
- scripts/actors/ — Actor (CharacterBody3D + рэгдолл на PhysicalBone3D), PoliceAI, ActorPool, BodyManager (гора тел), gore.gd. Модели Microsoft Rocketbox (MIT).
- scripts/yarik/ — боевой Ярик (пистолет, YarikActions: hand_over, open_hatch, cover_behind_hatch, descend_hatch, push_desk, cover_behind, run_to, cancel).
- scripts/vehicles/ — Vehicle, Heli, Explosion; scripts/fx/ — SoftDust, взрывы, мусор; scripts/light/beams.gd — лучи; scripts/quality.gd — уровни графики; scripts/warmup.gd + scenes/loading.tscn — экран загрузки (главная сцена).
- scripts/ballistics.gd — `Ballistics.fire(...)`, коллайдер `bullet_hit(info)`.
- tests/ — тесты (см. ниже), tools/ — regression.sh, build.sh.

### Оборона школы (сборка 30)
Вертолёт стреляет по окнам коридора 2 этажа с севера, поэтому укрытие вынесено в кабинет 203 (дверь x=1.5, z=6.0, южная стена коридора). Игрок и Ярик за баррикадой из трёх парт (BarricadeDesk) у двери; SWAT держатся в коридоре перед дверью (`HOLD`, `BACK_HOLD`), приходят по главной лестнице и по чёрной лестнице с запада. Контрольная точка при гибели игрока: волна заново, игрок в кабинете. Тест tests/defense.tscn проверяет линию видения от постов до игрока и что вертолёт его не видит.

## Облачная настройка (всё теряется при перезапуске контейнера)

1. Godot 4.6.2 для Linux (zip) и export templates (.tpz) с github.com/godotengine/godot/releases. Редактор в `/usr/local/bin/godot`; из .tpz скопировать windows_* и version.txt в `~/.local/share/godot/export_templates/4.6.2.stable/`.
2. `godot --headless --path . --import` (35 с). Повторять после добавления ассетов и новых `class_name`-скриптов.
3. Регрессия: `(nohup sh tools/regression.sh > /tmp/reg.log 2>&1 &)`, ждать строку `OK` (дольше 10 минут: запускать в фоне и опрашивать).
4. Экспорт: `godot --headless --path . --export-release "Windows" builds/windows/Kvartal01.exe`.
5. Кадры без GPU: `apt-get install mesa-vulkan-drivers xvfb`, затем `VK_ICD_FILENAMES=/usr/share/vulkan/icd.d/lvp_icd.json xvfb-run -a -s "-screen 0 1280x720x24" godot --path . --fixed-fps 30 --resolution 1280x720 res://tests/X.tscn -- --nomouse --shots=/tmp/dir` (медленно, ~1 с на кадр, запускать в фоне).
6. Ассеты с Sketchfab: переменная окружения SKETCHFAB_TOKEN (не печатать), `api.sketchfab.com/v3/models/UID/download`.
7. Прокси: HTTPS идёт через общий прокси (см. ~/.ccr/README.md).

## Тесты

Шаблон: tests/X.tscn + tests/X.gd, наследует `res://tests/integration.gd` (методы `_start_world()`, `wait_frames`, `tap`, `check(ok, label)`, `failures`). Основные: joints, furniture, destruction, classrooms, routes, episode (люк, забег, оборона), quality, bounds, reload, breach_walk, reach, reach_outdoor, stress, bodies (×3), bounce (труп на полу не взлетает), defense (3 волны, маршруты, контрольная точка, линия видения), strafe_events, handover, prone, integration, falltest, story. Снимки (нужен рендер): hatch_shots, corr_shots, run_shots, defense_shots, room_probe.

Что тесты НЕ проверяют: реальный FPS на Windows, звук, поведение окна, визуальную силу лучей света. Всё это владелец смотрит руками.

## Подводные камни

- Не называть метод узла `_set` (конфликт с Object._set).
- `PhysicsRayQueryParameters3D.exclude` — свойство возвращает копию: `q.exclude.append(x)` ничего не делает. Собирать массив целиком и присваивать (из-за этого в сборках 25–29 BodyManager.make_room поднимал стоящих убитых на 1.8 м; исправлено в 30, тест tests/bounce).
- В тестах у люка E подбирает винтовку: сначала `story._set_phase("play")`.
- `PackedStringArray` не имеет any().
- `Actor.death_clips = false`: клипы смерти гасили импульс, рэгдоллы переставали лететь. Не включать без проверки разлёта.
- BodyManager: `vmax_limit` 45 м/с, `wmax_limit` 80 рад/с (не резать разлёт).
- Программный рендер медленный: тесты с рендером в фоне.
- Файлы в контейнере пропадают; результаты класть в /mnt/project-files/.

## Не сделано / решения владельца

Вихорьков и финал, озвучка (реплики Ярика — черновики с субтитрами), настоящая «Нива» (стоит ВАЗ-2107), Папич за рулём, анимация двери посадки, всё после посадки/обороны; проверка на Windows (FPS, звук, лаунчер); лучи света в коридоре (проверить глазами); двери классов в коридоре и щит SWAT проверены только тестами, не глазами; нагрузка менеджера тел на реальном железе.

## Что писать владельцу

Короткие итоги простым языком, сначала результат. Владелец сам тестирует сборки и пишет отзыв; отзыв — приоритет над планом.
