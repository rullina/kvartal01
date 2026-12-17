# Статус переноса на Unity: задача → Godot → Unity → проверено / не проверено

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). **Файл собран скриптом, руками не править:** `python3 tools/unity-status/build_status.py`.

Источники: запись каждой задачи на доске [`docs/unity-board.html`](../unity-board.html) (блок `kvartal-board-state`), список задач и их вход из [`parity-table.md`](parity-table.md) (раздел 7), снимок PR `tools/unity-status/prs.json` (на 2026-12-17T13:32Z; обновляется `--refresh-prs`), наличие путей `unity/…` в дереве репозитория. Последнее обновление записей на доске: 2026-12-17.

**Как читать.** «Проверено» и «не проверено» берутся из поля `verified` записи на доске: предложения со словами «не проверено / не запускался» идут во второй столбец, остальные в первый. Записал это исполнитель задачи, скрипт ничего не проверяет сам. Windows, видеокарта, FPS и звук в наушниках по умолчанию не проверены нигде, пока владелец не скажет иное. Состояние «слит в main» берётся из снимка PR, он может отстать.

## Сводка

Задач в `parity-table.md`: 35. слит в main: 25; PR открыт: 6; не начато: 3; на доске, PR нет: 1.

Есть задачи, где в «проверено» упомянут Unity; проверьте их строки.

## Волна 0. Фундамент (блокирует остальных)

| Задача | Godot (вход) | Unity | Состояние | PR | Проверено | Не проверено | Дальше |
|---|---|---|---|---|---|---|---|
| **U-00** Решения и каркас Unity-проекта | `ROADMAP.md` | `unity/Kvartal01/Assets/Kvartal/Contracts/` (в main)<br>`docs/unity/contracts.md` (в main) | PR открыт<br>доска: PR #37 и U-00b на проверке | [#37](https://github.com/rullina/kvartal01/pull/37) черновик | dotnet test в облаке (Linux): Contracts 25 тестов, Core.Tests 32, AdapterCheck 21 (адаптеры собраны против заглушек). | Карта слоёв снята чтением кода Godot, в самом Godot и Unity не запускалась. Не проверено: Unity, Windows. | Слить PR; переключить AI, Story, SoundDsp, Core.State на Contracts; адаптеры других модулей добавлять в AdapterCheck. |
| **U-01** Формат выгрузки мира v2: общий экспортёр | `tools/unity203/*`<br>`ROADMAP.md`<br>`scripts/district/district.gd`<br>`scripts/school/school.gd`<br>и ещё 1 | `docs/unity/export-format.md` (в main) | слит в main<br>доска: Godot-сторона готова, PR #15 | [#15](https://github.com/rullina/kvartal01/pull/15) слит | Godot 4.6.2 headless: две выгрузки подряд совпали побайтно (world, district, school); verify_export.py проходит; деление на части проверено с --part-mib=3. | Unity, Windows и видеокарта не запускались. | Импортёр Kvartal.World/WorldImporter на ПК с Unity; сверка кабинета 203 с эталоном #6. |
| **U-01b** Импортёр мира Unity | `tools/unity-export/world/export_world.gd`<br>`docs/unity/export-format.md` | `unity/Kvartal01/Assets/Kvartal/World/` (в main)<br>`docs/unity/world-importer.md` (в main) | слит в main<br>доска: Разбор готов, Unity-часть не запускалась, PR #39 | [#39](https://github.com/rullina/kvartal01/pull/39) слит | dotnet-тесты и компиляция. | Не проверено: запуск в Unity, URP, нормали после зеркала Z, Windows, видеокарта, FPS. | U-00: проект и URP, прогон импорта на полной выгрузке, сверка кабинета 203 и кадров U-03; Shader Graph для 30 шейдерных материалов (U-20…U-22). |
| **U-02** Конвейер конвертации ассетов | `assets/**`<br>`credits/*.md` | нет | слит в main<br>доска: Скрипты готовы, PR #18 | [#18](https://github.com/rullina/kvartal01/pull/18) слит | Python-скрипты и Godot headless запущены, test_pipeline.py даёт failures=0. | Не проверено: C# не компилировался, Unity, glTFast, ось X клипов, Windows, видеокарта. | U-00 копирует unity-editor/*.cs в проект; в Unity прогнать «Проверить аватары Rocketbox» и «Проверить покой скелета»; Humanoid-ретаргет клипов в U-30. |
| **U-03** Паритетный стенд: снимки и тесты | `tests/shots/*.gd`<br>`tools/shots.sh`<br>`tools/shots_report.py`<br>`tools/regression.sh`<br>и ещё 1 | `docs/unity/test-map.md` (в main) | слит в main<br>доска: Черновик PR #16 | [#16](https://github.com/rullina/kvartal01/pull/16) слит | Запускались только Python-проверки check_parity.py и test_compare.py. C# не компилировался. | Godot, Unity, Windows, видеокарта, FPS и звук не проверялись | Прогнать export_points.sh с Godot 4.6.2, собрать раннер в Unity после U-00, добавить smoke-job в U-91. |

