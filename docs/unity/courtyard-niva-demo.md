# Первая общая демка — дневной двор и Нива

Один `Kvartal01.exe` без параметров начинает игру пешком в дневном дворе. Подойдите к водительской двери, нажмите **E**, проедьтесь с наружной камеры и из салона (**C**), остановитесь (**Пробел**), нажмите **E** и продолжайте идти. После выхода положение игрока определяется по месту остановки; другая сцена не загружается.

- Пешком: **WASD**, мышь для обзора. За рулём: **W/S** разгон и торможение, **A/D** поворот, **Пробел** стояночный тормоз.
- **Esc** освобождает мышь, щелчок возвращает управление. Садиться можно только рядом с водительской дверью, выходить только после остановки и при свободном месте. У машины камера смотрит на кузов; **S** отводит от него.

Общий маршрут ведётся в PR #144. Двор с окном из #132 и переключение полигонов по F9 из #135 проверялись на своих ревизиях. Для общего маршрута нужен собственный прогон. [#144](https://github.com/rullina/kvartal01/pull/144) · [#132](https://github.com/rullina/kvartal01/pull/132) · [#135](https://github.com/rullina/kvartal01/pull/135)

Размеры двора и расположение скамейки и клумб сверены с #136. Демо использует сетки и материалы двора из #129, а также Ниву, шасси, приборы и управление из #127. [#136](https://github.com/rullina/kvartal01/pull/136) · [#129](https://github.com/rullina/kvartal01/pull/129) · [#127](https://github.com/rullina/kvartal01/pull/127)

## Сборка и проверка

В полном чистом клоне rullina/kvartal01 выполните из корня репозитория в PowerShell. Нужен Unity 6000.3.30f1 с Windows Build Support (Mono).

```powershell
$sha = git rev-parse HEAD
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe'
& $unity -batchmode -quit -projectPath "$PWD/unity/Kvartal01" -buildTarget Win64 `
  -executeMethod Kvartal.Vehicles.Pilot.Editor.NivaPilotBuild.BuildCourtyardWin64 `
  -kvRouteSource $sha -logFile "$PWD/courtyard-build.log" | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Сборка Unity завершилась ошибкой. См. courtyard-build.log.' }
```

Результат — `unity/Kvartal01/Build/Win64/Kvartal01.exe` со сценой `CourtyardNiva`. Рядом лежат `niva-pilot.txt`, `courtyard-credits.md` и `build.txt` с SHA. Плеер также пишет SHA в журнал при старте. Unity CI вызывает тот же метод и прогоняет собранный EXE через Wine на том же раннере с помощью встроенного ввода. Выгрузка игровых архивов ограничена закрытой средой.

Для полной приёмки запустите проверку на активном рабочем столе Windows. Она открывает EXE без аргументов, сверяет SHA, нажимает клавиши через Windows и сохраняет четыре кадра и журнал в указанную папку.

```powershell
.\tools\unity-demo\check_demo_win64.ps1 -Player .\unity\Kvartal01\Build\Win64\Kvartal01.exe `
  -SourceSha $sha -Out .\courtyard-report
```

Проход включает подход к водительской двери, посадку, две камеры, отказ при попытке выйти на ходу, остановку и продолжение пешком рядом с машиной в той же сцене. Для проверки мыши, FPS и звука нужен отдельный ручной проход на ПК владельца.
