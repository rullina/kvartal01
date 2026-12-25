# Kvartal URP shaders (U-22a)

[rullina/kvartal01](https://github.com/rullina/kvartal01) ports 15 repository shaders (`assets/env/*.gdshader`, `scripts/school/**/*.gdshader`, `scripts/core/*.gdshader`) to HLSL for URP, adds `DepthNormals` + `_SCREEN_SPACE_OCCLUSION` for SSAO and integrates them into the world importer ([world-importer.md](world-importer.md), PR #39). Base PR #68, Gemini 2 in issue #79. URP is the project default ([render-pipeline.md](render-pipeline.md)).

**Status.** Ported 15/15 `.gdshader` files including 30/30 shader materials from U-20…U-22 world exports. All 107 stages pass glslang syntax and type checks with a URP stub (`check_hlsl.py`). Parameter table, `hint_range` ranges and defaults are checked by `check_parity.py` and `ShaderTableTests` against actual `.gdshader` files. **No Unity/URP execution or visual tuning.** Cloud environment lacked the Editor. The port follows formulas.

## File map

| Path | Contents |
|---|---|
| `unity/Kvartal01/Assets/Kvartal/Shaders/Env/Kvartal_*.shader` | 9 environment shaders — `Ground`, `City`, `CityRoof`, `Foliage`, `LeafCard`, `Glass`, `Stadium` (lit, URP Forward/Forward+, `DepthNormals` + SSAO), `Beam` (additive), `Sky` (Skybox) |
| `unity/Kvartal01/Assets/Kvartal/Shaders/School/Kvartal_School*.shader` | 5 school shaders — `SchoolWall`, `SchoolProps`, `SchoolFloor`, `SchoolCurtain` (lit, URP Forward/Forward+, `DepthNormals` + SSAO), `SchoolFlame` (dynamic additive flame billboard) |
| `unity/Kvartal01/Assets/Kvartal/Shaders/Core/Kvartal_DamageOverlay.shader` | 1 screen damage shader (`damage.gdshader` → `Kvartal/Core/DamageOverlay`, transparent overlay, `SampleSceneColor`) |
| `…/Env/KvartalEnvCommon.hlsl` | Noise, fbm, puddles and rain ripples (`common.gdshaderinc`), `k_tex` (explicit gradients), `k_srgb` with NaN guard (`max(c, 0.0)`) |
| `…/Env/KvartalEnvLitCore.hlsl`, `KvartalEnvLitPasses.hlsl` | Shared passes `UniversalForward`, `ShadowCaster`, `DepthOnly`, `DepthNormals` (`_GBUFFER_NORMALS_OCT`). `UniversalFragmentPBR`, `_SCREEN_SPACE_OCCLUSION`, specular workflow (Godot `SPECULAR` → F0), wind, `K_VERTEX_MOD_EX` (vertex offsets in every pass), `K_DEPTHNORMALS_GEO` (fast geometric normal branch for `DepthNormals` without `KSurface`), alpha clipping (`K_ALPHACLIP`), `BACKLIGHT`, `nointerpolation` on `Varyings.custom` |
| `…/Env/KvartalCityBody.hlsl` | City body (`city_body.gdshaderinc`) with axis projection, windows, seams and wetness |
| `unity/Kvartal01/Assets/Kvartal/World/GodotShaders.cs` | Maps 15 Godot shaders to Unity shaders, parameters, types, `Instance` flag and `HasRange`/`Min`/`Max` ranges (`R(...)`) |
| `unity/Kvartal01/Tests~/World/WorldTests.cs` (`ShaderTableTests`) | Checks table against actual `.gdshader` files (`assets/env`, `scripts/school`, `scripts/core`), `.shader` properties, `hint_range` ranges, presence of `DepthNormals` and `_SCREEN_SPACE_OCCLUSION`, plans from `MaterialMapper` and `PlanInstanceParam` |
| `tools/unity-shaders/check_hlsl.py`, `urp_shim.hlsl` | Recursively compiles every `Shaders/**/*.shader` pass with glslang including `DepthNormals` and `DepthNormals[OCT]` (install with `apt-get install glslang-tools`, run `python3 tools/unity-shaders/check_hlsl.py`) |
| `tools/unity-shaders/check_parity.py` | Checks 100% `**/*.gdshader` coverage, names, types, `instance` flags, `hint_range` ranges and defaults across `.gdshader`, `GodotShaders.cs` and `.shader`, plus `DepthNormals` + `_SCREEN_SPACE_OCCLUSION` (`python3 tools/unity-shaders/check_parity.py`) |

## Port conventions

- **Names.** Unity property = `"_" + Godot uniform name` (`wet` → `_wet`). Map `source_color` to `Color` (Material.SetColor converts to linear as in Godot), other vectors to `Vector`. Store `uniform int` (e.g. `kind` in `floor.gdshader`) as `Float`/`Int` and read via `(int)round(_kind)`.
- **Importer mirrors Z.** Compute patterns (noise, puddles, projections) on Godot axes with `KToGodot(v) = (x, y, -z)`. Numeric patterns match Godot. Convert output normals back.
- **UV.** Importer flips V. World-projected textures (`k_tex`) use `(u, -v)` to orient image and normal map as in Godot. `stadium` restores Godot UV (`1 - v`), `beam` uses `vt = 1 - uv.y`, `sky` flips HDRI V, `curtain` and `flame` align V with Godot axes.
- **MultiMesh instance data** (`COLOR`, `INSTANCE_CUSTOM`) use properties `_InstColor`, `_InstCustom`. `InstancedMeshGroup` sends batches of 1023. `COLOR` = vertex color × instance color, as in Godot. `Varyings.custom` uses `nointerpolation`.
- **Instance uniforms** (`tint`, `kind` for ground, `charring` for school props) reside in `WorldTag.instanceParam*` (JSON). `InstanceUniformApplier` and `InstancedMeshGroup` write them to `MaterialPropertyBlock` unchanged (number → Float, array → Vector). Ground `tint` receives raw input. Shader converts it to linear (`SRGBToLinear`) before `k_srgb` as in Godot.
- **Textures from `params`.** Importer copies from repository (`repoRoot`). Set normals to Normal map, keep alpha as data (roughness in `*_ar`), wrap Repeat, anisotropy 8.
- **`DepthNormals` and SSAO.** All 11 lit shaders (`Ground`, `City`, `CityRoof`, `Foliage`, `LeafCard`, `Glass`, `Stadium`, `SchoolWall`, `SchoolProps`, `SchoolFloor`, `SchoolCurtain`) include `#pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION` and a `DepthNormals` pass (`KDepthNormalsVert`/`KDepthNormalsFrag` supporting `_GBUFFER_NORMALS_OCT`). Shaders with normal maps (`Ground`, `City`, `CityRoof`, `Foliage`, `Stadium`) compute normals via `KSurface`. Those without normal maps (`LeafCard`, `Glass`, `SchoolWall`, `SchoolProps`, `SchoolFloor`, `SchoolCurtain`) use fast branch `#define K_DEPTHNORMALS_GEO` (world-space geometric normal, honoring `Cull Off` with `FRONT_FACE_SEMANTIC`). Transparent/unlit shaders (`Beam`, `Sky`, `SchoolFlame`, `DamageOverlay`) omit `DepthNormals`.
- **Vertex deformation (`K_VERTEX_MOD_EX`).** `Kvartal_SchoolCurtain.shader` defines `#define K_VERTEX_MOD_EX` for consistent curtain fold displacement across all four passes (`UniversalForward`, `ShadowCaster`, `DepthOnly`, `DepthNormals`).
- **URP differences.** Approximate foliage `BACKLIGHT` with main light and reversed normal. For `NORMAL_MAP` without mesh tangents use Godot world basis for ground/stadium and an arbitrary normal-based basis for foliage. Beam `blend_add` + `depth_texture` require Depth Texture enabled in the URP asset. Beam honors `fog_disabled` by omitting fog. `hint_screen_texture` in `Kvartal/Core/DamageOverlay` uses `SampleSceneColor` and requires Opaque Texture enabled in the URP asset. School shaders store linear color constants directly.

## Parameters (Godot uniform → Unity property)

Tables parsed from `.gdshader` including `#include`. Test `TableMatchesGodotShaders` and script `check_parity.py` check for drift.

### `ground.gdshader` → `Kvartal/Env/Ground` (`Kvartal_Ground.shader`)

| Godot uniform | Type | Default | Hint | Unity property |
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

| Godot uniform | Type | Default | Hint | Unity property |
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

| Godot uniform | Type | Default | Hint | Unity property |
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

| Godot uniform | Type | Default | Hint | Unity property |
|---|---|---|---|---|
| `wet` | float | 1.0 | hint_range(0.0, 1.0) | `_wet` |
| `wind` | float | 1.0 |  | `_wind` |

### `leafcard.gdshader` → `Kvartal/Env/LeafCard` (`Kvartal_LeafCard.shader`)

| Godot uniform | Type | Default | Hint | Unity property |
|---|---|---|---|---|
| `leaf_tex` | sampler2D |  | source_color, filter_linear_mipmap_anisotropic | `_leaf_tex` |
| `wet` | float | 1.0 | hint_range(0.0, 1.0) | `_wet` |
| `wind` | float | 1.0 |  | `_wind` |
| `alpha_cut` | float | 0.45 |  | `_alpha_cut` |

### `glass.gdshader` → `Kvartal/Env/Glass` (`Kvartal_Glass.shader`)

| Godot uniform | Type | Default | Hint | Unity property |
|---|---|---|---|---|
| `night` | float | 1.0 | hint_range(0.0, 1.0) | `_night` |
| `wet` | float | 1.0 | hint_range(0.0, 1.0) | `_wet` |

### `stadium.gdshader` → `Kvartal/Env/Stadium` (`Kvartal_Stadium.shader`)

| Godot uniform | Type | Default | Hint | Unity property |
|---|---|---|---|---|
| `wet` | float | 1.0 | hint_range(0.0, 1.0) | `_wet` |
| `rain` | float | 1.0 | hint_range(0.0, 1.0) | `_rain` |
| `tex_on` | float | 1.0 |  | `_tex_on` |
| `grass_ar` | sampler2D |  | source_color, filter_linear_mipmap_anisotropic, repeat_enable | `_grass_ar` |
| `rubber_ar` | sampler2D |  | source_color, filter_linear_mipmap_anisotropic, repeat_enable | `_rubber_ar` |
| `rubber_n` | sampler2D |  | hint_normal, filter_linear_mipmap_anisotropic, repeat_enable | `_rubber_n` |

### `beam.gdshader` → `Kvartal/Env/Beam` (`Kvartal_Beam.shader`)

| Godot uniform | Type | Default | Hint | Unity property |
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
| `depth_tex` | sampler2D | | hint_depth_texture, repeat_disable, filter_nearest | Built-in URP Depth Texture |

### `sky.gdshader` → `Kvartal/Env/Sky` (`Kvartal_Sky.shader`)

| Godot uniform | Type | Default | Hint | Unity property |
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

| Godot uniform | Type | Default | Hint | Unity property |
|---|---|---|---|---|
| `paint_col` | vec3 | vec3(0.33, 0.52, 0.50) | source_color | `_paint_col` |
| `white_col` | vec3 | vec3(0.86, 0.85, 0.80) | source_color | `_white_col` |
| `facade_col` | vec3 | vec3(0.90, 0.89, 0.83) | source_color | `_facade_col` |
| `plinth_col` | vec3 | vec3(0.62, 0.62, 0.58) | source_color | `_plinth_col` |
| `brick_col` | vec3 | vec3(0.55, 0.29, 0.22) | source_color | `_brick_col` |
| `panel_h` | float | 1.45 |  | `_panel_h` |

### `scripts/school/props.gdshader` → `Kvartal/School/Props` (`Kvartal_SchoolProps.shader`)

| Godot uniform | Type | Default | Hint | Unity property |
|---|---|---|---|---|
| `charring` (instance) | float | 0.0 | hint_range(0.0, 1.0) | `_charring` |
| `grain` | float | 0.12 |  | `_grain` |

### `scripts/school/floor.gdshader` → `Kvartal/School/Floor` (`Kvartal_SchoolFloor.shader`)

| Godot uniform | Type | Default | Hint | Unity property |
|---|---|---|---|---|
| `kind` | int | 0 |  | `_kind` |
| `c1` | vec3 | vec3(0.55, 0.52, 0.47) | source_color | `_c1` |
| `c2` | vec3 | vec3(0.36, 0.30, 0.26) | source_color | `_c2` |
| `center` | vec2 | vec2(0.0) |  | `_center` |

### `scripts/school/curtain.gdshader` → `Kvartal/School/Curtain` (`Kvartal_SchoolCurtain.shader`)

| Godot uniform | Type | Default | Hint | Unity property |
|---|---|---|---|---|
| `tint` | vec3 | vec3(0.75, 0.62, 0.42) | source_color | `_tint` |
| `pleats` | float | 26.0 |  | `_pleats` |
| `depth` | float | 0.05 |  | `_depth` |
| `sheer` | float | 0.0 |  | `_sheer` |

### `scripts/school/fire/flame.gdshader` → `Kvartal/School/Flame` (`Kvartal_SchoolFlame.shader`)

| Godot uniform | Type | Default | Hint | Unity property |
|---|---|---|---|---|
| `flow` | sampler2D |  | repeat_enable, filter_linear | `_flow` |

### `scripts/core/damage.gdshader` → `Kvartal/Core/DamageOverlay` (`Kvartal_DamageOverlay.shader`)

| Godot uniform | Type | Default | Hint | Unity property |
|---|---|---|---|---|
| `view` | sampler2D |  | hint_screen_texture, repeat_disable, filter_nearest | Built-in URP Opaque Texture (`SampleSceneColor`) |
| `hit` | float | 0.0 |  | `_hit` |
| `critical` | float | 0.0 |  | `_critical` |
| `pulse` | float | 0.0 |  | `_pulse` |
| `tint_dark` | vec3 | vec3(0.37, 0.018, 0.024) |  | `_tint_dark` |
| `tint_bright` | vec3 | vec3(0.84, 0.063, 0.053) |  | `_tint_bright` |

## Importer integration

`MaterialMapper.Plan` maps a `type: shader` material with known shader to `MatKind.Custom` (`UnityShader`, `ShaderParams`). `WorldImporter` creates the material, sets parameters and loads textures. Unknown shaders remain placeholders with a note in `import-report.txt`. `GodotShaders.All` registers all 15 repository `.gdshader` files covering all 30 shader materials in the world export (environment and school).

## Open checks and risks

- Actual Unity 6 and URP, Editor compilation, Forward+ (keyword `_FORWARD_PLUS` / `_CLUSTER_LIGHT_LOOP` varies by version, `#pragma` includes both), `ApplyShadowClamping` and `UniversalFragmentPBR` in the project's URP version.
- Verify `DepthNormals` pass with SSAO and Opaque Texture (`SampleSceneColor` in `Kvartal/Core/DamageOverlay`) in actual URP Renderer. Screen effect needs a fullscreen call from HUD or Renderer Feature.
- No Godot image comparison or visual tuning. Likely differences include URP/Godot light brightness, instance `COLOR` (no frame comparison), `SPECULAR` via specular workflow, `Kvartal/School/Flame` billboard orientation and `Kvartal/School/Curtain` fold depth.
- No Windows, GPU, FPS or `InstancedMeshGroup` load measurements with `SetVectorArray` for 40,000 instances.
- Sky `sun_dir` and `moon_dir` use Godot axes. Writers using `SkyCycleModel` (U-21) must supply those axes.

## Next

1. U-00 / Windows. Open Unity 6 (URP), import the full world export and check `import-report.txt` for 0 unknown shaders.
2. Enable Depth Texture, Opaque Texture and SSAO (DepthNormals) in URP Renderer. Visually check all 15 shaders on GPU and measure FPS.
3. Compare `tests/shots` with Unity frames (U-03) for ground, city, school, fire and night districts. Connect prism beams (`beam`) and sky day/night cycle (U-21).
