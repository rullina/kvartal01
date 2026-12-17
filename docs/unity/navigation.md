# Навигация района и школы (U-32)

[rullina/kvartal01](https://github.com/rullina/kvartal01) · [задача #60](https://github.com/rullina/kvartal01/issues/60) · [логика ИИ](ai-port.md)

## Как получить сетки

Из корня проекта в Godot 4.6.2 после `godot --headless --path . --import` запустите две команды. Первая обновит три JSON, вторая заново построит данные и сравнит каждый байт с файлом. Без флага действует проверка.

```sh
godot --headless --path . --script tools/unity-export/navigation/export_navigation.gd -- --write
godot --headless --path . --script tools/unity-export/navigation/export_navigation.gd -- --check
```

Результат лежит в `unity/Kvartal01/Assets/Kvartal/Actors/Navigation/Data/`. Каждый файл самодостаточен. При расхождении, отсутствии сетки или размере от 50 000 000 байт скрипт возвращает ошибку. Сверка входит в `tools/ci-smoke.sh` и `tools/regression.sh`.

| JSON | Источник | Клетка | Радиус агента |
|---|---|---|---|
| district_nav | assets/env/district_nav.tres, целый забор | 0,25 м | 0,5 м |
| district_nav_open | assets/env/district_nav_open.tres, пролом открыт | 0,25 м | 0,5 м |
| school_nav | School/Nav из scenes/school/school_interior.tscn сразу после SchoolNav.bake_from | 0,1 м | 0,3 м |

Версия 1 хранит координаты Godot в метрах. `vertices` содержит тройки X, Y, Z. Размер очередного выпуклого полигона в `sizes` задаёт, сколько следующих индексов из `indices` нужно взять. Нумерация с нуля. В файле также есть `id`, `cellSize`, `cellHeight`, `agentRadius`, `agentHeight`, `agentClimb` и `agentSlope` (градусы).

## Как подключить в Unity

В сборке `Kvartal.Actors.Navigation` вызовите `NavigationSnapshot.Read(textAsset.text).CreateMesh()` для наложения эталона на уровень. Чтение проверяет версию и имя карты, создание Mesh проверяет вершины и индексы, переводит координаты через `UnityAxes` (Z меняет знак) и разбивает грани на треугольники. После сравнения освободите Mesh через `Object.Destroy`.

Для движения нужен запечённый в Unity NavMesh. Запекайте по коллизиям уровня с двумя типами агентов для района и школы, как в [таблице переноса](parity-table.md). При повторном запекании по самому эталону радиус агента сузит проходы второй раз. Район до и после пролома использует один тип агента. Включайте только одно состояние района и меняйте его перед `Crowd.OpenBreach()`. Школьный снимок соответствует целому зданию. После разрушений карту нужно обновлять из текущей геометрии.

- На префабе выберите нужный тип `NavMeshAgent`. Для каждой выдачи из `IPoliceSpawner.Take` или `ICrowdSpawner.CreateCivilian` создайте один `new NavMeshActor(agent, kind)`, где `kind` равен `police`, `swat` или `civilian`. Передайте его существующему `PoliceAI` или `Crowd`. Размещение через `Warp` требует активного агента и подходящей сетки. Ошибка размещения вызывает исключение.
- `TakeCover` и `RunTo` передают цель в `SetDestination`. Бег со скоростью 3,3 м/с, при бегстве 5,4 м/с, остановка за 0,45 м взяты из `scripts/actors/actor.gd`. Пока Unity вычисляет путь, `HasGoal` остаётся истинным. По частичному маршруту агент идёт до доступной точки. Если карты нет или Unity сразу отклонила команду, срабатывает `RouteRejected`. Статус `PathInvalid` после расчёта снимает цель. Отсутствие цели само по себе не подтверждает достижение точки.
- Передавайте падение и подъём через `SetPosture(down, rising)`. Подключите обработчики `Aiming`, `Shooting`, `Panicking` и `Released` к префабу. При удалении вызовите `Free()`. Адаптер работает с командами ИИ и не создаёт персонажа, оружие или звук.

## Проверки

```sh
dotnet test unity/Stubs~/AdapterCheck
dotnet run -c Release --project unity/Kvartal01/Tests~/AI
godot --headless --fixed-fps 60 --path . res://tests/school_nav.tscn
```

В AdapterCheck заглушки подставляют результат поиска пути. Тесты читают все три файла и проверяют ориентацию граней после переноса. В школе обход по общим рёбрам треугольников связывает вход с семью точками из `tests/school_nav.gd` на двух этажах. Отдельные сценарии вызывают настоящий C#-код полиции и толпы. `school_nav.tscn` проверяет маршруты и пересборку после пробоины в Godot.

**Проверка на ПК ещё нужна.** В Unity 6 проверьте путь от входа через главную лестницу в 203, выход с чёрной лестницы и смену карты при проломе в заборе. Для школы используйте точки из `tests/school_nav.gd` со сменой знака Z. Убедитесь, что агент остаётся на нужном этаже и путь полный (`PathComplete`). Сверьте движение, узкие двери и обновление сетки после разрушений.
