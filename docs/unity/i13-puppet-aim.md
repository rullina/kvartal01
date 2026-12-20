# I-13 · Прицел и потеря опоры

Опыт в ветке [bodies/i13-puppet-aim](https://github.com/rullina/kvartal01/tree/bodies/i13-puppet-aim) репозитория rullina/kvartal01. [Материалы и версии](../../credits/officer-impact-lab.md) · [Стандартный стенд](officer-impact-lab.md) · [Контроль D2 из #220](https://github.com/rullina/kvartal01/actions/runs/50575956408) · [Исходный RootMotion](https://github.com/rullina/kvartal01/actions/runs/50601559031)

## Как получить тот же плеер

Нужны Unity 6000.3.30f1 с поддержкой сборки Windows Mono, Python 3 и два архива из [банка владельца](https://github.com/rullina/assets/releases/tag/final_lk_puppet). В примере архивы лежат в D:\I13-packages. Загружайте оба целиком. Скрипт распаковывает их в отдельную рабочую копию, там же размещает адаптер и тесты. Не добавляйте распакованные файлы в Git.

Из корня репозитория на ветке опыта в PowerShell выполните команды ниже. Используйте свободный путь для рабочей копии.

```powershell
git worktree add --detach ..\I13-run HEAD
Set-Location ..\I13-run
py -3 tools\unity-demo\stage_i13_rootmotion.py D:\I13-packages unity\Kvartal01
if ($LASTEXITCODE) { throw "Проверьте импорт пакетов" }
$unity = "C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe"
$build = Start-Process -Wait -PassThru -FilePath $unity -ArgumentList @(
  "-batchmode", "-quit", "-projectPath", "`"$PWD\unity\Kvartal01`"",
  "-executeMethod", "Kvartal.OfficerImpactLab.Editor.OfficerLabBuild.BuildWin64",
  "-logFile", "`"$PWD\officer-build.log`""
)
if ($build.ExitCode) { throw "См. officer-build.log" }
$player = "$PWD\unity\Kvartal01\Build\OfficerImpactLab\Win64\OfficerImpactLab.exe"
& $player -kvOfficerRootMotion -kvOfficerPairs
```

| Ключи OfficerImpactLab.exe | Что открывается |
| --- | --- |
| Без ключей | D2 |
| `-kvOfficerRootMotion -kvOfficerPairs -kvOfficerLegacy` | Исходное управление из 4140c1a |
| `-kvOfficerRootMotion -kvOfficerPairs` | Новое управление |

В панели смотрите название в верхней строке. Метка D2 означает, что адаптер не включён. Обычная команда `Kvartal01.exe -kvOfficerLab` из #223 открывает стенд D2. Для опыта нужны оба пакета и отдельная сборка, указанная выше. Ветка #227 с «Балансом» в сравнение не входит.

При входе проигрывается B50. «Контроль» выбирает стойку, «Импульс без тумбы» выбирает боковой толчок. Пробел запускает дубль, C меняет камеру, R повторяет. Флажок «Метки замеров» отключает вспомогательную графику.

## Как записать пары

В той же консоли, после закрытия ручного просмотра, запустите два прохода. Не меняйте размер окна. Кадры и CSV остаются в каталоге рядом с рабочей копией.

```powershell
$run = Join-Path (Split-Path $PWD.Path) ("I13-" + (Get-Date -Format yyyyMMdd-HHmmss))
foreach ($v in "before","after") {
  $options = @("-force-d3d11", "-screen-fullscreen", "0", "-screen-width", "960", "-screen-height", "540",
    "-kvOfficerRootMotion", "-kvOfficerPairs", "-kvOfficerCheck", "`"$run\i13-$v`"",
    "-kvOfficerSource", (git rev-parse HEAD))
  if ($v -eq "before") { $options += "-kvOfficerLegacy" }
  $take = Start-Process -Wait -PassThru -FilePath $player -ArgumentList $options
  if ($take.ExitCode) { throw "Обрыв прогона $v" }
}
py -3 tools\unity-demo\i13-rootmotion\verify_comparison.py "$run\i13-before" "$run\i13-after"
```

Оба прохода используют один Generic-риг D2Swat, 14 динамических тел общей массой 73,2 кг, тот же профиль винтовки, трение 0,65 и шаг 1/60 с. У каждого сценария 24 тика предварительного движения. Задание входа происходит на тике 0. В двух ракурсах сохраняется каждый второй тик до 144 включительно. Камеры переключаются без продвижения физики.

- A01-control держит цель в (0, 1,40 м, 5 м) без входящего воздействия. В режиме игры цель на 22 см ниже глаз наблюдателя. Вектор выстрела берётся из события shot до симуляции. Для сравнения с видимым стволом используется axis из frames.csv за тот же тик.
- A01-open подаёт 28 Н·с по +X в локальную точку груди (0, 0,08 м, 0,04 м). В events.csv сохранён принятый импульс. У кинематического D2 из #220 такой вход игнорируется.
- B50 проводит попадание через BulletSimulator. Команда упасть приходит из правил урона. Этот дубль измеряет переход после команды, а способность контроллера самостоятельно распознать потерю опоры остаётся отдельным вопросом. Сравнение заканчивается до подъёма, полная временная шкала есть в CSV.

В events.csv записи pose/clip и pose/mapped показывают положение дула и ось до и после физики. В pose/torso записаны центр груди и вектор от таза к груди, в pose/arms — правая кисть и вектор от неё к левой. В pose/drive записаны центр кости головы, веса притяжения к позе и мышц, затем демпфер. Ось и точки окончательной позы находятся в frames.csv. Зазор кисти при отпущенном хвате не является ошибкой прицеливания.
