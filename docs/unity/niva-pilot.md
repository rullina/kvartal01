# Пилот «Нивы» в Unity · I-03, I-06

[Задача #123 в rullina/kvartal01](https://github.com/rullina/kvartal01/issues/123)

## Осмотр исходника

База `306f8876292e67c30eadc08cc65a255c08264e1c`. Модель `assets/vehicles/niva/niva_v2.glb`, SHA-256 `41b1f386bad444db32f53281c085d007cd73e80070ed2764ba47189bc6ddc697`. В GLB 74 933 треугольника и 23 встроенных изображения. Автор исходной модели — Greg McKechnie, лицензия CC BY 4.0. [Модель и условия использования](../../credits/vehicles.md#управляемая-нива)

| Деталь | Что есть в исходнике | Как используем в пилоте |
| --- | --- | --- |
| Кузов и ходовая | Бежевый кузов, двери, светотехника и четыре отдельные ступицы. Радиус колеса 0,346 м, база 2,20 м, нос по −Z. | Импортируем исходную сетку и текстуры. Согласуем оси модели с Unity, поворот, вращение и ход колёс — с U-51. |
| Салон | Есть `InteriorRig`, руль, два отдельных меша стрелок, рычаги, педали и фактура панели. | Берём положение глаз из `cabin.gd`, привязываем руль и стрелки к шасси. Читаемость шкал смотрим в кадре Unity. |
| Стёкла | Лобовое, боковые и заднее стёкла раздельные. Материал `niva_glass` двусторонний с `alphaMode: BLEND`. | Сохраняем прозрачность и проверяем дорожные ориентиры через ветровое стекло из салона. |

Модель выбрана за готовый салон, выставленные ступицы и известную лицензию. Резерв — `Niva 1600` от marcteuber (CC BY), по карточке это более ранняя машина. Вариант Uragan27 заметно тюнингован. Для скана bendich не подтверждены отдельные детали. У альтернатив проверены карточки при прежнем отборе, их сетки в Unity не импортировались. [Сравнение и ссылки на источники](../../credits/vehicles.md#управляемая-нива)

В [PR #116](https://github.com/rullina/kvartal01/pull/116) полезны короткий повторяемый сценарий, наружный ракурс, раздельные кадры и журнал приёмки. Его временный кузов движется с заблокированными высотой и вращениями корпуса. Для пилота используем `Vehicles/Drive/Chassis.cs` и `DriveSpec.Niva()` через `Rigidbody` и лучи PhysX. `Vehicles/Niva/` и `Vehicles/NivaUnity/` содержат механику повреждений и привязку её деталей. Заезд I-03/I-06 проверяется на отдельной площадке, визуальную привязку кузова выполняем по тем же именам деталей.

## Полигон в общем Win64-плеере

Запустите `Kvartal01.exe`. Начальная сцена — игровой двор. **F9** открывает полигон, повторное **F9** загружает двор с начальной позиции. Для прямого запуска полигона в PowerShell используйте `.\Kvartal01.exe -nivaPilot`. Во время заезда действуют те же клавиши, что в пилоте ниже.

### Передача интегратору

1. Подключить двор из [#113](https://github.com/rullina/kvartal01/pull/113) с проверенной версией из [#130](https://github.com/rullina/kvartal01/pull/130) и пилот из [#127](https://github.com/rullina/kvartal01/pull/127). В `unity/Kvartal01/Packages/manifest.json` сохранить `com.unity.cloud.gltfast` версии `6.16.0` из #127. Если используете `Packages/packages-lock.json` из ветки двора, обновить его после подключения glTFast.
2. Между штатной настройкой URP и выбором сцен вызвать `Kvartal.Vehicles.Pilot.Editor.NivaPilotBuild.PrepareScene()`. Точки входа общей сборки — `tools/unity-ci/Editor/KvartalGameCiBuild.cs` в CI и шаг Win64 в `tools/unity-project/First-Run.ps1` локально. На чистом checkout вызов создаёт сцену, материалы и их `.meta` в `Assets/Kvartal/Vehicles/NivaPilot/Generated/`. Код, который вызывает оба редакторских компонента в одном процессе, должен иметь ссылки на `Kvartal.Bench.Editor` и `Kvartal.Vehicles.NivaPilot.Editor`. Сборка Нивы уже зависит от Bench.
3. В `unity/Kvartal01/ProjectSettings/EditorBuildSettings.asset` или `BuildPlayerOptions.scenes` общего `Kvartal01.exe` оставить первым включённый двор `Assets/Kvartal/Scenes/PlayableSandbox.unity` (GUID `aed8cf025233a3ea6d830ce50a1d3ccc`). Сразу после него включить `Assets/Kvartal/Vehicles/NivaPilot/Generated/NivaPilot.unity`. При записи `EditorBuildSettings.scenes` брать GUID полигона через `AssetDatabase.AssetPathToGUID` после генерации. Для `BuildPlayerOptions.scenes` достаточно путей. Сборка использует текущие Win64, Mono и URP.

На дереве с обеими сценами объединённую сборку можно повторить теми же аргументами редактора, что ниже, с `-executeMethod Kvartal.Vehicles.Pilot.Editor.NivaPilotBuild.BuildWithSandboxWin64`. Этот метод отдаёт `Build/NivaPilot/CombinedWin64/Kvartal01.exe` со списком из двух сцен. Проверка плеера в Windows запускается из корня репозитория.

```powershell
pwsh -File tools/unity-niva/check_combined_win64.ps1 `
  -Player unity/Kvartal01/Build/NivaPilot/CombinedWin64/Kvartal01.exe `
  -Out unity/Kvartal01/Reports/niva-combined -Revision (git rev-parse HEAD)
```

### Проверка общего Win64 · 18 декабря 2026

Плеер собран из `6150c819a19b8187b88d9a793b96d7443770c60e` с двором `d9f52f9b31faec57686c4106a662d3ea4e059a78`. Unity 6000.3.30f1, Win64 Mono/URP. Плеер запущен на Windows Server 2022 с Direct3D 11 WARP (`Microsoft Basic Render Driver`). [Запуск Actions](https://github.com/rullina/kvartal01/actions/runs/50292327413) · [Архив с Kvartal01.exe](https://github.com/rullina/kvartal01/actions/runs/50292327413/artifacts/17225326704)

- Обычный запуск открыл двор. Нажатия F9 через окно Windows переключили `PlayableSandbox → NivaPilot → PlayableSandbox`. Запуск с `-nivaPilot` открыл полигон автоматически.
- Автозаезд через `-nivaCheck` подтвердил посадку, четыре контакта колёс, 25,54 м пути, разгон до 9,15 м/с, поворот на 17,8°, переключение обеих камер, блокировку выхода на ходу, остановку, выход и повторную посадку. В кадре салона читаются оба прибора и разметка за лобовым стеклом.
- Тот же `Kvartal01.exe` прошёл `-kvSandboxCheck` с результатом `KV-SANDBOX PASS 2/2`. Проверены движение, пауза, окно и сброс. Журналы и оба кадра 1024×720 сохранены в отчёте. [Кадры и журналы](https://github.com/rullina/kvartal01/actions/runs/50292327413/artifacts/17225206023)

```text
KV-NIVA ROUTE VERIFIED PlayableSandbox > NivaPilot > PlayableSandbox
KV-NIVA OK visible scale markings tachometer=161 speedometer=239
KV-NIVA PASS sha=6150c819a19b8187b88d9a793b96d7443770c60e travel_m=25.54 pre_brake_mps=9.15 heading_deg=17.8
KV-SANDBOX PASS 2/2
```

Godot 4.6.2 прошёл импорт без ошибок разбора, 51 сценарий полной регрессии, 48 проверок Нивы, стенд шасси на 30/60/120 кадрах/с и заезд по карте. В .NET стенд Drive прошёл без сбоев, Niva выполнила 19 439 проверок, NivaUnity прошла 7 тестов с заглушками UnityEngine.

## Запуск

Для отдельной сборки пилота распакуйте архив Win64 целиком. Из каталога с `NivaPilot.exe` запустите `.\NivaPilot.exe` в PowerShell или откройте EXE в Проводнике.

В Unity 6000.3.30f1 откройте `unity/Kvartal01`, выберите **Kvartal → Нива → Открыть полигон** и нажмите Play. Команда копирует исходный GLB во временную папку `Assets/Kvartal/Vehicles/NivaPilot/Generated/`, импортирует URP-материалы через glTFast и сохраняет там `NivaPilot.unity`. Разметка и стойки помогают оценить скорость и видимость через ветровое стекло.

1. Подойдите к водительской двери и нажмите **E**.
2. **W/S** — разгон и торможение с переходом на задний ход или снова вперёд, **A/D** — руль, **Пробел** — стояночный тормоз. На ходу **E** выводит просьбу остановиться.
3. **C** переключает наружную камеру и салон. Мышь поворачивает взгляд. Шкалы тахометра и спидометра связаны с U-51.
4. Остановитесь, нажмите **E** и отойдите пешком с **WASD**. Для высадки нужна свободная площадка рядом с машиной. **Esc** освобождает курсор, щелчок возвращает управление.

Для самостоятельной сборки нужны активированная Unity на Windows и Windows Build Support (Mono). Запустите команды в PowerShell из корня репозитория.

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe'
$project = (Resolve-Path unity/Kvartal01).Path
$editorArgs = @('-batchmode', '-quit', '-nographics', '-buildTarget', 'Win64',
  '-projectPath', "`"$project`"", '-executeMethod',
  'Kvartal.Vehicles.Pilot.Editor.NivaPilotBuild.BuildWin64', '-logFile', 'NivaPilot-build.log')
$build = Start-Process -FilePath $unity -ArgumentList $editorArgs -Wait -PassThru
if ($build.ExitCode -ne 0) { throw 'Проверьте NivaPilot-build.log.' }
& .\unity\Kvartal01\Build\NivaPilot\Win64\NivaPilot.exe
```

Для повторения автоматического заезда запустите тот же плеер с графикой. Он проверит посадку, четыре контакта колёс, разгон, поворот, обе камеры, видимость делений обоих приборов, блокировку высадки в движении, остановку, высадку и повторную посадку. В каталоге отчёта будут два PNG и `player.log` со строкой `KV-NIVA PASS` при успешном завершении.

```powershell
$report = (New-Item -ItemType Directory -Force unity/Kvartal01/Reports/niva-pilot).FullName
& .\unity\Kvartal01\Build\NivaPilot\Win64\NivaPilot.exe `
  -nivaCheck $report -nivaRevision (git rev-parse HEAD) `
  -force-d3d11 -force-driver-type-warp -screen-width 1280 -screen-height 720 `
  -screen-fullscreen 0 -logFile (Join-Path $report 'player.log')
```

## Исходный вид и изменения в пилоте

Исходник открыт в Blender 4.3.2 (Cycles, CPU). Снаружи читаются решётка, шины и фактура кузова. Водитель видит руль, панель и фактуру загрязнения стекла. У штатной фактуры шкал низкий контраст. В Unity добавлены отдельные циферблаты и указатели на исходных осях, подсветка панели и более прозрачный материал с исходной текстурой. Движение колёс соответствует относительному ходу подвески, углу поворота и вращению шины U-51. Источник GLB в Git побайтно совпадает с базой.

## Приёмка Win64 · 18 декабря 2026

Проверен коммит `e7b0e63ef89cebd7b9a9d6be91a2153ebf559404` в Unity 6000.3.30f1 (Mono, URP). Плеер запущен на GitHub-hosted Windows Server 2022 с программным Direct3D 11 WARP (Microsoft Basic Render Driver). Заезд идёт на площадке из примитивов с исходной моделью машины. [Запуск GitHub Actions](https://github.com/rullina/kvartal01/actions/runs/50218447505)

Проверены посадка, четыре контакта колёс, разгон, поворот, смена камеры, отказ высадки на ходу, остановка, выход и повторная посадка. До торможения машина набрала 9,15 м/с (32,9 км/ч), за весь заезд прошла 25,54 м. Поворот составил 17,8°. В кадре из салона видны деления обоих приборов, указатели и полоса через лобовое стекло. [Скачать Win64](https://github.com/rullina/kvartal01/actions/runs/50218447505/artifacts/17192702348)

```text
KV-NIVA OK visible scale markings tachometer=161 speedometer=239
KV-NIVA PASS sha=e7b0e63ef89cebd7b9a9d6be91a2153ebf559404 travel_m=25.54 pre_brake_mps=9.15 heading_deg=17.8
```

Оба PNG сняты плеером в движении при 1024×720. [Наружная камера](niva-pilot/exterior.png) · [Салон](niva-pilot/cabin.png) · [Оба кадра и полный журнал плеера](https://github.com/rullina/kvartal01/actions/runs/50218447505/artifacts/17192816373)

Дополнительно на Linux прошли 51 сценарий `sh tools/regression.sh` и 48 проверок исходной Нивы в `res://tests/niva_visual.tscn` (Godot 4.6.2). Для C# прошли стенд Drive, 19 439 проверок Niva и 7 тестов NivaUnity с заглушками UnityEngine. Код пилота скомпилирован также против Unity API в обоих режимах ввода. Аппаратный FPS и ощущение управления относятся к ручной приёмке.
