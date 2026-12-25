# Crowd, gestures and Rocketbox clips in C# (U-33, U-30)

In rullina/kvartal01, `unity/Kvartal.Crowd` targets netstandard2.1 and C# 9, treats warnings as errors and has no UnityEngine dependency. The initial port had 14 xUnit tests in `unity/Kvartal.Crowd.Tests` (net8.0). Guest placement, the scene, skeletons and Animator belong to the Unity adapter.

## Ported logic

| C# | Godot | Behavior |
|---|---|---|
| `GestureTracks` (generated), `Gestures` | `arrival/gestures.gd`, `_sample` in `audience.gd` | 172 head motion tracks (`[seconds, yaw°, pitch°]`), cyclic sampling with float32 smoothstep and lerp |
| `AudienceData` | `arrival/audience.gd` | `ROOMS`, `DOORS`, `VARIANTS`, `YOUNG_ADULTS`, guest height (`guest_scale`, `shorter_index`), model name by number, delay, phase, lean, seated rotation, pelvis height above the chair, `_escape` route (172 free-play guests) and Niva exit schedule by path length to the door (74 guests) |
| `WaveScheduler` | `hear_shot`, `_next_room`, `_alarm` | Alert the room where the shot occurred, then rooms on that floor by distance to the door, then the other floor. Allow 0.78 s per step plus 1.45 s per floor. |
| `HeadPose` | `animate()` | Seated head and spine pose, including idle track, turn toward a visitor and response to a signal (`react`) |
| `ClipSelector` | `actor.gd` (`_idle_anim`, `_process`, `_pick_death`, `_react`), `weapons/body.gd` (`pick`), crowd | Select clips for actors (21 models), the player body, death by bullet direction, hit reactions and the crowd. |
| `ClipTable` (generated) | `rocketbox_anims.res`, `rocketbox_combat.res` | 57 clips with duration, looping, `speed` and `fall` metadata and Unity name (`<library>_<name>`) |

Godot computes path length to the door (`to_door`, Curve3D), chair positions, `room_at` and skeleton `to_local`. C# receives these from the export (`tests/vectors/crowd.json`) or the Unity adapter.

## Comparison with Godot

`sh tools/unity-clips/export_crowd.sh` and `sh tools/unity-clips/export_clips.sh` run the original scripts headlessly in Godot 4.6.2 with the school, 74 and 172 guests and 21 real actors. They write `tests/vectors/crowd.json` (about 250 KB) and `tests/vectors/clips.json` (about 260 KB). Two successive exports matched byte for byte. C# replays the same inputs.

- Check gesture tracks, 91 `_sample` calls, heights for 200 indices and constants.
- For 74 Niva guests, compare model, delay, phase, lean, track, rotation and `leave`/`rise` schedules for three rooms (1e-9).
- For 172 free-play guests, compare model, height, scale, rotation and escape route (within 1e-5 m).
- For four alarm waves, compare room order, time per room (1e-9) and step count.
- Compare head and spine quaternions after the original `animate()`, including turns toward the visitor and responses to signals (within 2e-5).
- Check clip selection across all 21 actors and about 10,000 state combinations (full grid for four actors, reduced grid for the rest), 3,840 player body cells, 32 death selections and 16 reactions with the same seed.

GDScript's global `randf()` divides one 32-bit PCG value by 2^32−1. It differs from `RandomPCG::randf` in `Kvartal.SoundDsp`. `hash(String)` uses djb2 over characters. The scene renames model nodes (`@Node3D@…`), so read the model name from `scene_file_path`. The game derives `kneel_pref` from the object ID. The export sets it explicitly.

## Rocketbox clips for Humanoid

`python3 tools/unity-clips/clip_table.py build` writes `docs/unity/clip-table.csv` and `clip-table.md`. For each of 57 clips it reports duration, looping, track and bone counts, **bones outside Humanoid**, users by model (21 actors, `Police_Male_02` as the player body, crowd) and code locations. Code uses 47 clips. The other 10 are `rb_m_idle_angry_01`, `cb_ar_reload`, `cb_idle_mil`, `cb_jog`, `cb_kneel`, `cb_knockback`, `cb_pistol_*` and `cb_roll`.

`python3 tools/unity-clips/clip_table.py check` and `test_clip_table.py` fail on missing clips, new scripts using the libraries, new sites that construct clip names, changes to the expected selections at those sites or stale committed tables. Every reference comes from a literal (`"rb/m_walk_neutral"`) or a clip selection exercised in Godot.

Every clip has extra `Bip01` root tracks. Most also have facial bones (eyebrows, eyelids, lips). Humanoid retargeting drops these tracks. The workstream owner decides whether facial clips are needed.

## Unity integration

1. The logic lives in `unity/Kvartal01/Assets/Kvartal/Actors/Crowd/Logic/` (engine-independent `Kvartal.Crowd` asmdef). `unity/Kvartal.Crowd` compiles the same files with dotnet.
2. Use `crowd.json` chair, route and schedule data to place Humanoid prefabs. Each frame, call `HeadPose.Compute` and apply the quaternions to the head and spine bones. Call `WaveScheduler.HearShot/Step` on shots and in `FixedUpdate` respectively.
3. Name Animator Controller states after `ClipTable.All[i].UnityName`. Select clips with `ClipSelector.Choose`, `BodyPick` and `PickDeath`.
4. U-02 exports clips via `tools/unity-assets/godot/export_clips.gd` using the same `<library>_<name>` convention.

