# I-13 · DemoCompare C3 · Visual events

Use one `ImpactView` per standalone Unity lab session. It never reads input, raycasts, moves the dummy or infers physics from visuals. Each accepted event produces a single visual response with a short amber pulse, a turquoise surface ring or both. Both elements are procedural. They use no Phoria/ARSA/Open textures, models, audio or materials. The URP shader ships in Resources without Shader.Find.

## Lead integration

1. Create one `ImpactView` on a separate object **in the dummy's scene**. Share the instance and profile between ARSA and Open. The code is independent of backend names and types.
2. Call `TryPresent(eventId, confirmed, surface, worldPoint, worldNormal, actorAnchor, out cue)` for a B1 result. Reuse its real stable ID (up to 256 characters, ordinal) across presentation attempts. Wait for confirmation before rendering any input response. A `true` return indicates a **new visual response** only. Physics is decided upstream.
3. For `Actor`, pass C2's current Transform for the backend-confirmed part. C2 requires unit anchor scale, +Y up, +Z forward. Store local point and rotation. Offset the ring 2 mm along the world normal. Never substitute the root or environment for an unknown or inactive anchor. C2 permanently deactivates the old anchor on part removal or replacement. `Environment` marks have no parent and stay fixed when the dummy scene or host component moves.
4. Set `Profile` to `None`, `Pulse`, `Decal` or `All`. Disabling immediately removes existing elements. Re-enabling replays nothing. A miss consumes no ID. A valid confirmed event consumes its ID even with the profile fully disabled, displaying nothing.
5. Call `ResetPresentation()` on reset and before changing backends or sessions. Disabling the component also resets it. Deduplication survives mark expiry and eviction. After 65,536 IDs per run, retain old IDs and reject new ones until reset. Default capacity is 48 concurrent groups with oldest-first eviction. Lifetimes ignore timeScale (0.22 s for pulses, 6 s for decals).

## Checks

In Unity 6000.3.30f1 select Test Runner → EditMode → `Kvartal.DemoCompare.ImpactView.Tests` or run the command below.

```sh
Unity -batchmode -nographics -projectPath unity/Kvartal01 -runTests -testPlatform EditMode -testFilter Kvartal.DemoCompare.ImpactView.Tests -testResults /tmp/c3-results.xml -logFile /tmp/c3.log
```

Tests cover confirmation and duplicates after expiry, C2 motion and rotation, fixed environment marks, incomplete data, profile visibility, independent lifetimes, limits, cleanup and a fresh run. Desktop graphics require separate acceptance. After B1/C2/D3 integration replay the same confirmed episode on ARSA and Open. Compare local mark motion, misses, resets and profiles in both Play Mode and Win64. These are demo effects. Check the specific Phoria preset separately against A1. No external A3 materials were used.
