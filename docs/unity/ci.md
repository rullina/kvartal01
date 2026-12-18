# Unity-CI и сборка Windows (задача U-91)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Workflow: [`.github/workflows/unity.yml`](../../.github/workflows/unity.yml), скрипты: [`tools/unity-ci/`](../../tools/unity-ci/). Godot-CI (`ci.yml`, `build.yml`, `shots.yml`) и `dotnet.yml` не тронуты: Godot-путь остаётся, пока владелец не решит иначе.

В [прогоне GitHub Actions](https://github.com/rullina/kvartal01/actions/runs/50187775946/job/154777041908) тег `windows-mono-4.0.0` уже был заменён на `windows-mono-4.0.0`. Новый образ загрузился и запустил Unity 6000.3.30f1, но Licensing Client не нашёл подходящих прав (код 404, отсутствовал токен доступа), и редактор завершился до импорта с `No valid Unity Editor license found`. Сборка Win64 в контейнере пока не подтверждена.

[Запуск GameCI Win64](https://github.com/rullina/kvartal01/actions/runs/50191442855/job/154789678925) дошёл до штатной активации файла и получил `Machine bindings don't match`. Этот `.ulf` привязан к другой машине. На GitHub-hosted раннере для следующей попытки нужно активировать лицензию через учётную запись на самом раннере. Метод сборки GameCI отдельно проверен на Windows, где Unity имеет действующую лицензию.

## Что делает workflow

| Job | Когда | Что |
|---|---|---|
| **Проверка файлов** | каждый PR, push в `main`, ручной запуск | тесты скриптов; `check_repo.py guard`: файл больше 50 МБ (ошибка, больше 25 МБ — предупреждение), `exe/pck/tpz/zip`, `.godot/`, `builds/`, `Library/ Temp/ obj/ bin/` и т. п. внутри `unity/` и Unity-проектов, `.csproj/.sln` Unity-проектов (ошибки); у Unity-проектов `.meta` для каждого файла `Assets/` и нет `.meta` без ассета (пока предупреждения, `--strict-meta` делает их ошибками); `plan`: какие Unity-проекты есть |
| **Unity `<проект>`** | на каждый найденный проект (каталог с `ProjectSettings/ProjectVersion.txt`); на PR только если тронуты `unity/`, `tools/unity*`, сам workflow | лицензия есть? иначе всё пропущено, job зелёный, причина в сводке; батч-импорт; EditMode-тесты (если в проекте есть asmdef с `UnityEngine.TestRunner`); на `main` и по ручному запуску сборка Win64 (если в Build Settings есть сцены); логи и XML как артефакт; zip, артефакт и pre-release |

В rullina/kvartal01 два проекта Unity 6000.3.30f1. Для [общего проекта](first-run.md) `unity/Kvartal01` в Build Settings включена сцена Boot, есть EditMode-тесты. В [пилоте](../../tools/unity203/ROUTE.md) `tools/unity203/Unity` сцены формирует `RunRoute.ps1`, который запускает также проверки плеера. В плане CI у пилота только импорт при наличии лицензии.

## Активация и варианты сборки

- **Unity Personal на Windows.** Вход в Unity Hub активирует лицензию. При необходимости в Hub есть Settings → Licenses → Add license → Get a free personal license. Ручная активация через `.alf` для Personal не поддерживается. Personal доступна в пределах финансового порога $200 000 за последние 12 месяцев. [Unity Hub](https://docs.unity.com/en-us/hub/manage-license) · [Активация Unity 6.3](https://docs.unity.com/en-us/engine/6000.3/manual/get-started/install-and-upgrade/licenses-and-activation/activation-faq) · [Условия Unity Editor](https://unity.com/legal/editor-terms-of-service/software).
- **GameCI в GitHub Actions.** В ручном запуске Unity включите `gameci` и задайте ветку проекта, например `unity/playable-sandbox`. Задание `GameCI Win64` запускает Unity Builder 6.0.1 и GameCI CLI v0.1.83 на GitHub-hosted runner. Оно подготавливает URP, собирает `StandaloneWindows64` и проверяет EXE, UnityPlayer.dll и каталог данных на раннере.
  - С одним `UNITY_LICENSE` Builder выполняет файловую активацию через Licensing Client.
  - Если заданы оба секрета `UNITY_EMAIL` и `UNITY_PASSWORD`, job использует активацию Personal через аккаунт. Для этой проверки предусмотрен отдельный Unity ID с подходящей лицензией. Значения секретов вводит владелец в настройках GitHub Actions.
  - Для подходящей платной подписки GameCI описывает серийную активацию и плавающую лицензию. Unity Build Server требует совместимого платного плана. [Активация GameCI](https://game.ci/docs/github/activation/) · [Builder](https://game.ci/docs/github/builder/) · [Условия Unity Editor](https://unity.com/legal/editor-terms-of-service/software).
- **Локальный Windows-раннер.** На выделенной машине можно вызывать установленный Unity 6000.3.30f1 с модулем Windows Build Support (Mono) напрямую из `FirstRun-Unity.cmd -SandboxCheck`. Процесс раннера должен работать в Windows-сеансе того пользователя, чью лицензию видит Unity Hub. Сначала проверяются ручная команда и нужный для плеера интерактивный сеанс, затем владелец подтверждает регистрацию раннера. Для автоматизации использовать изолированный компьютер и ручной запуск доверенной ревизии из отдельного закрытого репозитория управления сборками. [Рекомендации GitHub для self-hosted runners](https://docs.github.com/en/actions/reference/security/secure-use#hardening-for-self-hosted-runners).
- **Управляемая облачная сборка.** Unity Build Automation поддерживает GitHub и Windows; нужна подписка Unity DevOps. Проверить доступность 6000.3.30f1 и задать путь `unity/Kvartal01` и цель Win64 Mono в Unity Dashboard. [Подключение GitHub](https://docs.unity.com/en-us/build-automation/get-started-with-build-automation/connect-your-version-control-system) · [Настройка сборки](https://docs.unity.com/en-us/build-automation/basic-build-configuration/overview).

Переменная репозитория `UNITY_DOCKER_IMAGE` задаёт полный тег образа для Linux workflow.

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
