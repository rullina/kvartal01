# U-40 · Weapon logic (Kvartal.Weapons)

In rullina/kvartal01, #32 merged the vectors. This PR supplied code and tests. The completed logic matched Godot tick by tick. Unity was untested.

## Files

| File (`unity/Kvartal01/Assets/Kvartal/Weapons/`) | Behavior | Source |
|---|---|---|
| `WeaponBase.cs` | Draw (`DrawT`), recoil decay, aim FOV and sensitivity, camera recoil, circular spread and `MagazineWeapon` reloading | `weapon.gd` |
| `AmmoMagazine.cs` | Magazine, reserve, reload timer and HUD label | `ammo.gd` |
| `Rifles.cs` | `AkWeapon` (10 rounds/s, 240 m/s), `PmWeapon` (0.17 s delay), `RifleWeapon` (0.225 s delay, `LensZoom` scope) | `ak.gd`, `pm.gd`, `rifle.gd` |
| `MachineGun.cs` | PKM at 12.5 rounds/s, overheating at 52 rounds, 2.2 s lockout and cooling | `mg.gd` |
| `Rpg.cs` | `RpgWeapon` (1.1 s delay, 2.6 s with animation) and `Rocket` (70 m/s, g 1.5, up to 6 s, detonation 0.3 m behind the point) | `rpg.gd` |
| `Contracts.cs` | `IRandom`, `IBulletSink` (to `BulletSimulator` via `SimulatorSink`), `IWeaponUser` (player), `IRocketWorld` | `player.gd` fields |

`unity/tests/Kvartal.Weapons.Tests` held 24 tests. The Godot regression scene `tests/weapons_vectors.tscn` captures and checks `tests/vectors/weapons.json`.

## Checks

- In the Godot archive, run `godot --headless --fixed-fps 60 --path . tests/weapons_vectors.tscn`. Append `-- --write` to recapture vectors after an intentional weapon change.
- With .NET 8, run `dotnet test unity/tests/Kvartal.Weapons.Tests`. CI uses `.github/workflows/dotnet.yml`.

## Tolerances

Per-tick weapon state (cooldown, spread, recoil, ammo and heat) matches Godot within 2e-5. Preserving GDScript operation order and double arithmetic keeps shot intervals exact to the tick. Bullet origin tolerance is 2e-5 and speed tolerance is 0.02 m/s. Gravity, drag, damage, source and tracer cadence (every 4th and 3rd round) match exactly. Rocket position and detonation tolerances are both 1e-3 m.

Godot `randf` lacks a shared generator, so spread, barrel drift and roll cannot be replayed exactly. Vectors store them under `rnd_*` keys and tests check formula bounds. C# accepts `IRandom`. Tests enforce calls per shot of 6 for AK, 4 for PM, 6 for PKM and 2 for the rifle.

## Port author’s decisions

1. Godot gets reload duration from animation (`vm.play_once`). Use `WeaponOptions.ReloadClipSeconds`/`ReloadFullClipSeconds`. Tests derive clip duration from vectors as `ammo.length` / 0.92. Without a clip, use 2.3 s for AK or 1.6 s for PM.
2. `HasViewModel = false` reduces the RPG delay from 2.6 s to 1.1 s and changes the rifle casing ejection point.
3. The rocket adapter receives the detonation point and the object hit. The adapter and vehicle module handle the parent search for `explode`/`_start_crash` and `Explosion` itself. `IRocketWorld` must ignore areas and exclude the player, just like the Godot rocket ray.
4. Keep Godot axes with −Z forward. U-12 `UnityAxes` handles Unity conversion.

## Outstanding at this stage

- Wire the Unity adapter for physical keys, camera and recoil, `PlayerViewScale` in mouse sensitivity, FOV, event-driven sounds and flashes, physical casings, PKM steam and warm barrel glow, and hand animations (`Animator`).
- Read `Settings`, support weapon switching, issue AK/PM by default (owner decision of 2026-12-15) and add the aiming HUD (U-13).
- Unity, Windows, audio and recoil feel on a live display were unverified.
