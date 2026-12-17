# Шейдеры квартала на URP (U-22a)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Перенос всех 15 шейдеров репозитория (`assets/env/*.gdshader`, `scripts/school/**/*.gdshader`, `scripts/core/*.gdshader`) в HLSL для URP, добавление прохода `DepthNormals` + `_SCREEN_SPACE_OCCLUSION` для SSAO и подключение в импортёр мира ([world-importer.md](world-importer.md), PR #39). Базовый PR #68, поток Gemini 2 в issue #79. URP выбран по умолчанию для текущего проекта ([render-pipeline.md](render-pipeline.md)).

**Статус: все 15/15 `.gdshader` (включая все 30/30 шейдерных материалов выгрузки мира U-20…U-22) перенесены в HLSL; 107 стадий проходят проверку синтаксиса и типов компилятором glslang с заглушкой URP (`check_hlsl.py`); таблица параметров, диапазонов `hint_range` и значений по умолчанию сверяется скриптом `check_parity.py` и тестами `ShaderTableTests` с настоящими `.gdshader`. В Unity и URP шейдеры не запускались (в облаке редактора нет), по картинке ничего не подгонялось: переносились формулы.**

## Где что лежит

| Путь | Что |
|---|---|
| `unity/Kvartal01/Assets/Kvartal/Shaders/Env/Kvartal_*.shader` | 9 шейдеров окружения: `Ground`, `City`, `CityRoof`, `Foliage`, `LeafCard`, `Glass`, `Stadium` (освещаемые, URP Forward/Forward+, `DepthNormals` + SSAO), `Beam` (аддитивный), `Sky` (Skybox) |
| `unity/Kvartal01/Assets/Kvartal/Shaders/School/Kvartal_School*.shader` | 5 шейдеров школы: `SchoolWall`, `SchoolProps`, `SchoolFloor`, `SchoolCurtain` (освещаемые, URP Forward/Forward+, `DepthNormals` + SSAO), `SchoolFlame` (динамический билборд огня, аддитивный) |
| `unity/Kvartal01/Assets/Kvartal/Shaders/Core/Kvartal_DamageOverlay.shader` | 1 экранный шейдер урона (`damage.gdshader` → `Kvartal/Core/DamageOverlay`, прозрачный оверлей, `SampleSceneColor`) |
| `…/Env/KvartalEnvCommon.hlsl` | шум, fbm, лужи и круги от капель (`common.gdshaderinc`), `k_tex` (выборка с явными производными), `k_srgb` с защитой от NaN (`max(c, 0.0)`) |
| `…/Env/KvartalEnvLitCore.hlsl`, `KvartalEnvLitPasses.hlsl` | общий каркас: проходы `UniversalForward`, `ShadowCaster`, `DepthOnly`, `DepthNormals` (`_GBUFFER_NORMALS_OCT`); `UniversalFragmentPBR`, `_SCREEN_SPACE_OCCLUSION`, specular workflow (Godot `SPECULAR` → F0), ветер, `K_VERTEX_MOD_EX` (смещение вершин во всех проходах), `K_DEPTHNORMALS_GEO` (быстрая ветка `DepthNormals` по геометрической нормали без `KSurface`), альфа-отсечение (`K_ALPHACLIP`), `BACKLIGHT`, `nointerpolation` на `Varyings.custom` |
| `…/Env/KvartalCityBody.hlsl` | тело города (`city_body.gdshaderinc`): проекция текстур по оси, окна, швы, мокрота |
| `unity/Kvartal01/Assets/Kvartal/World/GodotShaders.cs` | таблица всех 15 Godot-шейдеров → шейдер Unity → параметры, типы, флаг `Instance` и диапазоны `HasRange`/`Min`/`Max` (`R(...)`) |
| `unity/Kvartal01/Tests~/World/WorldTests.cs` (`ShaderTableTests`) | сверка таблицы с настоящими `.gdshader` (`assets/env`, `scripts/school`, `scripts/core`), свойства `.shader`, диапазоны `hint_range`, наличие `DepthNormals` и `_SCREEN_SPACE_OCCLUSION`, планы `MaterialMapper` и `PlanInstanceParam` |
| `tools/unity-shaders/check_hlsl.py`, `urp_shim.hlsl` | рекурсивная компиляция каждого прохода `Shaders/**/*.shader` glslang'ом, включая `DepthNormals` и `DepthNormals[OCT]` (`apt-get install glslang-tools`; `python3 tools/unity-shaders/check_hlsl.py`) |
| `tools/unity-shaders/check_parity.py` | автопроверка 100% покрытия `**/*.gdshader`, имён/типов/флагов `instance`/диапазонов `hint_range`/дефолтов между `.gdshader`, `GodotShaders.cs` и `.shader`, а также прохода `DepthNormals` + `_SCREEN_SPACE_OCCLUSION` (`python3 tools/unity-shaders/check_parity.py`) |

