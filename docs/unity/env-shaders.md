# Шейдеры квартала на URP (U-22a)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Перенос 9 шейдеров `assets/env/*.gdshader` (Godot) в HLSL для URP и подключение их в импортёр мира ([world-importer.md](world-importer.md), PR #39). PR #68, заявка в issue #14. Решение «URP» предложено мной ([render-pipeline.md](render-pipeline.md)), не утверждено владельцем.

**Статус: HLSL написан, проходит проверку синтаксиса и типов компилятором glslang с заглушкой URP; таблица параметров сверяется тестами с настоящими `.gdshader`. В Unity и URP шейдеры не запускались (в облаке редактора нет), по картинке ничего не подгонялось: переносились формулы.**

## Где что лежит

| Путь | Что |
|---|---|
| `unity/Kvartal01/Assets/Kvartal/Shaders/Env/Kvartal_*.shader` | 9 шейдеров: `Ground`, `City`, `CityRoof`, `Foliage`, `LeafCard`, `Glass`, `Stadium` (освещаемые, URP Forward/Forward+), `Beam` (аддитивный), `Sky` (Skybox) |
| `…/Env/KvartalEnvCommon.hlsl` | шум, fbm, лужи и круги от капель (`common.gdshaderinc`), `k_tex` (выборка с явными производными) |
| `…/Env/KvartalEnvLitCore.hlsl`, `KvartalEnvLitPasses.hlsl` | общий каркас: проходы `UniversalForward`, `ShadowCaster`, `DepthOnly`; `UniversalFragmentPBR`, specular workflow (Godot `SPECULAR` → F0), ветер, альфа-отсечение, `BACKLIGHT` |
| `…/Env/KvartalCityBody.hlsl` | тело города (`city_body.gdshaderinc`): проекция текстур по оси, окна, швы, мокрота |
| `unity/Kvartal01/Assets/Kvartal/World/GodotShaders.cs` | таблица Godot-шейдер → шейдер Unity → параметры и их типы |
| `unity/Kvartal01/Tests~/World` (`ShaderTableTests`) | таблица = uniform из настоящих `.gdshader` = свойства в `.shader` |
| `tools/unity-shaders/check_hlsl.py`, `urp_shim.hlsl` | компиляция каждого прохода glslang'ом (`apt-get install glslang-tools`; `python3 tools/unity-shaders/check_hlsl.py`) |

## Соглашения переноса

- **Имена:** свойство Unity = `"_" + имя uniform Godot` (`wet` → `_wet`). Цвет `source_color` — `Color` (Material.SetColor сам переводит в линейное пространство, как Godot), остальные векторы — `Vector`.
- **Ось Z зеркалена импортёром**, поэтому шейдеры считают узоры (шум, лужи, проекции) в осях Godot: `KToGodot(v) = (x, y, -z)`. Узор совпадает с Godot в числах; нормаль на выходе переводится обратно.
- **UV:** импортёр переворачивает V. Текстуры, проецируемые по миру (`k_tex`), берутся с `(u, -v)`, чтобы изображение и карта нормалей лежали относительно осей так же, как в Godot. `stadium` возвращает Godot-UV (`1 - v`), `beam` берёт `vt = 1 - uv.y`, `sky` переворачивает V у HDRI.
- **Данные экземпляра MultiMesh** (`COLOR`, `INSTANCE_CUSTOM`): свойства `_InstColor`, `_InstCustom`, `InstancedMeshGroup` отдаёт их пачками по 1023. `COLOR` = цвет вершины × цвет экземпляра, как в Godot.
- **instance uniform** (`tint`, `kind` у земли): значения лежат в `WorldTag.instanceParam*` (JSON); `InstanceUniformApplier` и `InstancedMeshGroup` кладут их в `MaterialPropertyBlock` (число → Float, массив → Vector, без пересчёта). `tint` земли получает сырое значение; шейдер сам линеаризует его (`SRGBToLinear`) перед `k_srgb`, как Godot.
- **Текстуры из `params`:** импортёр копирует их из репозитория (`repoRoot`), нормали получают тип «Normal map», альфа остаётся данными (шероховатость в `*_ar`), повтор Repeat, анизотропия 8.
- **Где нет точного аналога URP:** `BACKLIGHT` (листва) — приближение через главный свет и обратную нормаль; `NORMAL_MAP` без тангентов в мешах (земля, стадион) считается по мировому базису осей Godot, листва — по произвольному базису от нормали; `blend_add` + `depth_texture` у луча требуют включённого Depth Texture в URP-ассете; `fog_disabled` у луча выполнено (туман не применяется). Нет прохода `DepthNormals`, поэтому SSAO по нормалям (6.7) не увидит эти поверхности: его нужно будет добавить, если включим.

## Параметры (Godot uniform → свойство Unity)

Таблица ниже получена разбором `.gdshader` (включая `#include`); тест `TableMatchesGodotShaders` следит, чтобы она не разошлась с файлами.

