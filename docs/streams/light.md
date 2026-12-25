# Lighting

## URP materials (U-20…U-22)

- The Gemini 2 package for steps 1–6 includes 15 shaders for the environment, school and screen effect, a material table and a DepthNormals pass for SSAO. [Package commit](https://github.com/rullina/kvartal01/commit/036558a08a717276f896150780476f2dee912f85) · [Parameter table](../unity/env-shaders.md).
- Linux checks covered 107 glslang stages with a URP stub, 15 of 15 Godot ↔ URP comparisons and, on .NET 8, 49 World tests in the standard run and 40 AdapterCheck tests. A fresh export matched 30 of 30 shader materials. FullExportTests expects 168 meshes but finds 169 and fails the same way on main.
- Next, import the full export into Unity 6 URP on a PC. Check Forward+, SSAO, Opaque Texture, visual parity and FPS.

## I-02 and I-04 · Courtyard benches

[PR #129](https://github.com/rullina/kvartal01/pull/129) · [Screenshots and settings](../unity/visual-demo.md) · [Sources](../../credits/visual-demo.md)

Use `unity/Kvartal01/Assets/Kvartal/VisualDemo/Courtyard.unity` to compare materials and daylight from the same camera. At `f834822`, Unity 6000.3.30f1 built Win64. Software D3D11 on Windows Server 2022 produced four frames without pink pixels. The owner still needs to check on a GPU and decide whether to transfer the materials to the playable courtyard.

Opening the courtyard in the editor checks that URP is active and leaves project settings unchanged. A separate command prepares a fresh project.
