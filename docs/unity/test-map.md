# Godot to Unity test map

> Godot commands and source paths refer to [archive/godot](https://github.com/rullina/kvartal01/tree/archive/godot). See [Unity reference checks](../../tests/reference/README.md).

In [rullina/kvartal01](https://github.com/rullina/kvartal01), U-03 in `docs/unity/parity-table.md` covers screenshots (`tools/unity-parity/`) and the replacement tests below.

**Draft proposal.** U-xx leads refine test names and assignments in their PRs. At proposal time, U-00 had yet to add Unity to `main`, all tests were unwritten and none had run in Unity. Individual rows record subsequent progress. Run `python3 tools/unity-parity/check_parity.py` to catch missing or extra cases against the saved `tools/regression.sh` and `tools/ci-smoke.sh` references.

## Rules

- Match the exact Godot values and thresholds. If a discrepancy comes from engine differences such as Jolt versus PhysX and the port is correct, document the tolerance and cause in the PR. Only the owner decides whether to accept or fix it.
- Use **EditMode** for fast, scene-free logic, **PlayMode** for scenes and physics in Unity Test Framework, and **Numbers** to compare C# results with headless Godot vectors. State the tolerance in the test.
- Each test names a class in `Kvartal.<Module>.Tests` under `unity/Kvartal01/Assets/Kvartal/<Module>/Tests/`. U-00 approves this layout from section 7 of `parity-table.md`.
- Godot checks for a log substring such as `[name] failures=0`. On success Unity must emit exactly the same text, e.g. `Debug.Log("[preferences] failures=0")`, and exit with code 0 so the same log search works.
- Tests depend on the `Kvartal.Parity` runner and U-00 shared contracts. They need no input devices or audio. Keep listening checks manual.
- Use `yes` for Smoke. The checker also accepts the legacy marker. These cases ran on every Godot PR via `tools/ci-smoke.sh`. Include their Unity equivalents in the U-91 smoke job.

## Regression suite (`tools/regression.sh`, 51 cases)

| ID | Smoke | Expected log text | Godot arguments | Unity test | Task | Type | Coverage and porting notes | Status |
|---|---|---|---|---|---|---|---|---|
| R01 | yes | `[preferences] failures=0` | `tests/preferences.tscn` | `Kvartal.Core.Tests.PreferencesTests` | U-10 | EditMode | Read and write preferences in a separate slot. Leave the main slot untouched. | Unwritten |
| R02 | yes | `[feedback] failures=0` | `tests/feedback.tscn -- --nomouse` | `Kvartal.Core.Tests.FeedbackTests` | U-13 | EditMode | Feedback signals without loading the district | Unwritten |
| R03 | yes | `[layout] failures=0` | `tests/layout.tscn -- --nomouse` | `Kvartal.Core.Tests.LayoutTests` | U-13 | PlayMode | Live Canvas/Control objects and resolution changes during play | Unwritten |
| R04 |  | `[checkpoint] failures=0` | `tests/checkpoint.tscn -- --nomouse` | `Kvartal.Core.Tests.CheckpointTests` | U-10 | EditMode | Save and restore a value-only state snapshot | Unwritten |
| R05 |  | `[chapter] failures=0` | `--fixed-fps 30 -s res://tests/chapter_flow.gd -- --menu --nomouse --noload --skip-drive` | `Kvartal.Core.Tests.ChapterFlowTests` | U-10 | PlayMode | Enter via the menu with a dedicated save slot | Unwritten |
| R06 |  | `[arrival-test] failures=0` | `--fixed-fps 30 -s res://tests/arrival.gd -- --arrival --rollcall --nomouse --skip-check` | `Kvartal.Arrival.Tests.ArrivalTests` | U-81 | PlayMode | Legacy prologue intro with `--arrival --rollcall` | Unwritten |
| R07 |  | `[free-roam] failures=0` | `--fixed-fps 30 -s res://tests/free_roam.gd -- --arrival --nomouse --noload --skip-check` | `Kvartal.Arrival.Tests.FreeRoamTests` | U-81 | PlayMode | Free intro with `--arrival` and no roll call. U-33 checked crowd data (172 guests, wave and gestures) in `Kvartal.Crowd.Tests`. | Data matches Godot, PlayMode unwritten |
| R08 | yes | `[joints] models=21 errors=0` | `tests/joints.tscn` | `Kvartal.Actors.Tests.JointsTests` | U-31 | EditMode | All 21 models must have error-free ragdoll joints. Keep the count fixed. | Unwritten |
| R09 | yes | `[furniture] failures=0` | `tests/furniture.tscn` | `Kvartal.School.Tests.FurnitureTests` | U-22 | PlayMode | Furniture compound colliders, rest and freezing | Unwritten |
| R10 | yes | `[school_nav] failures=0` | `tests/school_nav.tscn` | `Kvartal.School.Tests.SchoolNavTests` | U-22 | PlayMode | School NavMesh with 0.1 m cells. Check connections between floors and along defense routes. | Unwritten |
| R11 | yes | `[gaps] failures=0` | `tests/furniture_gaps.tscn` | `Kvartal.School.Tests.FurnitureGapsTests` | U-22 | PlayMode | Test clearances with a radius-0.29 capsule on a 0.1 m grid. Keep the free-floor fraction thresholds. | Unwritten |
| R12 |  | `[door_open] failures=0` | `tests/door_open.tscn` | `Kvartal.Doors.Tests.DoorLeafTests` (xunit logic only, Unity PlayMode pending) | U-25 | EditMode (xunit) + PlayMode | Hinged doors take 0.8 s / 0.65 s and must never close on a player in the doorway. | Logic matches Godot via `tests/vectors/doors.json`, PlayMode unwritten |
| R13 | yes | `[destruction] failures=0` | `tests/destruction.tscn` | `Kvartal.School.Tests.DestructionTests` | U-23 | PlayMode | Blast and bullet damage to walls and glass, collapse of load-bearing cells | Unwritten |
| R14 |  | `[classrooms] failures=0` | `tests/classrooms.tscn -- --nomouse` | `Kvartal.School.Tests.ClassroomsTests` | U-22 | PlayMode | Classroom list, dimensions, furniture and `room_at(pos)` | Unwritten |
| R15 |  | `[check] OK stand clear` | `tests/routes.tscn -- --nomouse` | `Kvartal.School.Tests.RoutesTests` | U-22 | PlayMode | Stair and corridor routes, “stand clear” | Unwritten |
| R16 |  | `[episode] failures=0` | `tests/episode.tscn -- --nomouse` | `Kvartal.Story.Tests.EpisodeTests` | U-83 | PlayMode | School episode by phase | Unwritten |
| R17 |  | `[pause] failures=0` | `tests/pause.tscn -- --nomouse` | `Kvartal.Core.Tests.PauseTests` | U-10 | PlayMode | Pause stops the world (`Time.timeScale = 0`) while the menu stays responsive. | Unwritten |
| R18 |  | `[quality] failures=0` | `tests/quality.tscn -- --nomouse` | `Kvartal.Core.Tests.QualityTests` | U-10 | PlayMode | Quality levels and automatic downscaling | Unwritten |
| R19 | yes | `[bounds] failures=0` | `tests/bounds.tscn -- --nomouse` | `Kvartal.World.Tests.BoundsTests` | U-20 | PlayMode | Rays from spawn at knee, chest and head height must find no way out of the map. | Unwritten |
| R20 |  | `[reload] failures=0` | `tests/reload.tscn -- --nomouse` | `Kvartal.Core.Tests.ReloadLeakTests` | U-10 | PlayMode | Recreate the scene 6 times. Object, orphan and memory counters must not grow. | Unwritten |
| R21 |  | `[breach] failures=0` | `tests/breach_walk.tscn -- --nomouse` | `Kvartal.School.Tests.BreachWalkTests` | U-23 | PlayMode | Walk through the partition breach near 203 after debris settles. | Unwritten |
| R22 |  | `[reach] failures=0` | `tests/reach.tscn -- --nomouse` | `Kvartal.School.Tests.ReachTests` | U-22 | PlayMode | Capsule reachability inside the school on a 0.3 m grid, ≥ 8% of room area | Unwritten |
| R23 |  | `[outdoor] failures=0` | `tests/reach_outdoor.tscn -- --nomouse` | `Kvartal.World.Tests.ReachOutdoorTests` | U-20 | PlayMode | Outdoor reachability from spawn on a 0.5 m grid | Unwritten |
| R24 |  | `[stress] OK` | `tests/stress.tscn -- --nomouse --school` | `Kvartal.School.Tests.StressTests` | U-23 | PlayMode | Blast all walls. Count debris, measure physics time and record frame time in the table. | Unwritten |
| R25 |  | `[bodies] failures=0` | `tests/bodies.tscn -- --n=60 --rate=6` | `Kvartal.Actors.Tests.BodyPileTests` | U-31 | PlayMode | Body pile with n=60, rate=6. Check active bodies and pile stability. | Unwritten |
| R26 |  | `[bodies] failures=0` | `tests/bodies.tscn -- --n=40 --rate=6 --inpile` | `Kvartal.Actors.Tests.BodyPileInPileTests` | U-31 | PlayMode | Body pile with n=40 and `--inpile` | Unwritten |
| R27 |  | `[bodies_school] failures=0` | `tests/bodies_school.tscn -- --nomouse --n=40` | `Kvartal.Actors.Tests.BodyPileSchoolTests` | U-31 | PlayMode | Bodies in the actual school (n=40) must freeze without falling through the floor. | Unwritten |
| R28 |  | `[bounce] failures=0` | `tests/bounce.tscn` | `Kvartal.Actors.Tests.BounceTests` | U-31 | PlayMode | A single corpse must not bounce (build 28 regression). | Unwritten |
| R29 |  | `[defense] failures=0` | `tests/defense.tscn --quit-after 30000 -- --nomouse` | `Kvartal.School.Tests.DefenseTests` | U-32 | PlayMode | Defense with SWAT routes, 3 waves and desks. Long run (~500 s). | Unwritten |
| R30 |  | `[events] failures=0` | `tests/strafe_events.tscn --quit-after 9000 -- --nomouse` | `Kvartal.School.Tests.StrafeEventsTests` | U-83 | PlayMode | Run events including lights, adults from 202, rocket and Yarik’s lines | Unwritten |
| R31 |  | `[handover] failures=0` | `tests/handover.tscn -- --nomouse` | `Kvartal.Yarik.Tests.HandoverTests` | U-82 | PlayMode | Yarik hands over the rifle on the roof. | Unwritten |
| R32 |  | `[prone] failures=0` | `tests/prone.tscn -- --nomouse` | `Kvartal.Core.Tests.ProneTests` | U-11 | PlayMode | Prone stance requires a low capsule, eyes near the ground and slow movement. Block standing under low ceilings. | Unwritten |
| R33 |  | `[step_up] failures=0` | `tests/step_up.tscn -- --nomouse` | `Kvartal.Core.Tests.StepUpTests` | U-11 | PlayMode | Auto-step up to 0.3 m inclusive. Block higher steps. | Unwritten |
| R34 |  | `[footsteps] failures=0` | `tests/footsteps.tscn -- --nomouse` | `Kvartal.Sound.Tests.FootstepsTests` | U-72 | PlayMode | Distinct grass, metal and water sounds. Use boot0/1 for school and asphalt. No listening test. U-72 ported sample selection and checked it against Godot in `Kvartal.SoundDsp.Tests.WorldTests.FootstepsMatchGodot`. | Unwritten |
| R35 |  | `[integration] failures=0` | `tests/integration.tscn -- --nomouse` | `Kvartal.Story.Tests.IntegrationTests` | U-83 | PlayMode | End-to-end rifle pickup, F9, sandbox and weapons | Unwritten |
| R36 |  | `[weapon_fx] failures=0` | `tests/weapon_fx.tscn -- --nomouse` | `Kvartal.Weapons.Tests.WeaponFxTests` | U-40 | PlayMode | Casings, smoke, bolt and camera recoil for the rifle, machine gun and RPG | Unwritten |
| R37 |  | `[ads_sens] failures=0` | `--script tests/ads_sens.gd` | `Kvartal.Core.Tests.AdsSensTests` | U-40 | EditMode | Sensitivity multiplier = tan(FOV/2) / tan(31°). Match the same values. | Unwritten |
| R38 |  | `[hit_feedback] failures=0` | `tests/hit_feedback.tscn -- --nomouse` | `Kvartal.Core.Tests.HitFeedbackTests` | U-12 | PlayMode | Hit, headshot and kill cues must be nonempty and free of clipping. U-71 checked synthesis against Godot in `Kvartal.SoundDsp.Tests.WorldTests.HitCuesMatchGodot`. | Unwritten |
| R39 |  | `[ammo] failures=0` | `tests/ammo.tscn -- --nomouse` | `Kvartal.Weapons.Tests.AmmoTests` | U-40 | PlayMode | Magazine, reserve, R, automatic reload, click and cancellation on weapon switch | Unwritten |
| R40 |  | `[body] failures=0` | `tests/body.tscn -- --nomouse` | `Kvartal.Weapons.Tests.PlayerBodyTests` | U-41 | PlayMode | Player animations, crouch, prone and hiding the body in the hatch | Unwritten |
| R41 |  | `[check] OK cut timer cancelled` | `tests/integration.tscn -- --cut --nomouse` | `Kvartal.Story.Tests.CutTimerCancelTests` | U-83 | PlayMode | With `--cut`, F9 interrupts the choice and cancels the cutscene timer. | Unwritten |
| R42 |  | `[falltest] ground=83 air_skipped=10 fell=0` | `-- --falltest` | `Kvartal.World.Tests.FallTests` | U-20 | PlayMode | `--falltest` checks 93 points. Expect 83 grounded, 10 airborne skipped and 0 falls. | Unwritten |
| R43 |  | `phase=wave2` | `-- --give --police --wave2 --stat --quit=1200` | `Kvartal.Story.Tests.Wave2PhaseTests` | U-83 | PlayMode | `--give --police --wave2` reaches wave2 within 1200 frames. | Unwritten |
| R44 |  | `[story] wave1` | `-- --give --police --stat --quit=600` | `Kvartal.Story.Tests.Wave1PhaseTests` | U-83 | PlayMode | `--give --police` reaches wave1 within 600 frames. | Unwritten |
| R45 |  | `[story] heli2` | `-- --finale --crash --stat --quit=2650` | `Kvartal.Story.Tests.Heli2PhaseTests` | U-83 | PlayMode | `--finale --crash` reaches heli2 within 2650 frames. | Unwritten |
| R46 |  | `[ballistics_vectors] failures=0` | `--fixed-fps 60 tests/ballistics_vectors.tscn` | `Kvartal.Core.Tests.BallisticsVectorsTests` | U-12 | Numbers | Compare ballistics and damage with Godot (`tests/vectors/ballistics.json`). R46 follows insertion order, though it appears earlier in `regression.sh`. Existing .NET tests live in `unity/tests/Kvartal.Core.Tests`. | Partial. C# port and comparison merged, Unity test unwritten |
| R47 |  | `[weapons_vectors] failures=0` | `--fixed-fps 60 tests/weapons_vectors.tscn` | `Kvartal.Weapons.Tests.RunVectorTests` | U-40 | Numbers | Compare weapon vectors with Godot (`tests/vectors/weapons.json`). U-33 added this row for `check_parity.py`. | Partial. C# port and comparison merged, Unity test unwritten |
| R48 | yes | `[district_data] failures=0` | `--script tools/unity-export/district/export_district.gd -- --check` | `Kvartal.World.District` (tests in `unity/Kvartal01/Tests~/`) | U-20 | Numbers | Godot district export must match committed data (`--check`). U-33 added this row for `check_parity.py`. | Partial. Export and C# data merged, Unity test unwritten |
| R49 | yes | `[district_geometry] failures=0` | `--script tools/unity-export/district/export_geometry.gd -- --check` | `GeometryTests` | U-20 | Numbers | Compare district geometry. | dotnet |
| R50 |  | `[police_vectors] failures=0` | `--fixed-fps 60 tests/police_vectors.tscn` | `CarVectorTests`, `HeliVectorTests` | U-53 | Numbers | Car and helicopter vectors | dotnet |
| R51 | yes | `[navigation] failures=0` | `--script tools/unity-export/navigation/export_navigation.gd -- --check` | `NavigationSnapshotTests`, `NavigationTests` | U-32 | Numbers | Byte comparison of three grids, school connectivity and AI commands | dotnet and stubs, Unity NavMesh unverified |

## Smoke only (`tools/ci-smoke.sh`)

These three fire tests run only in CI smoke and are absent from `regression.sh`.

| ID | Smoke | Expected log text | Godot arguments | Unity test | Task | Type | Coverage and porting notes | Status |
|---|---|---|---|---|---|---|---|---|
| S01 | yes | `[fire_sim] failures=0` | `--script tests/fire_sim.gd` | `Kvartal.Fire.Tests.FireSimNumbersTests` | U-24 | Numbers | Pure simulation vectors from `tests/fire_sim.gd`. Record tolerance in the task PR. | Unwritten |
| S02 | yes | `[school_fire] failures=0` | `tests/school_fire.tscn` | `Kvartal.Fire.Tests.SchoolFireTests` | U-24 | PlayMode | Fire spread, damage and smoke in the school | Unwritten |
| S03 | yes | `[verify] failures=0` | `tests/fire_verify.tscn` | `Kvartal.Fire.Tests.FireVerifyTests` | U-24 | PlayMode | Restart, windows on both sides, protected route and stairs | Unwritten |

Smoke includes 12 of the 51 regression cases plus 3 fire tests, for **15 smoke cases** and **54 distinct cases** overall.

## Owner checks

Keep these marked unverified in `U-90` until the owner checks them manually. Listen to footsteps, buses, muffling and voices. Assess movement, camera smoothness and weapon recoil. Check FPS on an actual RTX 3060 and verify the Windows build. Judge visual similarity from the frames. The pixel difference from `compare.py` is advisory.

## Other Godot tests outside `regression.sh`

`tests/yarik_school` (≈25 s), `lodcheck`, `perf`, `census`, `viewmodel`, `room_sound`, `evac`, `car_sound`, `drive_physics`, `drive_map`, `niva_visual`, `timeline`, `cutscenes`, `look`. Task leads decide their equivalents using the parity column in section 2 of `parity-table.md`.

## Screenshots

See [tools/unity-parity/README.md](../../tools/unity-parity/README.md) for all 17 points and the Unity runner. Start U-03 acceptance with `room_203`, `corridor_night` and `yard_morning`.
