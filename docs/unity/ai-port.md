# Police and crowd AI in C# (U-32)

[rullina/kvartal01](https://github.com/rullina/kvartal01) has a [navigation adapter](navigation.md) for [U-32](parity-table.md). The logic was checked against Godot. Prefab integration and Unity verification remain open.

## Ported logic

| C# (`unity/Kvartal01/Assets/Kvartal/Actors/AI/`) | Godot | Behavior |
|---|---|---|
| `PoliceAI` | `scripts/actors/police_ai.gd` | Deploy officers (`Deploy`, waves 1 and 2 via `StartWave`). Rank free cover by distance plus up to 3 m of random variation. Take the side away from the player. Move, crouch, peek, fire a burst and duck back. Relocate every 9–17 s. Give up destroyed cover, get SWAT back up after a fall and limit cover distance at the school. |
| `Crowd` | `scripts/actors/crowd.gd` | Place people around `CrowdCenter`. Trigger panic on a `rifle` or `mg` shot less than 55 m away or a scenario signal. Scatter after 0.15–1.2 s. `OpenBreach` assigns lanes, tracks passage and removes runners beyond 24 m. Send runners from `BackDoor` every 1.1–2.6 s. Fade the panic bed between −60 and −6 dB at 20 dB/s. |
| `IPoliceActor`, `ICrowdActor`, `ICover`, `ILineOfSight`, `IMapMarkers`, `IPoliceSpawner`, `ICrowdSpawner`, `IPanicBed`, `IAimTarget` | Data these scripts read from `actor.gd`, groups `cover`/`player`, map markers, `ActorPool`, `Sfx.play("panic")` | Keep UnityEngine outside the logic. |
| `IRandom`, `XorShiftRandom`, `SystemRandom` | `randf()`, `randf_range()` | Use any source in the game and xorshift32 for comparison. |
| `Vec3` | `Vector3` | Use `float` as in Godot. |

Random calls follow GDScript order. Even when a lane is already stored, `get_meta("lane", randf_range(...))` draws another number on every call.

## Verification

`tools/unity-ai/godot/export_trace.gd` loads the original `police_ai.gd` and `crowd.gd`. In copies it replaces only the generator (xorshift32 from `xrng.gd`), officer creation (`stub_actor.gd`), sight ray, timers and sound. It steps three scenarios manually at 1/60 s per frame.

- `police_cover` runs two patrol officers and SWAT with five cover objects. Destroy cover at frame 700, fall and recover at 1000–1100, lose sight at 1500–1800 and record a death at 2000.
- `police_wave` runs waves 1 and 2 at markers.
- `crowd` runs 24 people and 12 runners through panic and a breach, including a fallen and a dead actor.

`dotnet run -c Release --project "unity/Kvartal01/Tests~/AI"` replays `unity/Kvartal01/Tests~/AI/golden/ai_trace.json` in C# with a 0.01 m tolerance. A deliberately wrong seed failed comparison as expected. `PoliceTests.cs` and `CrowdTests.cs` add about 90 boundary and mode checks.

Regenerate the reference in the Godot checkout.

```
godot --headless --path . -s res://tools/unity-ai/godot/export_trace.gd -- --out=$PWD/unity/Kvartal01/Tests~/AI/golden/ai_trace.json
```

`census` and `bodies` count scene nodes (`tests/census.gd`) and physics bodies (`bodies.gd`). AI coverage comes from `tests/integration.gd` (police waves), `defense.gd` and `assault_*`. Their Unity scenarios depend on U-22, U-30 and U-20.

## Remaining Unity integration

- Connect [NavMeshActor](navigation.md) to the human prefab (U-30), animations, falling and getting up. It implements `IPoliceActor` and `ICrowdActor` for `NavMeshAgent`.
- Build `ICover` from U-01 objects marked `cover`. Set `IsValid` only while the object is alive and still marked `cover`.
- Implement `ILineOfSight` with `Physics.Raycast` on the world layer from chest height (1.45 m) to the aim point. Allow 1 m at the target.
- Populate `IMapMarkers` from exported `PoliceEntry`, `SwatEntry`, `PoliceStop1..4`, `SwatStop1..4`, `CrowdCenter`, `Breach` and `BackDoor`. Use the U-31 pool for `IPoliceSpawner`.
- Call `PoliceAI.Step(dt)` and `Crowd.Step(dt)` from `FixedUpdate` at 60 Hz, `Crowd.OnShot` on the U-12 hit event and `Crowd.Remove` when removing an actor.
- Connect both Unity maps (U-22/U-20) to the scene. Separate work covers the SWAT shield, assault and defense of room 203 (`school/assault`, `defense.gd`), screams and crowd noise (U-70).
- The comparison stub moves in a straight line at constant speed. Compare real speeds and obstacles in Unity.

## Unverified

The comparison excluded the real `actor.gd` and navigation. Unity, Windows, GPU, FPS and audio were untested.
