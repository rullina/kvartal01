# Таблица соответствия: Godot-тесты → Unity-тесты

> Команды Godot и пути к его исходникам относятся к [архивной ветке](https://github.com/rullina/kvartal01/tree/archive/godot). [Как проверить эталоны в Unity](../../tests/reference/README.md).

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Задача U-03 (`docs/unity/parity-table.md`), вторая половина: что чем заменяем в проверках. Первая половина (снимки) — `tools/unity-parity/`.

**Статус документа: предложено мной (заготовка).** Названия Unity-тестов и распределение по задачам — предложение, их уточняют владельцы задач U-xx в своих PR. Все строки в статусе «не написано»: Unity-проекта в `main` ещё нет (U-00), ни один Unity-тест не запускался. Список строк сверяется с реальными `tools/regression.sh` и `tools/ci-smoke.sh` скриптом `python3 tools/unity-parity/check_parity.py` (он падает, если строка добавлена или удалена в Godot-наборе, а здесь нет).

## Правила

- Эквивалент должен проверять **те же числа и пороги**, что и Godot-тест, а не «примерно то же». Если число не совпало и это не баг переноса (Jolt против PhysX), в PR записывают допуск и причину, решение «принять/исправить» за владельцем.
- Вид: **EditMode** (чистая логика, без сцены, быстрый), **PlayMode** (сцена и физика, Unity Test Framework), **Numbers** (сверка тест-векторов, выгруженных из Godot headless, с результатом C#; допуск пишется в тесте).
- Имя теста — класс в `Kvartal.<Модуль>.Tests`; файл лежит в `unity/Kvartal01/Assets/Kvartal/<Модуль>/Tests/` (структура из `parity-table.md`, раздел 7; её утверждает U-00).
- Условие успеха Godot-строки — подстрока в логе (`[имя] failures=0`). Unity-тест сообщает в консоль **ту же** строку, чтобы один и тот же грепер работал для обоих (`Debug.Log("[preferences] failures=0")`), и завершается кодом 0.
- Зависит от: `Kvartal.Parity` (раннер) и общих контрактов из U-00. Устройства ввода и звук в тестах не нужны; всё, что требует слуха, остаётся ручным (раздел «Что нельзя поймать числами»).
- Smoke — строки, которые Godot-CI гоняет на каждом PR (`tools/ci-smoke.sh`); их Unity-эквиваленты входят в smoke-job U-91.

## Основной набор (`tools/regression.sh`, 51 строка)

| № | Smoke | Ожидаемая строка в логе | Аргументы Godot | Unity-тест | Задача | Вид | Что проверяет / перенос | Статус |
|---|---|---|---|---|---|---|---|---|
| R01 | да | `[preferences] failures=0` | `tests/preferences.tscn` | `Kvartal.Core.Tests.PreferencesTests` | U-10 | EditMode | запись/чтение настроек в отдельный слот, основной слот не трогаем | не написано |
| R02 | да | `[feedback] failures=0` | `tests/feedback.tscn -- --nomouse` | `Kvartal.Core.Tests.FeedbackTests` | U-13 | EditMode | сигналы обратной связи без загрузки района | не написано |
| R03 | да | `[layout] failures=0` | `tests/layout.tscn -- --nomouse` | `Kvartal.Core.Tests.LayoutTests` | U-13 | PlayMode | реальные Canvas/Control, смена разрешения во время игры | не написано |
| R04 |  | `[checkpoint] failures=0` | `tests/checkpoint.tscn -- --nomouse` | `Kvartal.Core.Tests.CheckpointTests` | U-10 | EditMode | сохранение и восстановление снимка состояния «только значениями» | не написано |
| R05 |  | `[chapter] failures=0` | `--fixed-fps 30 -s res://tests/chapter_flow.gd -- --menu --nomouse --noload --skip-drive` | `Kvartal.Core.Tests.ChapterFlowTests` | U-10 | PlayMode | вход через меню, свой слот сохранения | не написано |
| R06 |  | `[arrival-test] failures=0` | `--fixed-fps 30 -s res://tests/arrival.gd -- --arrival --rollcall --nomouse --skip-check` | `Kvartal.Arrival.Tests.ArrivalTests` | U-81 | PlayMode | старый пролог `--arrival --rollcall` (вступление) | не написано |
| R07 |  | `[free-roam] failures=0` | `--fixed-fps 30 -s res://tests/free_roam.gd -- --arrival --nomouse --noload --skip-check` | `Kvartal.Arrival.Tests.FreeRoamTests` | U-81 | PlayMode | свободное вступление `--arrival` без ролла; данные массовки (172 гостя, волна, жесты) сверены в `Kvartal.Crowd.Tests` (U-33) | данные: сверено с Godot, PlayMode не написан |
| R08 | да | `[joints] models=21 errors=0` | `tests/joints.tscn` | `Kvartal.Actors.Tests.JointsTests` | U-31 | EditMode | 21 модель: суставы регдолла без ошибок (число моделей фиксируем) | не написано |
| R09 | да | `[furniture] failures=0` | `tests/furniture.tscn` | `Kvartal.School.Tests.FurnitureTests` | U-22 | PlayMode | мебель: составные коллайдеры, покой, замораживание | не написано |
| R10 | да | `[school_nav] failures=0` | `tests/school_nav.tscn` | `Kvartal.School.Tests.SchoolNavTests` | U-22 | PlayMode | NavMesh школы (клетка 0,1 м): связность этажей и маршрутов обороны | не написано |
| R11 | да | `[gaps] failures=0` | `tests/furniture_gaps.tscn` | `Kvartal.School.Tests.FurnitureGapsTests` | U-22 | PlayMode | проходы капсулой радиуса 0,29 по сетке 0,1 м; те же пороги доли свободного пола | не написано |
| R12 |  | `[door_open] failures=0` | `tests/door_open.tscn` | `Kvartal.Doors.Tests.DoorLeafTests` (логика, xunit); PlayMode в Unity ещё нет | U-25 | EditMode (xunit) + PlayMode | двери на петлях 0,8 с / 0,65 с, не закрываются на игроке в проёме | логика сверена с Godot по `tests/vectors/doors.json`, PlayMode не написан |
| R13 | да | `[destruction] failures=0` | `tests/destruction.tscn` | `Kvartal.School.Tests.DestructionTests` | U-23 | PlayMode | стены/стекло: blast и bullet, обрушение несущих ячеек | не написано |
| R14 |  | `[classrooms] failures=0` | `tests/classrooms.tscn -- --nomouse` | `Kvartal.School.Tests.ClassroomsTests` | U-22 | PlayMode | кабинеты: список, размеры, мебель, `room_at(pos)` | не написано |
| R15 |  | `[check] OK stand clear` | `tests/routes.tscn -- --nomouse` | `Kvartal.School.Tests.RoutesTests` | U-22 | PlayMode | маршруты по лестницам и коридорам, «stand clear» | не написано |
| R16 |  | `[episode] failures=0` | `tests/episode.tscn -- --nomouse` | `Kvartal.Story.Tests.EpisodeTests` | U-83 | PlayMode | школьный эпизод по фазам | не написано |
| R17 |  | `[pause] failures=0` | `tests/pause.tscn -- --nomouse` | `Kvartal.Core.Tests.PauseTests` | U-10 | PlayMode | пауза останавливает мир (`Time.timeScale = 0`), меню работает | не написано |
| R18 |  | `[quality] failures=0` | `tests/quality.tscn -- --nomouse` | `Kvartal.Core.Tests.QualityTests` | U-10 | PlayMode | уровни качества, авто-понижение | не написано |
| R19 | да | `[bounds] failures=0` | `tests/bounds.tscn -- --nomouse` | `Kvartal.World.Tests.BoundsTests` | U-20 | PlayMode | лучи из спавна на уровне колен/груди/головы: нет путей за карту | не написано |
| R20 |  | `[reload] failures=0` | `tests/reload.tscn -- --nomouse` | `Kvartal.Core.Tests.ReloadLeakTests` | U-10 | PlayMode | 6 пересозданий сцены: счётчики объектов, сирот, памяти не растут | не написано |
| R21 |  | `[breach] failures=0` | `tests/breach_walk.tscn -- --nomouse` | `Kvartal.School.Tests.BreachWalkTests` | U-23 | PlayMode | проход через пролом перегородки у 203 после падения обломков | не написано |
| R22 |  | `[reach] failures=0` | `tests/reach.tscn -- --nomouse` | `Kvartal.School.Tests.ReachTests` | U-22 | PlayMode | достижимость в школе сеткой 0,3 м капсулой, ≥ 8 % площади помещения | не написано |
| R23 |  | `[outdoor] failures=0` | `tests/reach_outdoor.tscn -- --nomouse` | `Kvartal.World.Tests.ReachOutdoorTests` | U-20 | PlayMode | достижимость на улице сеткой 0,5 м от спавна | не написано |
| R24 |  | `[stress] OK` | `tests/stress.tscn -- --nomouse --school` | `Kvartal.School.Tests.StressTests` | U-23 | PlayMode | подрыв всех стен: число обломков, время физики (замер кадра пишем в таблицу) | не написано |
| R25 |  | `[bodies] failures=0` | `tests/bodies.tscn -- --n=60 --rate=6` | `Kvartal.Actors.Tests.BodyPileTests` | U-31 | PlayMode | гора тел, n=60, rate=6: активные тела, устойчивость кучи | не написано |
| R26 |  | `[bodies] failures=0` | `tests/bodies.tscn -- --n=40 --rate=6 --inpile` | `Kvartal.Actors.Tests.BodyPileInPileTests` | U-31 | PlayMode | гора тел, n=40, `--inpile` | не написано |
| R27 |  | `[bodies_school] failures=0` | `tests/bodies_school.tscn -- --nomouse --n=40` | `Kvartal.Actors.Tests.BodyPileSchoolTests` | U-31 | PlayMode | тела в настоящей школе (n=40): замораживаются, не проваливаются | не написано |
| R28 |  | `[bounce] failures=0` | `tests/bounce.tscn` | `Kvartal.Actors.Tests.BounceTests` | U-31 | PlayMode | одиночный труп не подпрыгивает (регресс сборки 28) | не написано |
| R29 |  | `[defense] failures=0` | `tests/defense.tscn --quit-after 30000 -- --nomouse` | `Kvartal.School.Tests.DefenseTests` | U-32 | PlayMode | оборона: маршруты SWAT, 3 волны, парты; долгий (~500 с) | не написано |
| R30 |  | `[events] failures=0` | `tests/strafe_events.tscn --quit-after 9000 -- --nomouse` | `Kvartal.School.Tests.StrafeEventsTests` | U-83 | PlayMode | события забега: светильники, взрослые из 202, ракета, реплики Ярика | не написано |
| R31 |  | `[handover] failures=0` | `tests/handover.tscn -- --nomouse` | `Kvartal.Yarik.Tests.HandoverTests` | U-82 | PlayMode | передача винтовки Яриком на крыше | не написано |
| R32 |  | `[prone] failures=0` | `tests/prone.tscn -- --nomouse` | `Kvartal.Core.Tests.ProneTests` | U-11 | PlayMode | лёжа: низкая капсула, глаза у земли, медленный ход; под низким потолком не встать | не написано |
| R33 |  | `[step_up] failures=0` | `tests/step_up.tscn -- --nomouse` | `Kvartal.Core.Tests.StepUpTests` | U-11 | PlayMode | автоподъём до 0,3 м, выше не проходит | не написано |
| R34 |  | `[footsteps] failures=0` | `tests/footsteps.tscn -- --nomouse` | `Kvartal.Sound.Tests.FootstepsTests` | U-72 | PlayMode | покрытия: трава/металл/вода звучат иначе, школа/асфальт на boot0/1 (слух не проверяется). Логика выбора записи уже портирована и сверена с Godot: `Kvartal.SoundDsp.Tests.WorldTests.FootstepsMatchGodot` (U-72) | не написано |
| R35 |  | `[integration] failures=0` | `tests/integration.tscn -- --nomouse` | `Kvartal.Story.Tests.IntegrationTests` | U-83 | PlayMode | сквозная проверка: подбор винтовки, F9, песочница, оружие | не написано |
| R36 |  | `[weapon_fx] failures=0` | `tests/weapon_fx.tscn -- --nomouse` | `Kvartal.Weapons.Tests.WeaponFxTests` | U-40 | PlayMode | гильзы, дым, затвор, отдача камеры у винтовки, пулемёта, РПГ | не написано |
| R37 |  | `[ads_sens] failures=0` | `--script tests/ads_sens.gd` | `Kvartal.Core.Tests.AdsSensTests` | U-40 | EditMode | множитель чувствительности = tan(FOV/2) / tan(31°), числа те же | не написано |
| R38 |  | `[hit_feedback] failures=0` | `tests/hit_feedback.tscn -- --nomouse` | `Kvartal.Core.Tests.HitFeedbackTests` | U-12 | PlayMode | зоны попадание/голова/убийство, звуки не пустые и без клиппинга. Синтез сигналов сверен с Godot: `Kvartal.SoundDsp.Tests.WorldTests.HitCuesMatchGodot` (U-71) | не написано |
| R39 |  | `[ammo] failures=0` | `tests/ammo.tscn -- --nomouse` | `Kvartal.Weapons.Tests.AmmoTests` | U-40 | PlayMode | магазин, запас, R, автоперезарядка, щелчок, отмена при смене оружия | не написано |
| R40 |  | `[body] failures=0` | `tests/body.tscn -- --nomouse` | `Kvartal.Weapons.Tests.PlayerBodyTests` | U-41 | PlayMode | тело игрока: анимации, присед, лёжа, скрытие в люке | не написано |
| R41 |  | `[check] OK cut timer cancelled` | `tests/integration.tscn -- --cut --nomouse` | `Kvartal.Story.Tests.CutTimerCancelTests` | U-83 | PlayMode | `--cut`: F9 прерывает выбор, таймер катсцены отменён | не написано |
| R42 |  | `[falltest] ground=83 air_skipped=10 fell=0` | `-- --falltest` | `Kvartal.World.Tests.FallTests` | U-20 | PlayMode | `--falltest`: из 93 точек 83 на земле, 10 в воздухе пропущены, 0 упали | не написано |
| R43 |  | `phase=wave2` | `-- --give --police --wave2 --stat --quit=1200` | `Kvartal.Story.Tests.Wave2PhaseTests` | U-83 | PlayMode | `--give --police --wave2`: фаза wave2 за 1200 кадров | не написано |
| R44 |  | `[story] wave1` | `-- --give --police --stat --quit=600` | `Kvartal.Story.Tests.Wave1PhaseTests` | U-83 | PlayMode | `--give --police`: фаза wave1 за 600 кадров | не написано |
| R45 |  | `[story] heli2` | `-- --finale --crash --stat --quit=2650` | `Kvartal.Story.Tests.Heli2PhaseTests` | U-83 | PlayMode | `--finale --crash`: фаза heli2 за 2650 кадров | не написано |
| R46 |  | `[ballistics_vectors] failures=0` | `--fixed-fps 60 tests/ballistics_vectors.tscn` | `Kvartal.Core.Tests.BallisticsVectorsTests` | U-12 | Numbers | сверка тест-векторов баллистики и урона с Godot (`tests/vectors/ballistics.json`); номер R46 присвоен по порядку добавления, в `regression.sh` строка стоит выше. Тесты на dotnet уже есть: `unity/tests/Kvartal.Core.Tests` | частично: C#-порт со сверкой слит, Unity-тест не написан |
| R47 |  | `[weapons_vectors] failures=0` | `--fixed-fps 60 tests/weapons_vectors.tscn` | `Kvartal.Weapons.Tests.RunVectorTests` | U-40 | Numbers | сверка тест-векторов оружия с Godot (`tests/vectors/weapons.json`); строка добавлена потоком U-33, чтобы `check_parity.py` проходил | частично: C#-порт со сверкой слит, Unity-тест не написан |
| R48 | да | `[district_data] failures=0` | `--script tools/unity-export/district/export_district.gd -- --check` | `Kvartal.World.District` (тесты в `unity/Kvartal01/Tests~/`) | U-20 | Numbers | выгрузка данных района из Godot совпадает с закоммиченной (`--check`); строка добавлена потоком U-33, чтобы `check_parity.py` проходил | частично: выгрузка и C#-данные слиты, Unity-тест не написан |
| R49 | да | `[district_geometry] failures=0` | `--script tools/unity-export/district/export_geometry.gd -- --check` | `GeometryTests` | U-20 | Numbers | сверка геометрии района | dotnet |
| R50 |  | `[police_vectors] failures=0` | `--fixed-fps 60 tests/police_vectors.tscn` | `CarVectorTests`, `HeliVectorTests` | U-53 | Numbers | векторы машин и вертолётов | dotnet |
| R51 | да | `[navigation] failures=0` | `--script tools/unity-export/navigation/export_navigation.gd -- --check` | `NavigationSnapshotTests`, `NavigationTests` | U-32 | Numbers | байты трёх сеток, связность школы, команды ИИ | dotnet и заглушки, NavMesh в Unity не проверен |

## Только в быстром наборе (`tools/ci-smoke.sh`, нет в `regression.sh`)

Три строки пожара: в `regression.sh` их нет, они входят только в CI-smoke.

| № | Smoke | Ожидаемая строка в логе | Аргументы Godot | Unity-тест | Задача | Вид | Что проверяет / перенос | Статус |
|---|---|---|---|---|---|---|---|---|
| S01 | да | `[fire_sim] failures=0` | `--script tests/fire_sim.gd` | `Kvartal.Fire.Tests.FireSimNumbersTests` | U-24 | Numbers | чистая симуляция: числа тест-векторов из `tests/fire_sim.gd` (допуск в PR задачи) | не написано |
| S02 | да | `[school_fire] failures=0` | `tests/school_fire.tscn` | `Kvartal.Fire.Tests.SchoolFireTests` | U-24 | PlayMode | пожар в школе: перенос огня, повреждения, дым | не написано |
| S03 | да | `[verify] failures=0` | `tests/fire_verify.tscn` | `Kvartal.Fire.Tests.FireVerifyTests` | U-24 | PlayMode | повторный запуск, окна с двух сторон, защищённые путь и лестницы | не написано |

В основном наборе 51 проверка. В smoke входят 12 из них и 3 отдельные проверки пожара. Всего **15 проверок smoke** и **54 разные проверки**.

## Что нельзя поймать числами (остаётся ручной проверкой владельца)

Слух (шаги, шины, глушение, голос), ощущение движения и плавность камеры, FPS на реальной видеокарте (RTX 3060) и Windows-сборка, художественное сходство кадров (число расхождения пикселей `compare.py` подсказывает, но не решает), чувство отдачи оружия. Для них в `U-90` стоит статус «не проверено» до проверки владельцем.

## Тесты Godot, которых нет в `regression.sh`, но которые стоит помнить

`tests/yarik_school` (≈25 с), `lodcheck`, `perf`, `census`, `viewmodel`, `room_sound`, `evac`, `car_sound`, `drive_physics`, `drive_map`, `niva_visual`, `timeline`, `cutscenes`, `look`. В основной набор они не входят, их эквиваленты решают владельцы своих задач (см. столбец «Паритет проверять» в `parity-table.md`, раздел 2).

## Снимки

Снимочные точки (17 штук) и их Unity-раннер описаны в [tools/unity-parity/README.md](../../tools/unity-parity/README.md). Первые три точки для приёмки U-03: `room_203`, `corridor_night`, `yard_morning`.
