# Unity-адаптер повреждений «Нивы» (U-52)

Репозиторий: https://github.com/rullina/kvartal01.
Код адаптера: `unity/Kvartal01/Assets/Kvartal/Vehicles/NivaUnity/` (`Kvartal.Vehicles.Niva.Unity.asmdef`).
Тесты на заглушках `UnityEngine`: `unity/Kvartal01/Tests~/NivaUnity/`.

Папка `NivaUnity` вынесена рядом с `Niva` (без конфликта с глобом `Vehicles/Niva/**/*.cs` в `Tests~/Niva`).

## Состав адаптера

- **`NivaAxes.cs`** — перевод координат Godot (`-Z` нос) ↔ Unity (`+Z` нос), базисов `Basis`/`Xf` ↔ `Transform`, `RotationXRad` (чтобы не трогать открытый багажник) и слоёв `Kvartal.Vehicle` (10) / `Kvartal.Debris` (12).
- **`UnityNivaParts.cs`**:
  - `UnityNivaPart` (`INivaPart`), `UnityNivaPanelPart` (единая реализация `IPanelPart`, `IMovablePart`, `IHingePart` — один и тот же объект кладётся в `Panels` и `Movables` для бамперов, как требует `docs/unity/niva-damage-port.md`), `UnityNivaGlassPart` (`IGlassPart` с переключением `Original` / `Cracked` / `Laminated`), `UnityNivaMountPart` (`IMountPart` для фар/фонарей/номеров);
  - `UnityNivaRigHelper.BuildPanelSetup`: читает `Mesh.vertices` и `Mesh.colors32` (заполняя белым, если цветов нет), строит `PanelSurface` и регистрирует `Mesh` для обратной заливки в `IPanelPart.Upload` (`SetVertices`, `SetColors`, `RecalculateNormals`, `RecalculateBounds`).
  - `UnityNivaRigHelper.AutoBindFromMap` связывает детали по именам в `NivaRig`. Передайте через `surfaceProvider` читаемые экземпляры мешей для деформируемых панелей.
- **`UnityNivaDamageBehaviour.cs`** — `MonoBehaviour`, реализующий `INivaHost` и `ISparkSink`:
  - связывает `NivaDamage`, `NivaEffects`, `MountSet` и `INivaEffectsSink`;
  - принимает удары в координатах Unity (`ApplyImpactUnity`), пробой подвески (`OnBottomedUnity`), физический шаг (`StepPhysics` / `FixedUpdate`), сброс (`ResetAll`);
  - создаёт и освобождает физические обломки (`Rigidbody` + `BoxCollider` на слое `Kvartal.Debris`, лимит 8 шт., TTL 6 с). Подпишитесь на `OnDebrisSpawned`, чтобы добавить к обломку модель и перенести номер. Повторный `Bind` сбрасывает состояние прежней машины, уничтожение компонента освобождает оставшиеся обломки.

В префабе свяжите события контактов шасси с `ApplyImpactUnity`, подключите `INivaEffectsSink` и проверьте размеры коллайдеров оторванных деталей в разных ориентациях. Размер `BoxCollider` берётся из габаритов `Renderer.bounds`, заданных в мировых осях.

## Ограничения проверки

- Локально проверены компиляция и тесты `dotnet test` на Linux (.NET 8) против минимальных заглушек `UnityEngine` + регрессия эталонных тестов `Tests~/Niva` (19 439 проверок), а также `gen_meta.py --check`.
- **НЕ проверено:** Windows, реальный редактор Unity 6 (компиляция `.asmdef`, реальный `Mesh` из `niva_v2.glb`, материалы трещин и триплекса, PhysX `Collision`, частицы искр/дыма/осколков), видеокарта, FPS, звук в наушниках.
