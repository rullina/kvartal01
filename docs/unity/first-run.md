# Первый запуск Unity-проекта на ПК (U-00c)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Проект: `unity/Kvartal01` (Unity 6000.3.30f1, URP 17.3). **Статус: написано в облаке, Unity там не запускался.** Что именно проверено и что нет, см. внизу.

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

## Что делает

| Шаг | Что | Где результат |
|---|---|---|
| 1 | сведения о ПК и версии, поиск `Unity.exe` нужной версии (Hub, второй диск, `-Editor`, `UNITY_EDITOR`) | отчёт |
| 2 | драйвер слияния Git `UnityYAMLMerge` (для `.unity`, `.prefab`, `.asset`, см. `.gitattributes`) | `git config` |
| 3 | `dotnet test` / `dotnet run` по всем проектам в `unity/` | `dotnet-*.log` |
| 4 | batchmode: разрешение пакетов, компиляция, `ProjectBootstrap.Run` (URP-ассет в `Assets/Kvartal/Rendering`, Linear, D3D12→D3D11, Mono, замер кадра) | `unity-import.log` |
| 5 | EditMode-тесты (`Kvartal.Parity.Tests`, `Kvartal.Bootstrap.Tests`) | `editmode-results.xml` |
| 6 | сборка `unity\Kvartal01\Build\Win64\Kvartal01.exe` (сцена Boot, пока пустая) | `unity-build.log` |
| 7 | (`-Bench`) копия проекта на вариант, сцены замера, плеер, прогон, `BENCH.md` | `bench\` |
| 8 | `REPORT.md` и zip в `unity\Kvartal01\Reports\first-run-<время>\` | Reports/ (в Git не идёт) |
| 9 | (`-Publish`) ветка `unity/first-run-<время>` с отчётом в `docs/unity/reports/` и файлами `.meta`, `packages-lock.json`, ассетами URP | GitHub |

Сбой одного шага не останавливает остальные, кроме зависимых: без успешного импорта тесты и сборка пропускаются. Если импорт упал из-за ошибок компиляции, `REPORT.md` содержит строки `error CS…`. Их достаточно показать Claude: код Unity в облаке не компилировался.

## Что в проекте и зачем

- `Packages/manifest.json`: URP 17.3.0, Input System 1.14.2, Test Framework 1.6.0, uGUI 2.0.0, модули физики, ткани, частиц, `screencapture`. `Kvartal.Story`, `Kvartal.Doors`, `Kvartal.SoundDsp` подключены **локальными пакетами** (`file:../../…`): их исходники общие с dotnet-тестами, в каждой папке лежат `package.json` и `.asmdef`. Версию пакетов 6.7 LTS не подтверждали, поэтому вариант 6.7 в замере отложен.
- `unity/Directory.Build.props`: dotnet складывает `obj` и `bin` в `unity/.dotnet-obj` (Unity пропускает папки с точкой). Без этого `obj/*.AssemblyInfo.cs` внутри локального пакета ломает компиляцию Unity.
- `ProjectSettings/`: версия, `TagManager.asset` (слои `Kvartal.*` по `docs/unity/layers.md`: слой Unity = слой Godot + 7), список сцен. Остальные файлы Unity создаёт сам при первом открытии.
- Физика: матрица столкновений слоёв применяется кодом `Kvartal.Bootstrap.PhysicsSetup` при старте (не зависит от сохранённого `DynamicsManager.asset`). Когда `Kvartal.Contracts` (#37) будет в `main`, пары берутся оттуда.
- asmdef: `Kvartal.Core.Ballistics` (с движком: в папке `UnityBulletWorld.cs`) и `Kvartal.Weapons` добавлены; у остальных модулей были. Перекрёстные ссылки по `using Kvartal.*` проверены скриптом: недостающих нет.
- `.meta`: `python3 tools/unity-project/gen_meta.py` создаёт недостающие `.meta` с постоянным GUID (md5 пути). Запускать после добавления новых файлов (или оставить Unity: он создаст свои).
- `Assets/Kvartal/Input/Kvartal.inputactions`: действия по **физическим** клавишам (`<Keyboard>/w`), работают в русской раскладке. Перепривязка из меню (Settings.Keys) через `ApplyBindingOverride` пока не сделана.
- Правило `.gitignore`: `Library`, `Temp`, `Reports`, `Build`, `*.csproj` в корне проекта и т. д. не коммитятся. `packages-lock.json` коммитить нужно (первый запуск его создаст).

## Что проверено, что нет

Проверено в облаке: C#-код каркаса и замера (`Bench/Runtime`, `Bench/Editor`, `Bootstrap`) компилируется против настоящего API UnityEngine 2021.3 из NuGet и заглушек UnityEditor (`tools/unity-project/compile-check`, `dotnet build`); единственные ошибки — 4 обращения к `FrameTiming.cpuMainThreadFrameTime/cpuRenderThreadFrameTime`, которых нет в 2021.3, но есть в Unity 6 (сверено с документацией 6000.3). Заглушки UnityEditor отражают наши предположения, а не настоящий редактор. Все `.json`, `.asmdef`, `.inputactions` разбираются; `dotnet test unity/Kvartal.Doors.Tests` проходит после переноса `obj`; `gen_meta.py --check` чист; поток `First-Run.ps1` прогнан под PowerShell 7 на Linux с подставным «редактором» (шаги, разбор логов и XML, отчёт). **Не проверено:** компиляция C# настоящим Unity 6 (имена и сигнатуры `UnityEditor`, тесты каркаса `Kvartal.Bootstrap.Tests`), разбор вручную написанных `TagManager.asset`, `EditorBuildSettings.asset`, `Boot.unity`, разрешение пакетов, локальные пакеты `file:`, создание URP-ассета через рефлексию, Windows PowerShell 5.1, сборка Win64, любые цифры производительности.

## Если что-то упало

- «No valid Unity Editor license»: откройте Unity Hub, войдите и активируйте лицензию Personal, затем повторите.
- Ошибки пакетов: проверьте интернет и Unity Hub; в отчёте строка `resolving packages`.
- Ошибки `error CS…` в коде Kvartal: это наша недоработка, пришлите `REPORT.md` или запустите с `-Publish`.
- Ошибка про `obj` внутри `unity/Kvartal.*`: удалите папки `obj` и `bin` в `unity\Kvartal.Story`, `Kvartal.Doors`, `Kvartal.SoundDsp` (остались от старых запусков dotnet) и повторите.
