# Импортёр мира Unity (U-01b)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Читает выгрузку мира v2 ([export-format.md](export-format.md), U-01, PR #15) и собирает мир в Unity. Заявка в issue #14, PR #39.

**Статус: разбор и перевод данных готовы и проверены dotnet-тестами; Unity-часть написана, но в Unity не запускалась (в облаке редактора нет).**

## Состав

| Путь | Что | Проверено |
|---|---|---|
| `unity/Kvartal01/Assets/Kvartal/World/*.cs` (`Kvartal.World`, без UnityEngine) | `MiniJson`, `WorldReader` (world.json → `WorldDoc`), `WorldPackage` (меши, экземпляры, `Validate()` как `verify_export.py`), `Conv` (Godot→Unity), `MaterialMapper`, `ColliderMapper`, `LightMapper`, `GradientBaker` | 41 тест dotnet |
| `…/World/Runtime` (`Kvartal.World.Runtime`) | `WorldTag` (путь Godot, область, группы, meta), `InstancedMeshGroup` (замена `MultiMeshInstance3D`, `Graphics.RenderMeshInstanced`) | только компиляция против API Unity 2021.3 (NuGet `UnityEngine.Modules`); `UnityEditor` на заглушках |
| `…/World/Editor` (`Kvartal.World.Editor`) | `WorldImporter` и окно «Kvartal → Мир → Импортировать выгрузку мира…» | то же; в Unity не запускалось |
| `unity/Kvartal01/Tests~/World` | тесты на образце `fixture/` (380 КБ, вырезан из настоящей выгрузки скриптом `tools/unity-export/world/slice_fixture.py`) | CI: `dotnet.yml` |

## Как запускать

1. Выгрузка: `godot --headless --path . -s tools/unity-export/world/export_world.gd -- --out=/tmp/world` (см. export-format.md).
2. Тесты: `dotnet test unity/Kvartal01/Tests~/World`. Полная выгрузка вместо образца: `KVARTAL_WORLD_EXPORT=/tmp/world dotnet test unity/Kvartal01/Tests~/World` (168 мешей, 114 998 треугольников, 39 974 экземпляра разобраны без ошибок).
3. В Unity (после U-00, нужен URP): меню «Kvartal → Мир → Импортировать выгрузку мира…» или батч:
   `Unity -batchmode -quit -projectPath unity/Kvartal01 -executeMethod Kvartal.World.Editor.WorldImporter.ImportFromCommandLine -world-export /tmp/world [-repo-root КОРЕНЬ] [-world-scope district|school]`.
   Результат: `Assets/Generated/World/{Meshes,Materials,Textures,Collision}`, префаб `KvartalWorld.prefab`, `import-report.txt` (что не перенесено). Папка в `.gitignore`.

## Что и как переносится

- **Координаты:** `S = diag(1,1,−1)`: вершины и нормали `S·v`, `V → 1−V`, индексы без изменений; поза узла → `Trs` (знак определителя уходит в масштаб X). Узлы лежат плоско под корнями `district` и `school` с мировыми позами; путь Godot хранит `WorldTag.path`.
- **Меши:** один `Mesh` на `id`, подмеши по поверхностям, 32-битные индексы при >65535 вершин, тангенты `RecalculateTangents`.
- **MultiMesh:** `InstancedMeshGroup` с матрицами (нулевой масштаб не рисуется, но остаётся в массиве: индекс `j*nu+i` разрушаемых стен не сдвигается), цвет и custom в массивах.
- **Материалы `standard` → URP Lit/Unlit:** `smoothness = 1−rough`, cull Godot 0/1/2 → Unity _Cull 2/1/0, прозрачность alpha/scissor/hash → Transparent/Alpha Clip, UV tiling и offset с поправкой на переворот V (`offsetY' = 1 − scaleY − offsetY`), эмиссия `цвет × энергия`. Текстуры `res://` копируются из репозитория (`repoRoot`), `embedded:` берутся из выгрузки, `gradient:N` запекаются в PNG.
- **Материалы `shader` (30 из 72):** серо-фиолетовая заглушка с именем шейдера; параметры остаются в `WorldDoc` для Shader Graph (U-20…U-22).
- **Тела:** `box/sphere/capsule` → коллайдеры; `cylinder` → выпуклый меш (24 грани), `convex` → выпуклый `MeshCollider`, `trimesh` → `MeshCollider` на меше выгрузки, `plane` → бокс 2000×1×2000 под плоскостью. `rigid` → `Rigidbody` (frozen → kinematic), `animatable/character` → kinematic, `area` → триггер, `enabled=false` → неактивный объект. Слой Unity = 8 + младший бит маски Godot (≤31); исходные маски сохранены в `WorldTag`. Матрицу столкновений слоёв делает U-00.
- **Свет:** omni → Point, spot → Spot (`spotAngle = 2·angle`), directional; множитель `energy → intensity` в окне (по умолчанию 1, подбор по сверке U-03).
- **Маркеры:** пустые объекты с `WorldTag` (группы `PlayerSpawn`, `PoliceStop*`, `HeliPath*`…); **надписи:** `TextMesh` (размер приблизительный).
- **Не импортируется:** FogVolume, частицы, `Environment` (задачи U-21 и др.), актёры, машины, навмеш, звук.

## Не проверено и риски

- Unity, URP, сам импорт, видеокарта, Windows, FPS: не проверялись.
- Предположение: `spot_angle` Godot — половина раскрытия конуса (удвоено).
- Зеркало Z меняет рукавность; зелёный канал карт нормалей может потребовать инверсии (проверить глазом в Unity).
- URP Lit не читает цвет вершин и per-instance цвет: часть материалов района выглядит иначе до Shader Graph.
- `LegacyRuntime.ttf` (шрифт надписей) есть в Unity 2022.2+.

## Дальше

1. U-00: проект Unity, URP, слои и матрица столкновений; прогнать импорт на полной выгрузке и посмотреть `import-report.txt`.
2. Сверка кабинета 203 с эталоном #6 и сравнение с кадрами `tests/shots` (U-03).
3. Шейдеры земли, стёкол, неба: U-20…U-22; per-instance параметры из `WorldTag.instanceParam*`.
