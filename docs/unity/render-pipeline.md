# URP or HDRP for Unity 6000.3 · 17 December 2026 study

[rullina/kvartal01](https://github.com/rullina/kvartal01), [ROADMAP.md](../ROADMAP.md) stage 1 step 2. **Proposal only. The owner decides.** [Docs] means checked against Unity documentation, [Forum] a Unity forum post (weak evidence), [Assessment] an inference or uncited claim requiring verification. No Unity, Windows or RTX 3060 runs here. No FPS figures from our hardware.

## Findings

1. **Room 203 currently uses Built-in.** [Assessment based on `tools/unity203` in `origin/unity/room203`.] `Room.shader` and `Glass.shader` use CGPROGRAM and `surface surf Standard`. `Packages/manifest.json` includes no SRP package. Built-in is deprecated in 6.5 and slated for removal in Unity 7. Migration is necessary. Built-in room 203 measurements cannot settle URP vs HDRP.
2. **HDRP is in maintenance.** [Docs] Unity plans stability and critical fixes only. It plans to deprecate HDRP in Unity 7, retain it through the first Unity 7 LTS (estimated late 2027), then remove it. Support through late 2029 (2030 with Enterprise). New development focuses on URP.
3. **Recommend URP, Forward+, Unity 6.7 LTS** (released 9 December 2026) unless the experiment below shows a clear visual win for HDRP within budget. The earlier ROADMAP recommendation for HDRP predates review of Unity's 2026 strategy. Consider upgrading Editor from 6000.3.30f1 to 6.7 LTS. URP 6.3 lacks SSR, GTAO and dynamic GI, added in 6.7. The project is still small enough for a low-cost upgrade.
4. HDRP remains competitive for built-in visuals including volumetric fog, SSR, SSGI, contact shadows, skin SSS, cloth, hair and water. Its retirement is planned. Unity promises easier HDRP→URP migration only by late 2027.

## Comparison

| Criterion | URP | HDRP |
|---|---|---|
| Status | Unity's main investment and sole target pipeline for Unity 7 [Docs · [strategy](https://unity.com/topics/render-pipelines-strategy-for-2026), [single pipeline path](https://discussions.unity.com/t/the-path-to-a-single-render-pipeline-in-unity-7/1737908)] | Maintenance without new features. Removal after first Unity 7 LTS |
| Lighting | 6.3 has basic PBR, baked lighting and probes. No dynamic GI (Enlighten discontinued after Unity 6). 6.7 adds bake-free Surface Cache GI, SSR, GTAO and DLSS 4.5 [Docs · [Unity 6.7 LTS](https://unity.com/blog/unity-6.7-lts-is-now-available), [80.lv](https://80.lv/articles/unity-6-7-lts-is-out-now-with-real-time-bounce-lighting-without-baking), [path](https://discussions.unity.com/t/the-path-to-a-single-render-pipeline-in-unity-7/1737908)]. 6.7 feature maturity unverified | Physical light units, SSGI, APV, IES, rectangle and tube lights [Docs · [HDRP 17.3](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.3/manual/HDRP-Features.html)] |
| Shadows | Cascades, soft edges. No contact shadows or cascade blending | PCF/PCSS, contact and micro shadows, cascade blending, shadow cache, rectangle light shadows [Docs · [6.3 comparison](https://docs.unity.com/en-us/engine/6000.3/manual/render-pipelines/choose-a-render-pipeline/feature-comparison)] |
| Reflections | Probes. SSR absent in 6.3, available in 6.7. No planar reflections | SSR, planar probes, SSR refraction [Docs · 6.3 comparison] |
| Volumetric fog | Exponential and linear only. Volumetrics promised in 7.x (2027) [Docs · path]. Until then use custom Fullscreen Pass or Asset Store package [Assessment] | Volumetric fog, local volumes and volumetric clouds [Docs · 6.3 comparison] |
| Skin, cloth, hair, eyes | Basic PBR and clear coat only | SSS, anisotropy, fabric, hair, eyes [Docs · 6.3 comparison] |
| Decals | Opaque only | Opaque and transparent [Docs · 6.3 comparison] |
| Lights in frame | Forward+ allows 256 per camera, no per-object limit. Forward allows 1 directional + up to 8 per object | No per-object limit, 63 per tile/cluster [Docs · 6.3 comparison] |
| Upscaling | STP, FSR 1, DLSS in 6.7 | DLSS, STP, FSR 1 and 2 |
| RTX 3060 cost | No measurements. Empty scene on 2080 Ti around 0.5 ms vs 2 ms HDRP [Forum · [thread](https://discussions.unity.com/t/fps-comparison-for-built-in-urp-hdrp/944587)]. HDRP baseline appears higher. Measure the difference in a real scene | Reported HDRP render thread increase on 6.2→6.3 (3.3→6.0 ms), no Unity reply [Forum · [thread](https://discussions.unity.com/t/hdrp-performance-regression-after-upgrading-from-unity-6-2-to-6-3/1691742)] |
| GPU Resident Drawer | Requires Forward+, SRP Batcher, compute shaders and Mesh Renderer [Docs · [GRD 6.3](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/reduce-rendering-work-on-cpu/gpu-resident-drawer)] | Located 6.3 documentation covers URP only. HDRP unconfirmed |
| Shader Graph | Yes, templates, custom lighting via Unlit, Terrain | Yes, including Lit/StackLit/Fabric [Docs · [Unity 6.3](https://docs.unity.com/en-us/engine/6000.3/manual/whats-new/unity63.md)] |
| Platforms | All | Windows/consoles, sufficient here |
| Source | C#, GitHub, extensible | C#, GitHub, harder to extend [Docs · [pipeline choice](https://docs.unity.com/en-us/engine/6000.3/manual/render-pipelines/choose-a-render-pipeline/pipeline)] |

## Cloth and PhysX

Cloth requires Skinned Mesh Renderer, supports one-way interaction, sphere and capsule colliders only, and vertex-based self-collision [Docs · [Cloth](https://docs.unity.com/en-us/engine/6000.6/manual/physics-section/physics-overview/class-cloth.md)]. Documentation lists no pipeline dependency. Expect equivalent behavior in URP and HDRP [Assessment, confirm in pilot]. Fabric appearance differs. HDRP has a Fabric shader, URP uses Shader Graph. PhysX tools (WheelCollider, ragdoll, physics materials) are independent of rendering. Verify pipeline support for third-party cloth packages such as Obi before purchase [Assessment].

## Port from Godot

- **StandardMaterial3D materials** [Assessment]. Albedo, roughness, metallic, normal and emission map to both URP Lit and HDRP Lit. Unity uses smoothness (1 − roughness). HDRP uses a Mask Map (R metallic, G AO, B detail mask, A smoothness). URP stores smoothness in metallic or albedo alpha. Use one packing script. Invert roughness in the alpha of `assets/env/tex/*_albedo_rough.png`. Room 203 `Room.shader` selects plaster, tile and curtain via `_Mode` and needs a full Shader Graph rewrite.
- **`assets/env/*.gdshader`** spans 445 lines in 9 files. Rewrite manually. No automatic converter.
  - `ground`, `stadium`, `city_body.gdshaderinc` use world-projected PBR textures, puddles, rain ripples (`k_ripples` in `common.gdshaderinc`), wet sheen and `INSTANCE_CUSTOM` for windows. Shader Graph with MaterialPropertyBlock or GPU instancing works in both pipelines.
  - `foliage`, `leafcard` use vertex wind, backlight and alpha cut. Shader Graph supports HDRP translucency and an approximation in URP.
  - `glass` uses metallic 0.7 and nighttime window glow. Straightforward port.
  - `beam` uses additive depth-based baked light beams and `fog_disabled`. Requires Depth Texture. Works in both. Main URP workaround for volumetric fog until 2027.
  - `sky` combines procedural sky with two time-dependent HDRIs. URP needs a custom Skybox material. HDRP simplifies HDRI/physical sky but still needs custom day/night logic [Assessment, unverified].
- **Lighting.** Godot uses point lights with energy (two in room 203 plus windows). HDRP requires conversion to lumens and exposure tuning, a major hidden cost. URP intensity is closer to Godot [Assessment].
- **Rain and night.** Both support rain via VFX Graph or Particle System [Assessment]. HDRP simplifies night and fog with exposure and volumetrics. URP relies on baked light, window emission, `beam` and Bloom.
- **GPU Resident Drawer** matters for districts with thousands of repeating boxes (`city`, MultiMesh trees). Little benefit expected in room 203.

## Dependencies and migration risks

- URP needs `com.unity.render-pipelines.universal` + Shader Graph + core. HDRP needs `…high-definition` + core + config. The two cannot run together in one project [Docs · pipeline choice].
- Materials, lighting and Volume profiles are incompatible across URP and HDRP. Shader Graph transfers partially. Custom HLSL requires rewriting. Decide before adding custom shaders and lighting setups, which raise switching costs.
- URP risk. SSR, GTAO and GI arrived only in 6.7 and may be immature. Volumetric fog remains unreleased.
- HDRP risk. Retirement in Unity 7 takes the game off the main update path. Verified HDRP→URP migration promised by late 2027 [Docs · path].
- A working version suffices for this personal game. HDRP removal starts no earlier than late 2027 with support through 2029. Risk is moderate if the project stays on one Editor version for 1–2 years.

## Room 203 experiment (1–2 days per variant)

Start from `tools/unity203` on `origin/unity/room203` (import `slice.json`/`mesh.bin`, Run203.ps1, cameras from `reference/`). Branches `unity/room203-urp` and `unity/room203-hdrp`.

1. **Variants.** B) URP 6000.3.30f1 (Forward+, GRD). C) URP 6.7 LTS (GTAO, SSR, Surface Cache GI). D) HDRP 6000.3.30f1. A) Keep Built-in only as baseline.
2. **Port.** In `SliceImport.cs` replace `Shader.Find("Kvartal/Room"/"Kvartal/Glass")` with Shader Graph materials (plaster, tile with `Finishes203`, curtain, glass and board lettering). Material converter supports Standard only, excluding `Kvartal/Room`. Use 2 point lights and emissive windows. Use lumens in HDRP.
3. **Scenes.** Use identical 62.205° cameras from `reference`. (a) Standard angle and door view. (b) Night with classroom lights off, corridor lit, fog and rain outside. (c) Stress test with 30 seated Skinned Mesh characters, Cloth curtains and view through corridor. Test 1920×1080 and 2560×1440, native and upscaled.
4. **Metrics.** Run a fixed 60 s path on Win64 Release, RTX 3060, DX12 and DX11/Vulkan.
   - Median and 99th percentile frame time in ms, CPU and GPU separately via Frame Timing Manager, Unity Profiler and PresentMon. Track VRAM, draw calls and SetPass.
   - Import and build times, build size and shader variant count.
   - Port hours and count of changes outside shaders.
   - Pair visuals with Godot frames `reference/room_203*.png`. Owner rates blind from 1–5 for soft/contact shadows, linoleum and glass reflections, corridor light through door, night window and material readability.
5. **Decision rule**
   - Budget p99 ≤16.6 ms at 1440p in scene (c) and median ≤10 ms at 1080p in scene (a), reserving capacity for the school and 74 people.
   - Choose HDRP only if blind scores win by at least 1 point on most criteria, it meets budget and adds at most 3–4 ms over the best URP.
   - Choose URP if 6.7 meets budget and trails by at most 0.5 visual points.
   - If URP 6.7 is unstable (SSR/GTAO/GI artifacts on wall, glass or door), fall back to URP 6.3 with baked light and probes, plus `beam` and Fullscreen Pass for fog.
6. **Record** results in `tools/unity203/RESULTS.md` and status in `docs/unity-board.html` (`kvartal-board-state`) per AGENTS.md. Steps 3–5 remain unverified without the owner's PC.

## Sources

[2026 pipeline strategy](https://unity.com/topics/render-pipelines-strategy-for-2026) · [Path to one Unity 7 pipeline](https://discussions.unity.com/t/the-path-to-a-single-render-pipeline-in-unity-7/1737908) · [6.3 comparison](https://docs.unity.com/en-us/engine/6000.3/manual/render-pipelines/choose-a-render-pipeline/feature-comparison) · [6.3 pipeline choice](https://docs.unity.com/en-us/engine/6000.3/manual/render-pipelines/choose-a-render-pipeline/pipeline) · [What's new in 6.3](https://docs.unity.com/en-us/engine/6000.3/manual/whats-new/unity63.md) · [GPU Resident Drawer 6.3](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/reduce-rendering-work-on-cpu/gpu-resident-drawer) · [HDRP 17.3 features](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.3/manual/HDRP-Features.html) · [URP SSR preview](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494) · [URP GTAO preview](https://discussions.unity.com/t/preview-of-urp-ground-truth-ambient-occlusion-gtao/1724061/1) · [Unity 6.7 LTS](https://unity.com/blog/unity-6.7-lts-is-now-available) · [Cloth](https://docs.unity.com/en-us/engine/6000.6/manual/physics-section/physics-overview/class-cloth.md)
