# Эффекты: взрывы, горелка, обломки, тряска на C# (U-60)

Репозиторий: rullina/kvartal01. Код: `unity/Kvartal01/Assets/Kvartal/Fx/` (asmdef `Kvartal.Fx`, без ссылок на движок). Тесты: `unity/Kvartal01/Tests~/Fx` (`dotnet run -c Release`, шаг в `.github/workflows/dotnet.yml`). Золотая трасса: `tests/fx_trace.gd` → `tests/golden/fx_trace.json`.

## Что перенесено

| GDScript | C# |
|---|---|
| `scripts/fx/explosion.gd` | `ExplosionSpec` (огни, 6 слоёв вспышки, 5 выбросов частиц, число и разброс обломков, пятно гари, радиусы волны и ламп), `ExplosionPlayback` (ход за 12 с) |
| `VehFx.burst` (cfg частиц) | `BurstSpec`, `PlacedBurst` |
| `scripts/fx/burner.gd` | `BurnerModel`, `BurnerSettings`, `EmitterSpec` |
| `scripts/fx/debris.gd` | `DebrisModel`, `DebrisState` |
| `scripts/fx/cam_shake.gd` | `CamShake` |
| `scripts/fx/soft_dust.gd` | `SoftDust` |
| `scripts/fx/fx_lib.gd` | `FxLib` (слои, таблица материалов частиц, формулы текстур, сила тряски) |

Общее: `Rgba`, `ColorRamp`, `FxCurve` (кривая Godot: кубический эрмит с нулевыми касательными, плюс запечённая на 100 отсчётов), `IFxRandom`.

## Как использовать в Unity

Адаптер читает спецификацию и создаёт узлы: `ExplosionSpec.Build(power)` даёт всё нужное для `ParticleSystem`, света и декали; каждый кадр `ExplosionPlayback.Step(dt)` выдаёт энергию света и масштаб и прозрачность слоёв. Для обломков `PlanDebris(rng)` возвращает список с размерами, скоростями, временем жизни, признаками «угли» и «горит». Тряска: `CamShake.Add(a)`, затем `Step(dt, настройка, есть_камера)` и смещения `HOffset`, `VOffset`. Порядок обращений к генератору совпадает с GDScript, сами числа у Unity свои.

## Сверка с Godot

`tests/fx_trace.gd` создаёт настоящие `Explosion` (мощности 0,5 / 1 / 1,35 / 2,6), `VehBurner` (4 набора), `VehDebris` (5 тел), `CamShake`, `SoftDust` и читает свойства узлов: все параметры CPUParticles3D, огней, слоёв, материалов, коллизий, затем значения при ручных шагах 1/60 с. C# сверяется по всем (7 646 проверок), допуск 2e-5 относительный (в движке многие поля float32). Совпали: параметры 5 выбросов, кривые масштаба (обе версии), градиенты, ход света, слоёв и горелки, тушение и удаление, тряска, пиксели свечения и кольца (с отсечением до 8 бит), таблица материалов.

Снять заново: `godot --headless --fixed-fps 60 tests/fx_trace.tscn -- --out=tests/golden` (проект должен быть импортирован).

## Не перенесено и не проверено

- Шум FastNoiseLite для текстур клуба дыма и гари не воспроизводится побитно: в `FxLib` только формула пикселя при заданном шуме.
- Случайный разлёт обломков и угол пятна гари сверяются по диапазонам, а не по числам.
- Звук (`Sfx.explosion`), удар по актёрам (`apply_blast`), разбитие ламп и луч земли остаются адаптеру; здесь радиусы и сила тряски.
- Не проверено: Unity, `ParticleSystem`, реальные кадры взрыва «до/после», бюджет частиц, Windows, FPS.
