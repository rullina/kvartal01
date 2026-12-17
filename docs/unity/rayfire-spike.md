# Проба RayFire 2 на стене и окне школы (U-23c)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Задача [#109](https://github.com/rullina/kvartal01/issues/109), PR [#111](https://github.com/rullina/kvartal01/pull/111). Это замер S1 из [physics-cloth.md](physics-cloth.md): наша нарезка против RayFire 2 v2.13 (Asset Store id 342492). Решение, брать ли RayFire, остаётся за владельцем после прогона.

**Статус: проба собрана и запущена на ПК в Unity 6000.3.30f1. В отчёте первого успешного запуска плеера у RayFire ноль осколков. Исправлены прогрев, учёт обломков и критерий успеха.**

## Как запустить на ПК

```
git fetch origin
git switch unity/rayfire-spike
git pull --ff-only
FirstRun-Unity.cmd -RayFire "D:\путь\RayFire 2 v2.13 (14 Sep 2026).unitypackage" -SkipUnityTests -SkipBuild -Publish
```

Вместо пути можно `-RayFire auto` (скрипт ищет файл в `%APPDATA%\Unity\Asset Store-5.x` и в «Загрузках») или папку с пакетом. Дополнительно: `-SpikeRuns 3` (число повторов), `-SpikeFrames 300` (кадров окна замера), `-BenchRes 1920x1080`, `-BenchApis d3d12`.

Что делает скрипт (раздел 7б в `tools/unity-project/First-Run.ps1`):

1. Копирует `unity/Kvartal01` в `unity/Kvartal01.RayFireSpike` (рядом, чтобы работали пакеты `file:../../Kvartal.*`). Каталог в `.gitignore`.
2. Импортирует `.unitypackage` через `-importPackage` только в копию. Повторно не импортирует тот же файл (метка `rayfire-imported.txt`).
3. В Unity 6 скрипт обновляет типы `PhysicMaterial` и `PhysicMaterialCombine` в локальной копии пакета, включая ранее импортированную. Импорт и включение символа запускаются с `-accept-apiupdate`. `FractureSpikeSetup.EnableRayFire` ставит `KVARTAL_RAYFIRE` для Standalone, если пакет на месте.
4. `FractureSpikeSetup.PrepareData` кладёт `materials.json`, `glass.json`, `furniture.json` в `StreamingAssets/FractureData` копии, затем `ProjectBootstrap.Run` (URP, сцена Boot в сборке).
5. Собирает Development Build `spike.exe` (так виден счётчик `Physics.Simulate`).
6. Запускает его `-SpikeRuns` раз: `-kvFractureSpike -kvSpikeProviders own,rayfire`. На каждую пару поставщик × сценарий пишет JSON и CSV кадров.
7. Собирает таблицу `RAYFIRE.md` (строка медианного по p95 прогона) и вставляет её в `REPORT.md`. Прогон засчитывается, если все его сценарии завершились без ошибок. С `-Publish` скрипт отправляет отчёт, JSON, CSV и выдержки из логов Unity в ветку `unity/first-run-*`.

Локальные отчёты лежат в `unity\Kvartal01\Reports\first-run-<время>`. Если публикация завершилась ошибкой, в консоли будет указано, на каком шаге произошёл сбой. Отчёт и архив доступны в том же каталоге.

### Как увидеть разрушение

После сборки обновлённой пробы запусти `RayFire-Watch.cmd` в корне `rullina/kvartal01`. В отдельном окне последовательно откроются два сценария со стеной и один с окном. На экране показано число активных обломков. Окно автоматически закроется после третьего сценария. Режим просмотра работает при цели 60 FPS и не записывает результаты замера.

Основной проект и Git пакет не видят. Файл `.unitypackage` не коммитится (правило AGENTS.md про платные паки), в `.gitignore` добавлены `*.unitypackage`, `Assets/RayFire`, копия проекта.

## Сцены и сценарии

Одна стена 5 × 3 × 0,4 м (при ячейке 0,5 м это 60 ячеек, как «60 кусков» в S1) и одно окно 1,62 × 1,94 м из кабинета 203. Камера и земля общие. Числа в `SpikeGeometry.cs` одни для обоих поставщиков.

| Сценарий | Наша нарезка (`own`) | RayFire (`rayfire`) |
|---|---|---|
| `wall_blast` | `SchoolWall.Blast` радиусом 2,5 м в центре | `RayfireBomb` в 0,5 м от центра, `damageValue` 1000 |
| `wall_shots` | 12 выстрелов винтовки (0,12) в одну ячейку, через 5 кадров | 12 выстрелов `RayfireGun`, урон 12 от `damage.max` 100 |
| `window_shot` | `GlassPane` + `UnityGlassPaneBehaviour`, один выстрел | `RayfireRigid` (стекло, 40 осколков), один выстрел с уроном 100 |