## Соглашения переноса

- **Имена:** свойство Unity = `"_" + имя uniform Godot` (`wet` → `_wet`). Цвет `source_color` — `Color` (Material.SetColor сам переводит в линейное пространство, как Godot), остальные векторы — `Vector`. Целые `uniform int` (например, `kind` у `floor.gdshader`) хранятся как `Float`/`Int` и читаются через `(int)round(_kind)`.
- **Ось Z зеркалена импортёром**, поэтому шейдеры считают узоры (шум, лужи, проекции) в осях Godot: `KToGodot(v) = (x, y, -z)`. Узор совпадает с Godot в числах; нормаль на выходе переводится обратно.
- **UV:** импортёр переворачивает V. Текстуры, проецируемые по миру (`k_tex`), берутся с `(u, -v)`, чтобы изображение и карта нормалей лежали относительно осей так же, как в Godot. `stadium` возвращает Godot-UV (`1 - v`), `beam` берёт `vt = 1 - uv.y`, `sky` переворачивает V у HDRI, `curtain` и `flame` приводят V к осям Godot.
- **Данные экземпляра MultiMesh** (`COLOR`, `INSTANCE_CUSTOM`): свойства `_InstColor`, `_InstCustom`, `InstancedMeshGroup` отдаёт их пачками по 1023. `COLOR` = цвет вершины × цвет экземпляра, как в Godot. Поле `Varyings.custom` помечено `nointerpolation`.
- **instance uniform** (`tint`, `kind` у земли; `charring` у школьных пропов): значения лежат в `WorldTag.instanceParam*` (JSON); `InstanceUniformApplier` и `InstancedMeshGroup` кладут их в `MaterialPropertyBlock` (число → Float, массив → Vector, без пересчёта). `tint` земли получает сырое значение; шейдер сам линеаризует его (`SRGBToLinear`) перед `k_srgb`, как Godot.
- **Текстуры из `params`:** импортёр копирует их из репозитория (`repoRoot`), нормали получают тип «Normal map», альфа остаётся данными (шероховатость в `*_ar`), повтор Repeat, анизотропия 8.
- **Проход `DepthNormals` и SSAO:** все 11 освещаемых шейдеров (`Ground`, `City`, `CityRoof`, `Foliage`, `LeafCard`, `Glass`, `Stadium`, `SchoolWall`, `SchoolProps`, `SchoolFloor`, `SchoolCurtain`) включают `#pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION` и проход `DepthNormals` (`KDepthNormalsVert`/`KDepthNormalsFrag` с поддержкой `_GBUFFER_NORMALS_OCT`). Шейдеры с картами нормалей (`Ground`, `City`, `CityRoof`, `Foliage`, `Stadium`) вычисляют нормаль через `KSurface`; шейдеры без карт нормалей (`LeafCard`, `Glass`, `SchoolWall`, `SchoolProps`, `SchoolFloor`, `SchoolCurtain`) используют облегчённую ветку `#define K_DEPTHNORMALS_GEO` (геометрическая нормаль в мировом пространстве, при `Cull Off` с учётом `FRONT_FACE_SEMANTIC`). Прозрачные/неосвещаемые шейдеры (`Beam`, `Sky`, `SchoolFlame`, `DamageOverlay`) `DepthNormals` не используют.
- **Деформация вершин (`K_VERTEX_MOD_EX`):** `Kvartal_SchoolCurtain.shader` определяет `#define K_VERTEX_MOD_EX`, чтобы смещение складок штор выполнялось согласованно во всех четырёх проходах (`UniversalForward`, `ShadowCaster`, `DepthOnly`, `DepthNormals`).
- **Где нет точного аналога URP:** `BACKLIGHT` (листва) — приближение через главный свет и обратную нормаль; `NORMAL_MAP` без тангентов в мешах (земля, стадион) считается по мировому базису осей Godot, листва — по произвольному базису от нормали; `blend_add` + `depth_texture` у луча требуют включённого Depth Texture в URP-ассете; `fog_disabled` у луча выполнено (туман не применяется); `hint_screen_texture` у `Kvartal/Core/DamageOverlay` опирается на `SampleSceneColor` и требует включённого Opaque Texture в URP-ассете; линейные цветовые константы в школьных шейдерах записаны напрямую в линейном пространстве.

## Параметры (Godot uniform → свойство Unity)

Таблица ниже получена разбором `.gdshader` (включая `#include`); тест `TableMatchesGodotShaders` и скрипт `check_parity.py` следят, чтобы она не разошлась с файлами.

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

