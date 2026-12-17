# Массовка, жесты и клипы Rocketbox на C# (U-33, U-30)

Репозиторий: rullina/kvartal01. Код: `unity/Kvartal.Crowd` (netstandard2.1, C# 9, без UnityEngine, предупреждения как ошибки). Тесты: `unity/Kvartal.Crowd.Tests` (xunit, net8.0, 14 тестов). Расстановка гостей, сцена, скелеты и Animator остаются адаптеру Unity.

## Что перенесено

| C# | Godot | Что |
|---|---|---|
| `GestureTracks` (генерируется), `Gestures` | `arrival/gestures.gd`, `_sample` в `audience.gd` | 172 дорожки покачивания головы (`[секунда, рыскание°, тангаж°]`), выборка по кругу со smoothstep и lerp в float32 |
| `AudienceData` | `arrival/audience.gd` | Таблицы `ROOMS`, `DOORS`, `VARIANTS`, `YOUNG_ADULTS`; рост гостя (`guest_scale`, `shorter_index`), имя модели по номеру, задержка/фаза/наклон, поворот модели на стуле, высота таза над стулом, маршрут бегства `_escape` (свободная игра, 172 гостя), график выхода «Нивы» по длине пути до двери (74 гостя) |
| `WaveScheduler` | `hear_shot`, `_next_room`, `_alarm` | Тревога по комнатам: сначала комната выстрела, потом этаж выстрела по расстоянию до двери, потом другой этаж; шаг 0,78 с, +1,45 с на этаж |
| `HeadPose` | `animate()` | Поза головы и спины сидящего: дорожка покоя, поворот на посетителя, реакция на сигнал (`react`) |
| `ClipSelector` | `actor.gd` (`_idle_anim`, `_process`, `_pick_death`, `_react`), `weapons/body.gd` (`pick`), толпа | Какой клип играть: актёр (21 модель), тело игрока, смерть по направлению пули, реакция на попадание, клипы толпы |
| `ClipTable` (генерируется) | `rocketbox_anims.res`, `rocketbox_combat.res` | 57 клипов: длина, зацикливание, мета `speed` и `fall`, имя в Unity (`<библиотека>_<имя>`) |

Что считает Godot, а не C#: длина пути до двери (`to_door`, Curve3D), позиции стульев, `room_at`, `to_local` скелета. Они приходят данными из выгрузки (`tests/vectors/crowd.json`) или от адаптера Unity.

## Как сверено с Godot

`sh tools/unity-clips/export_crowd.sh` и `sh tools/unity-clips/export_clips.sh` запускают настоящие скрипты Godot 4.6.2 без окна (школа, 74 и 172 гостя, 21 настоящий актёр) и пишут `tests/vectors/crowd.json` (≈250 КБ) и `tests/vectors/clips.json` (≈260 КБ). Две выгрузки подряд совпадают байт в байт. В C# те же входы прогоняются заново:

- дорожки жестов, 91 выборка `_sample`, рост для 200 номеров, константы;
- 74 гостя «Нивы»: модель, задержка, фаза, наклон, дорожка, поворот, график `leave`/`rise` для трёх комнат (1e-9);
- 172 гостя свободной игры: модель, рост, масштаб, поворот, маршрут бегства (до 1e-5 м);
- 4 волны тревоги: порядок комнат и время каждой (1e-9), число шагов;
- поза головы и спины после настоящего `animate()` (кватернионы, до 2e-5), в том числе поворот на посетителя и реакция на сигнал;
- выбор клипа: все 21 актёр × около 10 000 сочетаний состояния (на четырёх актёрах полная сетка, на остальных сокращённая), 3 840 ячеек тела игрока, 32 выбора смерти и 16 реакций с тем же seed.

Подводные камни, найденные при сверке: глобальный `randf()` GDScript — одно 32-битное число PCG, делённое на 2^32−1 (это не `RandomPCG::randf` из `Kvartal.SoundDsp`); `hash(String)` — djb2 по символам; имена узлов моделей в сцене переименованы (`@Node3D@…`), поэтому имя модели берётся из `scene_file_path`; `kneel_pref` в игре зависит от id объекта, в выгрузке задаётся явно.

## Таблица клипов Rocketbox → Humanoid

`python3 tools/unity-clips/clip_table.py build` пишет `docs/unity/clip-table.csv` и `clip-table.md`: для каждого из 57 клипов длина, зацикливание, число дорожек и костей, **кости вне Humanoid**, кто использует (по моделям: 21 актёр, `Police_Male_02` как тело игрока, толпа) и где в коде. 47 клипов использует код, 10 нет (`rb_m_idle_angry_01`, `cb_ar_reload`, `cb_idle_mil`, `cb_jog`, `cb_kneel`, `cb_knockback`, `cb_pistol_*`, `cb_roll`).

`python3 tools/unity-clips/clip_table.py check` (и тесты `test_clip_table.py`) падают, если: ссылка в коде указывает на несуществующий клип; в проекте появился новый скрипт с библиотеками клипов; появилось новое место, где имя клипа собирается из частей, или оно перестало выдавать ожидаемые клипы; таблица в Git устарела. Каждая ссылка попадает в таблицу либо прямым литералом (`"rb/m_walk_neutral"`), либо через выбор клипа, который реально прогнан в Godot.

Для Unity: у всех клипов лишние дорожки корня `Bip01`, у большинства лицевые кости (брови, веки, губы). Humanoid-ретаргет их не переносит; решение, нужны ли лицевые клипы, за владельцем направления.

## Как подключить в Unity

1. Логика уже лежит в Unity-проекте: `unity/Kvartal01/Assets/Kvartal/Actors/Crowd/Logic/` (asmdef `Kvartal.Crowd` без движка). `unity/Kvartal.Crowd` (dotnet) компилирует те же файлы.
2. Адаптер массовки: по данным `crowd.json` (стулья, маршруты, график) расставить префабы Humanoid, каждый кадр звать `HeadPose.Compute` и ставить кватернионы на кости головы и спины; `WaveScheduler.HearShot/Step` вызывать из события выстрела и `FixedUpdate`.
3. Animator Controller: имена состояний = `ClipTable.All[i].UnityName`; выбор клипа через `ClipSelector.Choose`, `BodyPick`, `PickDeath`.
4. Клипы выгружает U-02 (`tools/unity-assets/godot/export_clips.gd`), имена там совпадают с этой таблицей по `<библиотека>_<имя>`.

## Не проверено и не перенесено

- Unity: Humanoid-ретаргет клипов, Animator, поза костей головы на настоящем скелете, 172 актёра в кадре (FPS на RTX 3060 в Godot тоже не измерен).
- Сборка путей и график выхода из `Curve3D` (длина пути берётся данными), `room_at`, физика стульев.
- Кровь, конечности и разрыв (`splatter.gd`, `limb.gd`), падения и споткнувшиеся (`guest.gd`), голос и звук тревоги.
- Windows и реальная видеокарта.

## Адаптер массовки (U-33b): что сделано, что дальше

PR [#84](https://github.com/rullina/kvartal01/pull/84), заявка и записки в [issue #14](https://github.com/rullina/kvartal01/issues/14). Лицевые клипы не делаются: решение за владельцем.

**Сделано (чистая логика, `Logic/`, тесты `dotnet test unity/Kvartal.Crowd.Tests`, 22 теста):**
- `SeatPose`: поза посадки (ноги, руки), порт блока посадки из `audience.gd::_fill`. Сверена с Godot по 14 людям × 12 костей (`seat_prologue`, `seat_free`, `rests` в `crowd.json`). Поза даётся без качания спины и головы: `build()` кончается `animate(0.0)`, поэтому выгрузка возвращает исходные повороты спины и головы. В Unity спина и голова ставятся поверх этой позы каждый кадр (`HeadPose`), руки как дети спины качаются вместе с ней, как в Godot.
- `GuestRunner`: сидит → задержка тревоги → встаёт 0,43 с → бежит по маршруту (шаги 1 и 2 медленнее) → приседает на конце; крик беглеца по таймеру. Числа перенесены из `guest.gd`/`actor.gd`, по эталону Godot НЕ сверены (там `CharacterBody3D`), покрыты только своими тестами.
- `CrowdPlan` + `CrowdSim`: план 172 гостей из мест (`SeatSpot`: номер, комната, стул, поворот стула), волна тревоги (`WaveScheduler`), `HearShot`, `HearImpact`, события `RoomAlerted`, `Stood`, `Screamed`. Внешний мир один: `ICrowdWorld.RoomAt(point)` (в Unity — запрос к зданию школы).

**Дальше (по порядку), всё это ещё не сделано:**
1. Данные мест. Выгрузить из `crowd.json` минимальный `crowd_seats.json` (комнаты: x, z, w, d, y0; места свободной игры: n, комната, стул, поворот стула) скриптом `tools/unity-clips/gen_seats.py` с `--check` в CI. Формат под `JsonUtility`: массивы объектов с плоскими полями. Остальное (модель, рост, маршрут) считает `CrowdPlan`; тест `PlanMatchesGodotPeople` уже сверяет это с Godot.
2. Адаптер `Kvartal.Crowd.Unity` (asmdef ссылается на `Kvartal.Crowd` и `Kvartal.Contracts`), папка `Actors/Crowd/Adapter/`:
   - `CrowdDirector : MonoBehaviour`: строит гостей из префабов по `GuestPlan.Variant`, масштаб = `Stature`, подписки через `GameEvents.Subscribe<ShotFired>` (`HearShot`, оси через `UnityAxes.ToCore`) и `HitLanded` (`HearImpact`), `FixedUpdate` зовёт `CrowdSim.Step`; `Update` ставит позу головы и спины через `HeadPose.Compute`.
   - `CrowdGuestView`: ставит таз на стул (`AudienceData.SeatHeight`, `SeatOffsetX`), поворот `ModelYaw`, позу `SeatPose` на кости Humanoid (`GetBoneTransform`, имена костей и Humanoid-карта в `tools/unity-assets/rocketbox.py::build_map`, суставы Rocketbox: `Actors/Bodies/rocketbox-joint-map.json`). Оси Godot → Unity: `UnityAxes`, кватернионы зеркалятся по Z.
   - Гость реализует `IActor` (Kind `civilian`), `ScreamAt` через `Services.Sfx`. Столкновения, падения, споткнувшиеся и смерть делает слой тел `Actors/Bodies`, не этот адаптер.
   - `ActorClipDriver`: `Animator.CrossFadeInFixedTime(UnityName, blend)`, `animator.speed = ClipChoice.Rate`, выбор клипа `ClipSelector.Choose`.
   - Редактор: `ClipControllerBuilder` создаёт AnimatorController с состоянием на каждый `ClipTable.All[i].UnityName` (переходов не нужно, переключает драйвер).
3. Заглушки Unity под адаптер (`unity/Stubs~/UnityEngine`): `Animator` (`CrossFadeInFixedTime`, `speed`, `GetBoneTransform`), `HumanBodyBones`, `Transform.localRotation`; только то, что есть в Unity 6 с той же сигнатурой. Папки адаптера добавить в `Compile Include` у `unity/Stubs~/AdapterCheck/Kvartal.AdapterCheck.csproj`, тесты NUnit с подставным `ICrowdWorld`.
4. Режим «Нива» (прологовые гости, `prologue.people`: `rise`, `leave`, `to_door` в `crowd.json`), `AudienceData.Schedule` уже сверен; адаптер не начат.
5. Проверка на ПК владельца: Humanoid-ретаргет, поза посадки на настоящем скелете, 172 актёра (FPS).

Пересчёт эталона: `sh tools/unity-clips/export_crowd.sh` (Godot 4.6.2, импорт проекта ~25 минут на 4 ядрах, запуск под `timeout`); после этого `dotnet test unity/Kvartal.Crowd.Tests`, `python3 tools/unity-clips/gen_cs.py --check`, `python3 tools/unity-parity/check_parity.py`.
