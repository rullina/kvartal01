# U-12 · Ballistics and damage port (Kvartal.Core/Ballistics)

In rullina/kvartal01 PR #21, the logic was complete and checked against Godot vectors. Unity was untested.

## Files

| File | Behavior | Source |
|---|---|---|
| `unity/Kvartal01/Assets/Kvartal/Core/Ballistics/BulletSimulator.cs`, `Bullet.cs` | Bullet velocity, gravity, drag, per-frame ray, flyby whiz, hit resolution and surface selection | `scripts/ballistics.gd` |
| `ActorHealth.cs` | Human HP, hit multipliers for head ×4, torso ×1, arm ×0.45 and leg ×0.6, SWAT plate ×0.75 and fire damage | `actor.gd` (`on_bullet`, `apply_fire`), `hitbox.gd` |
| `PlayerHealth.cs` | Player damage, bullets passing overhead while crouched or prone, blasts and shake | `player.gd` (`damage`, `bullet_hit`, `apply_blast`) |
| `DamageOverlay.cs` | Red vignette, merging and fading arrows (up to 4), pulse at HP ≤ 30, `HurtMeter` | `core/damage.gd`, `hud.gd` (`hurt`) |
| `Contracts.cs` | `IBulletTarget`, `IBulletCollider`, `IBulletWorld`, `BulletHitInfo` | Duck-typed `bullet_hit`, `surface` metadata, `vehicle` group |
| `UnityBulletWorld.cs` | Unity adapter (`#if UNITY_5_3_OR_NEWER`) with `Physics.RaycastNonAlloc`, `BulletSurface` and `BulletSystem` | Unity |
| `unity/tests/Kvartal.Core.Tests` | 31 xUnit tests | — |
| `tests/ballistics_vectors.gd/.tscn`, `tests/vectors/ballistics.json` | Capture and check vectors in the actual game | Godot |

## Checks

- In the Godot archive, run `godot --headless --fixed-fps 60 --path . tests/ballistics_vectors.tscn` to compare against the file. Append `-- --write` to recapture vectors after intentional changes to `ballistics.gd`, `actor.gd`, `player.gd` or `damage.gd`.
- With .NET 8, run `dotnet test unity/tests/Kvartal.Core.Tests`. CI uses `.github/workflows/dotnet.yml`.

## Tolerances requested in the U-12 table

Per-frame bullet positions must be less than 2e-5 m from Godot. The port preserves GDScript’s float32/double operation order and was also checked at 5e-6. Impact normal and speed tolerances are 1e-3 and 1e-4 respectively. Frames to impact, whiz frame, termination reason (hit, 4 s or below −50 m) and targets called must match exactly. Actor and player HP tolerance is 1e-4.

## Port author’s decisions for review

1. The core uses the vectors’ right-handed Godot axes with −Z forward. `UnityAxes` flips Z at the boundary. For the overlay, use `yawGodot = −(Euler Y in radians)`.
2. The port kept contracts such as `IBulletTarget` alongside the code. Once U-00 creates `Kvartal.Contracts`, move them there in one commit. U-00 defines the `.asmdef`, so this port added none.
3. The port preserves the original bug. Friendly rounds (`rifle`, `mg`, `yarik`) exclude the player. Police rounds can hit the player. Explicit `surface` metadata takes priority over vehicle classification.
4. `TestWorld.cs` reproduces the floor, walls and targets with boxes. Jolt and Unity PhysX rays may disagree at seams. Only Unity can verify this.

## Outstanding at this stage

- Handle `SurfaceImpact` with a bullet-hole decal, sparks, dust and surface audio. Use `TracerPlacement` for the tracer.
- Port the red vignette shader `damage.gdshader` and synthesize the heartbeat. Draw arrows using geometry from `DamageOverlay.TryArrow`.
- Map Godot collision layers to Unity. Exclude movement capsules (layer 21) from the bullet mask. Add `BulletSurface` to prefabs and `IBulletTarget` to hitboxes (U-31), vehicles and walls (U-23).
- Port `hit_feedback` coverage for audio and the HUD indicator (U-13 and audio).
- The actors module owns blast damage to actors (`Actor.apply_blast`).
- The adapter compiled only against a `UnityEngine` stub. Compilation in Unity remained unverified.
