# Приёмка разрушаемой стены · I-07 / #109

Пробный кузов использует сцену и импорт RayFire из стенда S1. SHA предыдущей проверки — `19912647dbee4e34e05dbf0d25c3e5c54bd3f7f1`. После контрольного `b456f2d` поменялись только доска и сводка. [Стенд #111](https://github.com/rullina/kvartal01/pull/111) · [Заезд #116](https://github.com/rullina/kvartal01/pull/116) · [Сравнение коммитов](https://github.com/rullina/kvartal01/compare/b456f2dd31692b2a695a1b7cb01d1aae9fa448de...19912647dbee4e34e05dbf0d25c3e5c54bd3f7f1)

## Заезд RayFire

### Приёмка свежей сборки на Windows

18 декабря 2026, Windows 11, RTX 3060, Direct3D 11, PhysX 4.1.2. В отдельной рабочей копии на `b456f2dd31692b2a695a1b7cb01d1aae9fa448de` выполнена свежая сборка `FirstRun-Unity.cmd -CarDemo -Editor "<Unity 6000.3.30f1\Editor\Unity.exe>" -RayFire "<локальный пакет RayFire 2.13.unitypackage>"`. Журнал сборки подтвердил сцену `RayFireCar.unity`, материалы URP и `KVARTAL-BUILD: Succeeded`. SHA из `rayfire-car.txt` совпал с HEAD.

Автозаезд запущен из той же рабочей копии.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\unity-project\Test-CarPlayer.ps1
```

Скрипт завершился с кодом 0. Лёгкое касание при 2,00 м/с сохранило стену (`run=1 check=light_ok`). Четыре сильных удара при 14,30 / 16,80 / 16,80 / 16,80 м/с дали по 60 динамических обломков. В журнале три сброса и `run=4 check=passed`. На четырёх стартовых кадрах видна целая стена, а на четырёх кадрах после удара видны обломки. Начальные кадры заездов 2–4 подтвердили восстановление стены после сбросов.

[Журнал заезда](evidence/i07-rayfire-win64-b456f2d/runs.log) · [До удара](evidence/i07-rayfire-win64-b456f2d/1-start.png) · [После удара](evidence/i07-rayfire-win64-b456f2d/1-impact.png) · [После первого сброса](evidence/i07-rayfire-win64-b456f2d/2-start.png)

### Предыдущие проверки

Ручной запуск с `build_local=true` прошёл 26 тестов и проверил упаковку в Windows PowerShell. Задание `RayFireCar.exe` пропущено. В логе `LOCAL_MODE` пустой, поэтому условие для выделенного Windows-раннера не выполнено. Свежих кадров и `runs.log` заезда пока нет. [Запуск Actions](https://github.com/rullina/kvartal01/actions/runs/50212514460)

Последний подтверждённый чёрный экран возникал при запуске Win64 на `b604866`. Журнал фиксирует Unity 6000.3.30f1, инициализацию D3D11 и PhysX и штатное завершение. Строк запуска сцены RayFireCar в нём нет. После исправления материалов URP владелец сообщил о рабочем окне на обновлённой сборке. SHA этого локального EXE, версия RayFire и результаты контактов по журналу ещё не подтверждены. [История запусков в PR #116](https://github.com/rullina/kvartal01/pull/116)

### Повтор готового эталона

Владелец подтвердил, что в готовой сборке стена разрушалась. Исходная контрольная точка сохранена на `b456f2dd31692b2a695a1b7cb01d1aae9fa448de`. Для повтора без выделенного Windows-раннера нужна копия готовой папки `Build/RayFireCar` с `RayFireCar.exe`, `RayFireCar_Data`, библиотеками и `rayfire-car.txt`. На GitHub опубликованы исходники и скрипты запуска. [Контрольная ветка](https://github.com/rullina/kvartal01/tree/unity/rayfire-car-working-20261218) · [Подтверждение рабочего заезда](https://github.com/rullina/kvartal01/pull/116#issuecomment-7827356978)

Сверить SHA по `rayfire-car.txt`. Команда для облачного окружения Debian с Wine 10.0 и Xvfb запускается из копии папки сборки.

```sh
check_id=$(python3 -c 'import uuid; print(uuid.uuid4().hex)')
mkdir "check-$check_id"
LIBGL_ALWAYS_SOFTWARE=1 timeout 210s xvfb-run -a -s '-screen 0 1280x720x24' \
  /usr/lib/wine/wine64 ./RayFireCar.exe -kvCarCheck "$check_id" -force-d3d11 \
  -screen-fullscreen 0 -screen-width 1280 -screen-height 720 \
  -logFile "check-$check_id/player.log"
```

Для приёмки сверить в `check-*/runs.log` SHA и версию RayFire, `run=1 check=light_ok`, четыре строки удара с ненулевым числом тел, три сброса и `run=4 check=passed`. По кадрам начала и удара проверить, что стена видна до касания, а обломки видны после сильного удара. Повтор через Wine ожидает готовую сборку.

### Запуск из исходников на ПК

Для прогона на Windows распаковать три скрипта рядом с `FirstRun-Unity.cmd` в чистой рабочей копии. Архив прошёл проверку CRC и SHA-256. [Архив запуска на проверяемом SHA](https://github.com/rullina/kvartal01/actions/runs/50212514460/artifacts/17188074707)

```bat
Check-RayFireCar.cmd
```

Для EXE, уже собранного из этого SHA, из корня рабочей копии можно запустить только проверку. Она сверит `rayfire-car.txt` с `HEAD`.

```bat
powershell -NoProfile -ExecutionPolicy Bypass -File tools\unity-project\Test-CarPlayer.ps1
```

Отчёт будет в `unity\Kvartal01.RayFireSpike\Build\RayFireCar\check-*`. В `runs.log` ожидаются лёгкий контакт с целой стеной, четыре сильных удара с ненулевым числом физических тел и три сброса. Для визуальной приёмки нужны `1-start.png` и `1-impact.png` с различимыми стеной и обломками. При сбое сохранить `runs.log` и `player.log` из той же папки.

## Штатная нарезка в Unity

GameCI собрал Win64 из `1991264` в Unity 6000.3.30f1 с нулём ошибок и предупреждений сборки. Плеер запускался в Linux под Wine 10.0, с D3D11, программным рендером Mesa и экраном Xvfb 960 × 540. Данные для `-kvSpikeData` взяты из `unity/Kvartal01/Assets/Kvartal/School/Fracture/Data` того же коммита. [Сборка GameCI](https://github.com/rullina/kvartal01/actions/runs/50212807080) · [Архив Win64](https://github.com/rullina/kvartal01/actions/runs/50212807080/artifacts/17190004337)

```sh
/usr/lib/wine/wine64 /bench/player/Kvartal01.exe \
  -force-d3d11 -screen-fullscreen 0 -screen-width 960 -screen-height 540 \
  -kvFractureSpike -kvSpikeProviders own -kvSpikeData 'Z:\bench\data' \
  -kvSpikeOut 'Z:\bench\results' -kvSpikeRun r2 \
  -logFile 'Z:\bench\results\player-r2.log'
```

Плеер с PhysX 4.1.2 выполнил все сценарии в трёх повторах (`r2`–`r4`). Число тел и фрагментов совпало во всех повторах. Первый запуск `r1` исключён из таблицы из-за предупреждения о нехватке места.

| Сценарий `own` | Тел до | Пик тел | Фрагментов в конце | Медиана p95 кадра, мс |
|---|---:|---:|---:|---:|
| Стена, импульс (`wall_blast`) | 0 | 29 | 29 | 35,61 |
| Стена, серия попаданий (`wall_shots`) | 0 | 1 | 1 | 34,35 |
| Окно, попадание (`window_shot`) | 0 | 0 | 34 | 34,58 |

У окна считаются треугольники осколков, физических тел нет. Время кадра относится к программному рендеру в этом окружении. Для сравнения с RayFire требуется повторить замер обоих поставщиков в одном окружении. [Журнал плеера](evidence/i07-own-1991264/own-player.log) · [Данные девяти прогонов сценариев](evidence/i07-own-1991264/own-results.json)

Для кадров та же сборка запускалась с `-kvSpikeWatch -kvSpikeScenarios wall_blast -kvSpikeFrames 170`. Кадры в начале и конце просмотра показывают розовую площадку и пустую панель. В журнале просмотра зафиксирована ошибка загрузки шрифта `LegacyRuntime`. `UnitySchoolWallBehaviour` хранит геометрию ячеек и коллайдеры, а `UnityDebrisManager` создаёт физические тела без рендереров. Приёмка видимых обломков остаётся открытой. [Начало сцены](evidence/i07-own-1991264/own-start.png) · [Конец сцены](evidence/i07-own-1991264/own-end.png)

## Проверки кода стенда

Linux, .NET SDK 8.0.428, тот же SHA.

```sh
dotnet test 'unity/Kvartal01/Tests~/FractureSpike'
dotnet test 'unity/Kvartal01/Tests~/Destruction'
dotnet test 'unity/Kvartal01/Tests~/DestructionUnity'
dotnet run --project 'unity/Kvartal01/Tests~/Fracture'
```

Прошли 26, 38 и 9 тестов соответственно. Дополнительно прошли 525 проверок `Fracture`. Приёмка контактов, визуальных обломков и сброса в RayFire остаётся открытой. [Задача #109](https://github.com/rullina/kvartal01/issues/109)
