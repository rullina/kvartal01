# Unity-CI и сборка Windows (задача U-91)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Workflow: [`.github/workflows/unity.yml`](../../.github/workflows/unity.yml), скрипты: [`tools/unity-ci/`](../../tools/unity-ci/). Godot-CI (`ci.yml`, `build.yml`, `shots.yml`) и `dotnet.yml` не тронуты: Godot-путь остаётся, пока владелец не решит иначе.

**Честно о статусе.** Unity в облаке не запускался (лицензии нет). Проверено: `actionlint` по workflow (0 замечаний), 12 тестов `check_repo.py`, `container.sh` на заглушке Unity (нет лицензии → код 3 и «пропуск», ошибка компиляции, тесты без XML, сборка без exe, чистка вставленного скрипта). **Не проверено:** тег образа Docker, активация лицензии Unity 6.3, настоящий импорт, EditMode-тесты, сборка Win64 в контейнере, запуск exe на Windows, видеокарта, FPS, звук.

## Что делает workflow

| Job | Когда | Что |
|---|---|---|
| **Проверка файлов** | каждый PR, push в `main`, ручной запуск | тесты скриптов; `check_repo.py guard`: файл больше 50 МБ (ошибка, больше 25 МБ — предупреждение), `exe/pck/tpz/zip`, `.godot/`, `builds/`, `Library/ Temp/ obj/ bin/` и т. п. внутри `unity/` и Unity-проектов, `.csproj/.sln` Unity-проектов (ошибки); у Unity-проектов `.meta` для каждого файла `Assets/` и нет `.meta` без ассета (пока предупреждения, `--strict-meta` делает их ошибками); `plan`: какие Unity-проекты есть |
| **Unity `<проект>`** | на каждый найденный проект (каталог с `ProjectSettings/ProjectVersion.txt`); на PR только если тронуты `unity/`, `tools/unity*`, сам workflow | лицензия есть? иначе всё пропущено, job зелёный, причина в сводке; батч-импорт; EditMode-тесты (если в проекте есть asmdef с `UnityEngine.TestRunner`); на `main` и по ручному запуску сборка Win64 (если в Build Settings есть сцены); логи и XML как артефакт; zip, артефакт и pre-release |

В rullina/kvartal01 два проекта Unity 6000.3.30f1. Для [общего проекта](first-run.md) `unity/Kvartal01` в Build Settings включена сцена PlayableSandbox, есть EditMode-тесты. В [пилоте](../../tools/unity203/ROUTE.md) `tools/unity203/Unity` сцены формирует `RunRoute.ps1`, который запускает также проверки плеера. В плане CI у пилота только импорт при наличии лицензии.

## Что должен сделать владелец

Один раз добавить секреты в Settings → Secrets and variables → Actions (я их не создаю и не вижу):

- Вариант A (личная лицензия): `UNITY_LICENSE` — текст файла `.ulf` (ручная активация через `.alf` по инструкции game-ci).
- Вариант B (серийный ключ, Pro/Plus): `UNITY_SERIAL`, `UNITY_EMAIL`, `UNITY_PASSWORD`.
- Необязательно, переменная `UNITY_DOCKER_IMAGE`: образ целиком, если тег по умолчанию не найдётся.

Какой вариант примет Unity 6.3 для личной лицензии, я не проверял (правила лицензирования в Unity 6 менялись). Windows-сборка занимает вторую «посадку» лицензии, при параллельных запусках активация может падать.

## Как работает

- Образ по умолчанию `unityci/editor:ubuntu-<версия из ProjectVersion.txt>-windows-mono-3` ([game-ci](https://github.com/game-ci/docker)): один образ для импорта, тестов и Win64 (Mono; IL2CPP на Linux под Windows не соберётся).
- Скрипты берутся из версии workflow (`.ci/tools/unity-ci`), а не из собираемой ветки, как в `build.yml`.
- Для сборки `container.sh` на время копирует `tools/unity-ci/Editor/KvartalCiBuild.cs` в `<проект>/Assets/Editor` (метод `Kvartal.Ci.CiBuild.BuildWin64`, сцены из Build Settings) и убирает его после. В проект ничего не коммитится.
- Ошибки компиляции и лицензии ловятся по логу (`error CS…`, `No valid Unity Editor license…`), потому что код возврата Unity в batchmode ненадёжен.
- Pre-release: `unity-main-latest` (основной проект `unity/Kvartal01`), для других проектов `unity-<имя>-main-latest`; ручная ветка: `unity-dev-<ветка>` (`-f release=true`). Теги отличаются от Godot `main-latest` и `dev-…`.
- Локально: `UNITY_LICENSE="$(cat Unity_lic.ulf)" sh tools/unity-ci/run.sh import unity/Kvartal01` (режимы `import`, `test`, `build`; из корня репозитория, нужен docker).

## Не сделано (следующие шаги)

- Снимки паритета (U-03) в Unity-CI: нужны мир U-01 и GPU/программный рендер Unity; `tools/unity-parity/Run-Parity.ps1` запускается на Windows.
- PlayMode-тесты и smoke-набор Unity по `docs/unity/test-map.md` (появятся с проектом U-00).
- Сборка IL2CPP и Windows-раннер CI, подпись, установщик.