## Outside the initial port and checks

- Unity Humanoid retargeting, Animator, head pose on a real skeleton and 172 actors in frame. Godot FPS on an RTX 3060 was also unmeasured.
- Generating routes and exit schedules from `Curve3D` (path length comes from data), `room_at` and chair physics.
- Blood, limbs and dismemberment (`splatter.gd`, `limb.gd`), falls and trips (`guest.gd`), voices and alarm audio.
- Windows and physical GPU testing.

## Crowd adapter follow-up (U-33b)

See PR [#84](https://github.com/rullina/kvartal01/pull/84) and the request and notes in [issue #14](https://github.com/rullina/kvartal01/issues/14). Leave facial clips out pending the owner's decision.

### Completed logic

`Logic/` has 22 tests at this stage. Run `dotnet test unity/Kvartal.Crowd.Tests`.

- `SeatPose` ports the seated arm and leg pose from `audience.gd::_fill`. It matched Godot for 14 people × 12 bones (`seat_prologue`, `seat_free`, `rests` in `crowd.json`). The base pose excludes spine and head motion. Since `build()` ends with `animate(0.0)`, the export restores the original spine and head rotations. In Unity overlay `HeadPose` each frame. As children of the spine, the arms move with it as in Godot.
- `GuestRunner` waits seated through the alarm delay, stands in 0.43 s, follows the route (steps 1 and 2 are slower) and crouches at the end. A timer triggers the runner's scream. Values come from `guest.gd`/`actor.gd`. Only local tests cover them. There was no Godot reference comparison for this `CharacterBody3D` behavior.
- `CrowdPlan` and `CrowdSim` plan 172 guests from `SeatSpot` entries (number, room, chair, chair rotation). They handle alarm waves (`WaveScheduler`), `HearShot`, `HearImpact` and the events `RoomAlerted`, `Stood` and `Screamed`. The only external query is `ICrowdWorld.RoomAt(point)`, supplied by the school building in Unity.

### Remaining steps in order

1. Use `tools/unity-clips/gen_seats.py` to extract a minimal `crowd_seats.json` from `crowd.json`. Run `--check` in CI. For `JsonUtility` use arrays of objects with flat fields. Store x, z, w, d, y0 for rooms and n, room, chair and chair rotation for free-play seats. `CrowdPlan` computes model, height and route. `PlanMatchesGodotPeople` already compares these with Godot.
2. Add the `Kvartal.Crowd.Unity` adapter in `Actors/Crowd/Adapter/`. Reference `Kvartal.Crowd` and `Kvartal.Contracts` in its asmdef.
   - In `CrowdDirector : MonoBehaviour`, instantiate prefabs by `GuestPlan.Variant` and scale by `Stature`. Subscribe via `GameEvents.Subscribe<ShotFired>` (`HearShot`, convert axes with `UnityAxes.ToCore`) and `HitLanded` (`HearImpact`). Call `CrowdSim.Step` in `FixedUpdate` and apply head and spine poses via `HeadPose.Compute` in `Update`.
   - In `CrowdGuestView`, seat the pelvis with `AudienceData.SeatHeight` and `SeatOffsetX`, rotate by `ModelYaw` and apply `SeatPose` to Humanoid bones using `GetBoneTransform`. See `tools/unity-assets/rocketbox.py::build_map` for names and mapping and `Actors/Bodies/rocketbox-joint-map.json` for joints. Use `UnityAxes` for Godot to Unity conversion and mirror quaternions across Z.
   - Have each guest implement `IActor` (Kind `civilian`). Route `ScreamAt` through `Services.Sfx`. Leave collisions, falls, trips and death to `Actors/Bodies`.
   - In `ActorClipDriver` use `Animator.CrossFadeInFixedTime(UnityName, blend)`, `animator.speed = ClipChoice.Rate` and `ClipSelector.Choose`.
   - In the Editor, have `ClipControllerBuilder` build an AnimatorController with one state per `ClipTable.All[i].UnityName`. The driver switches states, so no transitions are needed.
3. Add stubs in `unity/Stubs~/UnityEngine` for `Animator` (`CrossFadeInFixedTime`, `speed`, `GetBoneTransform`), `HumanBodyBones` and `Transform.localRotation`. Use only Unity 6 APIs with matching signatures. Add adapter directories to `Compile Include` in `unity/Stubs~/AdapterCheck/Kvartal.AdapterCheck.csproj` and write NUnit tests with a fake `ICrowdWorld`.
4. Implement Niva mode for prologue guests (`prologue.people` with `rise`, `leave` and `to_door` in `crowd.json`). `AudienceData.Schedule` has been verified. Adapter work has yet to start.
5. Check Humanoid retargeting, seated pose on a real skeleton and FPS with 172 actors on the owner's PC.

To regenerate the reference, run `sh tools/unity-clips/export_crowd.sh` with Godot 4.6.2 under `timeout`. Project import takes about 25 minutes on four cores. Then run `dotnet test unity/Kvartal.Crowd.Tests`, `python3 tools/unity-clips/gen_cs.py --check` and `python3 tools/unity-parity/check_parity.py`.
