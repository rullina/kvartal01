# Fracture data and IFractureProvider for PhysX

In rullina/kvartal01, `unity/Kvartal01/Assets/Kvartal/School/Fracture/` contains the engine-independent `Kvartal.School.Fracture` assembly and its data. This separate layer prepares for PhysX and stages 2–3 of [docs/destruction-spec.md](../destruction-spec.md). It leaves `School/Destruction` (U-23) unchanged.

Run `dotnet run -c Release` in `unity/Kvartal01/Tests~/Fracture`. See the step in `.github/workflows/dotnet.yml`.

## Files

| File | Contents |
|---|---|
| `Data/materials.json` | 6 materials (exterior wall, partition, slab, glass, furniture, board). Each defines density, strength, bullet and fire damage scales, minimum piece masses, cell size, fracture surface and sound, friction, damping and PhysX values. Also defines wall cell stages and bullet damage by weapon. |
| `Data/glass.json` | Window size, particle cleanup, floor shards, damage table and `glass_parity` stages (intact or shattered in one shot, no cracks per Boo, 17.12.2026). |
| `Data/furniture.json` | Mass, center of mass and collision boxes for a desk, chair and barricade desk. Barricade breakup (6 boards, splinters, sounds) and prop masses (door, frame, shield, bench, crates, blocks). |
| `DataModel.cs` | `[Serializable]` classes with public snake_case fields, no dictionaries or properties. Readable by `JsonUtility` and System.Text.Json (`IncludeFields`). |
| `FractureCatalog.cs` | ID lookup, `StageIndex(set, hp)` and `Validate()` for IDs, descending stage order (1.0 → 0.0), references and positive masses. |
| `IFractureProvider.cs` | Stateless `Apply(FractureRequest) → FractureResult`. Pass current target hp as a fraction (0..1). The request and seed alone determine the new hp, stage, pieces and events (sound, effect). |
| `DataFractureProvider.cs` | Data-driven implementation. In `staged` (default, approved by Boo), a blast damages cells near the edge and removes them near the center. In `parity` it removes all cells within range as in Godot. Glass breaks immediately in both profiles. |

## Godot parity rules

- Bullet damage is 0.12 for rifle, 0.2 for machine gun, 0.16 for helicopter, 0.34 for gunship, 0.04 for police and 0.08 otherwise. Multiply by 1 for exterior walls or 2 for partitions. A destroyed cell yields a fragment 0.45–0.85 times its size. Mass is `volume × 1600` with a minimum of 2 kg.
- Multiply fire dose by 0.23 for exterior walls or 1.12 for partitions.
- A blast removes every cell within its radius.
- Any hit shatters glass. Play `glass` at −4 dB and emit 130 + 90 particles, 18 dust particles and 34 floor shards.
- The barricade desk has 330 hp. Default damage is 30 (11 hits). Emit 8 splinters per hit and 40 on breakup. Spawn 6 boards for 20 s, each 1.5 kg and 0.08×0.04×0.38 m. Sounds are `fence` at −10 dB and `stone` at −2 dB. Ordinary desks and chairs never break.

## Owner decisions (Boo, 17.12.2026)

- Accepted stage 1 of docs/destruction-spec.md as written, with wall cell thresholds 0.66 / 0.33 / 0, dust at the chipped stage and blast damage falloff.
- Keep Godot’s one-shot glass. The proposed progressive damage scheme (3 rifle hits, `glass_crack` sound) was withdrawn.
- My proposals still awaiting a separate decision include a 50% intermediate barricade stage, slab strength (×0.5 bullet damage), glass density 2500, `physx` settings (copy Godot friction to both static and dynamic friction, restitution 0) and `bounce`.

## Recorded checks

525 checks, 0 errors. Tests compare data against literals from `scripts/school/*.gd` (saved under `tests/reference/` on main). Changing a reference value alone fails the test. Coverage includes `BULLET`, scales ×1/×2 and 0.23/1.12, density 1600 and minimum masses, glass particles (counts, lifetimes, sizes, speeds, spread, opacity), floor shards, sound and cleanup time, desk and chair colliders, centers of mass, damping, friction, masses of 14 kg and 4 kg and frame density of 1.8 kg/m², barricade settings and prop masses.

Tests also require uninterrupted descending stages ending at zero, valid cross-file references, a source per record, reproducible results by seed, positive piece mass for every material × cause × profile combination, and glass shattering from one shot or a blast in either profile.

## Outstanding at this stage

- The PhysX adapter still needed prefractured pieces (stage 2), a structural support graph (stage 3) and mesh assembly. Plug in the provider via `IFractureProvider`.
- The format should work with `JsonUtility`, but loading these files in Unity, PhysX, Windows and FPS were untested.
- This layer includes only masses for `world_breaker` (benches, fences, blocks splitting into 4 pieces) and doors. U-23 had already ported the logic.
