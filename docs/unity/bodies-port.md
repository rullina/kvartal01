# Bodies and actor pool in C# (U-31)

In rullina/kvartal01, `unity/Kvartal01/Assets/Kvartal/Actors/Bodies/` uses the engine-independent `Kvartal.Actors.Bodies` asmdef. Run `dotnet run -c Release` in `unity/Kvartal01/Tests~/Bodies`. CI uses `dotnet.yml`.

## Ported logic

| GDScript | C# |
|---|---|
| `scripts/actors/body_manager.gd` | `BodyManager`, `BodySettings` |
| `scripts/actors/ragdoll_freezer.gd` | `RagdollFreezer` |
| `scripts/actors/actor_pool.gd` | `ActorPool<T>`, `IActorFactory<T>` |
| `scripts/actors/gore.gd` (rules) | `Gore` constants, `PoolGrowth`, `DecalLimiter<T>` |

The engine interfaces are `IBodyBone`, `IRagdollActor`, `IBodyWorld` (support, top of the corpse below a point, camera) and `ICameraView`.

## Documented GDScript defaults

- Limit active ragdolls to 12 and corpses to 140.
- Rest requires linear speed < 0.10, angular speed < 0.8, bone movement of at most 0.35 m and age ≥ 0.9 s. Maximum age is 8 s with a hard limit of 16 s.
- Under pressure from many active bodies, use the relaxed age thresholds of 1.0 / 3.0 s.
- Apply freezing at the start of the next `Tick`. Do not freeze unsupported bodies in flight.
- An explosion wakes corpses within its radius. Impulse decreases linearly with distance. The documented wake limit is 6 at a time.
- Cull excess corpses by distance and visibility.
- Correct lifts above support only when they exceed 2 cm.
- Limit blood effects to 160 wounds and 40 pools. Pools grow along a cubic curve over 7 s.

**Implementation differences.** In `BodyManager.cs`, `Judge` measures `CalmTime` in seconds (0.35 s) and defers freezing while unsupported until the accumulated airborne delay reaches 12 s. `Blast` forces `Wake`, bypassing the normal six-body limit.

## Remaining work

The Unity adapter still needs procedural blood textures and particles. `FastNoiseLite` and `RandomNumberGenerator` will differ at the bit level.

## Verification

A test harness with fakes reproduced scenarios from `tests/bodies.gd`, `bodies_school.gd` and `bounce.gd`. Rest, pressure, piles, flight, waking, blasts, culling, making room, velocity clamping, debris, collisions, pooling and blood yielded `failures=0`.

Numerical comparison against Godot traces, Unity/PhysX, Windows and FPS remain unverified.
