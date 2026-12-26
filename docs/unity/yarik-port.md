# U-82 · Yarik’s actions and route guidance in C# (rullina/kvartal01)

`unity/Kvartal.Story/Yarik/` ports `scripts/yarik/yarik_actions.gd`, `yarik_leader.gd` and `yarik_lid.gd`. The logic receives the world via interfaces and has no `UnityEngine` dependency. See the [English translations](yarik-adapter.md#owner-rules). The handover line «Держи!» and all four calls («Сюда, быстрее!», «За мной!», «Не стой, давай!», «Бегом, бегом!») match Godot verbatim.

## Owner rules

- Only the owner records Yarik’s voice. `IYarikBody.Say(voice, subtitle, seconds)` receives the recording path (empty if unavailable) and subtitle text. Always show subtitles. Never synthesize speech.
- The port preserved dialogue intensity and made no story decisions.

## Ported logic

| C# | Godot | Behavior |
|---|---|---|
| `Coroutine`, `Wait`, `Tweens`, `YMath` | `await`, `create_tween`, `move_toward` | `IEnumerator` coroutines with `yield null` for the next tick, `Wait` in seconds and linear tweens |
| `YarikActions` | `yarik_actions.gd` | `RunTo`, `HandOver`, `OpenHatch`, `CoverBehindHatch`, `DescendHatch`, `PushDesk`, `CoverBehind`, `GunDown`, `Lead`, `Flinch`, `Cancel`. A new action interrupts the previous one. |
| `YarikLeader` | `yarik_leader.gd` | Follows a route, adjusts speed to the gap to the player, calls out, sidesteps obstacles, skips a waypoint when stuck, stops at windows to shoot and break glass, and handles `Duck`. |
| `LidShield` | `yarik_lid.gd` | Hatch lid shield hits, kick and `Struck` event |
| `Vec3` (shared file) | `Vector3` | Added operators and `Length/Dot/Cross/Normalized/WithY`. Existing members stayed unchanged. |

## Unity adapter requirements outstanding at this stage

Implement the interfaces in `Yarik/Interfaces.cs`. Supply `IYarikBody` (position, rotation, external velocity, crouch, hand poses and `Say`), `IYarikGun`, `IPlayerRef`, `IYarikWorld` (`GroundY` and ray/capsule `Blocked` checks), `IHatch`, `ICarryProp`, `IDesk`, `ICoverObject`, `IGlass`, `IThreatSource` and `IRandom`. Use the existing `ISfx` for audio. Call `YarikActions.Tick(dt)` and `Leader.Tick` from `FixedUpdate`.

The port excluded `yarik_gun.gd`, the `yarik.gd` model, `story.gd`, `world_link.gd`, `choice_panel.gd` and `hatch_scene.gd`.

## Godot comparison

In the archive, `godot --headless --fixed-fps 60 --path . res://tests/yarik_trace.tscn -- --out=tests/golden` writes `tests/golden/yarik_golden.json` (about 70 KB). It contains carry matrices, hatch and roof points, routes, 119 school windows and two leader simulations. `YarikGoldenTests` compares C# rows every 6 steps within 2e-3. Event steps must match exactly. Leader scalars use `double` (GDScript `float` is double precision) and vectors use `float`.

## Checks

```
cd unity && dotnet test Kvartal.Story.Tests
```

Tests port `tests/handover.gd` and part 4 of `tests/yarik_school.gd` and cover leader, coroutine and shield behavior. The stage used .NET 8 on Linux and headless Godot 4.6.2 for the trace. There was no Unity adapter yet. Unity, Windows, GPU, FPS and audio were unverified.