## Волна 1. Ядро (границы: `Kvartal.Core`, `Kvartal.Contracts` читает)

| Задача | Godot (вход) | Unity | Состояние | PR | Проверено | Не проверено | Дальше |
|---|---|---|---|---|---|---|---|
| **U-10** Bootstrap, настройки, главы, чекпоинты, меню, пауза | `scripts/core/*`<br>`route.gd`<br>`main_menu.tscn`<br>`game.gd`<br>и ещё 3 | `unity/Kvartal01/Assets/Kvartal/Core/State` (в main) | слит в main<br>доска: Логика готова, Unity-части нет | [#22](https://github.com/rullina/kvartal01/pull/22) слит | dotnet test: 84 из 84 (Linux). | Не проверено: Unity, Windows, рисование меню, звук, сохранения Godot (формат слота свой). | Unity-адаптер: Bootstrap, Game.unity, меню и панель настроек в uGUI, loading, quality. Часть U-10 остаётся открытой. |
| **U-11** Игрок и камера | `scripts/player.gd`<br>`docs/fps-rules.md` | `unity/Kvartal01/Assets/Kvartal/Core/Player/` (в main)<br>`docs/unity/player-locomotion.md` (в main) | PR открыт<br>доска: Первый подэтап готов, PR #48 на проверке | [#48](https://github.com/rullina/kvartal01/pull/48) открыт | Сверено 697 тактов Godot 4.6.2 под Linux. Прошли 10 тестов C#, 13 быстрых и 48 регрессионных проверок Godot. | Unity и Windows не запускались. | Unity-адаптер, коллизии, автоподъём, лестница, привязка ввода, FOV и кабинет 203. |
| **U-12** Баллистика и урон | `scripts/ballistics.gd`<br>`core/damage.gd`<br>`core/damage.gdshader` | нет | слит в main<br>доска: PR на проверке | [#21](https://github.com/rullina/kvartal01/pull/21) слит | Godot 4.6.2 headless и dotnet 8 в облаке: траектории совпадают до 2e-5 м. | Unity не запускался: адаптер собран только против заглушки UnityEngine. | Собрать адаптер в Unity после U-00, подключить эффекты (дырки, искры, звук) и шейдер красного края, перенести слои коллизий. |
| **U-13** HUD и субтитры | `scripts/hud.gd`<br>`core/ui.gd`<br>`story/cutscenes/overlay.gd`<br>`skip_hold.gd` | `unity/Kvartal.Story` (в main) | слит в main<br>доска: Логика готова, Unity-адаптера нет | [#19](https://github.com/rullina/kvartal01/pull/19) слит | dotnet test: 32 из 32 (Linux). | Не проверено: Unity, Windows, рисование, звук. | Адаптер Unity (ITimelineHost, ввод, uGUI/TMP) после U-10; затем U-81/U-82. |

## Волна 2. Мир (границы: `Kvartal.World`, `Kvartal.School`)

| Задача | Godot (вход) | Unity | Состояние | PR | Проверено | Не проверено | Дальше |
|---|---|---|---|---|---|---|---|
| **U-20** Район: статика, земля, дома, дорога, стадион, фонари | `scripts/district/*`<br>`assets/env/*.gdshader`<br>`district_nav*.tres` | `unity/Kvartal01/Assets/Kvartal/World/District` (в main) | слит в main<br>доска: Данные готовы, геометрии района нет | [#38](https://github.com/rullina/kvartal01/pull/38) слит | Godot 4.6.2 headless: --check без ошибок, лишний rnd() в _poles() ловится; dotnet test: 20 из 20 (Linux). Состояние rnd() после машин зависит от загрузки моделей (импортированный проект). | Не проверено: Unity, Windows, геометрия района. | Unity-адаптер: дома из DistrictBlocksData и HousePlanner; остальная геометрия района (U-20), деревья и фонари читают те же метки rnd(). |
| **U-21** Небо, свет, цикл суток, лучи | `scripts/district/sky_cycle.gd`<br>`scripts/light/*`<br>`assets/env/sky.gdshader`<br>`beam.gdshader` | `unity/Kvartal01/Assets/Kvartal/World/Light/` (в main)<br>`docs/unity/sky-cycle-port.md` (в main) | слит в main<br>доска: Слито в main (#30) | [#30](https://github.com/rullina/kvartal01/pull/30) слит | dotnet run: сверка с Godot без расхождений (допуск 2e-5), правка таблицы сверку роняет. | Не проверено: Unity, рендер неба, тонемаппинг, Windows, видеокарта, FPS. | Адаптер: Volume, свет и материал неба; лучи и снимки k=0, 0,11, 0,68, 1 после выбора URP. |
| **U-22** Школа: статичный интерьер и мебель | `scripts/school/school.gd`<br>`furnish.gd`<br>`mesh_kit.gd`<br>`furniture_physics.gd` | `unity/Kvartal01/Assets/Kvartal/Shaders/Env/` (в main)<br>`docs/unity/env-shaders.md` (в main) | на доске, PR нет<br>доска: HLSL готов, Unity не запускалось, PR #68 | нет | dotnet-тесты, glslang по всем проходам, компиляция C# против API Unity 2021.3. | Не проверено: Unity и URP, Forward+, совпадение с картинкой Godot, нагрузка, Windows, видеокарта, FPS. | U-00: проект и URP, прогон импорта, сравнение кадров U-03; проход DepthNormals для SSAO. |
| **U-23** Школа: разрушаемые стены, стекло, обломки | `scripts/school/dwall.gd`<br>`cell.gd`<br>`world_breaker.gd`<br>`glass.gd`<br>и ещё 5 | `unity/Kvartal01/Assets/Kvartal/School/Destruction` (в main)<br>`unity/Kvartal01/Assets/Kvartal/School/Fracture/` (в main) | слит в main<br>доска: Логика готова, Unity-части нет; Данные и логика готовы, PR на проверке | [#28](https://github.com/rullina/kvartal01/pull/28) слит | dotnet test: 38 из 38 (Linux). dotnet run Tests~/Fracture: 541 проверка, 0 ошибок. Числа сверены регулярками со скриптами Godot (BULLET, масса 1600, парта 14 кг, баррикада 330 hp и 6 досок, частицы стекла, коллайдеры мебели, массы предметов мира). | Не проверено: Unity, Windows, физика тел, частицы, время кадра на 260 телах, точные значения случайных чисел Godot. Unity, PhysX, Windows не проверены; значения proposed придуманы, решение за владельцем. | Unity-адаптер: SchoolWall → MultiMesh и BoxCollider, обломки на Rigidbody, замер кадра; затем U-22 и U-24 (общий контракт ячейки). Слить PR. Затем адаптер PhysX: читает JSON и подставляет свой IFract… |
| **U-24** Пожар и дым | `scripts/school/fire/*`<br>`flame.gdshader`<br>`tests/fire_sim.gd` | `unity/Kvartal01/Assets/Kvartal/School/Fire/` (в main) | слит в main<br>доска: Слито в main (#20) | [#20](https://github.com/rullina/kvartal01/pull/20) слит | dotnet run: failures=0. 225 шагов (45 с) после взрыва в 203 в двух сценариях совпали с Godot: число горящих, потолочных и тёплых ячеек и порядок загорания точно, дым до 1e-8. | Unity, Windows, FPS, эффекты не проверены. | Обёртка MonoBehaviour: ячейки из сцены школы, лучи видимости, эффекты, снимки fire_203_*. Зависит от U-22, U-23, U-60. |
| **U-25** Двери, люк, взаимодействие | `school/door_leaf.gd`<br>`door_use.gd`<br>`hatch.gd`<br>`hatch_scene.gd` | `unity/Kvartal.Doors` (в main) | слит в main<br>доска: Черновик PR | [#31](https://github.com/rullina/kvartal01/pull/31) слит | dotnet test: 16 тестов проходят, выгрузка векторов из Godot 4.6.2 повторяема. | В Unity (коллайдеры, слои, меши), на Windows не проверялось; очередь LidBurst сверена по правилам, не по векторам. | Адаптер Unity (IDoorHost, коллайдеры, слои, частицы) и PlayMode-тест door_open; таймлайн hatch_scene. |

## Волна 3. Люди и оружие (границы: `Kvartal.Actors`, `Kvartal.Weapons`)

| Задача | Godot (вход) | Unity | Состояние | PR | Проверено | Не проверено | Дальше |
|---|---|---|---|---|---|---|---|
| **U-30** Люди: модели, клипы, ретаргет, поза | `assets/characters/**`<br>`scripts/actors/actor.gd`<br>`pose_fx.gd`<br>`weapon_prop.gd`<br>и ещё 3 | нет | PR открыт | [#41](https://github.com/rullina/kvartal01/pull/41) черновик | — | — | — |
| **U-31** Регдолл, тела, пул, кровь | `actor.gd`<br>`hitbox.gd`<br>`ragdoll_freezer.gd`<br>`body_manager.gd`<br>и ещё 3 | `unity/Kvartal01/Assets/Kvartal/Actors/Bodies/` (в main) | слит в main<br>доска: Логика готова, PR на проверке | [#29](https://github.com/rullina/kvartal01/pull/29) слит | dotnet run Tests~/Bodies: failures=0 по сценариям tests/bodies. Сверки по числам с Godot нет, только правила. | Unity, Physics, Windows не проверены. | Слить PR. Затем адаптер Unity: IBodyBone, IRagdollActor, IBodyWorld. |
| **U-32** ИИ: полиция, толпа, навигация | `police_ai.gd`<br>`crowd.gd`<br>`school/school_nav.gd` | `unity/Kvartal01/Assets/Kvartal/Actors/AI/` (в main)<br>`docs/unity/ai-port.md` (в main) | слит в main<br>доска: Логика готова, PR #26 | [#26](https://github.com/rullina/kvartal01/pull/26) слит | dotnet run на трёх сценариях без расхождений, неверный seed сверку роняет. | Не проверено: Unity, настоящий актёр и навигация, Windows, видеокарта, FPS, звук. | Адаптер Unity после U-30 (префаб человека) и U-22 (навигация школы). |
| **U-33** Массовка и гости (вступление) | `arrival/audience.gd`<br>`guest.gd`<br>`gestures.gd`<br>`limb.gd`<br>и ещё 1 | нет | PR открыт | [#41](https://github.com/rullina/kvartal01/pull/41) черновик | — | — | — |
| **U-40** Оружие игрока и руки | `scripts/weapons/*`<br>`body.gd`<br>`assets/weapons/**`<br>`docs/streams/weapons.md` | нет | слит в main<br>доска: PR на проверке | [#32](https://github.com/rullina/kvartal01/pull/32) слит, [#36](https://github.com/rullina/kvartal01/pull/36) слит | Godot 4.6.2 headless и dotnet 8 в облаке: состояние оружия по тактам совпадает до 2e-5, выстрелы совпадают по такту и параметрам пули. Случайный разброс проверен только границами. | Unity не запускался. | Адаптер Unity (ввод игрока, камера, анимации рук, вспышки, гильзы, звук), длины клипов перезарядки из Animator, ракета через Physics.Raycast. |
| **U-41** Тело игрока | `scripts/weapons/body.gd` | нет | не начато | нет | — | — | — |

## Волна 4. Техника, эффекты, звук

| Задача | Godot (вход) | Unity | Состояние | PR | Проверено | Не проверено | Дальше |
|---|---|---|---|---|---|---|---|
| **U-50** Визуал техники | `vehicles/niva/niva_visual.gd`<br>`vehicle_models.gd`<br>`heli_models.gd`<br>`model_swap.gd`<br>и ещё 2 | нет | не начато | нет | — | — | — |
| **U-51** Физика вождения | `vehicles/drive/*`<br>`docs/streams/vehicles.md`<br>`tests/drive_physics.gd`<br>`drive_map.gd`<br>и ещё 2 | `unity/Kvartal01/Assets/Kvartal/Vehicles/Drive/` (в main) | слит в main<br>доска: Слито в main (#24) | [#24](https://github.com/rullina/kvartal01/pull/24) слит | dotnet run: failures=0. 0–50 км/ч 5,03 с (цель 5,03), торможение 11,35 м (11,36), радиус 4,51 м (4,51), крен 4,21° (4,20), клевок 2,81° (2,85) при 60 Гц; 30 и 120 Гц в допуске. | Стенд не Jolt/PhysX: точные удары, бордюры, фонари не проверены. Unity, Windows не запускались. | Обёртка: Rigidbody Unity/PhysX, лучи Physics.Raycast, покрытие района, замер на реальной физике. |
| **U-52** Повреждения Нивы | `vehicles/niva/damage.gd`<br>`effects.gd` | `unity/Kvartal01/Assets/Kvartal/Vehicles/Niva` (в main)<br>`docs/unity/niva-damage-port.md` (в main) | PR открыт<br>доска: Логика готова, Unity-адаптера нет | [#44](https://github.com/rullina/kvartal01/pull/44) открыт | dotnet run на Linux: 0 расхождений с Godot (два прогона, цвет краски побайтно); две выгрузки эталона совпали побайтно. | Unity, Windows, видеокарта и звук не запускались. | Unity-адаптер: сбор NivaRig по именам узлов, заливка вершин в меш, обломки, осколки, искры; подключение к контактам шасси. |
| **U-53** Полиция и вертолёты | `vehicles/vehicle.gd`<br>`heli.gd`<br>`heli_hitbox.gd`<br>`rotor_audio.gd` | нет | PR открыт | [#42](https://github.com/rullina/kvartal01/pull/42) черновик | — | — | — |
| **U-60** Эффекты: взрывы, обломки, дым | `scripts/fx/*` | `unity/Kvartal01/Assets/Kvartal/Fx/` (в main) | слит в main<br>доска: Логика готова, PR на проверке | [#43](https://github.com/rullina/kvartal01/pull/43) слит | dotnet run Tests~/Fx: 7646 проверок, 0 ошибок. Параметры частиц, света, слоёв, кривые, ход во времени, тряска, пиксели свечения и кольца совпали с Godot до 2e-5. | Шум клуба дыма и гари, Unity, кадры взрыва, бюджет частиц и Windows не проверены. | Слить PR. Затем адаптер Unity: ParticleSystem по BurstSpec, кадры «до/после». |
| **U-70** Аудио-архитектура | `scripts/sound/sound.gd`<br>`buses.gd`<br>`emitter.gd`<br>`credits/sound.md`<br>и ещё 1 | `unity/Kvartal01/Assets/Kvartal/Sound/` (в main)<br>`docs/unity/audio-architecture.md` (в main) | слит в main<br>доска: Слито в main (#40) | [#40](https://github.com/rullina/kvartal01/pull/40) слит | dotnet run: сверка с Godot без расхождений, порча таблицы и констант тесты роняет. | Не проверено: Unity, сборка AudioMixer, JsonUtility, звук на слух, Windows, видеокарта, FPS. | Адаптер: редакторный скрипт групп по audio_buses.json, exposed-параметры Mix, окклюзия; перенос контракта в Kvartal.Contracts, когда сборка появится. |
| **U-71** Звук машин и синтез | `sound/car/*`<br>`vehicles/drive/sound.gd`<br>`sound/heli_audio.gd`<br>`hit_cues.gd`<br>и ещё 1 | `unity/Kvartal.SoundDsp` (в main) | слит в main<br>доска: Черновик PR | [#23](https://github.com/rullina/kvartal01/pull/23) слит | dotnet test: 21 тест проходит, выгрузка векторов из Godot 4.6.2 повторяема. | На слух, в Unity, на Windows не проверялось. | Адаптер Unity (AudioSource, AudioMixer, лучи погоды) в U-70; слух проверяет владелец. |
| **U-72** Погода и шаги | `sound/weather.gd`<br>`footsteps.gd`<br>`tools/sound/*.py` | `unity/Kvartal.SoundDsp` (в main) | слит в main<br>доска: Черновик PR | [#23](https://github.com/rullina/kvartal01/pull/23) слит | dotnet test: 21 тест проходит, выгрузка векторов из Godot 4.6.2 повторяема. | На слух, в Unity, на Windows не проверялось. | Адаптер Unity (AudioSource, AudioMixer, лучи погоды) в U-70; слух проверяет владелец. |

## Волна 5. Сюжет, Ярик, пролог, бой

| Задача | Godot (вход) | Unity | Состояние | PR | Проверено | Не проверено | Дальше |
|---|---|---|---|---|---|---|---|
| **U-80** Таймлайн и катсцены | `story/cutscenes/*`<br>`core/route.gd` | `unity/Kvartal.Story` (в main) | слит в main<br>доска: Логика готова, Unity-адаптера нет | [#19](https://github.com/rullina/kvartal01/pull/19) слит | dotnet test: 32 из 32 (Linux). | Не проверено: Unity, Windows, рисование, звук. | Адаптер Unity (ITimelineHost, ввод, uGUI/TMP) после U-10; затем U-81/U-82. |
| **U-81** Пролог и «Нива» (вступление) | `arrival/prologue.gd`<br>`niva.gd`<br>`cases.gd`<br>`free_roam.gd`<br>и ещё 3 | `unity/Kvartal.Story/Arrival/` (в main) | слит в main<br>доска: Логика готова, PR на проверке | [#27](https://github.com/rullina/kvartal01/pull/27) слит | dotnet test Kvartal.Story.Tests: 53 теста зелёные. Реплики слово в слово и пороги переходов совпали с prologue.gd и lines.gd. | Unity, Windows, картинка не проверены. | Слить PR. Затем адаптер: камеры тактов, машина и багажник, аудитория, возврат на крышу. |
| **U-82** Ярик и сюжетная прослойка | `scripts/yarik/*`<br>`story/story.gd`<br>`yarik.gd`<br>`world_link.gd`<br>и ещё 2 | `unity/Kvartal.Story/Yarik` (в main)<br>`docs/unity/yarik-port.md` (в main) | слит в main<br>доска: Логика готова, Unity-адаптера нет | [#25](https://github.com/rullina/kvartal01/pull/25) слит | dotnet test на Linux; ведущий совпал с Godot по золотой трассе (окна, дук, 119 окон). | Unity, Windows, видеокарта и звук не запускались. | Unity-адаптер интерфейсов IYarikBody/IHatch/IYarikWorld; yarik_gun.gd и модель Ярика не портированы. |
| **U-83** Школьный эпизод и бой | `school/episode.gd`<br>`defense.gd`<br>`strafe.gd`<br>`demo.gd`<br>и ещё 3 | нет | не начато | нет | — | — | — |

## Волна 6. Закрытие

| Задача | Godot (вход) | Unity | Состояние | PR | Проверено | Не проверено | Дальше |
|---|---|---|---|---|---|---|---|
| **U-90** Сводная таблица паритета и профиль | — | `docs/unity/status.md` (в main) | слит в main<br>доска: Исправлена привязка подэтапов к таблице | [#45](https://github.com/rullina/kvartal01/pull/45) слит, [#49](https://github.com/rullina/kvartal01/pull/49) слит | На данных main карточка U-01b входит в U-01. Проверены отдельная строка подэтапа, повторы и неизвестный родитель. python3 tools/unity-status/test_status.py: failures=0 (разбор, деление, сборка на искусственных и настоящих данных); правка разбора тесты роняет. | Не проверено: актуальность снимка PR после даты в prs.json, Unity, Windows. | Обновлять снимок (--refresh-prs) и status.md при обходах; исполнителям синхронизировать статусы доски с PR; добавить в таблицу результаты U-03 (снимки) и профиль RTX 3060, когда появятся. |
| **U-91** Unity-CI и сборка Windows | `.github/workflows/*`<br>`tools/build.sh` | `docs/unity/ci.md` (в main) | слит в main<br>доска: Черновик PR #35 | [#35](https://github.com/rullina/kvartal01/pull/35) слит | 12 тестов check_repo.py, actionlint без замечаний, container.sh на заглушке Unity (нет лицензии, ошибка компиляции, нет XML тестов, нет exe). | Unity, образ Docker, активация лицензии, настоящая сборка, Windows, видеокарта, FPS и звук не проверены. | Владелец добавляет секреты UNITY_LICENSE (или UNITY_SERIAL+UNITY_EMAIL+UNITY_PASSWORD); после появления проекта U-00 разобрать первый настоящий прогон, затем снимки паритета и PlayMode. |

## Записи на доске без номера задачи

| Запись | Статус | Проверено | Не проверено |
|---|---|---|---|
| Gemini Pro (`gemini`) | Разбор получен | Сверены комплект файлов и эталонный SHA. | — |
| Условие готовности (`packet`) | Пакет получен | — | — |
| Codex (`codex`) | Кабинет и коридор приняты · №6 | Win64 Mono, TS-01…05 в PhysX, проекции двух камер и материалы на RTX 3060. Владелец подтвердил ручную приёмку. | — |
| Первый игровой рубеж (`route`) | Черновик №9 · Win64 не проверен | 4 из 4 в Godot и отдельно в PhysX 5 на Linux. От высадки до 203 без перестановки капсулы. C# скомпилирован с API Unity 6.3. | Плеер маршрута не запускался. |
| Шаг 0 · до одного часа (`check`) | Для редактора нужен ПК | Run203.ps1 -CheckOnly прошёл в PowerShell 7 под Linux. | В облаке импорт Unity и Win64 не запускались. |
| Проверка на ПК (`pc`) | Ручная приёмка кабинета пройдена | TS-01…05 прошли на RTX 3060. Владелец подтвердил, что надписи не просвечивают, и принял кабинет 203 с коридором на Win64. | — |
| Ментор-наблюдатель (Claude) (`mentor`) | Документы в PR | Только чтение кода и документации. | Unity, Windows и RTX 3060 не запускались. |

## Расхождения: PR слит, а на доске статус прежний

- U-03: на доске «Черновик PR #16», а PR #16 слит. Нужно обновить запись.
- U-12: на доске «PR на проверке», а PR #21 слит. Нужно обновить запись.
- U-23: на доске «Логика готова, Unity-части нет; Данные и логика готовы, PR на проверке», а PR #28 слит. Нужно обновить запись.
- U-25: на доске «Черновик PR», а PR #31 слит. Нужно обновить запись.
- U-31: на доске «Логика готова, PR на проверке», а PR #29 слит. Нужно обновить запись.
- U-40: на доске «PR на проверке», а PR #32, #36 слит. Нужно обновить запись.
- U-60: на доске «Логика готова, PR на проверке», а PR #43 слит. Нужно обновить запись.
- U-71: на доске «Черновик PR», а PR #23 слит. Нужно обновить запись.
- U-72: на доске «Черновик PR», а PR #23 слит. Нужно обновить запись.
- U-81: на доске «Логика готова, PR на проверке», а PR #27 слит. Нужно обновить запись.
- U-91: на доске «Черновик PR #35», а PR #35 слит. Нужно обновить запись.

## Не начато (нет ни записи на доске, ни PR)

U-41 Тело игрока, U-50 Визуал техники, U-83 Школьный эпизод и бой

## Что может проверить только владелец

Слух (шаги, шины, глушение, голос), ощущение движения и камеры, FPS на RTX 3060, сборка и поведение на Windows, художественное сходство кадров, отдача оружия. Подробнее: [`test-map.md`](test-map.md).
