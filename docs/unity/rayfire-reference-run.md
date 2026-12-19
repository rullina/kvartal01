# Повтор приёмки стены RayFire на ПК

Ветка `unity/rayfire-car-repro` в [rullina/kvartal01](https://github.com/rullina/kvartal01) собирает стенд на точном SHA успешной Win64-приёмки `b456f2dd31692b2a695a1b7cb01d1aae9fa448de`. Приёмка выполнена на Windows 11 и RTX 3060 с Direct3D 11. [Запись #109](https://github.com/rullina/kvartal01/issues/109#issuecomment-7839241515) · [Журнал](https://github.com/rullina/kvartal01/blob/ddca20f4dc05a673ebcad56287d294cdfc8ad63d/docs/unity/evidence/i07-rayfire-win64-b456f2d/runs.log) · [Отчёт #128](https://github.com/rullina/kvartal01/pull/128)

## Сборка и автозаезд

Нужны Windows x64 с активной графической сессией, Git, Windows PowerShell, активированная Unity 6000.3.30f1 с Windows Build Support (Mono) и локальный пакет RayFire 2 v2.13 (`.unitypackage`, Asset Store #342492). Потребуется место для рабочей копии и кэша Unity. Из корня ветки выполните:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\unity-project\Test-RayFireReference.ps1 -RayFire "D:\Packages\RayFire.2.v2.13.14.Sep.2026.unitypackage"
```

Без `-RayFire` штатный скрипт ищет пакет в кэше Unity Asset Store и в «Загрузках». Если установлено несколько версий RayFire, укажите файл 2.13 явно. Для Unity вне стандартного каталога Hub укажите `-Editor "D:\Unity\6000.3.30f1\Editor\Unity.exe"`.

Скрипт создаёт свежую рабочую копию `builds/rf-*` на закреплённом SHA, затем вызывает штатный `First-Run.ps1 -CarDemo` и `Test-CarPlayer.ps1`. Первый импорт выполняется командой Unity `-importPackage` в `unity/Kvartal01.RayFireSpike` внутри этой копии. Сборка двора использует основной проект `unity/Kvartal01` и штатный `FirstRun-Unity.cmd` без параметров RayFire.

Журнал импорта и сборки сохраняется в `builds/rf-*/unity/Kvartal01.RayFireSpike/Logs/car-*/rayfire/` (`unity-import-package.log`, `unity-build.log`). `rayfire-car.txt` рядом с EXE содержит полный SHA. Автозаезд пишет `runs.log`, `player.log` и восемь PNG в `builds/rf-*/unity/Kvartal01.RayFireSpike/Build/RayFireCar/check-*`. Сохраните нужные журналы и кадры перед удалением рабочей копии.

Ожидаемый результат из журнала Win64: лёгкое касание при 2,00 м/с и `run=1 check=light_ok`, четыре сильных удара с физическими обломками, три строки `reset` и `run=4 check=passed`. Проверьте по PNG видимые обломки после каждого удара и целую стену в начале заездов 2–4. В журнале плеера должны быть Unity 6000.3.30f1, RayFire 2.13 и SHA `b456f2d…`.
