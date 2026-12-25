# Kvartal 01 Unity handoff

> Godot commands and source paths refer to the [archive branch](https://github.com/rullina/kvartal01/tree/archive/godot). See [reference checks in Unity](../tests/reference/README.md).

For an isolated fix, choose the affected area in the [project map](../PROJECT.md). Use this guide to continue the migration.

Bring the gameplay experience and suitable assets to Unity. The first playable slice combines the daylight courtyard, walking and driving the Niva. See the [repository](https://github.com/rullina/kvartal01), [courtyard and Niva build and acceptance guide](unity/courtyard-niva-demo.md), [project rules](../AGENTS.md) and [original game reference](https://github.com/rullina/kvartal01/blob/archive/godot/docs/archive/HANDOFF-32.md).

When handing over a team, preserve [all assignments](../AGENTS.md#assigned-work), even before a worker claims them. If blocked, tell the owner and wait for a reassignment decision. Continue independent work.

## Горизонт, 19.12

Текущая цель — Unity-песочница: общий двор, проезд, условная «Школа» со взрослыми тестовыми NPC, Нива с физикой повреждений и свободный выезд. Сюжет после входа в кабинет, эвакуация, громкоговоритель Ярика и сценарный приезд полиции относятся к прежнему сценарию. [Дорожная карта](ROADMAP.md) · [Атлас](map/kvartal01-map.html) · [Замысел](map/ideas.md).

Владелец запустил F1 и заметил скачок позиции бойца после падения. Правка хвата и исправления D2/U-30 вошли в ветку [#160](https://github.com/rullina/kvartal01/pull/160) через [#161](https://github.com/rullina/kvartal01/pull/161) и [#162](https://github.com/rullina/kvartal01/pull/162).

## Where to start

1. Follow [AGENTS.md](../AGENTS.md). Check the [roadmap](ROADMAP.md) when choosing the next stage.
2. Check the [Unity board](unity-board.md) for the stage. For the map, follow the [update procedure](map/UPDATE.md).
3. Use the [migration table](unity/status.md) and [legacy task descriptions](unity/parity-table.md) only to compare with the original. Verify each feature against the branch code and tests. Run `python3 tools/unity-status/build_status.py` to generate the table. Add `--refresh-prs` to update the PR snapshot.
4. Check availability and claim the work in [Atlas Live #203](https://github.com/rullina/kvartal01/issues/203). For earlier assignments, check relevant discussions in [Claude coordination #14](https://github.com/rullina/kvartal01/issues/14), [#58](https://github.com/rullina/kvartal01/issues/58), [#59](https://github.com/rullina/kvartal01/issues/59) and [Gemini streams #79](https://github.com/rullina/kvartal01/issues/79).
5. Start from the assigned base or, if unspecified, fresh `main`. Follow the [branch and PR rules](../AGENTS.md#git) and [update your board entry](agents/work.md#unity-board). If another worker manages the board, give them `BOARD-UPDATE.md`.
6. Recommend a [model and effort](../AGENTS.md#github-tasks) based on the remaining work. The handoff and ZIP may name the previous worker. The owner [names the recipient in the new chat](../AGENTS.md#chat-identity).

## Assets, test rigs and builds

The owner stores and tests assets in [rullina/assets](https://github.com/rullina/assets) and prepares experimental scenes, tests and builds there. Reuse existing materials and results for test rigs where appropriate. Look for builds in [Releases](https://github.com/rullina/assets/releases) and Actions artifacts. See [Physics Lab and its checks](https://github.com/rullina/assets/blob/main/docs/physics-lab.md).

Start with the desired effect. Prepare an [HTML showcase](unity/MASTER-PROMPT.md#present) with a recommendation, embedded examples and a visual comparison of each candidate’s strengths and weaknesses. The owner decides whether to build a test rig after viewing it. See [selection rules](../AGENTS.md#assets).

## Verify the migration

Test logic in `unity/…/Tests~` with .NET 8. [GameCI](unity/ci.md) checks Unity import, EditMode and Win64 builds. It runs the shared demo Player under Wine. Report Windows desktop launch, physical input, FPS and sound only from separate acceptance tests. Use the old Godot vectors to compare mechanics.

## Состояние по направлениям

«Логика» означает чистый C# с тестами, сверенными по векторам Godot. «Адаптер» означает слой MonoBehaviour в Unity, пока не написан или собран только против заглушек UnityEngine (`unity/Stubs~`).

| Направление | Состояние | Проверено | Не проверено | Следующий шаг |
|---|---|---|---|---|
| Каркас и рендер (U-00, U-00c) | `unity/Kvartal01` (Unity 6000.3.30f1, URP по умолчанию), контракты `Kvartal.Contracts`, заглушки, `FirstRun-Unity.cmd` | Roslyn с API Unity компилирует сборки; dotnet-тесты | Импорт и сборка в настоящем Unity, URP против HDRP на RTX 3060 | Запуск `FirstRun-Unity.cmd` на ПК ([first-run.md](unity/first-run.md), [render-bench.md](unity/render-bench.md)); решение URP/HDRP по замеру |
| Кабинет 203 и маршрут (Codex) | Слиты #6 и #9, ручная приёмка Win64 пройдена владельцем (по записи на доске) | TS-01…05 в PhysX на RTX 3060 | Полный маршрут на другом железе | Подключить маршрут к общему проекту ([ROUTE.md](../tools/unity203/ROUTE.md)) |
| Мир: выгрузка и импортёр (U-01, U-20, U-21) | Экспорт из Godot воспроизводим побайтно, импортёр, данные района, математика неба | Godot headless, dotnet | Импорт полной выгрузки в Unity, небо, лучи, кадры | Прогон импорта на полной выгрузке, адаптер района и Volume ([world-importer.md](unity/world-importer.md), [sky-cycle-port.md](unity/sky-cycle-port.md)) |
| Шейдеры (U-20…U-22) | 9 `.gdshader` перенесены в HLSL URP, документ таблицы параметров | dotnet, glslang | Внешний вид, Forward+, FPS | Сравнение кадров U-03 на ПК, SSAO ([env-shaders.md](unity/env-shaders.md)); поток Gemini 2, issue #79 |
| Школа (U-23, U-24, U-25) | Логика разрушения, пожара, дверей и люка; данные PhysX-разрушения | dotnet, векторы Godot | PhysX, время кадра на 260 телах, RayFire | Адаптеры SchoolWall, огня, дверей; замер S1 ([fire-port.md](unity/fire-port.md), [fracture-data.md](unity/fracture-data.md), [doors-port.md](unity/doors-port.md)) |
| Игрок, ядро, HUD (U-10…U-13) | Логика ядра и игрока, адаптер ввода, звук шагов в работе (#87), логика субтитров | dotnet, сверка с `player.gd` | Ощущение движения, русская раскладка, Input System | Адаптеры HUD и камеры, issue [#58](https://github.com/rullina/kvartal01/issues/58), [#59](https://github.com/rullina/kvartal01/issues/59) |
| Оружие и баллистика (U-12, U-40, U-41) | Логика баллистики и оружия; U-41 тело игрока не начата | Godot headless и dotnet совпали до 2e-5 | Unity, прицеливание, слои Raycast | Адаптеры (#59), порт `weapons/body.gd` |
| Люди и ИИ (U-30…U-33) | Логика ИИ, массовки, тел, таблица клипов Rocketbox, таблица суставов | dotnet, векторы Godot | Humanoid-ретаргет, Animator, 172 актёра, регдолл на PhysX | Адаптер массовки и Animator (PR #84 в работе), NavMesh ([navigation.md](unity/navigation.md), [crowd-port.md](unity/crowd-port.md)) |
| Техника (U-50…U-53) | Логика шасси, повреждений Нивы, полиции и вертолётов; U-50 визуал не начат | Цели шасси (0–50 за 5,03 с и др.) совпали на стенде | Jolt против PhysX, колёса, вид | Адаптеры (Rigidbody, NivaRig), порт моделей U-50 |
| Эффекты и звук (U-60, U-70…U-72) | Параметры эффектов, шины звука, DSP машин, вертолёта, погоды | dotnet, сверка с Godot | Слух, AudioMixer, частицы | Адаптеры (ParticleSystem, AudioMixer); слух проверяет владелец |
| Сюжет, Ярик, пролог (U-80…U-83) | Таймлайн, субтитры, Ярик, пролог и свободный въезд; U-83 школьный эпизод и бой не начат | dotnet, реплики слово в слово | Unity, Windows, картинка | Подключение к общей сцене, адаптеры Yarik, U-83 |
| Инфраструктура (U-02, U-03, U-90, U-91) | Конвейер ассетов, паритетный стенд, `status.md`, Unity-CI | Python, actionlint, заглушка Unity | Настоящий прогон CI (нужен секрет лицензии), снимки паритета, Rocketbox-проверки в Unity | Запуск снимков U-03 и Unity-job после секрета |
| Фаза 3, ткань | Данные шторы 203 и интерфейс `IClothProvider` с заглушками | Данные сверены с выгрузкой Godot | Любая настоящая ткань | Пилот шторы после выбора пакета (покупку решает владелец) |

## Decisions and checks for the owner (Boo)

- See [#66](https://github.com/rullina/kvartal01/issues/66) for outstanding decisions and confirmations.
- Run `FirstRun-Unity.cmd` and its `-Bench` mode on PC. Optional `-Publish` puts the report on `unity/first-run-<timestamp>`.
- Confirm or reject URP, decide whether to buy Obi, Magica and RayFire ([estimated at about $332](unity/physics-cloth.md)), and record Yarik’s voice.
- Only the owner assesses [sound by ear, FPS, control feel and appearance](unity/test-map.md).

## Restrictions

Do not change dialogue or story, synthesize Yarik’s voice, disable subtitles or soften his language. Do not add the crowd massacre scene without an owner decision. Never push directly to `main`, force-push to others’ branches or commit files over 50 MB. Leave `tools/unity203/` alone unless the task requires it.
