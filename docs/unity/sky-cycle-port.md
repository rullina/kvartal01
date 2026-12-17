# Порт математики неба и цикла суток (U-21, часть про числа)

Репозиторий: rullina/kvartal01. Задача U-21 из [parity-table.md](parity-table.md). Здесь только числа; Volume-профили, Shader Graph неба и лучи (`beams`, `sky.gdshader`, `beam.gdshader`) не сделаны: нужен Unity и решение по URP (см. [render-pipeline.md](render-pipeline.md)).

## Что портировано

| C# (`unity/Kvartal01/Assets/Kvartal/World/Light/`) | Godot | Что |
|---|---|---|
| `DayEveningProfile` | `scripts/light/day_evening_cycle.gd` | Четыре ключевых кадра (k = 0, 0,35, 0,68, 1), `Sample(k)` (цвета и энергии солнца, ambient, тумана, экспозиция, контраст, насыщенность, параметры неба и HDRI, направление солнца и света), яркость фонарей `StreetLampGain`, яркость прожекторов `FloodGain` |
| `SkyCycleModel` | `scripts/district/sky_cycle.gd` | Время цикла (6 минут, `SetTime`, `Tick`, заморозка), `Frame`: что `_apply` выставляет свету, окружению и шейдеру неба (с множителями `look` и общей яркостью), луна, дождь, мокрость, «ночь» и яркость окон, пороги включения фонарей (ЛКГ с seed 7, прожекторы не гаснут), гистерезис поворота света 0,005, `HdriEnergy` |
| `V3`, `Rgba`, `Mathd` | `Vector3`, `Color`, `lerpf`/`smooth` | Те же формулы в float и double, что в Godot |

## Как проверено

`tools/unity-sky/godot/export_sky.gd` запускает настоящие `day_evening_cycle.gd` и `sky_cycle.gd` без правок (двенадцать значений k от 0 до 1, среди них 0, 0,11, 0,35, 0,68, 1; два набора параметров вида; двенадцать заглушек-фонарей; ход времени и заморозка) и пишет эталон `Tests~/Sky/golden/sky_golden.json`. `dotnet run -c Release --project "unity/Kvartal01/Tests~/Sky"` воспроизводит его на C# с допуском 2·10⁻⁵ (Godot хранит float32) и добавляет проверки границ. Исправленное значение в таблице ключей обрушивает сверку (проверено).

Обновить эталон:

```
godot --headless --path . -s res://tools/unity-sky/godot/export_sky.gd -- --out=$PWD/unity/Kvartal01/Tests~/Sky/golden/sky_golden.json
```

## Что должен сделать Unity-адаптер (не сделано)

- Каждый физический или обычный кадр звать `SkyCycleModel.Tick(dt)` (с учётом time scale) и переносить `Frame` в Unity: `LightColor`/`LightEnergy` и поворот `LookRotation(-AppliedLightDir)` в Directional Light; `Ambient*`, `Fog*`, `Vfog*`, `Tonemap*`, `Contrast`, `Saturation` в Volume-профиль выбранного пайплайна (тонемаппер Godot Filmic/ACES и экспозиция в Unity подбираются сравнением кадров, соответствия 1:1 нет); `Sky*`, `SunDir`, `MoonDir`, `FogTint`, `Hdri*` в материал неба.
- `HdriOk` = оба HDRI загружены; `HdriEnergy(средняя яркость верха 64×32, строки 0–13)` считает адаптер.
- Фонари: `RegisterLamps` с флагами «прожектор», `LampGain`/`LampPowered` на лампы; энергия лампы = исходная энергия × `LampGain`, как в `_apply`.
- Лучи (`beams.gd`) и `sky.set_time(k)` для них (`beams.set_k`) остаются за U-21 (вторая часть) после решения по URP.
- Единицы света Godot и Unity разные: сравнивать по снимкам `k = 0`, `0,11`, `0,68`, `1` в четырёх точках (U-03), не по цифрам.

## Что не проверено

Unity не запускался; рендер неба, туман, тонемаппинг и яркость кадра не сверялись; Windows, видеокарта, FPS не проверялись.
