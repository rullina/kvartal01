# Sky and time-of-day math (U-21)

rullina/kvartal01 · U-21 in [parity-table.md](parity-table.md)

This port covers numerical behavior only. Volume profiles, sky Shader Graph and beams (`beams`, `sky.gdshader`, `beam.gdshader`) required Unity and a URP decision. See [render-pipeline.md](render-pipeline.md).

## Ported components

| C# (`unity/Kvartal01/Assets/Kvartal/World/Light/`) | Godot | Behavior |
|---|---|---|
| `DayEveningProfile` | `scripts/light/day_evening_cycle.gd` | Four keyframes at k = 0, 0.35, 0.68 and 1. `Sample(k)` gives sun and ambient colors and energy, fog color and density, exposure, contrast, saturation, sky and HDRI parameters, sun and light directions. `StreetLampGain` and `FloodGain` control streetlight and floodlight brightness. |
| `SkyCycleModel` | `scripts/district/sky_cycle.gd` | Six-minute cycle with `SetTime`, `Tick` and freeze. `Frame` captures what `_apply` sets on the light, environment and sky shader, including `look` multipliers and overall brightness. Also models the moon, rain, wetness, night, window brightness, lamp thresholds (linear congruential generator seeded with 7, floodlights stay on), light rotation hysteresis of 0.005 and `HdriEnergy`. |
| `V3` (now `Kvartal.Contracts.Vec3`), `Rgba`, `Mathd` | `Vector3`, `Color`, `lerpf`/`smooth` | Same float and double formulas as Godot |

## Recorded checks

`tools/unity-sky/godot/export_sky.gd` runs the original `day_evening_cycle.gd` and `sky_cycle.gd` unmodified. It covers twelve k values from 0 to 1 (including 0, 0.11, 0.35, 0.68 and 1), two sets of look parameters, twelve stub lamps, time progression and freeze. It writes `Tests~/Sky/golden/sky_golden.json`.

Run `dotnet run -c Release --project "unity/Kvartal01/Tests~/Sky"` to replay the reference in C# with tolerance 2·10⁻⁵ (Godot stores float32) and check boundaries. Changing a keyframe table value was confirmed to fail the comparison.

To regenerate the reference in the Godot archive, run

```
godot --headless --path . -s res://tools/unity-sky/godot/export_sky.gd -- --out=$PWD/unity/Kvartal01/Tests~/Sky/golden/sky_golden.json
```

## Unity adapter work outstanding at this stage

Call `SkyCycleModel.Tick(dt)` each physics step or regular frame, accounting for time scale. Apply `Frame` as follows.

- Set Directional Light to `LightColor`, `LightEnergy` and rotation `LookRotation(-AppliedLightDir)`.
- Pass `Ambient*`, `Fog*`, `Vfog*`, `Tonemap*`, `Contrast` and `Saturation` to the selected pipeline’s Volume profile. Match Godot Filmic/ACES and exposure in Unity by comparing frames. There is no 1:1 mapping.
- Pass `Sky*`, `SunDir`, `MoonDir`, `FogTint` and `Hdri*` to the sky material.
- Set `HdriOk` only when both HDRIs are loaded. Compute `HdriEnergy` in the adapter using mean luminance over the top of the 64×32 image (rows 0–13).
- Call `RegisterLamps` with floodlight flags. Apply `LampGain` and `LampPowered` per lamp. As in `_apply`, multiply original energy by `LampGain`.
- Leave beams (`beams.gd`) and their `sky.set_time(k)` integration (`beams.set_k`) for the second part of U-21 after the URP decision.

Godot and Unity use different lighting units. Compare screenshots at four U-03 viewpoints for `k = 0`, `0.11`, `0.68` and `1` instead of comparing raw light values.

## Limits

Unity was never run for this check. Sky rendering, fog, tonemapping and frame brightness remained unverified, as did Windows, GPU and FPS.
