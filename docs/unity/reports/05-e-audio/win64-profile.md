# 05‑E · Neutral Win64 audio profile

Base [#152](https://github.com/rullina/kvartal01/pull/152), `dcea78f7c23b6d6810468b856177e8fc9b949691`. Upstream #151, #149 and A3 #144. For #152 at this base [Unity CI](https://github.com/rullina/kvartal01/actions/runs/50370133095) passed 20/20 EditMode, build and Wine route. The new profile remains unverified by that run.

Standard Win64 with `CourtyardNiva` receives only six approved recordings whose hashes match verified originals. Unity adds them to `StreamingAssets/Kvartal05E/` at build time without copying into Assets. Player ignores local Editor profile. Ship [NOTICE](../../../../credits/demo-audio-05-win64-NOTICE.txt) with every recording delivery. Branch contains code, evidence and attribution only. No WAVs or build archives.

| Event / input | Recording / fallback | Bus and source gain cap |
| --- | --- | --- |
| Courtyard at startup | Procedural loop | Ambience, 0.14 |
| Hard surface step | Short procedural sound | Footsteps, 0.20 |
| Grass / Gravel tag while walking grounded | `step_grass0.wav` / `step_gravel0.wav` | Footsteps, 0.20 |
| Driver, speed, gear | `idle.wav`, pitch follows vehicle state | Vehicle, 0.22 |
| Contact and speed, Paved / Loose | `asphalt.wav` / `gravel.wav` | Vehicle, 0.16 |
| Braking, handbrake only with rear axle support | `pads.wav` once with fade | Vehicle, 0.11 |

Unavailable recordings retain the default synthetic fallback in their slots. Engine and tires are silent without a connected driver. Footsteps are silent when stationary, airborne or in the vehicle. Camera keeps the standard AudioListener. Neutral profile installs no global audio service. Other events excluded.

## After CI

[Native packaging result, two packager checks and local acceptance](win64-handoff.md).

## Checks and integration for 06/07

1. Use Unity 6000.3.30f1 and standard StandaloneWindows64 CourtyardNiva build per [courtyard and Niva](../../courtyard-niva-demo.md). Leave shared generator, scene and packages unchanged. In Win64 Player data folder find `StreamingAssets/Kvartal05E` with six WAVs and attribution `NOTICE.txt`. No local Editor profile files.
2. Check actual build list and warnings. In a separate test copy remove one bundled file. Expect synthesis for the missing slot only. Standard scene walking surface is asphalt. Grass/Gravel footsteps need a separate neutral tagged surface.
3. Without audio output check profile, one listener, five sources, one brake start per interval, engine and tire spatial anchors, rebinding and two resets. On Win64 with working output compare courtyard and cabin, braking and source shutdown on exit. Passing build alone cannot establish audibility.
4. [Hashes, formats and peaks for six originals](win64-source-lock.txt) all match the pinned list, mono PCM16/44.1 kHz. Estimated pre-DSP sample sum ≤0.727 FS for checked recordings with unit peaks on two synthetic slots. Nominal sum of gain caps is 0.83. No measurement of Unity master output, filters, spatial mix or physical device.

## Implementation checks

- [13 packager host checks](win64-packager-checks.txt) with Unity API stubs cover target Win64, missing/changed/corrupt recordings, directory conflict and NOTICE requirement. Reserved system path `Assets/StreamingAssets/Kvartal05E` must be absent. If present stop build without deleting or silently including files.
- [12 loader host checks](win64-decoder-checks.txt) cover six original decodes, PCM signedness, format and length limits. Windows-only branch compiled against Unity API stubs. Separate decoder EditMode test added.
- In standard checks `05E_WIN64 packed=…` lists registered files, `05E_WIN64_PLAYER loaded=…` lists clips created by Player and `fallback=…` lists substitutions. Check both lines and listen on the specific build. Host tests cannot replace these checks.
- API: [Unity 6000.3, PrepareForBuild](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/build/buildplayerprocessor/prepareforbuild), [AddAdditionalPathToStreamingAssets](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/build/buildplayercontext/addadditionalpathtostreamingassets).
