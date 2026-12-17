# U-12: порт баллистики и урона (Kvartal.Core/Ballistics)

Репозиторий: rullina/kvartal01. PR #21. Статус: логика готова и проверена по векторам Godot, Unity-часть не запускалась.

## Что где

| Файл | Что делает | Откуда |
|---|---|---|
| `unity/Kvartal01/Assets/Kvartal/Core/Ballistics/BulletSimulator.cs`, `Bullet.cs` | пули: скорость, гравитация, сопротивление, луч за кадр, свист, разбор попадания, выбор поверхности | `scripts/ballistics.gd` |
| `ActorHealth.cs` | hp человека: зоны ×4/×1/×0,45/×0,6, плита SWAT ×0,75, огонь | `actor.gd` (`on_bullet`, `apply_fire`), `hitbox.gd` |
| `PlayerHealth.cs` | урон игроку, пули выше головы в приседе и лёжа, взрыв, тряска | `player.gd` (`damage`, `bullet_hit`, `apply_blast`) |
| `DamageOverlay.cs` | красный край, стрелки (слияние, максимум 4, затухание), пульс при hp ≤ 30, `HurtMeter` | `core/damage.gd`, `hud.gd` (`hurt`) |
| `Contracts.cs` | `IBulletTarget`, `IBulletCollider`, `IBulletWorld`, `BulletHitInfo` | утиная типизация `bullet_hit`, meta `surface`, группа `vehicle` |
| `UnityBulletWorld.cs` | адаптер Unity (`#if UNITY_5_3_OR_NEWER`): `Physics.RaycastNonAlloc`, `BulletSurface`, `BulletSystem` | Unity |
| `unity/tests/Kvartal.Core.Tests` | xUnit, 31 тест | — |
| `tests/ballistics_vectors.gd/.tscn`, `tests/vectors/ballistics.json` | снимает и проверяет векторы в настоящей игре | Godot |

## Как проверить

- Godot: `godot --headless --fixed-fps 60 --path . tests/ballistics_vectors.tscn` (сверка с файлом; `-- --write` пересняет векторы после намеренной правки `ballistics.gd`, `actor.gd`, `player.gd`, `damage.gd`).
- C#: `dotnet test unity/tests/Kvartal.Core.Tests` (нужен .NET 8; CI `.github/workflows/dotnet.yml`).

## Допуск (по просьбе в таблице U-12)

Траектории пуль покадрово: расстояние до точки Godot меньше 2e-5 м (порядок float32/double из GDScript повторён; проверено и на 5e-6). Нормаль и скорость попадания: 1e-3 и 1e-4. Число кадров до попадания, кадр свиста, причина конца (попадание, 4 с, ниже −50 м), вызванные цели совпадают точно. hp актёров и игрока: 1e-4.

## Решения, которые принял исполнитель (проверь, если не согласен)

1. Ядро считает в осях Godot (правая система, вперёд −Z), потому что векторы сняты там. `UnityAxes` меняет знак Z на границе; рыскание для оверлея `yawGodot = −(Euler Y в радианах)`.
2. Контракты (`IBulletTarget` и др.) лежат рядом с кодом; когда U-00 заведёт `Kvartal.Contracts`, их надо перенести туда одним коммитом. `.asmdef` не добавлялся (его определяет U-00).
3. Баг оригинала сохранён: свои пули (`rifle`, `mg`, `yarik`) не задевают игрока, а пули полиции не исключают его. Перенесён и выбор поверхности: meta `surface` сильнее техники.
4. Мир теста (пол, стены, цели) повторён в `TestWorld.cs` по ящикам; Jolt и Unity PhysX по лучу могут разойтись на стыках, это проверяется только в Unity.

## Не сделано (следующим исполнителям)

- Эффекты по событию `SurfaceImpact`: дырка (декаль), искры, пыль, звук поверхности; трассер из `TracerPlacement`.
- Шейдер красного края `damage.gdshader` и синтез звука сердца; отрисовка стрелок (`DamageOverlay.TryArrow` отдаёт геометрию).
- Слои коллизий Godot → Unity (маска пули без капсул движения, слой 21), `BulletSurface` на префабах, `IBulletTarget` у хитбоксов (U-31), машин и стен (U-23).
- Тест-аналог `hit_feedback` для звуков и отметки HUD (это U-13 и звук).
- Взрыв по актёрам (`Actor.apply_blast`) оставлен модулю актёров.
- Адаптер собирался только против заглушки `UnityEngine`; в самом Unity не компилировался.
