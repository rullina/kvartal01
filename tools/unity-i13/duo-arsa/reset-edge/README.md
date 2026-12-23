# Изолированный тест ARSA: край модели и два пересоздания

Тест не меняет поведение игры. Профиль из DuoFighter: 1,78 м, 75 кг, muscle=1, seed=1301; конструктор греет 45 фиксированных шагов. Тестируется исходный C# NativeBody.DuoArsa с реальным Linux ARSA. Файл D2.1 используется только локально.

## Linux

Из корня Kvartal01, после сборки ARSA по docs/unity/duo-arsa.md. Нужны Python 3 c numpy/scipy, .NET 8, библиотека с экспортом kv_duo_arsa_part.

```sh
set -eu
repo=$PWD
t=$repo/tools/unity-i13/duo-arsa/reset-edge
# Укажите абсолютный путь к каталогу, созданному duo-arsa/build.py.
: "${ARSA_LINUX:?set ARSA_LINUX to the native library directory}"
output=$(mktemp -d)
python3 "$t/prepare.py" "$repo" "$ARSA_LINUX/libarsa_c_abi.so" "$output"
dotnet build "$t/EdgeProbe.csproj" -c Release -p:GameRepo="$repo" --disable-build-servers
LD_LIBRARY_PATH="$ARSA_LINUX" dotnet "$t/bin/Release/net8.0/EdgeProbe.dll" "$output/rays.csv" > "$output/adapter.csv"
LD_LIBRARY_PATH="$ARSA_LINUX" dotnet "$t/bin/Release/net8.0/EdgeProbe.dll" "$output/rays.csv" > "$output/repeat.csv"
cmp "$output/adapter.csv" "$output/repeat.csv"
sha256sum "$output/"{rays,adapter}.csv   # bash
```

Поля rays: в метрах, оси Unity относительно начала бойца. `d2_margin` и `native_margin`: положительное значение означает заход внутрь проекции на XY; это не расстояние по лучу. Капсула радиусом 0,095 и половиной осевого отрезка 0,015 м относится только к указанному профилю. Ориентация и центры нативной капсулы непосредственно из ARSA; сфера D2 аналитически восстановлена по bind-иерархии и торсовой цепи Officer.Apply. PhysX здесь нет. Лучам, не пересекающим D2, подставляется контрольная точка на глубине центра; при обычной игре такой вызов до адаптера не дойдёт. В adapter одна строка на case/frame/reset. Состояние перед воздействием и на следующем шаге хешируется по всем 17×7 float. Предыдущее тело дополнительно выводится из покоя перед Dispose. На типичном результате промах не меняет HP. Здесь нет мира машины/двора, сцен Unity и ввода B.

## Реальная сцена Unity (отдельный, не исполненный здесь контроль)

Только для **одноразовой тестовой копии**: скопировать UnityEdgeObserver.cs из этой папки в Assets/Kvartal/Zvezda/ проекта Unity. Пересобрать Win64, поставить нативные плагины штатным tools/unity-i13/native.py. Наблюдатель находится вне Assets в обычном проекте и не вносит изменений в release. При наличии файла в тестовом плеере он бездействует без указанного флага.

```
Kvartal01.exe -kvDuo -duoTrace -duoEdgeAudit -logFile edge.log
```

Не добавлять -duoCheck. Оставить машину, камеру и бойцов нетронутыми. Дождаться кадров >=30 (0,5 с симуляции), нажать B, дождаться появления нового двора и снова >=30 кадров, затем ещё раз B. Во всех трёх сценах дать отработать минимум 30 fixed ticks. Не заменять B кнопкой «Сброс» панели F2. Наличие флага само по себе не доказывает запуск диагностики.

```sh
python3 tools/unity-i13/duo-arsa/reset-edge/check_scene.py edge.log scene.csv
```

Ожидаются ровно 2 события KV-RANGE RESET, 3 разных handle сцены, 63 строки (3 поколения × 3 тика × 7 лучей, мировой луч в поколениях идентичен). Выход 0: выбранные лучи не изменили результат, геометрия совпала до 0,01 мм; 2: измеренное расхождение, а не автоматическое доказательство бага; остальные ошибки: несостоятельный/неполный прогон. Поля сохраняют PhysX попадание именно в SphereCollider головы, ближайший среди бойцов, центры bounds и Transform, центр/поворот нативной головы и настоящий индекс ARSA. Коллизии двора, камера, путь выстрела D1, история конкретного пользовательского выстрела и общая ручная приёмка этим тестом не проверяются.