### `ground.gdshader` → `Kvartal/Env/Ground` (`Kvartal_Ground.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `tint` (instance) | vec4 | vec4(0.5, 0.5, 0.5, 1.0) | source_color | `_tint` |
| `kind` (instance) | float | 1.0 |  | `_kind` |
| `wet` | float | 1.0 | hint_range(0.0, 1.0) | `_wet` |
| `rain` | float | 1.0 | hint_range(0.0, 1.0) | `_rain` |
| `tex_on` | float | 1.0 |  | `_tex_on` |
| `grass_ar` | sampler2D |  | source_color, filter_linear_mipmap_anisotropic, repeat_enable | `_grass_ar` |
| `grass_n` | sampler2D |  | hint_normal, filter_linear_mipmap_anisotropic, repeat_enable | `_grass_n` |
| `asphalt_ar` | sampler2D |  | source_color, filter_linear_mipmap_anisotropic, repeat_enable | `_asphalt_ar` |
| `asphalt_n` | sampler2D |  | hint_normal, filter_linear_mipmap_anisotropic, repeat_enable | `_asphalt_n` |
| `dirt_ar` | sampler2D |  | source_color, filter_linear_mipmap_anisotropic, repeat_enable | `_dirt_ar` |
| `dirt_n` | sampler2D |  | hint_normal, filter_linear_mipmap_anisotropic, repeat_enable | `_dirt_n` |
| `rubber_ar` | sampler2D |  | source_color, filter_linear_mipmap_anisotropic, repeat_enable | `_rubber_ar` |
| `rubber_n` | sampler2D |  | hint_normal, filter_linear_mipmap_anisotropic, repeat_enable | `_rubber_n` |
| `paving_ar` | sampler2D |  | source_color, filter_linear_mipmap_anisotropic, repeat_enable | `_paving_ar` |
| `paving_n` | sampler2D |  | hint_normal, filter_linear_mipmap_anisotropic, repeat_enable | `_paving_n` |

### `city.gdshader` → `Kvartal/Env/City` (`Kvartal_City.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `wet` | float | 1.0 | hint_range(0.0, 1.0) | `_wet` |
| `lit_windows` | float | 0.35 | hint_range(0.0, 1.0) | `_lit_windows` |
| `night` | float | 1.0 | hint_range(0.0, 1.0) | `_night` |
| `base_rough` | float | 0.86 |  | `_base_rough` |
| `metal` | float | 0.0 |  | `_metal` |
| `tex_on` | float | 0.0 |  | `_tex_on` |
| `tex_ar` | sampler2D |  | source_color, filter_linear_mipmap_anisotropic, repeat_enable | `_tex_ar` |
| `tex_n` | sampler2D |  | hint_normal, filter_linear_mipmap_anisotropic, repeat_enable | `_tex_n` |
| `tex_mean` | vec3 | vec3(0.5) |  | `_tex_mean` |
| `tex_scale` | float | 2.0 |  | `_tex_scale` |
| `use_color` | float | 1.0 |  | `_use_color` |
| `normal_strength` | float | 1.0 |  | `_normal_strength` |

### `city_roof.gdshader` → `Kvartal/Env/CityRoof` (`Kvartal_CityRoof.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `wet` | float | 1.0 | hint_range(0.0, 1.0) | `_wet` |
| `lit_windows` | float | 0.35 | hint_range(0.0, 1.0) | `_lit_windows` |
| `night` | float | 1.0 | hint_range(0.0, 1.0) | `_night` |
| `base_rough` | float | 0.86 |  | `_base_rough` |
| `metal` | float | 0.0 |  | `_metal` |
| `tex_on` | float | 0.0 |  | `_tex_on` |
| `tex_ar` | sampler2D |  | source_color, filter_linear_mipmap_anisotropic, repeat_enable | `_tex_ar` |
| `tex_n` | sampler2D |  | hint_normal, filter_linear_mipmap_anisotropic, repeat_enable | `_tex_n` |
| `tex_mean` | vec3 | vec3(0.5) |  | `_tex_mean` |
| `tex_scale` | float | 2.0 |  | `_tex_scale` |
| `use_color` | float | 1.0 |  | `_use_color` |
| `normal_strength` | float | 1.0 |  | `_normal_strength` |

### `foliage.gdshader` → `Kvartal/Env/Foliage` (`Kvartal_Foliage.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `wet` | float | 1.0 | hint_range(0.0, 1.0) | `_wet` |
| `wind` | float | 1.0 |  | `_wind` |

### `leafcard.gdshader` → `Kvartal/Env/LeafCard` (`Kvartal_LeafCard.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `leaf_tex` | sampler2D |  | source_color, filter_linear_mipmap_anisotropic | `_leaf_tex` |
| `wet` | float | 1.0 | hint_range(0.0, 1.0) | `_wet` |
| `wind` | float | 1.0 |  | `_wind` |
| `alpha_cut` | float | 0.45 |  | `_alpha_cut` |

