# Benchmark URP against HDRP (U-00c, stage 1, step 2)

This guide covers the [rullina/kvartal01](https://github.com/rullina/kvartal01) benchmark tool. See the room 203 experiment in [render-pipeline.md](render-pipeline.md) for the research and full decision rule. The original cloud work included no Unity or RTX 3060 run and produced no measurements.

## Run after the standard first run

Allow about an hour for two project imports and builds, each with two resolutions, three scenes and 65 seconds per scene. The second example shortens sampling and skips the standard tests and build. The third specifies APIs and resolutions.

```bat
FirstRun-Unity.cmd -Bench
FirstRun-Unity.cmd -Bench -SkipUnityTests -SkipBuild -BenchSeconds 30
FirstRun-Unity.cmd -Bench -BenchApis d3d12,d3d11 -BenchRes 1920x1080,2560x1440
```

For each variant the script copies `Assets` and `ProjectSettings` into `Reports\first-run-<timestamp>\bench\<variant>\proj` and installs that variant's manifest without `com.kvartal.*` packages. `ProjectBootstrap.Run -kvBenchScenes` creates the pipeline asset and three scenes in `Assets/Kvartal/Bench/Generated`. The script builds `bench.exe` (Release, Mono) and runs it for each resolution and API. Look for the `BENCH.md` summary table, JSON and three screenshots per scene.

| Variant | Editor | Package | Manifest |
|---|---|---|---|
| `urp63` | 6000.3.30f1 | URP 17.3.0, Forward+ | `Packages/manifest.json` |
| `hdrp63` | 6000.3.30f1 | HDRP 17.3.0 | `tools/unity-project/manifests/manifest.hdrp.json` |
| `urp67` | 6.7 LTS (`-Editor67`) | URP | `manifests/manifest.urp67.json` is missing. Package versions remain unconfirmed. After installing 6.7 and trying `-Editor67`, create the manifest with verified versions. The script skips a missing manifest. |

## Procedural scenes

`BenchSceneBuilder` builds these scenes without external assets.

- **A, classroom.** An 8 × 3.2 × 10 m room with 12 desks, three bright emissive windows, a door to a lit corridor, sunlight and two shadow-casting point lights. The camera travels through the room and corridor with a 62.2° field of view as in Godot.
- **B, night corridor.** A 40 m corridor with ten fluorescent tubes (five light sources, some casting shadows), moonlight, exponential fog and rain at 4,000 stretched particles per second.
- **C, load.** A 16 × 22 m hall with 30 desks, 30 swaying human stand-ins (skinned meshes with a bone), six `Cloth` curtains (12 × 20 vertices each), six lights and sunlight.

The camera follows the child waypoints of `BenchPath` in a smooth 20-second loop. These scenes simplify the geometry and lighting of Godot's room 203. Use them to measure pipeline load, CPU/GPU frame times and draw calls. Compare visuals separately in the actual room 203 for each variant using `tools/unity203` and `Run203.ps1`.

## Measurements

`BenchRunner` runs only with `-kvBench`. By default it disables VSync, warms up for 5 seconds, then samples for the requested duration. It records elapsed frame time (`unscaledDeltaTime`) and main-thread CPU, render-thread CPU and GPU times from `FrameTimingManager`. Statistics include mean, p50, p95, p99 and maximum.

`ProfilerRecorder` supplies `Draw Calls`, `SetPass`, `Triangles` and memory. Non-Development builds may lack these counters (`countersAvailable: 0`). Treat missing values as unavailable. Check VRAM and PresentMon manually.

Player arguments are `-kvBench -kvVariant <name> -kvScenes A,B -kvOut <directory> -kvSeconds 60 -kvWarmup 5 [-kvVsync] [-kvNoQuit]`. Substitute actual scene names for `A,B`. The runner also works in other project scenes, including room 203.

## Decision rule

Both frame budgets must hold. Scene C at 2560x1440 needs p99 ≤ 16.6 ms. Scene A at 1920x1080 needs a median ≤ 10 ms.

Choose HDRP only if it meets both budgets, wins by at least one point on most visual criteria in the owner's blind comparison and adds no more than 3–4 ms over the fastest URP. Otherwise choose URP.

## Limitations

- HDRP light levels in lux and lumens are approximate. Volume exposure is untuned and `HDAdditionalLightData` is absent. Frames may be too dark or overexposed. **Only frame timing is reliable for HDRP here. Do not judge visuals from these scenes.** Volumetric fog, SSR and SSGI are off.
- URP omits the 6.7 SSR, GTAO and dynamic GI features. Volume post-processing is unconfigured.
- The tool creates pipeline assets through reflection (`UniversalRenderPipelineAsset.Create`, `HDRenderPipelineAsset`). If the 17.3 signatures differ, check `KVARTAL-BOOT` for an error. Assignment can fail and leave the benchmark running on the built-in pipeline. Verify the actual `pipeline` field in JSON.
- The original cloud environment did not run the editor or compile the scene and runner code. Expect possible fixes after the first run.
