<a id="м2--i-21--civilian-npc"></a>
# M2 / I-21 · Civilian NPC

In rullina/kvartal01, find `Assets/Kvartal/Actors/Civilian/CivilianHumanoid.prefab` in `unity/Kvartal01`. It uses the adult Rocketbox `Male_Adult_01`, a Humanoid Avatar and URP materials. The Animator blends `rb_m_idle_neutral_01` and `rb_m_walk_neutral` from the U-30 table. The standard walking speed is 1.402 m/s. [U-30](crowd-port.md#rocketbox-clips-for-humanoid) · [Sources and MIT license](../../credits/people.md)

## Connect one character in the [#166 sandbox](https://github.com/rullina/kvartal01/pull/166)

These steps describe the #166 scene. The current `CourtyardRange` calls `SchoolParticipants.Install`.

1. Reference `Kvartal.Actors.Civilian` in `Kvartal.DemoRange.asmdef`. Add a `civilianPrefab` field of type `CivilianVisual` to `CourtyardRange`. Assign the prefab in the Inspector or in `DemoRangeBuilder.Install` during scene generation. If the generator uses `CivilianVisual`, add the same reference to `Kvartal.DemoRange.Editor.asmdef`.
2. In `CourtyardRange.SpawnPhysicsParticipants`, choose one marker, for example «У двери» (by the door). After `participant.Initialize()`, create the child visual with `Instantiate(civilianPrefab, participant.transform, false)` and hide the default `participant.Rig.Skins` (`skin.enabled = false`). In `Update`, pass the speed from `SwatActor.FixedUpdate` via `civilian.SetPlanarSpeed(participant.Speed)`. At zero speed the Animator returns to idle. `SwatActor` controls position and rotation. Keep `Apply Root Motion` off on the visual.
3. To reset one character, call `participant.ResetActor()` before `civilian.ResetPose()`. Reloading the courtyard recreates the instance at the marker. When the physical pose changes, check `participant.Body.Down || participant.Body.Rising`. In either state, show the default `Rig.Skins` and disable the child civilian visual. On return to standing, hide `Rig.Skins`, enable the civilian visual and call `ResetPose()` once before passing speed.

## Verification

In Unity 6000.3.30f1 open **Window → General → Test Runner → PlayMode** and run `Kvartal.Actors.Civilian.PlayMode`. The test creates a separate scene, exercises standing, walking, turning and braking, checks sole height above the plane and resets the first instance while the second takes a step.

From the rullina/kvartal01 root, set `UNITY` to the 6000.3.30f1 Editor path and run

```sh
"$UNITY" -batchmode -projectPath "$PWD/unity/Kvartal01" -runTests \
  -testPlatform PlayMode -assemblyNames Kvartal.Actors.Civilian.PlayMode \
  -testResults "$PWD/i21-playmode.xml" -logFile "$PWD/i21-playmode.log"
```

For PNGs, add `-kvCivilianCapture "$PWD/i21-frames"` and run the Editor with a graphics device. To select the same tests in GameCI, run this from the branch root.

```sh
gh workflow run unity.yml --repo rullina/kvartal01 --ref unity/i21-civilian-humanoid \
  -f civilian_playmode=true -f build=false
```

## Import

The FBX contains the skeleton, mesh and two clips. To export again, import the source project in Godot 4.6.2 and specify absolute paths for the intermediate GLB and new FBX. Blender 4.3.2 bakes clips at 30 fps.

```sh
godot --headless --path . -s res://tools/unity-assets/civilian/export_civilian.gd -- "$GLB"
blender -b --python-exit-code 1 --python tools/unity-assets/civilian/blender_export.py -- "$GLB" "$FBX"
```

Keep `Male_Adult_01.fbx.meta` with its Humanoid mapping and clip settings when updating the mesh. **Bake Into Pose** on root rotation and position keeps the NPC controller in charge of movement.
