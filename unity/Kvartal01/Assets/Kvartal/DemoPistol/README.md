# D1 · ПМ, изолированный стенд и игровой режим

Вход: `610c445122d4c872122ee41a1b73efd75d447bba` (#144); целевой main на старте: `2caee74f9fd645c3d754fa27bd94f9633ff8b0b5`. Из #132 сверена схема сессии, ветка не влита. Общий двор и его сборщик не изменены. На отдельном полигоне есть только мишень. Игровой режим подключается явно при наличии модуля 04. За маршрут отвечает 06.

## Запуск

Полная рабочая копия, Unity **6000.3.30f1**, URP 17.3.0, Input System 1.14.2, glTFast 6.16.0. В редакторе откройте проект `unity/Kvartal01`, выберите **Kvartal → D1 → Open neutral range → Play**. ПКМ удерживает прицеливание, ЛКМ делает один выстрел за нажатие, R начинает перезарядку. A/D переключают два направления на стенде, Tab убирает/возвращает руки, F5 полностью сбрасывает стенд. HUD отсутствует.

Меню извлекает игровые модели из рабочего дерева (см. [учёт моделей](../../../../../credits/weapons.md) и [учёт ПМ](../../../../../credits/yarik.md)). Свои импортированные копии, материалы и префаб рук создаёт в локальном `Assets/Kvartal/DemoPistol/LocalArt`, сцену и префаб мишени — в `Assets/Kvartal/DemoPistol/Generated/{NeutralRange.unity,PracticePlate.prefab}`. Эти выходы не предназначены для коммита, публикации или редактирования вручную. Исходные GLB и общие файлы не меняются.

Для другой игровой сцены подготовьте модели через **Kvartal → Проверки → D1: подготовить модели** в редакторе, затем назначьте сгенерированный `LocalArt/D1ViewArt.prefab` в поле `artPrefab` компонента `D1View` на том же объекте, что `D1Session`. Префаб не в `Resources` и не включается в чужую сборку только по факту его наличия. Старый локальный префаб из `Resources` переносится с сохранением GUID. Если в редакторе уже открыт старый сгенерированный полигон, закройте его и откройте заново через меню D1. Исходный XD скрывается в префабе, поверх рук ставится отдельная модель. Все привязки имён художественных узлов находятся в импортёре, а не в игровой логике. Маркеры и простые звуковые отклики стенда создаются кодом; обычной сцене нужен её штатный сервис звука.

## Игровое подключение для 06

В [rullina/kvartal01](https://github.com/rullina/kvartal01) используйте актуальный DemoPistol из #150 и только DemoReactions с метафайлами из [#157 на 9fa4ebc](https://github.com/rullina/kvartal01/tree/9fa4ebc62aeb7e16ca494ec8bfee56b99c01c305/unity/Kvartal01/Assets/Kvartal/DemoReactions). В истории #157 остался ранний D1. Сборка интегратора использует `Kvartal.DemoPistol`, `Kvartal.DemoReactions`, `Kvartal.Core.Ballistics` и `Kvartal.Contracts`. Сам D1 не зависит от 04.

Выберите режим при первой привязке. Для полигона оставьте `Bind(camera, root, mask)`. Для общей сцены сразу вызовите `BindGameplay`. Повторная привязка поддерживает тот же режим и экземпляр здоровья. Переход между режимами требует другой сессии, чтобы летящие пули и подписки не попадали с полигона в игру. Вход в машину и выход из неё режим привязки не меняют.

```csharp
// Один раз при установке. playerRoot содержит все коллайдеры игрока.
// feet — точка ног. Если у владельца уже есть PlayerHealth, используйте его.
var health = new PlayerHealth { Position = UnityAxes.ToCore(feet.position) };
var sim = session.BindGameplay(existingCamera, playerRoot, D2Encounter.BulletMask, health);

// playerHitbox — отдельный коллайдер игрока на слое 11 под playerRoot.
// Если уже есть IBulletTarget, он должен передавать контакт в тот же health.
var handler = playerHitbox.GetComponentInParent<IBulletTarget>();
if (handler == null) handler = playerHitbox.gameObject.AddComponent<D2HealthReceiver>();
if (handler is D2HealthReceiver receiver) receiver.Health = health;

// У yard должны быть прямые дочерние SwatStart, Cover и Pane.
// Первый Install запоминает зависимости. Повторный возвращает прежний объект.
var encounter = D2Encounter.Install(yard, existingCamera.transform, sim, health);

// При каждой высадке
encounter.AfterExit();

// Владелец движения поддерживает положение ног и стойку до шага физики.
health.Position = UnityAxes.ToCore(feet.position);
health.Crouch = crouch01;
health.Prone = prone01;

// Один раз в конце каждого кадра после установки камеры, в том числе в машине
session.TickAfterView(onFoot && !paused);

// При полном сбросе, между физическими шагами, до следующей высадки
session.ResetSession();
target.ClearMarks(); // для каждой имеющейся D1Target
health.Revive();
encounter.ResetEncounter();
```

- Маска 04 включает 0, 8, 9, 10, 11. Осколки на 12 исключены. На пути к стеклу нужен свободный проём. Пули игрока исключают потомков `playerRoot`. Ответ `police` должен видеть приёмник. Мировые препятствия для обзора находятся на 0, 8 или 10.
- В игровом режиме сохраняется исходный `UnityBulletCollider`. Ближайший `IBulletTarget` в иерархии сам обрабатывает 25 игровых единиц с учётом зоны. У `D1Target` остаётся 75 из 100. `true` исключает общий `SurfaceImpact`. Не вызывайте `BulletHit` из `HitLanded`. Это уведомление после контакта.
- Только `D1Session.FixedUpdate` продвигает общий симулятор. SWAT сам добавляет в него ответ. Не добавляйте `BulletSystem` и не вызывайте `Step` или `Officer.Tick` вручную. При `IsDowned` сессия блокирует ввод, а 04 перестаёт считать игрока доступной целью.
- Слух 04 уже подписан на `sim.Discharged`. Для ПМ источник `rifle`, для звука один `Services.Sfx.Shot(..., "pistol")`. Не публикуйте дополнительно `GameEvents.ShotFired`, не подключайте `BallisticsService` к этому симулятору и не вызывайте `HearShot` отдельно. При сбросе владелец возвращает позицию и стойку, а также снимает свои временные подписки.
- Для интеграционной проверки используйте `D1D2GameplayTests.TwoPassesWithSharedSession` из временной ветки [unity/check-03-04-ad81002-9fa4ebc](https://github.com/rullina/kvartal01/tree/unity/check-03-04-ad81002-9fa4ebc). Только там сборка тестов 03 ссылается на 04. Следующая команда запускает тесты 03 из корня этой ветки без сборки плеера.

```sh
"$UNITY" -batchmode -projectPath "$PWD/unity/Kvartal01" -runTests -testPlatform EditMode \
  -testFilter 'Kvartal.DemoPistol.Editor.Tests' -testResults "$PWD/d1-d2.xml" -logFile "$PWD/d1-d2.log"
```

## Камера и управление

1. Один постоянный `D1Session` на отдельном объекте; не отключать его компонент при смене режима. После конфигурации NivaPilot используйте привязку выбранного режима. Не добавлять камеру, компонент движения, BulletSystem или вторую обработку физики. При необходимости добавить ссылку на сборку `Kvartal.DemoPistol` в сборке интегратора.
2. Вызывать `session.TickAfterView(onFoot && !paused)` из владельца камеры после установки её позиции и ориентации, в каждом режиме. У NivaPilot несколько ранних выходов из LateUpdate: поставить общий вызов после выбора **любого** режима, а не только в пешей ветке. Перед движением камеры следующего кадра применять смещение от `CameraKick` к хранимому смещению/углу владельца, **не** просто вращать Transform: `v.x` — градусы по локальной X, `v.y` — по Y. Стенд показывает способ затухания.
3. Посадка/пауза передают false: D1 снимает свою поправку FOV, но не перезаписывает новый FOV, уже выставленный владельцем камеры, руки скрываются, перезарядка отменяется, остаток сохраняется. На выходе надо снова нажать кнопку. При полном сбросе вызвать `session.ResetSession()` и `ClearMarks()` на принадлежащих сцене D1Target. Пересоздавать сессию при посадке нельзя.

## Изолированный стенд с Bind

Цель на стенде: слой Default (0), маска `1 << 0`; `Practice plate` с BoxCollider, D1Target и D1Surface. Компонент D1Target допустим на родителе коллайдера. Любая одиночная материальная поверхность без D1Target обрабатывается через SurfaceImpact. Для дерева передать `D1Surface.kind = "wood"`, металла — `"metal"`, бетона — `"concrete"`. D1 один раз продвигает симуляцию на FixedUpdate; каждый отрезок обрабатывается через UnityBulletWorld, без отдельного луча при вводе. Запуск изнутри чужого коллайдера блокируется проверкой пересечения в начале. Отмеченные коллайдеры наблюдателя должны находиться под переданным корнем.

`HitLanded(BulletHitInfo)` — событие после решения о контакте, не второй вызов мишени. `info.Position` и `info.Normal` — в осях ядра, для Unity используйте `UnityAxes.ToUnity` (например, (1, 2, −3) → (1, 2, 3)). Для диагностики: `D1Target.Hits`, `HitLandedCount`, `SegmentCount`; `DiagnosticTrace=true` включает координаты сегментов. Обычный режим их не отображает. Источник существующих игровых правил остаётся `rifle`, звук — `pistol`; D1 применяет 25 условных HP только к неодушевлённой `D1Target` с базовыми 100 HP, без модели реального урона. Внешние `IBulletTarget` не вызываются; прочие объекты дают эффект поверхности. В проверке отдельный графический жетон с 0 HP оставляет состояние пластины без изменений. Цвет материала и звуковой сигнал выбираются один раз на контакт. Этот режим проверяет изоляцию от внешних целей.

## Воспроизведение

Из корня репозитория (UNITY — полный путь к редактору), без выгрузки сборки:

```sh
dotnet run --project unity/Kvartal01/Assets/Kvartal/DemoPistol/Tests~/D1LoopCheck.csproj
"$UNITY" -batchmode -projectPath "$PWD/unity/Kvartal01" -executeMethod Kvartal.DemoPistol.Editor.D1BenchMenu.RunAcceptance -logFile "$PWD/d1-editor.log"
# Приёмкой владеет Play Mode: для этой команды НЕ указывать -quit.
"$UNITY" -batchmode -quit -buildTarget StandaloneWindows64 -projectPath "$PWD/unity/Kvartal01" -executeMethod Kvartal.DemoPistol.Editor.D1BenchMenu.BuildLocalWindows -logFile "$PWD/d1-build.log"
```

В Windows запустить локальный изолированный плеер:

```powershell
# Старт с новой рабочей копии нужного SHA, не поверх старой папки Build/D1Range.
$exe = (Resolve-Path '.\unity\Kvartal01\Build\D1Range\D1Range.exe').Path
$dir = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid().ToString()))
$log = Join-Path $dir.FullName 'd1-player.log'
$p = Start-Process -FilePath $exe -WorkingDirectory $dir.FullName -ArgumentList ('-d1Check -d1Capture -logFile "' + $log + '"') -PassThru
if (-not $p.WaitForExit(150000)) { Stop-Process -Id $p.Id; throw 'D1 timed out' }
if ($p.ExitCode -ne 0 -or -not (Test-Path $log) -or -not (Select-String -Path $log -Pattern '^KV-D1 PASS$' -Quiet)) { throw "D1 not accepted: $log" }
```

Сценарий ставит события виртуальной мыши/клавиатуры в Input System, не вызывает метод мишени. Проверяет 8/40, смену режима/новое нажатие, промах, попадание, ближайшую преграду, препятствие возле камеры, несколько шагов, расход/пустой магазин/R, HP пластины при попадании, промахе, обеих преградах, отдельном нулевом контакте и полном сбросе, а также сохранение нового FOV владельца камеры. Успех требует `KV-D1 PASS`; в EditMode доступен тест `D1RangeTest.InputThroughCollider`. Это не проверка физического устройства.

Для локального просмотра: **Kvartal → D1 → Play acceptance and capture**. PNG рук, прицеливания, контакта, перезарядки и последовательность перезарядки сохраняются в `unity/Kvartal01/BenchOut/D1Evidence/`, у отдельного плеера — в D1Evidence рядом с EXE. Внутри создаётся новая поддиректория запуска; точный путь виден в KV-D1 LOCAL EVIDENCE. Проверьте читаемость силуэта, положение рук, скрытый XD, отсутствие пересечения ближней плоскости, направление движения деталей, смену магазина, направление/возврат камеры. Кадры и записи не выкладывать. Кадры `shot-*.png` и `reload-*.png` записываются с фактическими метками времени. Из каталога кадров: `ffmpeg -f concat -safe 1 -i shot.ffconcat -fps_mode vfr -c:v libx264 -pix_fmt yuv420p shot.mp4`; для перезарядки заменить shot на reload. В batch-режиме PNG остаются только во временном каталоге отдельного запуска; в логе есть контрольная сумма и число изменившихся пикселей при выключении рук и модели по отдельности. Полные PNG не выводятся в лог и не публикуются. Эти метрики не заменяют просмотр композиции или прослушивание. Проверка не меняет Input Settings проекта: виртуальные устройства живут на временной копии настроек только на стенде.

**Локальный ролик без публикации.** В batch-проверке D1 сохраняет `shot.mkv` и `reload.mkv` (видео без аудиодорожки, MJPEG, по 16 кадров с реальными временными метками). Плеер/редактор с графическим окном сохраняет последовательности; меню **Kvartal → D1 → Encode local evidence (no upload)** соберёт ролики из выбранной папки. Проверка заново открывает каждый MKV, сверяет таймкоды и разрешение и декодирует все 16 кадров; если уже установлен /usr/bin/ffprobe, сверяет с ним длительность и количество кадров. В отчёт идут только числа и SHA. Условия и авторы исходных материалов — в [CREDITS.txt](CREDITS.txt).

**Изоляция редактора.** Play acceptance и сборщик создают сцены во временной аддитивной сцене; они не заменяют открытые пользовательские сцены. При запуске пробы D1 временно выбирает свою стартовую сцену и восстанавливает прежнюю. Меню acceptance автоматически выходит из Play при PASS/FAIL; успех, сбой и отключение освобождают добавленные устройства и настройки ввода. Обычный ручной **Open neutral range → Play** не создаёт виртуальных устройств.

Если до запуска открыт Untitled, Unity предлагает сохранить его; отмена оставляет сцены нетронутыми. Batch может назвать только чистую стартовую сцену во временном Generated, не сохраняя пользовательский dirty Untitled.
