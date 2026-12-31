# P4.3 · Play Tavda in CourtyardNiva

For the integrated school, Niva and off-road build, follow [the single-map procedure](../../tools/tavda/ONE_MAP.md). This page covers the earlier optional district.

Launch the existing Windows game with `-kvTavda` and a verified private `Tavda/` beside `Kvartal01.exe`. Leave the switch off for the original courtyard. Keep previous games and their data paired. A missing or corrupt release leaves or restores the courtyard until relaunch. Scripted QA exits nonzero instead.

## Source and build

- Game baseline `1b298e6a95f1ab893800a23f08ecf8329a29c399`. For the exact runtime commit, check the release receipt and the `game=` field in the Player log. Map `308c627be6149702612258d82ec5e3fb83acad2b`. Both projects use Unity 6000.3.30f1 and URP 17.3.0.
- Use the normal private [game build](courtyard-niva-demo.md#build-and-verify) with `Kvartal.Game.Editor.GameBuild.BuildWin64` and `-kvRouteSource <full-game-commit>`. Use the [offline export and rollback procedure](../../tools/tavda/README.md) for [the release manifest](../../tools/tavda/release.json). Keep [credits](../../credits/tavda.md) and `Tavda/TERRAIN_ATTRIBUTION.md` with the game. Never publish the game, licensed inputs or map payloads.
- The adapter lives in [NivaPilot/Tavda](../../unity/Kvartal01/Assets/Kvartal/Vehicles/NivaPilot/Tavda). The packet keeps native metres, X east, Y up, Z south. Elevation is 44 + Y. Use **game X = −Map X**, Y and Z unchanged. In game space east is −X and north is −Z. The Map viewer corrects handedness at the camera. Here the adapter reflects origins, local vertices, normals and yaw exactly once and reverses winding for visuals and collision. It converts streaming queries back into the original half-open bounds. Keep UVs, the camera, controls and the car's local axes unchanged. One welded floor serves the walker and car. The same scene keeps its camera, listener, controller, car, input, pause and audio. Courtyard geometry, encounter and mission triggers remain outside the district.
- In Tavda only, on-foot movement advances at 60 Hz. Rendering, camera motion and the live replay clock remain uncapped by the walker. Short jump presses and stance toggles survive until the next movement tick. A loss of control clears pending input. Ground queries retain the normal 0.3 m and 50° limits.
- The pin has 24 connected 300 m cells (Q01–09, Q14–24, Q33–36), 227 site IDs and 18 detailed Kirova lots. Detail varies. Some cells have only ground. The school exterior uses the 2024-09-20 reference. Kirova mixes dates and uncertain labels. No indoor transition, new save format, NPC placement, building damage or weather is implied.
- Q01, Q02 and the Kirova lots load before the player takes control. Other cells follow the walker and vehicle with 220 m and 251 m selection radii and a 36 m retention margin. The game unloads detail away from the route. Use `TryGetTerrainSurface` on `TavdaWorld` for a matching source key, point and normal. Treat false as unknown, including ambiguous matches. Footsteps retain their hard-surface fallback.

## Desktop route

1. Use WASD and the mouse. Shift runs, Ctrl crouches, Space jumps. F6 toggles the guide. F5 shows credits. Start at School No. 1. Climb the steps to the closed door, descend, pass the gate and follow the fence to Narodnaya.
2. Cross from Q01 into Q02 at Z = −206 m on foot. Return across the road to the driver's door in Q01. Press E, drive south into Q02, use C for the cabin and Space to brake. Stop completely before pressing E to leave. R rights the car.
3. Walk east along Kirova. Inspect 59, the gate and 59A. Continue into Q03 at game X = 1069 m (Map X = −1069 m) and return west. Follow the guide to the car or rejoin the east side of the crossing to return to the school. Esc opens the pause menu. Restart there or press B to reload the scene. The route starts over.

## Orientation checks

At the school steps, the plaque is left of the door. Its letters read left to right. The gym is to the right of the main roof and the red court to the left of the green pitch. On Kirova check the order of 59, its gate and 59A. Confirm the guide address on the same frame as each first hit. Walk around the Niva to its left-hand driver door and verify normal right steering. Check the school return cue, asphalt wear over gravel, field grass and track clay. A successful load alone cannot establish orientation or real-world fidelity.

## Repeat the checks

Run Unity EditMode and PlayMode filtered to `Tavda` with the verified folder at the project root. Use a new evidence folder per run, a visible 1280 × 720 D3D11 window and a separate log. Use `KVARTAL_SETTINGS_DIR` to isolate settings. Run one Player at a time.

| Arguments after the executable | Evidence |
| --- | --- |
| `-nivaCheck <dir> -nivaRevision <full-game-commit>` | Default courtyard driving and views |
| `-kvTavda -kvTavdaPair -kvTavdaReplay <dir>` | Q01/Q02 detail, walk and drive, restart |
| `-kvTavda -kvTavdaSweep -kvTavdaReplay <dir>` | Two scripted laps, pause and restart, then synthetic residency sweep |
| `-kvTavda -kvTavdaOnce -kvTavdaRealtime -kvTavdaReplay <dir>` | One live-clock scripted traversal without captures |

Check process exit, source and data digests, `KV-TAVDA PASS`, CSV frame intervals and screenshots. The fixed-step replay injects normal controller inputs and invokes pause methods. It checks 1.74 m standing height, 1.59 m eye height, landmark contacts, camera clearance, four-wheel crossing, safe exit, Kirova IDs and Q06 unloading and reloading. Synthetic cell focus checks package coverage only. Use the live clock for frame pacing. Manual controls, listening and owner acceptance require separate review.

## Verified on 2026-12-27

At a2e7163, 7 EditMode and 3 PlayMode tests passed. Win64 D3D11 completed two scripted School No. 1 to Kirova 59A round trips with a scene restart and no recoveries. Synthetic loads covered all 24 cells and 18 Kirova lots. First lap measured 658.3 m on foot and 26.4 m in the Niva. These runs do not establish district-wide playability or 60 FPS. Check the current release evidence separately for the additional 100 m Q03 walk, the change to Kirova loading and the latched fallback.
