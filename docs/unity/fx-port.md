# Explosions, burner, debris and camera shake in C# (U-60)

rullina/kvartal01 · `unity/Kvartal01/Assets/Kvartal/Fx/` (engine-independent `Kvartal.Fx` assembly)

Run `dotnet run -c Release` in `unity/Kvartal01/Tests~/Fx`. See `.github/workflows/dotnet.yml`. The reference trace comes from `tests/fx_trace.gd` → `tests/golden/fx_trace.json`.

## Ported components

| GDScript | C# |
|---|---|
| `scripts/fx/explosion.gd` | `ExplosionSpec` (lights, 6 flash layers, 5 particle bursts, debris count and spread, scorch mark, shockwave and lamp radii), `ExplosionPlayback` (12 s sequence) |
| `VehFx.burst` (particle configuration) | `BurstSpec`, `PlacedBurst` |
| `scripts/fx/burner.gd` | `BurnerModel`, `BurnerSettings`, `EmitterSpec` |
| `scripts/fx/debris.gd` | `DebrisModel`, `DebrisState` |
| `scripts/fx/cam_shake.gd` | `CamShake` |
| `scripts/fx/soft_dust.gd` | `SoftDust` |
| `scripts/fx/fx_lib.gd` | `FxLib` (layers, particle material table, texture formulas and shake strength) |

Shared types include `Rgba`, `ColorRamp`, `FxCurve` (Godot’s cubic Hermite curve with zero tangents and a version baked at 100 samples) and `IFxRandom`.

## Unity adapter

- Build nodes from `ExplosionSpec.Build(power)`, which supplies parameters for `ParticleSystem`, lights and the decal. Each frame, `ExplosionPlayback.Step(dt)` updates light energy, layer scale and opacity.
- `PlanDebris(rng)` lists sizes, velocities, lifetimes, ember flags and burn durations.
- For camera shake, call `CamShake.Add(a)`, then `Step(dt, settings, hasCamera)` and apply `HOffset` and `VOffset`. Random draws follow GDScript order. Unity supplies its own values.

## Recorded Godot comparison

`tests/fx_trace.gd` creates actual `Explosion` nodes (power 0.5 / 1 / 1.35 / 2.6), `VehBurner` (4 configurations), `VehDebris` (5 bodies), `CamShake` and `SoftDust`. It reads all CPUParticles3D, light, layer, material and collision parameters and records values during manual 1/60 s steps.

The C# comparison covered all values (7,646 checks), using relative tolerance 2e-5 because many engine fields use float32. Matches included parameters for all 5 bursts, both scale curve versions, gradients, light, layer and burner progression, extinguishing and removal, shake, glow and ring pixels clipped to 8 bits, and the material table.

To regenerate, import the project in the Godot archive first, then run `godot --headless --fixed-fps 60 tests/fx_trace.tscn -- --out=tests/golden`.

## Limits at this stage

- `FxLib` computes pixel values for a given noise input. It does not reproduce FastNoiseLite noise bit for bit for smoke puff and scorch textures.
- Random debris spread and scorch angle were checked by range only.
- The adapter still had to handle sound (`Sfx.explosion`), actor impact (`apply_blast`), lamp breakage and a ground raycast. This port supplied radii and shake strength.
- Unity, `ParticleSystem`, actual before/after explosion frames, particle budget, Windows and FPS remained untested.