В каждом прогоне: не меньше 60 кадров и 0,25 с прогрева, затем 300 кадров замера. Пишутся время каждого кадра, медиана, p95, p99, максимум, стоимость самого выстрела или взрыва, `Physics.Simulate` (только кадры с шагом физики), GC за кадр, число тел до, в пике и после. Процентиль по рангу ⌈p·n⌉, как в `Measure-Cloth.ps1`. Пороги S1 — физика ≤ 3 мс и кадр ≤ 16,6 мс. Сценарий считается успешным, когда появились осколки. У RayFire их отслеживает событие разрушения, даже если исходный объект уже удалён.

## Что где лежит

| Путь | Что |
|---|---|
| `unity/Kvartal01/Assets/Kvartal/School/FractureSpike/` | сборка без пакета: `SpikeModel`, `SpikeStats`, `OwnCutScenario`, `SpikeRunner` |
| `.../School/FractureSpikeRayFire/` | сборка за `KVARTAL_RAYFIRE`: `RayFireFractureProvider` (`IFractureProvider`), `RayFireScenarioSource` |
| `.../School/FractureSpikeEditor/` | `FractureSpikeSetup` (только Editor) |
| `unity/Kvartal01/Tests~/FractureSpike/` | dotnet-тесты, шаг в `dotnet.yml` |
| `tools/unity-project/rayfire-compile-check/` | сборка кода пробы против RayFire и UnityEngine 2021.3 без Unity |

`RayFireFractureProvider` держит реестр целей (`Register(rigid, materialId, bulletScale)`), ищет цель по точке попадания, переводит оси Godot→Unity через `DestructionAxes`, зовёт `rigid.ApplyDamage` и отдаёт куски из `rigid.fragments` в `FractureResult.Pieces`. Демолиция в RayFire идёт через очередь менеджера, поэтому куски могут появиться на следующих кадрах.

## Чем RayFire отличается от нашей нарезки (из исходников пакета)

- RayFire режет объект целиком, когда накопленный урон доходит до `damage.max`. Локальных пробоин по ячейкам и стадий скола (0,66 / 0,33 / 0, принятых Boo) нет. Для них нужны Connectivity или Connected Cluster и пре-фрагментация, в пробу не входят.
- Звук, пыль, копоть, огонь и граф опор остаются нашими. У RayFire свои `RayfireDust` и `RayfireSound`, в пробу не включены.
- Стекло у нас: частицы и треугольники осколков на полу, тел нет (число «Куски» это осколки на полу). У RayFire осколки стекла физические тела.
- Случайность: у RayFire `mshDemol.sd` задаёт нарезку, но физика PhysX между запусками не обязана совпадать.

## Что не проверено

- В отчёте с ПК на коммите `ed239d4` все 26 наборов .NET-тестов прошли, основной Unity-проект скомпилировался. Копия с RayFire 2.13 остановилась на `CS0619` в `RFMaterial.cs` и `RFPhysic.cs`, до сборки плеера.
- В отчёте на `1936196` исправление материалов сработало. Плеер собрался и три раза выполнил все сценарии. Для своей нарезки он сообщил 29, 1 и 34 осколка, для RayFire во всех строках 0. Сравнение производительности после исправления стенда требует нового прогона.
- Если встроенный меш куба недоступен для чтения, стенд создаёт читаемый куб. Реальный вид сцены и режим `RayFire-Watch.cmd` предстоит проверить на ПК.
- Подобранные мной числа: радиус взрыва 2,5 м, сила бомбы ×3, урон бомбы 1000, 40 осколков окна, время жизни кусков 8–10 с. С Godot не сверялись.
- Проверено в облаке: 12 dotnet-тестов (статистика, наша нарезка на заглушках, «без пакета всё собирается»), код RayFire-сборки компилируется против UnityEngine 2021.3 и исходников RayFire (`sh tools/unity-project/rayfire-compile-check/run.sh <пакет>`), поток `First-Run.ps1 -RayFire` на PowerShell 7 с подставным редактором.

## Лицензия

Пакет у владельца (My Assets другого ПК). Для пробы файл импортируется локально, вход в Asset Store не нужен. Кто и как подтверждает лицензию при публикации игры, решает владелец. Игра не публичная ([AGENTS.md](../../AGENTS.md)).
