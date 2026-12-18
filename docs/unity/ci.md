# Unity CI и сборка Windows

В [rullina/kvartal01](https://github.com/rullina/kvartal01) сборкой управляет [Unity](../../.github/workflows/unity.yml). [Список запусков в GitHub Actions](https://github.com/rullina/kvartal01/actions/workflows/unity.yml).

## Скачать игру

1. Откройте успешный запуск Unity для нужной ветки и проверьте SHA исходников в сводке. При ручном запуске ветка workflow и ветка игры могут отличаться.
2. Нажмите «Скачать ZIP Win64» в сводке либо выберите артефакт `Kvartal01-unity-<ветка>-<SHA>-win` в разделе Artifacts. Для скачивания войдите в GitHub. Срок хранения — 14 дней.
3. Распакуйте весь ZIP в одну папку и откройте `Kvartal01.exe`. Рядом должны остаться `UnityPlayer.dll`, `Kvartal01_Data` и `MonoBleedingEdge`. В `build.txt` записан результат сборки.

Игра запускается с первой включённой сцены Build Settings выбранной ветки. Для двора нужна ветка `unity/playable-sandbox`. В ней поддерживается `Kvartal01.exe -kvSandboxCheck`. Проверка в EXE выполняется на Windows отдельно от CI.

## Когда запускается

- Проверки файлов идут для каждого PR, push в main и ручного запуска. Скрипты из [tools/unity-ci](../../tools/unity-ci/) проверяют размер файлов, запрещённые каталоги и метафайлы.
- Для PR из этого репозитория с изменениями в `unity/`, `tools/unity*` или самом workflow, а также для push в main автоматически запускается GameCI. На основном проекте выполняются EditMode и сборка Win64 Mono с URP. XML тестов хранится 7 дней. Для пилота `tools/unity203/Unity` без сцен в Build Settings проверяется импорт. Проекты проходят последовательно.
- Workflow фиксирует SHA на шаге планирования и берёт скрипты CI из версии workflow. Перед загрузкой архива проверяются EXE, библиотеки, данные и успешный результат Unity. GitHub упаковывает каталог один раз. Вспомогательные отладочные каталоги Unity исключены.
- При push в main для основного проекта обновляется предварительный релиз `unity-main-latest`. В PR опубликован только артефакт Actions. Для ручного запуска предварительный релиз выключен по умолчанию. С ключом `release=true` используется тег `unity-dev-<ветка>` или `unity-main-latest` для main.

## Ручная сборка

В Actions → Unity → Run workflow выберите ветку с нужной версией workflow. В поле `branch` укажите ветку игры. До слияния #117 используйте `--ref unity/ci-activation-docs`, после слияния — `--ref main`.

```sh
gh workflow run unity.yml --ref unity/ci-activation-docs -f branch=unity/playable-sandbox -f gameci=true -f build=true -f release=false
```

Ключ `gameci=true` оставлен для быстрого запуска только основного проекта без тестов. Без него запускается полный набор. Для проверки без сборки используйте `build=false` при выключенном быстром режиме. Сборка для своего ПК описана в [first-run.md](first-run.md).

## Лицензия

Два запуска [первый](https://github.com/rullina/kvartal01/actions/runs/50192838848) и [повторный](https://github.com/rullina/kvartal01/actions/runs/50193673888) собрали Win64 на `f41bfe8` и вернули лицензию Unity Personal. Тот же способ активации используется в автоматических заданиях GameCI.

- Для Unity Personal нужны секреты GitHub Actions `UNITY_EMAIL` и `UNITY_PASSWORD` для Unity ID с действующей лицензией. Если заданы оба, старый `UNITY_LICENSE` исключается. Для подходящей платной лицензии дополнительно поддерживается `UNITY_SERIAL`.
- Без пары секретов GameCI может использовать `UNITY_LICENSE`. Файл .ulf с другого компьютера на GitHub-hosted runner [отклонён из-за привязки к машине](https://github.com/rullina/kvartal01/actions/runs/50191442855/job/154789678925). Не добавляйте учётные данные или файлы лицензии в репозиторий.
- PR из форков проходят только проверку файлов Unity. Когда данных активации нет, PR получает сообщение о пропуске, а запуск на main или вручную завершается ошибкой. Запускайте сборки с секретами только для доверенного кода.
- Закреплены Unity Builder 6.0.1, Test Runner 4.4.1 и GameCI CLI v0.1.83. По умолчанию используется `unityci/editor:ubuntu-<версия>-windows-mono-4.0.0`. Переменная `UNITY_DOCKER_IMAGE` переопределяет образ. [Активация GameCI](https://game.ci/docs/github/activation/) · [Unity Personal](https://docs.unity.com/en-us/hub/manage-license).

Для локальной диагностики Docker с подходящим .ulf или серийной активацией остаётся `sh tools/unity-ci/run.sh import unity/Kvartal01`. Для PR из rullina/kvartal01, которые меняют `Assets/Kvartal/CharacterReactionDemo/`, после сборки отдельное задание запускает [стенд манекена](character-reaction.md) на Windows Server 2022 с программным D3D11 WARP. Артефакт `reaction-<SHA>` содержит кадры и диагностику, хранится 14 дней. Общего прогона PlayMode, проверки звука, замера FPS на видеокарте и подписи EXE в workflow нет.