### `glass.gdshader` → `Kvartal/Env/Glass` (`Kvartal_Glass.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `night` | float | 1.0 | hint_range(0.0, 1.0) | `_night` |
| `wet` | float | 1.0 | hint_range(0.0, 1.0) | `_wet` |

### `stadium.gdshader` → `Kvartal/Env/Stadium` (`Kvartal_Stadium.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `wet` | float | 1.0 | hint_range(0.0, 1.0) | `_wet` |
| `rain` | float | 1.0 | hint_range(0.0, 1.0) | `_rain` |
| `tex_on` | float | 1.0 |  | `_tex_on` |
| `grass_ar` | sampler2D |  | source_color, filter_linear_mipmap_anisotropic, repeat_enable | `_grass_ar` |
| `rubber_ar` | sampler2D |  | source_color, filter_linear_mipmap_anisotropic, repeat_enable | `_rubber_ar` |
| `rubber_n` | sampler2D |  | hint_normal, filter_linear_mipmap_anisotropic, repeat_enable | `_rubber_n` |

### `beam.gdshader` → `Kvartal/Env/Beam` (`Kvartal_Beam.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `tint` | vec4 | vec4(0.8, 0.9, 1.0, 1.0) | source_color | `_tint` |
| `power` | float | 1.0 |  | `_power` |
| `alpha` | float | 0.32 | hint_range(0.0, 1.0) | `_alpha` |
| `density` | float | 0.45 | hint_range(0.0, 2.0) | `_density` |
| `edge_pow` | float | 2.6 | hint_range(0.5, 8.0) | `_edge_pow` |
| `edge_fade` | float | 0.22 | hint_range(0.0, 0.9) | `_edge_fade` |
| `fade_in` | float | 0.10 |  | `_fade_in` |
| `len_pow` | float | 1.6 |  | `_len_pow` |
| `soft_dist` | float | 2.4 |  | `_soft_dist` |
| `near_fade` | vec2 | vec2(1.0, 3.6) |  | `_near_fade` |
| `depth_tex` | sampler2D | | hint_depth_texture, repeat_disable, filter_nearest | встроено: Depth Texture URP |

### `sky.gdshader` → `Kvartal/Env/Sky` (`Kvartal_Sky.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `dawn_s` | vec4 | vec4(0.0, 1.0, 0.0, 0.0) |  | `_dawn_s` |
| `sun_dir` | vec3 | vec3(0.8, -0.1, -0.5) |  | `_sun_dir` |
| `moon_dir` | vec3 | vec3(-0.4, 0.36, -0.85) |  | `_moon_dir` |
| `fog_tint` | vec3 | vec3(0.22, 0.31, 0.37) | source_color | `_fog_tint` |
| `brightness` | float | 1.0 |  | `_brightness` |
| `hdri_dawn` | sampler2D |  | filter_linear, repeat_enable | `_hdri_dawn` |
| `hdri_day` | sampler2D |  | filter_linear, repeat_enable | `_hdri_day` |
| `hdri_mix` | float | 0.0 |  | `_hdri_mix` |
| `hdri_day_w` | float | 0.0 |  | `_hdri_day_w` |
| `hdri_energy` | float | 1.0 |  | `_hdri_energy` |
| `hdri_yaw` | float | 0.0 |  | `_hdri_yaw` |

## Подключение в импортёре

`MaterialMapper.Plan` для материала `type: shader` с известным шейдером возвращает план `MatKind.Custom` (`UnityShader`, `ShaderParams`); `WorldImporter` создаёт материал, выставляет параметры и загружает текстуры. Неизвестный шейдер остаётся заглушкой с замечанием в `import-report.txt`. Названия шейдеров в Godot-материалах сейчас: ground, city, city_roof, foliage, leafcard, glass, stadium (в образце выгрузки 4 шейдерных материала).

## Не проверено и риски

- Unity и URP, компиляция в Unity, Forward+ (имя ключевого слова `_FORWARD_PLUS` / `_CLUSTER_LIGHT_LOOP` меняется по версиям; в `#pragma` стоят оба), `ApplyShadowClamping` и `UniversalFragmentPBR` в версии URP проекта.
- Совпадение с картинкой Godot: не проверялось, подгонки не было. Вероятные расхождения: яркость света URP против Godot, цвет `COLOR` экземпляров (не сравнивался на кадрах), `SPECULAR` через specular workflow.
- `InstancedMeshGroup` с `SetVectorArray` для 40 тысяч экземпляров: нагрузка не мерилась.
- Небо: `sun_dir` и `moon_dir` в осях Godot; кто пишет их из `SkyCycleModel` (U-21), должен отдавать Godot-оси.

## Дальше

1. U-00: проект Unity с URP, прогнать импорт полной выгрузки и посмотреть `import-report.txt` (замечания по материалам).
2. Кадры `tests/shots` против Unity-кадров (U-03): сравнить районы с землёй, городом, ночью.
3. Проход `DepthNormals` (SSAO), лучи-призмы в сцене (`beam` через sky_cycle), настройка цикла суток у неба (U-21).
