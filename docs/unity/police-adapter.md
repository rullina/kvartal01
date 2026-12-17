# Unity-адаптер полиции и вертолётов (U-53)

Адаптер связывает чистую C#-логику `Kvartal.Vehicles.Police` (`PoliceCar`, `PoliceHeli`, `BezierPath`, `ICarEnvironment`, `IHeliEnvironment`) с Unity 6 (URP) и контрактами `Kvartal.Contracts`.

## Состав

- `unity/Kvartal01/Assets/Kvartal/Vehicles/Police/Kvartal.Vehicles.Police.asmdef` — сборка чистой логики (`noEngineReferences: true`, ссылка на `Kvartal.Contracts`).
- `unity/Kvartal01/Assets/Kvartal/Vehicles/PoliceUnity/Kvartal.Vehicles.Police.Unity.asmdef` — сборка Unity-адаптера.
- `PoliceAxes.cs` — перевод осей Godot (`−Z` вперёд, правая система) ↔ Unity (`+Z` вперёд, левая система), перевод углов Эйлера `(rx, ry, rz) → (−rx, −ry, +rz)` для `PoliceCar` и `PoliceHeli.Rotation`, слои `CollisionLayers` (`World = 8`, `Hitbox = 9`, `Vehicle = 10`, `Debris = 12`).
- `UnityPoliceEffects.cs` — приёмники `IPoliceCarEffectsSink`, `IPoliceHeliEffectsSink` (включая `OnHeliShot` для вспышки/звука/нагрева), `IPoliceBallisticsSink` и `UnityPoliceGroundProbe` (`ICarEnvironment` поверх `Physics.Raycast` по `WorldMask` или делегата `GroundSampler`).
- `UnityPoliceCarBehaviour.cs` — `MonoBehaviour`, `IBulletTarget`, `ISurface` (`IsVehicle = true`, `SurfaceMeta = "metal"`): оборачивает `PoliceCar` (`"uaz"` / `"swat"`), синхронизирует позицию (`SwayY`/`WreckHop`), поворот (`Yaw`, `Pitch`, `WreckPitch`, `WreckRoll`), вращение колёс (`WheelSpin`), раскрытие дверей (`DoorAngle`) и мигалки (`RedPhase`, `LightPulse`, выключение после взрыва).
- `UnityPoliceCarHitbox.cs` — `MonoBehaviour`, `IBulletTarget`, `ISurface` на слое `Hitbox`: позволяет разбивать коллайдер машины на дочерние зоны (`0 = engine`, `1 = body`, `2..3 = wheel`) и пробрасывает `ShapeIndex` в `UnityPoliceCarBehaviour`.
- `UnityPoliceHeliBehaviour.cs` — `MonoBehaviour`, `IHeliEnvironment`: оборачивает `PoliceHeli` (`"police"` EC135 / `"gunship"` Ми-35), вращает несущий и хвостовой винты по `Rpm`/`TailSpin`, управляет прожектором (`SearchOn`/`SearchAim` + `searchLightLookOffsetEuler`), наводит турель (`AimGun` + `gunLookOffsetEuler`), отправляет выстрелы в `IPoliceBallisticsSink` и пробрасывает `Heli.Shot` в `IPoliceHeliEffectsSink.OnHeliShot`.
- `UnityPoliceSceneSink.cs` — опциональный готовый `MonoBehaviour`-приёмник `IPoliceCarEffectsSink`, `IPoliceHeliEffectsSink` и `IPoliceBallisticsSink` поверх стандартных `ParticleSystem`, `AudioSource` и делегатов HUD/камеры/баллистики.
- `UnityPoliceHeliHitbox.cs` — `MonoBehaviour`, `IBulletTarget`, `ISurface` на слое `Hitbox`: проставляет `BulletHitInfo.Zone` (`"body"`, `"engine"` ×1.5, `"tail"` ×2.0, `"boom"`, `"wing"`) и передаёт попадание в `UnityPoliceHeliBehaviour.OnBullet`.

## Тесты

- `unity/Kvartal01/Tests~/PoliceUnity/` — 8 модульных тестов адаптера против минимальных заглушек `UnityEngine`:
  - УАЗ: движение по пути Безье, вращение колёс, приезд и открытие дверей, 3 попадания в мотор (`ShapeIndex = 0`), взрыв, подброс остова, выключение мигалок.
  - Броневик SWAT: рикошет от брони (`CarFx.ArmorSpark`) без урона от стрелкового оружия и взрыв только при `Explode(force: true)`.
  - Дочерний хитбокс машины (`UnityPoliceCarHitbox`), проброс `Heli.Shot` → `OnHeliShot` (`MuzzleHeat`, `PlayFar`, `PlayReport`) и поправочные углы `gunLookOffsetEuler` / `searchLightLookOffsetEuler`.
  - Полицейский вертолёт EC135: множители зон `UnityPoliceHeliHitbox` (`engine` ×1.5, `tail` ×2.0), переход стадий дыма/огня, падение (`Crash`), крушение (`Wreck`), вращение винтов и наведение прожектора.
  - Ударный вертолёт Ми-35 (`gunship`): неуязвимость с подсказкой брони (`Message`), автоматический и ручной огонь (`FireManualUnity` → `IPoliceBallisticsSink`), тряска камеры от потока винта (`Shake`).
- Существующие тесты чистой логики `unity/tests/Kvartal.Police.Tests` (25 тестов против `tests/vectors/police.json`) не затронуты и проходят полностью.