### `scripts/school/wall.gdshader` → `Kvartal/School/Wall` (`Kvartal_SchoolWall.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `paint_col` | vec3 | vec3(0.33, 0.52, 0.50) | source_color | `_paint_col` |
| `white_col` | vec3 | vec3(0.86, 0.85, 0.80) | source_color | `_white_col` |
| `facade_col` | vec3 | vec3(0.90, 0.89, 0.83) | source_color | `_facade_col` |
| `plinth_col` | vec3 | vec3(0.62, 0.62, 0.58) | source_color | `_plinth_col` |
| `brick_col` | vec3 | vec3(0.55, 0.29, 0.22) | source_color | `_brick_col` |
| `panel_h` | float | 1.45 |  | `_panel_h` |

### `scripts/school/props.gdshader` → `Kvartal/School/Props` (`Kvartal_SchoolProps.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `charring` (instance) | float | 0.0 | hint_range(0.0, 1.0) | `_charring` |
| `grain` | float | 0.12 |  | `_grain` |

### `scripts/school/floor.gdshader` → `Kvartal/School/Floor` (`Kvartal_SchoolFloor.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `kind` | int | 0 |  | `_kind` |
| `c1` | vec3 | vec3(0.55, 0.52, 0.47) | source_color | `_c1` |
| `c2` | vec3 | vec3(0.36, 0.30, 0.26) | source_color | `_c2` |
| `center` | vec2 | vec2(0.0) |  | `_center` |

### `scripts/school/curtain.gdshader` → `Kvartal/School/Curtain` (`Kvartal_SchoolCurtain.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `tint` | vec3 | vec3(0.75, 0.62, 0.42) | source_color | `_tint` |
| `pleats` | float | 26.0 |  | `_pleats` |
| `depth` | float | 0.05 |  | `_depth` |
| `sheer` | float | 0.0 |  | `_sheer` |

### `scripts/school/fire/flame.gdshader` → `Kvartal/School/Flame` (`Kvartal_SchoolFlame.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `flow` | sampler2D |  | repeat_enable, filter_linear | `_flow` |

### `scripts/core/damage.gdshader` → `Kvartal/Core/DamageOverlay` (`Kvartal_DamageOverlay.shader`)

| uniform Godot | тип | по умолчанию | подсказка | свойство Unity |
|---|---|---|---|---|
| `view` | sampler2D |  | hint_screen_texture, repeat_disable, filter_nearest | встроено: Opaque Texture URP (`SampleSceneColor`) |
| `hit` | float | 0.0 |  | `_hit` |
| `critical` | float | 0.0 |  | `_critical` |
| `pulse` | float | 0.0 |  | `_pulse` |
| `tint_dark` | vec3 | vec3(0.37, 0.018, 0.024) |  | `_tint_dark` |
| `tint_bright` | vec3 | vec3(0.84, 0.063, 0.053) |  | `_tint_bright` |

## Подключение в импортёре

`MaterialMapper.Plan` для материала `type: shader` с известным шейдером возвращает план `MatKind.Custom` (`UnityShader`, `ShaderParams`); `WorldImporter` создаёт материал, выставляет параметры и загружает текстуры. Неизвестный шейдер остаётся заглушкой с замечанием в `import-report.txt`. В таблице `GodotShaders.All` зарегистрированы все 15 `.gdshader` репозитория, включая все 30 шейдерных материалов выгрузки мира (окружение + школа).

## Не проверено и риски

- Реальный Unity 6 и URP, компиляция в редакторе, Forward+ (имя ключевого слова `_FORWARD_PLUS` / `_CLUSTER_LIGHT_LOOP` меняется по версиям; в `#pragma` стоят оба), `ApplyShadowClamping` и `UniversalFragmentPBR` в версии URP проекта.
- Проход `DepthNormals` с SSAO и Opaque Texture (`SampleSceneColor` в `Kvartal/Core/DamageOverlay`) в реальном URP Renderer. Для экранного эффекта нужен полноэкранный вызов от HUD или Renderer Feature.
- Совпадение с картинкой Godot: не проверялось, подгонки не было. Вероятные расхождения: яркость света URP против Godot, цвет `COLOR` экземпляров (не сравнивался на кадрах), `SPECULAR` через specular workflow, ориентация билборда `Kvartal/School/Flame` и глубина складок `Kvartal/School/Curtain`.
- Windows, видеокарта, FPS и нагрузка `InstancedMeshGroup` с `SetVectorArray` для 40 тысяч экземпляров не мерились.
- Небо: `sun_dir` и `moon_dir` в осях Godot; кто пишет их из `SkyCycleModel` (U-21), должен отдавать Godot-оси.

## Дальше

1. U-00 / Windows: открыть проект Unity 6 (URP), импортировать полную выгрузку мира и проверить `import-report.txt` (0 неизвестных шейдеров).
2. Включить Depth Texture, Opaque Texture и SSAO (DepthNormals) в URP Renderer, проверить визуально все 15 шейдеров на видеокарте и замерить FPS.
3. Кадры `tests/shots` против Unity-кадров (U-03): сравнить районы с землёй, городом, школой, огнём и ночью; подключить лучи-призмы (`beam`) и цикл суток у неба (U-21).
