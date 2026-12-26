# Fire and smoke preview in Unity

W‑05 / I‑18 in [rullina/kvartal01 ideas](../map/ideas.md). The `FireRoom` scene shows fire, smoke and partial destruction in a fictional room with a courtyard approach and an open doorway.

## Run the preview

In Unity 6000.3.30f1 with URP, open the fire and smoke preview with **Kvartal → School → Open fire and smoke test** and press Play. For a standalone Win64 build, select **Kvartal → School → Build fire and smoke test for Win64**. The generator saves the scene and materials in `Assets/Kvartal/Bench/Generated/FireRoom` and the player in `Build/FireRoom/FireRoom.exe`.

- Use **WASD** to move and the **mouse** to look around. **Esc** releases the cursor. Click to capture it again.
- Watch from the courtyard and inside. Fire starts low near the floor and grows along the wall and ceiling. Shards, flames and smoke appear at the window. Walk through the doorway before and after the glass falls out.
- Press **R** to restore glass and finishes, clear particles, return to the courtyard and replay the preview.

`FireRoomPreview` sequences the effects. A URP material, procedural masks and built-in `ParticleSystem` components handle visuals. `PlayerAdapter` handles movement. Use this scene to make effects easy to read before sandbox integration. See [U‑24 logic](fire-port.md).

## Checks

In EditMode, `FireRoomTests` builds the same scene and checks the ceiling and window phases, darkening, emitters, capsule passage in both directions and reset. With a graphics device, Unity also renders frames from the courtyard and inside to check how much visible flames and smoke contribute.

For a verifiable build, call `Kvartal.School.FirePreview.Editor.FireRoomBuilder.BuildWin64` with `-kvFireSource <SHA>`. Pass [check_fire_room_wine.sh](../../tools/unity-demo/check_fire_room_wine.sh) the path to `FireRoom.exe`, the same SHA and the report directory, in that order. Under Xvfb with Wine and `xdotool`, the check uses normal keys to walk through the door twice, waits for the glass to fall out, checks the courtyard view and resets with R. The player logs results and the build revision on `KV-FIRE-WIN64` lines.
