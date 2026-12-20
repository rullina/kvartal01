# Первый запуск Unity-проекта на ПК (U-00c)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Проект: `unity/Kvartal01` (Unity 6000.3.30f1, URP 17.3). `FirstRun-Unity.cmd` собирает Win64 со всеми включёнными сценами из Build Settings. В текущих настройках `Boot` идёт первой, `CharacterReactionDemo` — второй. Для играбельной сцены `CourtyardNiva` используй [отдельную инструкцию сборки двора и Нивы](courtyard-niva-demo.md#сборка-и-проверка). Для игрового маршрута до кабинета 203 есть [отдельный проект и команда проверки](../../tools/unity203/ROUTE.md).

## Одна команда

Нужны: Unity Hub с редактором **6000.3.30f1** (модуль Windows Build Support, Mono) и вход в Hub с лицензией; по желанию .NET SDK 8 (тогда прогонятся ещё и dotnet-тесты логики).

```
git pull
FirstRun-Unity.cmd                  (двойной щелчок или из консоли в корне репозитория)
FirstRun-Unity.cmd -Bench           (+ замер URP против HDRP, см. render-bench.md)
FirstRun-Unity.cmd -Publish         (+ отправить отчёт и файлы, созданные Unity, в ветку GitHub)
FirstRun-Unity.cmd -CheckOnly       (только проверить окружение)
```

То же без cmd: `powershell -ExecutionPolicy Bypass -File tools\unity-project\First-Run.ps1 [ключи]`. Другие ключи: `-Editor "путь\Unity.exe"`, `-SkipDotnet`, `-SkipUnityTests`, `-SkipBuild`, `-BenchSeconds 60`, `-BenchRes 1920x1080,2560x1440`, `-BenchApis d3d12,d3d11`.

### RayFire 2

Закрой редактор, если `unity/Kvartal01` в нём открыт. Чтобы установить пакет владельца и проверить импорт проекта без сборки, запусти из корня репозитория:

```bat
FirstRun-Unity.cmd -RayFirePackage "C:\путь\RayFire.2.v2.13.14.Sep.2026.unitypackage" -SkipDotnet -SkipBuild
```

Команда импортирует пакет в `Assets/RayFire`, затем запускает обычную проверку компиляции и EditMode-тесты. Лог импорта пакета — `unity-rayfire.log` в каталоге локального отчёта. `Assets/RayFire/` и `Assets/RayFire.meta` исключены из Git. Для `-Publish` используйте отдельную рабочую копию без локального RayFire.

## Что делает

