# Навыки для настольного ПК

[Выбор по задаче](../../AGENTS.md#выбор-навыка) · [Файлы навыков](../../.agents/skills/)

Открывай корень репозитория в Codex. Установка всего каталога в личный профиль не требуется. При работе по ссылке без клона прочитай только нужный SKILL.md и необходимые ему файлы. Если нужный инструмент уже выполнил проверку на этой версии, не запускай второй инструмент ради названия навыка.

## Unity

В основном проекте закреплён пакет com.unity.pipeline 1.2.0. Нужны редактор из ProjectVersion.txt и [Unity CLI](../../.agents/skills/unity-cli/SKILL.md). Открой именно этот проект и дождись импорта. Из корня репозитория в PowerShell проверь связь.

~~~powershell
$env:UNITY_PROJECT_PATH = (Resolve-Path unity/Kvartal01).Path
unity pipeline editors --json
unity command editor status
unity command console status
~~~

Сверь путь, версию, отсутствие Safe Mode и готовность редактора. При ошибках смотри сообщения консоли. Не переключай чужие сцены, не закрывай чужой редактор и не сохраняй чужие правки. Для чистого импорта нужен короткий путь к репозиторию и каталог assets/characters в корне. Указывай, что проверил в редакторе и что требует личной оценки игрока.

## Страницы и CI

Для браузера сначала используй имеющийся тест. При необходимости в Windows проверь playwright-cli.cmd --version и используй Chrome. Для локальной страницы при запрете file URL подними временный сервер на 127.0.0.1 только с тестируемыми файлами. Останови сервер после проверки. Для диагностики Actions нужны gh и доступ к репозиторию.

## Происхождение

- [Unity Technologies](https://github.com/Unity-Technologies/skills/tree/e1193de643289528359b5a59369f51e9ec9e2db5/skills) — unity-pipeline, unity-cli, analyze-profiler-captures, fix-3d-physics-collisions. Для CLI оставлена короткая инструкция со ссылкой на полный справочник, версия редактора перенесена в metadata для совместимости с Codex. В папках сохранено уведомление Unity Companion License.
- [Superpowers](https://github.com/obra/superpowers/tree/522986dabe61efd8bee711a6ffe30df679cf6195/skills/systematic-debugging) — systematic-debugging, MIT.
- [OpenAI](https://github.com/openai/skills/tree/49f948faa9258a0c61caceaf225e179651397431/skills/.curated) — playwright и gh-fix-ci, Apache 2.0. В playwright добавлен способ запуска для Windows. Сохранены уведомления. При переносе текстов нормализованы пробелы в конце строк.
