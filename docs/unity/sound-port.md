# C# sound logic (U-71, U-72)

In [rullina/kvartal01](https://github.com/rullina/kvartal01), `unity/Kvartal.SoundDsp/` targets netstandard2.1 and C# 9 without `UnityEngine`. Find xUnit tests in `unity/Kvartal.SoundDsp.Tests/` and Godot vectors in `tests/vectors/sound.json`. To regenerate vectors, run `sh tools/unity-sound/export_vectors.sh` in the [archive worktree](../../tests/reference/README.md).

The port selects clips, gain and pitch over time. It includes node-free car logic, helicopter audio, weather levels and footsteps. Only `hit_cues.gd` synthesizes sound without files. Keep `audio/cars/*.wav` unchanged. The U-70 Unity adapter handles playback, buses, effects, `AudioSource` and voice allocation for loops only while audible.

| C# | Godot |
|---|---|
| `EngineMix`, `BrakeMix`, `RoadMix`, `ContactMix`, `MechanicsMix` | `scripts/sound/car/{engine,brakes,road,contact,mechanics}.gd` |
| `CarAudio` (`Drive`, `Route`, `Arrival`, `Impact`, `Bottomed`, `CabinMix`) | `scripts/sound/car/audio.gd` |
| `HeliAudio` | `scripts/sound/heli_audio.gd` |
| `WeatherMix`, `SurfaceTables` | `scripts/sound/weather.gd` (`_process`, `surface_of`, tables) |
| `FootstepsMix` | `scripts/sound/footsteps.gd` |
| `HitCues` | `scripts/sound/hit_cues.gd` |
| `GodotRandom`, `GdMath` | Godot PCG32, `smoothstep`/`lerp`/`move_toward`/`db_to_linear` |

## Godot comparison

`tools/unity-sound/export_vectors.gd` runs the original scripts with `rec_audio.gd` recording `layer` and `shot` calls instead of playing them. Fixed scenarios cover RPM sweeps for three profiles, braking, road noise, `route`, `arrival`, `drive` with wheels, impacts and glass, scraping, gear shifts and starter, two helicopter types, rain and wind with a fixed `seed`, footsteps, hit cues and random number generation.

Two consecutive exports matched byte for byte. Tests replay the same inputs in C# and compare calls and state. Use relative tolerance `1e-9`, `1e-5…1e-6` for float32 node properties and at most ±1 least significant bit for hit cue PCM because the libraries implement `sin` and `pow` differently. All 21 tests passed at the time of the report.

## Exclusions and remaining checks

- The owner assesses timbre, balance, cabin muffling, echo, Doppler and `AudioMixer` by ear. The manually derived `CabinMix` formulas have no reference vectors because Godot applies them on `AudioServer` buses.
- Leave optional Gemini recordings from `user://car_audio_gemini/` outside Git and the port. Use the standard `crush`, `dent` and `glass` clips.
- The host passes weather raycast results to `WeatherMix.Process`. The port excludes `_rescan` (surfaces under four points and a roof overhead) and the `Sfx` layer (`play`, `_echo_tail` and occlusion).
- The footstep WAVs already exist in `audio/sfx/`. No need to port synthesis from `tools/sound/*.py`.
- This stage ran neither Unity nor Windows. It recommended moving adapter contracts `IAudioOut`, `ICarTelemetry` and `ISurfaceNode` to `Kvartal.Contracts` after U-00.