| Шаг | Что | Где результат |
|---|---|---|
| 1 | сведения о ПК и версии, поиск `Unity.exe` нужной версии (Hub, второй диск, `-Editor`, `UNITY_EDITOR`) | отчёт |
| 2 | драйвер слияния Git `UnityYAMLMerge` (для `.unity`, `.prefab`, `.asset`, см. `.gitattributes`) | `git config` |
| 3 | `dotnet test` / `dotnet run` по всем проектам в `unity/` | `dotnet-*.log` |
| 4 | batchmode: разрешение пакетов, компиляция, `ProjectBootstrap.Run` (URP-ассет в `Assets/Kvartal/Rendering`, Linear, D3D12→D3D11, Mono, замер кадра) | `unity-import.log` |
| 5 | EditMode-тесты (`Kvartal.Parity.Tests`, `Kvartal.Bootstrap.Tests`, `Kvartal.Story.FreeRoam.Tests`) | `editmode-results.xml` |
| 6 | сборка `unity\Kvartal01\Build\Win64\Kvartal01.exe` (включённые сцены из Build Settings; стартует первая) | `unity-build.log` |
| 7 | (`-Bench`) копия проекта на вариант, сцены замера, плеер, прогон, `BENCH.md` | `bench\` |
| 8 | `REPORT.md` и zip в `unity\Kvartal01\Reports\first-run-<время>\` | Reports/ (в Git не идёт) |
| 9 | (`-Publish`) ветка `unity/first-run-<время>` с отчётом в `docs/unity/reports/` и файлами `.meta`, `packages-lock.json`, ассетами URP | GitHub |

Сбой одного шага не останавливает остальные, кроме зависимых: без успешного импорта тесты и сборка пропускаются. Если импорт упал из-за ошибок компиляции, `REPORT.md` содержит строки `error CS…`. Если хотя бы один шаг получил `FAIL`, скрипт завершится с кодом 1 после записи отчёта. Для успеха EditMode редактор должен вернуть код 0 и XML хотя бы с одним прошедшим тестом и без упавших тестов.

## Что в проекте и зачем

- `Packages/manifest.json`: URP 17.3.0, Input System 1.14.2, Test Framework 1.6.0, uGUI 2.0.0, модули физики, ткани, частиц, `screencapture`. `Kvartal.Story`, `Kvartal.Doors`, `Kvartal.SoundDsp` подключены **локальными пакетами** (`file:../../…`): их исходники общие с dotnet-тестами, в каждой папке лежат `package.json` и `.asmdef`. Версию пакетов 6.7 LTS не подтверждали, поэтому вариант 6.7 в замере отложен.
- `unity/Directory.Build.props`: dotnet складывает `obj` и `bin` в `unity/.dotnet-obj` (Unity пропускает папки с точкой). Без этого `obj/*.AssemblyInfo.cs` внутри локального пакета ломает компиляцию Unity.
- `ProjectSettings/`: версия, `TagManager.asset` (слои `Kvartal.*` по `docs/unity/layers.md`: слой Unity = слой Godot + 7), список сцен. Остальные файлы Unity создаёт сам при первом открытии.
- Физика: матрица столкновений слоёв применяется кодом `Kvartal.Bootstrap.PhysicsSetup` при старте (не зависит от сохранённого `DynamicsManager.asset`). Список пар пока продублирован в `PhysicsSetup` и `Kvartal.Contracts.LayerMatrix`.
- asmdef: `Kvartal.Core.Ballistics` (с движком: в папке `UnityBulletWorld.cs`) и `Kvartal.Weapons` добавлены; `Kvartal.Contracts` разрешает ссылки на UnityEngine для преобразования `Vector3` в `UnityAxes.cs`. В тестах чистой логики этот файл исключён условием компиляции.
- `.meta`: `python3 tools/unity-project/gen_meta.py` создаёт недостающие `.meta` с постоянным GUID (md5 пути). Запускать после добавления новых файлов. Генератор сохраняет существующие GUID. Для `.inputactions` он указывает импортёр Input System 1.14.2.
- `Assets/Kvartal/Input/Kvartal.inputactions`: действия по **физическим** клавишам (`<Keyboard>/w`), работают в русской раскладке. Перепривязка из меню (Settings.Keys) через `ApplyBindingOverride` пока не сделана.
- Правило `.gitignore`: `Library`, `Temp`, `Reports`, `Build`, `*.csproj` в корне проекта и т. д. не коммитятся. `packages-lock.json` коммитить нужно (первый запуск его создаст).

## Что проверено, что нет

В Linux код проекта скомпилирован Roslyn с управляемыми библиотеками Unity 6000.3.30f1, Input System 1.14.2 и NUnit из com.unity.ext.nunit 2.0.5. Проверены ссылки asmdef, манифесты, YAML сцены Boot и настроек, уникальность GUID и полнота `.meta`. PowerShell 7 с имитацией редактора различил успешный прогон, ошибку импорта, ненулевой код Unity и полностью пропущенные тесты. Старый вспомогательный `compile-check` с API 2021.3 не знает полей FrameTiming из Unity 6.

Импорт в самом Unity, разрешение пакетов, назначение URP, выполнение EditMode, Windows PowerShell 5.1, сборка и запуск Win64, замеры URP/HDRP и звук пока не проверены.

## Если что-то упало

- «No valid Unity Editor license»: откройте Unity Hub, войдите и активируйте лицензию Personal, затем повторите.
- Ошибки пакетов: проверьте интернет и Unity Hub; в отчёте строка `resolving packages`.
- Ошибки `error CS…` в коде Kvartal: это наша недоработка, пришлите `REPORT.md` или запустите с `-Publish`.
- Ошибка про `obj` внутри `unity/Kvartal.*`: удалите папки `obj` и `bin` в `unity\Kvartal.Story`, `Kvartal.Doors`, `Kvartal.SoundDsp` (остались от старых запусков dotnet) и повторите.
