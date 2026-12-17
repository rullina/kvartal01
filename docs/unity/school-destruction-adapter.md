# Unity-адаптер разрушения школы (U-23 + стыковка с `IFractureProvider`)

Репозиторий: https://github.com/rullina/kvartal01.
Код адаптера: `unity/Kvartal01/Assets/Kvartal/School/DestructionUnity/` (`Kvartal.School.Destruction.Unity.asmdef`).
Тесты на заглушках `UnityEngine`: `unity/Kvartal01/Tests~/DestructionUnity/`.

Папка `DestructionUnity` вынесена рядом с `Destruction` (как `Core/StateUnity` рядом с `Core/State`), чтобы существующие тесты чистой логики `Tests~/Destruction` (компилирующие `School/Destruction/**/*.cs`) не тянули зависимости `UnityEngine`.

## Состав адаптера

- **`DestructionAxes.cs`** — перевод координат Godot (`-Z`) ↔ Unity (`+Z`), базисов `Basis3` → `Quaternion`, угловых скоростей, слоёв `Kvartal.World` (8) и `Kvartal.Debris` (12), а также константы идентификаторов материалов из `School/Fracture/Data/*.json` (`brick_exterior`, `partition`, `glass_window`, `wood_furniture`, `barricade_desk`).
- **`UnityDestructionEffects.cs`** — интерфейс `IDestructionEffectsSink` (пыль, осколки стекла, щепки, звуки, события `FractureEvent`) и `UnityDebrisManager` (`MonoBehaviour`, реализация `ISchoolHost`):
  - спавнит `Rigidbody` + `BoxCollider` для одиночных обломков (`SpawnDebris`), составных кусков стен (`SpawnChunk`: крупные `Area >= 0.45 м²` идут на слой `World`, мелкие — на `Debris`), досок баррикады (`SpawnBoard`) и `FracturePiece` из `IFractureProvider`;
  - ведёт лимит `DebrisBudget` (260 тел, удаление старых, заморозка `isKinematic = true` через 9 с при скорости `< 0,3 м/с`).
- **`UnitySchoolWallBehaviour.cs`** — `MonoBehaviour` + `IBulletTarget` + `ISurface`:
  - при `SchoolWall.CellsChanged` переиспользует и перестраивает `BoxCollider` по склеенным `CollisionRects` и собирает массив `WallCellInstance` (`CustomData` сколов/копоти для шейдера);
  - при подключённом `IFractureProvider` запрашивает стадии/события для ячейки под точкой попадания и отправляет их в `IDestructionEffectsSink`.
- **`UnityGlassPaneBehaviour.cs`** — `MonoBehaviour` + `IBulletTarget` + `ISurface`:
  - в профиле `parity` (или без провайдера) бьёт стекло с первого попадания и передаёт `GlassShatter` + мировые треугольники осколков на полу в `IDestructionEffectsSink`;
  - в профиле `staged` (`DataFractureProvider` со `StagedProfile`) проходит промежуточные стадии трещин (`cracked` → `spiderweb` → `broken`), не разбивая окно до обнуления `Hp`.
- **`UnityBarricadeDeskBehaviour.cs`** — `MonoBehaviour` + `IBulletTarget` + `ISurface`:
  - прикладывает импульс `AddForceAtPosition` к `Rigidbody`, отправляет щепки и звуки (включая события `IFractureProvider`), а при поломке снимает флаг укрытия `IsCover` и спавнит 6 досок.
- **`UnitySchoolDestructionCoordinator.cs`** — координатор взрывов (`BlastField.ApplyBlast` + опциональный `WorldBreaker.ApplyBlast`): разрушает стены, бьёт стёкла в радиусе ударной волны, размораживает и толкает мебель (`PropKick`).

## Ограничения проверки

- Локально проверены только компиляция и тесты `dotnet test` на Linux (.NET 8) против минимальных заглушек `UnityEngine` + регрессия `Tests~/Destruction` и `Tests~/Fracture`, а также `gen_meta.py --check`.
- **НЕ проверено:** Windows, реальный редактор Unity 6 (компиляция `.asmdef`, физика PhysX `BoxCollider`/`Rigidbody`, инстансинг шейдера стен), видеокарта, FPS, звук в наушниках.
