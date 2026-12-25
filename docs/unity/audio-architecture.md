# U-70 · Godot bus data for Unity AudioMixer

Build the Unity adapter from the exported routing table and C# rules. Values come directly from Godot’s `scripts/sound/buses.gd` and `scripts/sound/sound.gd` without adjustments by ear.

## Implementation

| Data or behavior | Source |
|---|---|
| 28 buses in order, sends, levels, effect parameters and occlusion pairs | `unity/Kvartal01/Assets/Kvartal/Sound/Data/audio_buses.json` |
| 29 profiles (bus, `unit`, `max`, filter, voice limit, pitch variation and echo), shot types, UI sounds, loops and constants | `Data/sfx_profiles.json` |
| 149 actual `Sfx.*` calls across 45 game files | `Data/sfx_usage.json` |
| Original `ISfx` contract matching the Sfx autoload calls and defaults, now shared through `ISfxService` | `Sfx.cs` and `Kvartal.Contracts` |
| Profile and bus selection, shot and impact plans, hit confirmation and damage | `SfxRouting.cs`, `SfxTable.cs` |
| Voice ducking, concussion, ringing and `apply_mix` | `MixController.cs` |
| Bus table, validation, group paths and Godot-to-Unity effect mapping | `BusTable.cs` |
| .NET tests | `unity/Kvartal01/Tests~/Sound/` |

`Kvartal.Sound` uses C# 9 without UnityEngine (`noEngineReferences`). It references `Kvartal.Contracts` for `ISfxService`, `ISoundHandle`, `IPositionSource`, `Vec3` and `SurfaceKinds`. Only the extension `ISfxClipBank : ISfxService` remains in `Sfx.cs`, exposing `ClipNames` and `GetClip`.

## Re-export from Godot

Run in the [archive worktree](../../tests/reference/README.md). Replace the output placeholder with an absolute directory.

```
godot --headless --path . -s res://tools/unity-sound/godot/export_buses.gd -- --out=/absolute/output/directory
python3 tools/unity-sound/sfx_usage.py > unity/Kvartal01/Assets/Kvartal/Sound/Data/sfx_usage.json
```

`export_buses.gd` calls `Buses.build()` on the actual `AudioServer`. Put `audio_buses.json` and `sfx_profiles.json` in `Assets/Kvartal/Sound/Data/` and the reference `sound_golden.json` in `Tests~/Sound/golden/`. Two runs produced identical files.

## Test coverage

Run `cd unity/Kvartal01/Tests~/Sound && dotnet run -c Release` as in CI.

- Compare Mix volume and the concussion low-pass filter at 28 Godot `Buses.apply_mix(duck, muffle)` points.
- Check 20 Godot `Sound.profile(name)` queries including trailing digits, the first word before `_` and the fallback profile.
- Require `Master` first, each destination before its source, a valid group tree, occluded buses at −7 dB with a 900 Hz low-pass filter and mappings for all 9 effect types. Corrupt copies failed validation.
- Check every recorded `Sfx.*` call in `sfx_usage.json` against the sound interface and verify defaults against `sound.gd`.
- Check at least 40 ms between hit confirmations, player damage, distant shots (>180 m, delay d/343), ricochets (<65 m), whizzes (<6 m), voice ducking and ringing.

Changing a tested constant such as −16 dB for `duck`, or changing profile name parsing, breaks the tests.

## Proposed Unity AudioMixer adapter

This stage did not implement the adapter.

1. Have an Editor script read `audio_buses.json` and create groups using `BusTable.GroupPath`. Each non-root bus has one send, forming a tree like `Master/Mix/World/Cars`. Keep `Voice`, `UI` and `Music` directly under `Master` to bypass `Mix`. An empty send on `Music` resolves to `Master`.
2. Apply `EffectMapping`. Use chains or custom filters for band-pass, limiter, EQ6 and multi-tap Delay, which lack exact equivalents.
3. Expose volume and low-pass cutoff on `Mix`. Each frame, call `MixController.Update(dt, timeScale, talking)` and apply `MixOutput`.
4. For a source behind a wall, switch to the group returned by `OccludedBusFor` (World → Occluded, Heli → HiddenHeli, Guns → HiddenGuns, Booms → HiddenBooms).
5. Keep zone echoes (`RoomShots`, `YardShots`), wall reflections and listener raycasts in the adapter because they require Unity physics.

## Verification limits and voice rule

- Only .NET 8 (C# 9) compilation was checked. Unity compilation and `JsonUtility` deserialization remain unverified. Check `@params` and `@base` in particular.
- No AudioMixer, groups or effects were created. `EffectMapping` is a design proposal pending listening tests.
- No listening, headphone, Windows, GPU or FPS checks ran.
- Use only recorded speech for Yarik. Never substitute synthesized speech. Keep subtitles.
