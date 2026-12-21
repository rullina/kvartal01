# Unity CI и сборка Windows

В [rullina/kvartal01](https://github.com/rullina/kvartal01) сборкой управляет [Unity](../../.github/workflows/unity.yml). [Список запусков в GitHub Actions](https://github.com/rullina/kvartal01/actions/workflows/unity.yml).

## Сборка для своего ПК

Для первой общей демки используйте [инструкцию двора и Нивы](courtyard-niva-demo.md). Она описывает локальную сборку, проверку SHA и запуск без аргументов. Для скачивания ZIP при ручном запуске включите `save_zip` или `release`.

1. Откройте успешный запуск Unity для нужной ветки и проверьте SHA исходников в сводке. При ручном запуске ветка workflow и ветка игры могут отличаться.
2. Нажмите «Скачать ZIP Win64» в сводке либо выберите артефакт `Kvartal01-unity-<ветка>-<SHA>-win` в разделе Artifacts. Для скачивания войдите в GitHub. Срок хранения — 14 дней.
3. Распакуйте весь ZIP в одну папку и откройте `Kvartal01.exe`. Рядом должны остаться `UnityPlayer.dll`, `Kvartal01_Data` и `MonoBleedingEdge`. В `build.txt` записан результат сборки.

Общая демка начинает игру со сцены `CourtyardNiva`. В прежних ветках плеер берёт первую включённую сцену Build Settings. В стенде `unity/playable-sandbox` доступен собственный режим `Kvartal01.exe -kvSandboxCheck`.

Win64-архив из [запуска #135](https://github.com/rullina/kvartal01/actions/runs/50294052535) собран из `522b829` обычным методом GameCI. В нём одна сцена, `Boot.unity`, с камерой `Main Camera` и направленным светом. Камера смотрит в пустую сцену, поэтому плеер показывает однотонный фон. Для игрового маршрута используйте [сборку `CourtyardNiva` из `main`](courtyard-niva-demo.md), которая вошла в `main` с [PR #160](https://github.com/rullina/kvartal01/pull/160).

## Когда запускается

- Проверки файлов идут для каждого PR, push в main и ручного запуска. Скрипты из [tools/unity-ci](../../tools/unity-ci/) проверяют размер файлов, запрещённые каталоги и метафайлы.
- Для PR из этого репозитория с изменениями в `unity/`, `tools/unity*` или самом workflow, а также для push в main автоматически запускается GameCI. На основном проекте выполняются EditMode и сборка Win64 Mono с URP. XML тестов хранится 7 дней. Для пилота `tools/unity203/Unity` без сцен в Build Settings проверяется импорт. Проекты проходят последовательно.
- Workflow фиксирует SHA на шаге планирования и берёт скрипты CI из версии workflow. Перед загрузкой архива проверяются EXE, библиотеки, данные и успешный результат Unity. GitHub упаковывает каталог один раз. Вспомогательные отладочные каталоги Unity исключены.
- Автоматические проверки не создают релиз. При ручном запуске `save_zip=true` сохраняет плеер в артефактах. Параметр `release=true` включает сохранение и обновляет предварительный релиз `unity-dev-<ветка>`, для main используется `unity-main-latest`. В отдельном workflow [Courtyard](../../.github/workflows/visual-demo.yml) параметр `capture=true` сохраняет плеер и кадры с Windows.

## Ручная сборка

Для старой игровой ветки запускайте актуальный workflow из `main` и указывайте нужную ветку или полный SHA в поле `branch`. Для общей демки в PR #144 используйте её workflow.

```sh
gh workflow run unity.yml -R rullina/kvartal01 --ref main -f branch=unity/first-playable-courtyard-niva -f build=true -f save_zip=true
```

Ключ `gameci=true` запускает только сборку основного проекта. Полный набор включает EditMode и для общей демки проход собранного Win64 через Wine на Linux. Для проверки без сборки используйте `build=false` при выключенном быстром режиме.

## Лицензия

Два запуска [первый](https://github.com/rullina/kvartal01/actions/runs/50192838848) и [повторный](https://github.com/rullina/kvartal01/actions/runs/50193673888) собрали Win64 на `f41bfe8` и вернули лицензию Unity Personal. Тот же способ активации используется в автоматических заданиях GameCI.

- Для Unity Personal нужны секреты GitHub Actions `UNITY_EMAIL` и `UNITY_PASSWORD` для Unity ID с действующей лицензией. Если заданы оба, старый `UNITY_LICENSE` исключается. Для подходящей платной лицензии дополнительно поддерживается `UNITY_SERIAL`.
- Без пары секретов GameCI может использовать `UNITY_LICENSE`. Файл .ulf с другого компьютера на GitHub-hosted runner [отклонён из-за привязки к машине](https://github.com/rullina/kvartal01/actions/runs/50191442855/job/154789678925). Не добавляйте учётные данные или файлы лицензии в репозиторий.
- PR из форков проходят только проверку файлов Unity. Когда данных активации нет, PR получает сообщение о пропуске, а запуск на main или вручную завершается ошибкой. Запускайте сборки с секретами только для доверенного кода.
- Закреплены Unity Builder 6.0.1, Test Runner 4.4.1 и GameCI CLI v0.1.83. По умолчанию используется `unityci/editor:ubuntu-<версия>-windows-mono-4.0.0`. Переменная `UNITY_DOCKER_IMAGE` переопределяет образ. [Активация GameCI](https://game.ci/docs/github/activation/) · [Unity Personal](https://docs.unity.com/en-us/hub/manage-license).

Для локальной диагностики Docker с подходящим .ulf или серийной активацией остаётся `sh tools/unity-ci/run.sh import unity/Kvartal01`. Для приёмки управления на нативной Windows и оценки звука и FPS используйте проверку на ПК.

Для PR, которые меняют `Assets/Kvartal/CharacterReactionDemo/`, GameCI добавляет [стенд манекена](character-reaction.md) второй сценой плеера и после прогона маршрута запускает `-kvReactionCheck` через Wine. Плеер, кадры и журнал используются на раннере. Результат и SHA сборки видны в сводке задания Unity.
