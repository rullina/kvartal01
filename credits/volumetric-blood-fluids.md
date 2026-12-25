# Volumetric Blood Fluids 1.0.11 · KriptoFX

[Owner-supplied Unity package](https://github.com/rullina/assets/releases/tag/volumetric-blood-fluids-1.0.11). SHA-256 `186b6ea1a5a00be18c72a797f66f6e7beee278e53e426e7a7473ea1db66bdefa`. For licensed project use only. Keep the source package and generated vendor assets outside Git.

From the repository root run `python tools/demo-compare/stage_vbf.py path/to/Volumetric_Blood_Fluids.zip` on a clean checkout before opening Unity 6000.3.30f1. Use the normal character and FPS staging steps. The script verifies the archive, applies the URP patch in memory and stages the Blood1 effect, preserving Unity GUIDs. It fixes ground height at the room floor, clears an unused flow map slot, cancels delayed callbacks on reuse and frees cloned decal materials on destruction.

Open Kvartal → DemoCompare → Открыть комнату. At an unarmored hit the room loads `Resources/DemoCompareVBF/Blood1`. Skin marks still follow the character. Each actor recycles at most 16 effects and clears them on reset. An unstaged project uses the existing procedural effects. The Win64 play check requires the KriptoFX mesh shader on both backends.
