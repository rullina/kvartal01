# Вход для любой модели: Квартал 01 и перенос на Unity

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Состояние на 17 декабря 2026. Здесь только состояние и порядок работы, подробности по ссылкам. Правила проекта: [AGENTS.md](../AGENTS.md). Устройство Godot-игры (эталон, сборка 32): [HANDOFF.md](../HANDOFF.md).

## Горизонт, 19.12

Текущая цель — Unity-песочница: общий двор, проезд, условная «Школа» со взрослыми тестовыми NPC, Нива с физикой повреждений и свободный выезд. Сюжет после входа в кабинет, эвакуация, громкоговоритель Ярика и сценарный приезд полиции относятся к прежнему сценарию. [Дорожная карта](ROADMAP.md) · [Атлас](map/kvartal01-map.html) · [Замысел](map/ideas.md).

Владелец запустил F1 и заметил скачок позиции бойца после падения. Правка хвата и исправления D2/U-30 вошли в ветку [#160](https://github.com/rullina/kvartal01/pull/160) через [#161](https://github.com/rullina/kvartal01/pull/161) и [#162](https://github.com/rullina/kvartal01/pull/162).

## С чего начать

1. Прочитай [AGENTS.md](../AGENTS.md) и этот файл, затем [docs/ROADMAP.md](ROADMAP.md).
2. Актуальная таблица «задача → Godot → Unity → проверено / не проверено»: [docs/unity/status.md](unity/status.md). Её собирает скрипт `python3 tools/unity-status/build_status.py` (`--refresh-prs` обновляет снимок PR). Интерактивные доска и карта: [docs/unity-board.md](unity-board.md), [docs/map/UPDATE.md](map/UPDATE.md).
3. Список задач и границы файлов: [docs/unity/parity-table.md](unity/parity-table.md) (раздел 7).
4. Открытые задачи для передачи: issue [#14](https://github.com/rullina/kvartal01/issues/14) (журнал), [#58](https://github.com/rullina/kvartal01/issues/58), [#59](https://github.com/rullina/kvartal01/issues/59), [#79](https://github.com/rullina/kvartal01/issues/79) (потоки Gemini).
5. Перед стартом оставь комментарий в нужном issue, возьми свежий `main`, ветка `unity/<тема>`, один PR на задачу. После работы обнови свою запись в `docs/unity-board.html` и пересобери `status.md`.

## Ассеты, тестовые стенды и сборки

В `rullina/assets` владелец хранит и испытывает ассеты, готовит экспериментальные сцены, тесты и сборки с ассетами. При подборе материалов или подготовке похожего стенда проверь, можно ли взять готовое для «Квартала 01». Опубликованные сборки ищи в Releases и артефактах Actions. Уже есть описание физического полигона с результатами проверок. [Assets](https://github.com/rullina/assets) · [Releases](https://github.com/rullina/assets/releases) · [Физический полигон](https://github.com/rullina/assets/blob/main/docs/physics-lab.md)

## Как проверять без Unity

Unity в облаке не запускается (лицензии нет). Проверка идёт на dotnet 8 (`unity/…/Tests~`, шаги в `.github/workflows/dotnet.yml`), Godot 4.6.2 headless (`tests/*_vectors.gd`, `tests/vectors/`) и Python. Всё, что требует Unity, Windows, RTX 3060, FPS или слуха, по умолчанию **не проверено**: так и писать.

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

## Что ждёт владельца (Boo)

- Issue [#66](https://github.com/rullina/kvartal01/issues/66): решения и подтверждения.
- Запуск `FirstRun-Unity.cmd` (и `-Bench`) на ПК, по желанию `-Publish`: отчёт ляжет в ветку `unity/first-run-<время>`.
- Секрет лицензии Unity для CI (`UNITY_LICENSE`) владелец уже добавил, повторно просить не нужно. CI его видит, но Personal `.ulf` с Windows на Linux-раннере отвергается (`No valid Unity Editor license found`); исправление образа в ветке `unity/ci-gameci-4`, возможно понадобится другая активация ([ci.md](unity/ci.md)).
- Решения: подтвердить или отменить URP, покупать ли Obi, Magica, RayFire (около 332 долларов по оценке, [physics-cloth.md](unity/physics-cloth.md)), записать голос Ярика.
- Слух, FPS, ощущение управления, внешний вид: проверяет только владелец ([test-map.md](unity/test-map.md)).

## Чего не делать

Не менять реплики и сюжет, не заменять голос Ярика синтетикой, не отключать субтитры, не смягчать резкость Ярика; не добавлять сцену расправы над толпой без решения владельца. Не пушить в `main` напрямую, не форс-пушить в чужие ветки, не трогать `tools/unity203/` без причины, не коммитить файлы больше 50 МБ.
