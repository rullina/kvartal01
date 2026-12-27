# P2.3 · Enemy brain

Open `Assets/Kvartal/EnemyBrain/Lab/EnemyBrain.unity` in Unity and press Play. Pause, step or restart the same 18-second sequence for three adult actors. The scene stays outside Build Settings. From the repository root use the same simulation without Unity.

```sh
dotnet run -c Release --project unity/Kvartal01/Tests~/EnemyBrain
dotnet run -c Release --project unity/Kvartal01/Tests~/EnemyBrain -- --scene
```

## ARSA and Open Delirium++ adapter contract

1. Create one [Brain](../../unity/Kvartal01/Assets/Kvartal/EnemyBrain/Brain.cs) per spawn with a stable, distinct seed. Implement [IBody and INavigation](../../unity/Kvartal01/Assets/Kvartal/EnemyBrain/Ports.cs). Convert engine coordinates at the boundary. Contracts uses metres, Y up and −Z forward. UnityAxes flips Z.
2. After physics, expose a coherent BodyState. Supply position, measured balance (1 stable), posture, support loss, wall reach, usable limbs, weapon flags and incapacitation. Normalize movement, fatigue, pain, blood loss and each injury to 0–1. Resolve damage once through Contracts and the health owner. Never apply ActorHealth zone or armour multipliers again. The fake body alone derives balance from a leg wound.
3. Before each simulation tick, feed accepted Observation events via Sense. The adapter supplies occlusion, light and local sound or contact points. Reports carry estimates. Sight wins simultaneous cues. Do not pass a target reference or use DamageInfo.Origin to track a shooter. Send danger, suppression, nearby losses and allies separately in Situation. Supply distance to the simulation interest centre for scheduling only.
4. Call Tick with elapsed seconds. On a decision, Read returns the snapshot and Apply receives one request. Movement destinations come from TryPoint, which can reject unavailable routes. P2.2 owns paths. Use Crawl on the ground. Step may carry a retreat destination. The actuator owns balance, pose, wound holding, hand selection, drawing and reload completion. Reflect actual results in the next snapshot. Stop requests on incapacitation. Surrender persists until respawn.
5. Fire requests one round. Use the sampled AimPoint once. Recheck current sight, alignment, hand, ammunition, cadence and muzzle clearance before release. Never replay LastRequest. The adapter and ballistics decide whether the round hits. ErrorDegrees is the cone half-angle. Smaller means tighter grouping.
6. Read Result(ago) for the selected action and reason, Logged(decision, ago) for each score and criterion. Zero selects the newest of 32 entries. A negative score means unavailable. A survival action can override the winning tactic. Reuse ports and buffers during play.

## [Tuning](../../unity/Kvartal01/Assets/Kvartal/EnemyBrain/Tuning.cs)

| Input | Defaults |
|---|---|
| Sight | 60° half-cone, 60 m × light, minimum light 0.08 |
| Shot / steps / car / touch | 90 / 12 / 45 / 2 m |
| Memory / reaction | −0.14 certainty/s, investigate 1.2 s, react in 0.15–0.42 s plus scheduling |
| Decisions | 10 / 5 / 2 Hz below 20 m, below 60 m and beyond. Seeded phase, +0.09 for current choice |
| Brave / average / fearful | 0.96 / 0.72 / 0.48 initial will. Break below 0.32, surrender below 0.11 or helpless when broken |
| Pain / blood loss / suppression / losses | −0.32 / −0.26 / −0.29 / −0.28 |
| Cover / allies / calm recovery | +0.12 / +0.10 / +0.09 per calm second toward baseline |
| Balance | Unstable below 0.62. Fire through a stumble at balance ≥0.32 and will ≥0.62 with support |
| Error | 0.35°–14°. Add 3° for imbalance, 2° movement, 4° arm, 1.5° leg, 2° torso, 2° head at full severity |
| Other error | 1.2° fatigue, 2° fear, 0.025°/m, 2.5° poor visibility, 1° down, 1.5° staggering, 1° lost support |

Reuse Contracts.Vec3 and Actors.AI.XorShiftRandom. SwatActor and SwatTactics already gate shots and use PoliceAI. Preserve them. This module replaces direct target lookup, the fixed cover cycle and group panic with local evidence, individual will and scored tactics. Fake navigation supplies points only. Native body adapters, damage delivery, map traversal and game integration remain separate.
