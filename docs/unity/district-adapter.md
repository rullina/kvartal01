# Unity-адаптер района (U-20: данные и геометрия)

Репозиторий: https://github.com/rullina/kvartal01.
Код адаптера: `unity/Kvartal01/Assets/Kvartal/World/DistrictUnity/` (`Kvartal.World.District.Unity.asmdef`).
Тесты на заглушках `UnityEngine`: `unity/Kvartal01/Tests~/DistrictUnity/`.

Папка `DistrictUnity` вынесена рядом с `District` (по тому же правилу, что `Core/StateUnity` и `School/DestructionUnity`), чтобы существующие тесты эталонного паритета `Tests~/District` (компилирующие `World/District/**/*.cs`) не тянули зависимости `UnityEngine`.

## Состав адаптера

- **`DistrictAxes.cs`** — перевод координат Godot (`-Z`) ↔ Unity (`+Z`), разложение `Xf` в TRS (`Vector3`, `Quaternion`, `Vector3`) и `Matrix4x4`, преобразование углов `YawRadToUnity`, цветов `Rgba` → `Color` и слоя `Kvartal.World` (8).
- **`UnityDistrictSink.cs`** — реализация `IDistrictSink`:
  - пакетная группировка экземпляров по `(MeshKind, MatKind, shadow)` в `DistrictInstanceBatch`. Матрицы, цвета и `customData` разделены на группы до 511 экземпляров для обычного вызова `Graphics.RenderMeshInstanced` с неравномерным масштабом;
  - создание плоскостей земли `GroundPlanes` (с хуком `OnGroundPlaneCreated` для шейдера земли);
  - создание статических коллайдеров `Solid` (центр `y0 + h/2`, поворот `-a`) и укрытий `Cover` с применением `CoverMovedZ` (с учётом смены знака Z);
  - размещение запросов `CoverModel` (скамейка, контейнер), надписей `Signs` и фонарей `Lamps` (`Light` Spot/Point, лампочки `Bulb_*`, коллайдеры опор).
- **`UnityDistrictBuilderBehaviour.cs`** — `MonoBehaviour` запуска 6 портированных этапов (`ground`, `stadium`, `yard`, `trees`, `cover_props`, `lamps`) по меткам RNG из `district_data.json` и доступа к `DistrictBlocksData.All`.

При подключении к сцене нужно передать метки RNG и планы в `BuildAll`, вызвать отрисовку пакетов и настроить визуалы земли, лампочек, укрытий и надписей.

## Ограничения проверки

- Локально проверены компиляция и тесты `dotnet test` на Linux (.NET 8) против минимальных заглушек `UnityEngine` с загрузкой реальных `district_data.json` и обновлённого `district_geometry.json` (коммит `7d80c8b`, стабилизированное округление прожекторов PR #78), регрессия `Tests~/District`, а также `gen_meta.py --check`.
- **НЕ проверено:** Windows, реальный редактор Unity 6 (компиляция `.asmdef`, `Graphics.RenderMeshInstanced`, материалы/шейдеры URP, реальное затенение `Light` Spot/Point), видеокарта, FPS, звук в наушниках.
