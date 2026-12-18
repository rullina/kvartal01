# Приёмка разрушаемой стены · I-07 / #109

Проверяем пробный кузов из [PR #116](https://github.com/rullina/kvartal01/pull/116), который использует сцену и импорт RayFire из [PR #111](https://github.com/rullina/kvartal01/pull/111). Исходный SHA проверки — [`19912647dbee4e34e05dbf0d25c3e5c54bd3f7f1`](https://github.com/rullina/kvartal01/commit/19912647dbee4e34e05dbf0d25c3e5c54bd3f7f1). После контрольного [`b456f2d`](https://github.com/rullina/kvartal01/commit/b456f2dd31692b2a695a1b7cb01d1aae9fa448de) поменялись только доска и сводка.

## Заезд RayFire

Ручной запуск с `build_local=true` прошёл 26 тестов и проверил упаковку в Windows PowerShell. Задание `RayFireCar.exe` пропущено. В логе `LOCAL_MODE` пустой, поэтому условие для выделенного Windows-раннера не выполнено. Свежих кадров и `runs.log` заезда пока нет. [Запуск Actions](https://github.com/rullina/kvartal01/actions/runs/50212514460)

Последний подтверждённый чёрный экран возникал при запуске Win64 на `b604866`. Журнал фиксирует Unity 6000.3.30f1, инициализацию D3D11 и PhysX и штатное завершение. Строк запуска сцены RayFireCar в нём нет. После исправления материалов URP владелец сообщил о рабочем окне на обновлённой сборке. SHA этого локального EXE, версия RayFire и результаты контактов по журналу ещё не подтверждены. [История запусков в PR #116](https://github.com/rullina/kvartal01/pull/116)

Для прогона на Windows распаковать [архив запуска на проверяемом SHA](https://github.com/rullina/kvartal01/actions/runs/50212514460/artifacts/17188074707) рядом с `FirstRun-Unity.cmd` в чистой рабочей копии. Архив прошёл проверку CRC и SHA-256, внутри три скрипта запуска.

```bat
Check-RayFireCar.cmd
```

Для EXE, уже собранного из этого SHA, из корня рабочей копии можно запустить только проверку. Она сверит `rayfire-car.txt` с `HEAD`.

```bat
powershell -NoProfile -ExecutionPolicy Bypass -File tools\unity-project\Test-CarPlayer.ps1
```

Отчёт будет в `unity\Kvartal01.RayFireSpike\Build\RayFireCar\check-*`. В `runs.log` ожидаются лёгкий контакт с целой стеной, четыре сильных удара с ненулевым числом физических тел и три сброса. Для визуальной приёмки нужны `1-start.png` и `1-impact.png` с различимыми стеной и обломками. При сбое сохранить `runs.log` и `player.log` из той же папки.

## Проверки кода стенда

Linux, .NET SDK 8.0.428, тот же SHA.

```sh
dotnet test 'unity/Kvartal01/Tests~/FractureSpike'
dotnet test 'unity/Kvartal01/Tests~/Destruction'
dotnet test 'unity/Kvartal01/Tests~/DestructionUnity'
dotnet run --project 'unity/Kvartal01/Tests~/Fracture'
```

Прошли 26, 38 и 9 тестов соответственно. Дополнительно прошли 525 проверок `Fracture`. Приёмка контактов, визуальных обломков и сброса в RayFire остаётся открытой. [Задача #109](https://github.com/rullina/kvartal01/issues/109)
