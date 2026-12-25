# I-13 · DemoCompare C3 · Visual events

Create one `ImpactView` per standalone Unity demo session. It consumes accepted events without reading input, raycasting, moving actors or inferring physics from visuals. Each accepted event produces one cue with a short amber pulse, a turquoise surface ring or both. These procedural elements use no external Phoria, ARSA or Open textures, models, sounds or materials. The URP shader ships through Resources without Shader.Find.

## Host integration

1. Add one `ImpactView` to a separate object in the actor's scene. Share the instance and profile across ARSA and Open. Keep it independent of backend names and types.
2. Submit B1 results via `TryPresent(eventId, confirmed, surface, worldPoint, worldNormal, actorAnchor, out cue)`. Use the original stable ID (ordinal comparison, 256 characters maximum). Wait for confirmation before rendering. A true return means a new cue was presented.
3. For `Actor` pass the current C2 transform for the confirmed part. Use unit scale, +Y up and +Z forward. Store local position and rotation. Offset the ring 2 mm along the world normal. Reject unknown or inactive anchors. Never substitute the root or environment. C2 deactivates obsolete anchors permanently. For `Environment` leave the mark unparented so actor and presenter motion cannot move it.
4. Set `Profile` to `None`, `Pulse`, `Decal` or `All`. Disabling a cue removes it immediately. Re-enabling never replays it. Misses consume no ID. Valid confirmed events consume their ID even with all effects off.
5. Call `ResetPresentation()` on reset and before session or backend changes. Disabling the component also resets it. Deduplication survives mark expiry and eviction. Retain up to 65,536 IDs per run, then reject new IDs until reset. Default capacity is 48 simultaneous groups with oldest-first eviction. Use unscaled lifetimes of 0.22 s for pulses and 6 s for decals.

## Verification

In Unity 6000.3.30f1 select Test Runner → EditMode → `Kvartal.DemoCompare.ImpactView.Tests` or run the command below.

```sh
Unity -batchmode -nographics -projectPath unity/Kvartal01 -runTests -testPlatform EditMode -testFilter Kvartal.DemoCompare.ImpactView.Tests -testResults /tmp/c3-results.xml -logFile /tmp/c3.log
```

Checks cover confirmation, duplicates after expiry, C2 motion and rotation, fixed environment marks, incomplete data, visibility profiles, independent lifetimes, limits, cleanup and new runs. After B1/C2/D3 integration replay the same confirmed event on ARSA and Open in Play Mode and Win64. Inspect local mark motion, misses, reset and profiles. Verify any Phoria preset match separately against A1. This module uses no A3 external assets.
