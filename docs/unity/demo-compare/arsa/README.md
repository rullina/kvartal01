# A2 · ARSA Playground from shove to recovery attempt

**Observed in the live [official demo](https://thecapibara.github.io/ARSA/) on desktop Chrome, 23 December 2026 UTC.** With Auto Get-Up on, two identical Trip Test shoves each produced a recovery attempt on the HUD after about seven seconds. With it off, the dummy still fell but made no attempt in the same window. `RECOVERING` does not establish that the dummy is standing.

**Version.** The HUD showed v0.8 — ARSA Engine. The [latest successful Pages deployment](https://github.com/thecapibara/ARSA/actions/runs/47703974090) at the time pointed to `f93b0d864304123d0ca2f792dc8d5a20e5de368a`. Its [workflow](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/.github/workflows/pages.yml) builds and publishes Playground. The deployment log and UI support this link. JS/WASM bytes were unverified. No local HTML was used. Kvartal base `c60710c44b98a9d5df371f9f7b6f242bfd406fd1`, [task #313](https://github.com/rullina/kvartal01/issues/313).

## Shared setup

1. Open the demo on desktop and wait for a live HUD with nonzero FPS. Start in **Flat Lab** with one dummy and Grab active. Keep **Standard** (178 cm, 75 kg, strength 1.00×), Stagger 0%, Earthquake Off, Walk off and normal speed 1.00×. Leave **Active Muscle**, HUD and telemetry on. Keep **Auto Get-Up** on unless specified below.
2. For each run, select the scenario in the bottom menu and press **Reset → Front → 2 Shove**. Use Orbit camera, front view. Confirm `BALANCED`, one dummy and 100% HP. Reset restored the same apparent starting pose. Internal coordinates were not compared bitwise.
3. Left-click once in the center of the dummy's upper torso panel in the scene. Selecting the tool alone does nothing to the dummy. Keep the camera still and watch the HUD state. All five cloud runs used viewport point (681, 345). Aim by panel at other resolutions.

Times are wall-clock seconds from the click command to the **first HUD reading** showing each state. They include input and reading delays and bound the observed time from above. Internal transition times are unknown. A dash means no observation within the window.

## A2-F · Flat Lab

The flat surface had no obstacle behind the feet. The HUD showed 17 bodies and 1 dummy. In both runs, one Shove unbalanced the standing dummy. The HUD changed from `BALANCED` to `STUMBLING` and then `FALLING`.

| Run | STUMBLING, s | FALLING, s | Last reading, s | Last observation |
|---|---:|---:|---:|---|
| F1 | 0.780 | 1.069 | 2.387 | FALLING, HP 100% |
| F2 | 0.555 | 0.969 | 1.538 | FALLING, HP 100% |

Both runs repeated the sequence (2/2). The short windows leave later recovery unknown. Reset before F2 restored the starting stance and one dummy.

## A2-T · Trip Test and control

Select **Trip Test**. From the front, a low bar is visible behind the legs. The HUD body count rises from 17 to 18. Apply the same single Shove with the same profile and pose. For T3 switch off only **Auto Get-Up**, then repeat Reset → Front → Shove. It remains OFF after reset. Leave Active Muscle on.

| Run | Auto Get-Up | STUMBLING, s | FALLING, s | DOWNED, s | RECOVERING, s | Last reading, s / state |
|---|---|---:|---:|---:|---:|---|
| T1 | ON | 0.837 | 1.120 | 2.388 | 6.719 | 12.028 / RECOVERING |
| T2 | ON | 0.905 | 1.511 | 2.687 | 6.993 | 12.118 / RECOVERING |
| T3 | OFF | 0.652 | 1.100 | 2.343 | — | 12.066 / DOWNED |

All three reached DOWNED and ended at 100% HP. Recovery began in 2/2 ON runs and 0/1 OFF runs within 12 s. After **Reset** in T3 the HUD again showed BALANCED, 18 bodies, 1 dummy and OFF. Restoring ON and resetting again confirmed BALANCED. This difference applies only to this scenario and observation window. It cannot characterize all falls or overall SDK quality.

## Observations and source review

- **Live HUD and controls.** Mode, state, health and counters changed in the demo. PHYSICS stayed at **600 Hz**. Browser FPS is separate from simulation frequency and provides no target Windows performance measurement.
- **Timing from code.** At 1× speed the [wrapper settings](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/playground/src/main.ts#L120-L130) and [loop](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/playground/src/main.ts#L1535-L1554) send 1/60 s steps to the engine, up to four per frame. The [world](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/core/src/world.rs#L164-L174) defaults to 10 substeps, nominally 600 per simulated second. The [count adapts](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/core/src/world.rs#L941-L955). The 600 Hz label cannot establish exactly 600 executed substeps each wall-clock second.
- **Responsibilities.** Playground handles scenario and tool selection, camera and HUD ([reset](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/playground/src/main.ts#L341-L372), [Front preset](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/playground/src/camera.ts#L12-L16)). WASM [passes the step](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/bindings/wasm/src/lib.rs#L436-L441) to the physics world. Transfer only the test method to DemoCompare. Exclude source code, meshes and effects.
- **Phoria comparison.** ARSA runs in a browser lab with an explicit profile and HUD state machine. [Official Phoria 3.8.2](https://github.com/lucsss86/PhoriaSandbox/releases/tag/v3.8.2) also ships a standalone PC build. Its release notes describe a separate visual effects setting in Gameplay Settings, default level 0. Record profile, Auto Get-Up and FX separately. [A1](https://github.com/rullina/kvartal01/issues/312) tested Fred in Playroom with Grab held during camera rotation. That headless test measured object state retention. Here a live interactive HUD showed a free fall after Shove and a recovery attempt. Neither episode ranks the engines or visually compares both.

Reproduce with browser actions 1–3 above. No build commands were involved. Review covered only the published text readings and linked code. The interactive scenarios were run separately. Microticks, exact contacts, native Windows FPS and audio were unmeasured. Draw no movement improvement conclusions beyond the twelve-second window. The delivery excluded SDK code, assets and screenshots.
