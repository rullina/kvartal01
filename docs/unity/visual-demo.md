# Courtyard bench · I-02 and I-04

[rullina/kvartal01 · #121](https://github.com/rullina/kvartal01/issues/121) · [Asset selection #124](https://github.com/rullina/kvartal01/issues/124) · [Concept](https://github.com/rullina/kvartal01/blob/f955f47/docs/map/ideas.md)

[Download Win64](https://github.com/rullina/kvartal01/actions/runs/50214891248/artifacts/17190269036) · [Frames and full log](https://github.com/rullina/kvartal01/actions/runs/50214891248/artifacts/17190684066) · [Build and run](https://github.com/rullina/kvartal01/actions/runs/50214891248)

Two views from one camera. Left shows the same area in its original #113 courtyard palette. Right shows URP materials with normal maps, daylight and sky reflections. Captured in Windows Player at [`f834822`](https://github.com/rullina/kvartal01/commit/f8348228254f807c1be8c6aa93f1c867bae4c8fa). Click a frame for full size.

| View | Before | After |
|---|---|---|
| Medium | [![Facade benches before tuning](visual-demo/medium-before.png)](visual-demo/medium-before.png) | [![Brickwork and tree shadows](visual-demo/medium-after.png)](visual-demo/medium-after.png) |
| Close | [![Seat before tuning](visual-demo/close-before.png)](visual-demo/close-before.png) | [![Worn edge, wood and textured paving](visual-demo/close-after.png)](visual-demo/close-after.png) |

## View the demo

In the [Courtyard scene](../../unity/Kvartal01/Assets/Kvartal/VisualDemo/Courtyard.unity) press **1** to return to medium view and **2** for a close look at wear. **Space** toggles original and final looks in place. Starts with final medium view. No assets from other branches or map files needed.

- **Editor.** Open `unity/Kvartal01` in Unity 6000.3.30f1. On a fresh project without URP, first configure URP and Player settings with **Kvartal → Подготовить проект (URP, настройки игрока)**. If the current quality level uses another pipeline, switch to one with URP. Open the courtyard with **Kvartal → Visual Demo → Открыть двор (URP)** and press Play. The courtyard command checks for active URP and leaves Player and Quality settings unchanged.
- **Windows.** Extract the complete Courtyard-Win64 archive and open `Courtyard.exe`. To recapture run `.\Courtyard.exe -force-d3d11 -kvVisualCapture -logFile player.log` from the EXE directory. Player writes four PNGs to `Captures` beside the EXE and closes.
- **Standalone build.** With Windows Build Support (Mono) installed, build the standalone Win64 player with **Kvartal → Visual Demo → Собрать отдельный Win64** or run the PowerShell command below from the rullina/kvartal01 root with the Editor path in `$env:UNITY`. Output is `unity/Kvartal01/Build/VisualDemo/Courtyard.exe`. Shared Build Settings scene order stays unchanged.

```powershell
& $env:UNITY -batchmode -quit -projectPath "$PWD/unity/Kvartal01" -buildTarget Win64 -executeMethod Kvartal.VisualDemo.Editor.DemoBuild.Win64 -logFile "$PWD/courtyard-build.log"
```

## Materials and lighting

| Element | Choice and rationale |
|---|---|
| Camera | Both pairs use one Camera, 62.2° vertical and about 94° horizontal at 16:9. Medium eye height 1.59 m, close 1.09 m. Positions in meters (−1.02 / 1.59 / −2.24) and (0.96 / 1.09 / −0.81). Far plane at 10 m confines shadow volume to the courtyard |
| Original look | URP Lit surfaces with uniform #113 colors, smoothness 0.22. Directional light rotation (50°, −30°, 0°), intensity 1. Uniform fill. Leaves retain mask for comparable silhouettes |
| Courtyard lighting | One Directional Light 35° above horizon, azimuth 46°, intensity 1.75, color #FFF4E4. Leaf gaps cast light and shadow on wood. Three ambient colors give cool overhead light and warm bounce below. Static daylight without time changes or auto-exposure |
| Benches | Two instances of one mesh with original UVs. sRGB color, alpha smoothness from 1 − ARM.G. Linear occlusion from ARM.R. OpenGL normals, strength 0.88, metallic 0 |
| Stone | Paving tiles every 2.2 m, brick 1.6 m and concrete 2.5 m. Coordinates follow face size. Color alpha stores 1 − roughness as in [project converter](../../tools/unity-assets/channels.py). Smoothness scaled by 0.84 for paving and 0.80 for brick to keep stone matte. Normal Map mode, trilinear filtering, anisotropy 8 |
| Background | Plinth and planter edges use different shades of the same concrete. Frames and grilles use simple materials. Opaque windows without interiors. Canopies and shrubs use two-sided planes with alpha cutoff 0.4. Area designed for two angles |
| Windows and edges | Kloofendal Overcast cubemap at intensity 0.46 for highlights. MSAA ×4 on a scene-local URP copy reduces jagged grille edges |

## Area and asset selection

Base `main` at `306f887`. Reference is the west bench in [PlayableSandbox, #113](https://github.com/rullina/kvartal01/blob/5ea7a79/unity/Kvartal01/Assets/Kvartal/Scenes/PlayableSandbox.unity) at x = −5.70 m, z = −1 m. Reuse the space length, eye height and plain material palette. Move origin to the bench. Inspect painted wood, masonry joints and stone relief in grazing light. One static slice without map binding, rig, audio or game physics. At a few meters the original mesh needs no LOD switch.

| Candidate | Source check | Decision |
|---|---|---|
| Bench seat and two supports from #113 | Three boxes, 2.34 × 0.50 × 0.48 m. URP Lit Wood and Concrete with solid colors | Comparison palette. Lacks close detail |
| [yard_bench_concrete_planter_v2](../../unity/Kvartal01/Assets/Kvartal/Environment/Steps01_13/assets/yard_bench_concrete_planter_v2) | OBJ 107 KiB, 532 triangles, seven materials. With planter 3.40 × 1.02 × 1.32 m. Wood 256² without normal map | Medium view fallback, [preview #31](environment-assets-preview.jpg) |
| [Painted Wooden Bench](../../assets/env/props/bench) | glTF, 25 KiB mesh, 677 vertices, 630 triangles, 1.165 × 0.889 × 0.497 m. UV atlas within 0…1, three 1024² JPEGs about 1.9 MiB | Primary choice. Two instances offset ±0.60 m as in [district.gd, bench](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/district/district.gd#L678). Worn red paint and original GL normal map |

All three already exist in the project. Selected files need no extra payment or permissions. No paid packs downloaded for this check. [Authors and terms](../../credits/visual-demo.md).

PavingStones138 shows joints and moss near bench legs. Asphalt024C gives only fine grain and suits the drive. Bricks105 provides clear wall courses, subtler Concrete034 frames them. Tiling periods from [ground.gdshader](https://github.com/rullina/kvartal01/blob/archive/godot/assets/env/ground.gdshader#L61) and [district.gd](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/district/district.gd#L234). Sun elevation and light color from [day_evening_cycle.gd](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/light/day_evening_cycle.gd#L12).

Pilot baseline uses the same models and angles with simplified courtyard materials and lighting to isolate their contribution. Scene #113 stays unchanged.

## Verification on 18 December 2026

Unity 6000.3.30f1 in GameCI on Ubuntu built standalone Win64 Mono with `Assets/Kvartal/VisualDemo/Courtyard.unity` as the only scene. [Import check](../../unity/Kvartal01/Assets/Kvartal/VisualDemo/Editor/DemoBuild.cs) opens it and checks 13 mesh objects, URP Lit references, bench dimensions, normals and tangents. Static geometry totals 9,248 triangles including both benches.

[Windows Server 2022 in Actions](https://github.com/rullina/kvartal01/actions/runs/50214891248) ran `Courtyard.exe -force-d3d11 -force-driver-type-warp -screen-fullscreen 0 -screen-width 960 -screen-height 540 -noaudio -kvVisualCapture -logFile Captures/player.log`. Camera captured to a 1600 × 900 RenderTexture. All check lines from Player log at `f8348228254f807c1be8c6aa93f1c867bae4c8fa` follow.

```text
KV-VISUAL Unity 6000.3.30f1 WindowsPlayer Microsoft Basic Render Driver Direct3D11 Kvartal_URP(Clone) (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset) Linear
KV-VISUAL reflection=Kloofendal (UnityEngine.Cubemap), MSAA request=4
KV-VISUAL medium-before (-1.02, 1.59, -2.24) (0.13859, 0.20989, -0.03007, 0.96739) 62.2°
KV-VISUAL mean=98.2 sigma=31.3 pink=0
KV-VISUAL medium-after (-1.02, 1.59, -2.24) (0.13859, 0.20989, -0.03007, 0.96739) 62.2°
KV-VISUAL mean=86.4 sigma=40.7 pink=0
KV-VISUAL close-before (0.96, 1.09, -0.81) (0.24584, -0.27027, 0.07159, 0.92811) 62.2°
KV-VISUAL mean=90.4 sigma=21.5 pink=0
KV-VISUAL close-after (0.96, 1.09, -0.81) (0.24584, -0.27027, 0.07159, 0.92811) 62.2°
KV-VISUAL mean=78.6 sigma=39.7 pink=0
KV-VISUAL PASS 4/4
```

Position, rotation and field of view match within each pair. Medium view reveals paving joints, brick courses and canopy light patches. Close view shows wood grain and worn edges. Check rejects overly dark, bright or uniform frames and frames with ≥0.1% bright pink pixels (R and B above 200, G below 45). All four PNGs contain 0 such pixels. No Unity placeholders in demo. Comparison excludes auxiliary Blender geometry preview.

Software rendering. Runner reported no audio device or hardware video decoding. Pilot has no audio or video. GPU FPS and physical key presses untested. Actions archives expire 14 days after run. PNGs remain beside this page.
