# Unity-CI и сборка Windows (задача U-91)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Workflow: [`.github/workflows/unity.yml`](../../.github/workflows/unity.yml), скрипты: [`tools/unity-ci/`](../../tools/unity-ci/). Godot-CI (`ci.yml`, `build.yml`, `shots.yml`) и `dotnet.yml` не тронуты: Godot-путь остаётся, пока владелец не решит иначе.

В [прогоне на GitHub Actions](https://github.com/rullina/kvartal01/actions/runs/50158074827) оба задания загрузили образ GameCI 4.0.0 и запустили Unity 6000.3.30f1. Редактор отклонил переданный с Windows файл Personal `.ulf` (`No valid Unity Editor license found`) и завершился до импорта. Проверка файлов и 12 тестов `check_repo.py` прошли. Импорт, EditMode и сборка Win64 в контейнере остаются открытыми.

## Что делает workflow

| Job | Когда | Что |
|---|---|---|
| **Проверка файлов** | каждый PR, push в `main`, ручной запуск | тесты скриптов; `check_repo.py guard`: файл больше 50 МБ (ошибка, больше 25 МБ — предупреждение), `exe/pck/tpz/zip`, `.godot/`, `builds/`, `Library/ Temp/ obj/ bin/` и т. п. внутри `unity/` и Unity-проектов, `.csproj/.sln` Unity-проектов (ошибки); у Unity-проектов `.meta` для каждого файла `Assets/` и нет `.meta` без ассета (пока предупреждения, `--strict-meta` делает их ошибками); `plan`: какие Unity-проекты есть |
| **Unity `<проект>`** | на каждый найденный проект (каталог с `ProjectSettings/ProjectVersion.txt`); на PR только если тронуты `unity/`, `tools/unity*`, сам workflow | лицензия есть? иначе всё пропущено, job зелёный, причина в сводке; батч-импорт; EditMode-тесты (если в проекте есть asmdef с `UnityEngine.TestRunner`); на `main` и по ручному запуску сборка Win64 (если в Build Settings есть сцены); логи и XML как артефакт; zip, артефакт и pre-release |

В rullina/kvartal01 два проекта Unity 6000.3.30f1. Для [общего проекта](first-run.md) `unity/Kvartal01` в Build Settings включена сцена Boot, есть EditMode-тесты. В [пилоте](../../tools/unity203/ROUTE.md) `tools/unity203/Unity` сцены формирует `RunRoute.ps1`, который запускает также проверки плеера. В плане CI у пилота только импорт при наличии лицензии.

## Что должен сделать владелец

Один раз добавить секреты в Settings → Secrets and variables → Actions (я их не создаю и не вижу):

- Вариант A (файловая активация): `UNITY_LICENSE` — содержимое `.ulf`, действительного для редактора на раннере. Unity 6.3 отклонила проверенный Windows Personal `.ulf`. Для локального запуска с Personal используется Unity Hub ([методы активации Unity 6.3](https://docs.unity3d.com/6000.3/Documentation/Manual/ManualActivationGuide.html)).
- Вариант B (серийный ключ, Pro/Plus): `UNITY_SERIAL`, `UNITY_EMAIL`, `UNITY_PASSWORD`.
- Необязательно, переменная `UNITY_DOCKER_IMAGE`: образ целиком, если тег по умолчанию не найдётся.

Для проверки на Windows с уже активированной через Hub лицензией используется [`FirstRun-Unity.cmd`](first-run.md). Настройка облачной активации Personal требует отдельной проверки.

## Как работает

- Образ по умолчанию `unityci/editor:ubuntu-<версия из ProjectVersion.txt>-windows-mono-4.0.0` ([game-ci](https://github.com/game-ci/docker)): один образ для импорта, тестов и Win64 (Mono; IL2CPP на Linux под Windows не соберётся).
- Скрипты берутся из версии workflow (`.ci/tools/unity-ci`), а не из собираемой ветки, как в `build.yml`.
- Для сборки `container.sh` на время копирует `tools/unity-ci/Editor/KvartalCiBuild.cs` в `<проект>/Assets/Editor` (метод `Kvartal.Ci.CiBuild.BuildWin64`, сцены из Build Settings) и убирает его после. В проект ничего не коммитится.
- Ошибки компиляции и лицензии ловятся по логу (`error CS…`, `No valid Unity Editor license…`), потому что код возврата Unity в batchmode ненадёжен.
- Pre-release: `unity-main-latest` (основной проект `unity/Kvartal01`), для других проектов `unity-<имя>-main-latest`; ручная ветка: `unity-dev-<ветка>` (`-f release=true`). Теги отличаются от Godot `main-latest` и `dev-…`.
- Локально: `UNITY_LICENSE="$(cat Unity_lic.ulf)" sh tools/unity-ci/run.sh import unity/Kvartal01` (режимы `import`, `test`, `build`; из корня репозитория, нужен docker).

## Не сделано (следующие шаги)

- Снимки паритета (U-03) в Unity-CI: нужны мир U-01 и GPU/программный рендер Unity; `tools/unity-parity/Run-Parity.ps1` запускается на Windows.
- PlayMode-тесты и smoke-набор Unity по `docs/unity/test-map.md` (появятся с проектом U-00).
- Сборка IL2CPP и Windows-раннер CI, подпись, установщик.
