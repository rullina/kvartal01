# First shared demo · daylight courtyard and Niva

Start `Kvartal01.exe` without arguments. Walk to the driver’s door, press **E**, drive in both exterior and cabin views (**C**), stop with **Space**, press **E** and continue on foot. The player exits where the Niva stopped. The scene stays loaded.

- Walk with **WASD** and look with the mouse. **Shift** runs, **Space** jumps, **Ctrl** or **C** crouches, **Z** goes prone. Drive with **W/S** for acceleration and braking, **A/D** for steering and **Space** for the parking brake.
- While seated with the game focused and the cursor locked, press **R** to put the car back on its wheels, stop it and reset damage. Recovery is disabled while paused and during `DrivingCheck`.
- **Esc** pauses and releases the cursor. Select **Resume** or press **Esc** to regain control and capture the mouse. See [CourtyardPauseMenu.cs labels](game-text.csv) for the original wording. Enter only near the driver’s door. Exit only when stopped with space to get out. The camera faces the car when nearby. **S** moves away.

[#144](https://github.com/rullina/kvartal01/pull/144) tracks the combined route. The window in [#132](https://github.com/rullina/kvartal01/pull/132) and F9 scene switching in [#135](https://github.com/rullina/kvartal01/pull/135) were checked on their own revisions. Test the combined route separately.

Courtyard dimensions and the bench and flower bed positions match [#136](https://github.com/rullina/kvartal01/pull/136). The demo uses courtyard meshes and materials from [#129](https://github.com/rullina/kvartal01/pull/129) and the Niva, chassis, instruments and controls from [#127](https://github.com/rullina/kvartal01/pull/127).

<a id="сборка-и-проверка"></a>
## Build and verify

Run PowerShell from the root of a full clean rullina/kvartal01 clone. Install Unity 6000.3.30f1 with Windows Build Support (Mono).

```powershell
$sha = git rev-parse HEAD
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe'
& $unity -batchmode -quit -projectPath "$PWD/unity/Kvartal01" -buildTarget Win64 `
  -executeMethod Kvartal.Game.Editor.GameBuild.BuildWin64 `
  -kvRouteSource $sha -logFile "$PWD/courtyard-build.log" | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Unity build failed. See courtyard-build.log.' }
```

The [Game module](../../unity/Kvartal01/Assets/Kvartal/Game/Editor/GameBuild.cs) builds `unity/Kvartal01/Build/Win64/Kvartal01.exe` with the `CourtyardNiva` scene, plus `niva-pilot.txt`, `courtyard-credits.md` and `build.txt` with the SHA. The player logs `KV-GAME START` with its SHA on startup. Unity CI calls the same method and runs the EXE under Wine on the same runner. M4 sends normal input through the window. Enable `save_zip` on a manual Unity CI run to download the archive.

For full acceptance, run this check on an active Windows desktop. It launches the EXE without arguments, verifies the SHA, sends Windows keystrokes and saves four frames and a log to the output directory.

```powershell
.\tools\unity-demo\check_demo_win64.ps1 -Player .\unity\Kvartal01\Build\Win64\Kvartal01.exe `
  -SourceSha $sha -Out .\courtyard-report
```

The route checks approach, entry through the driver’s door, both cameras, refusal to exit while moving, stopping and walking away beside the car in the same scene.

<a id="пауза-и-настройки-i24"></a>
## Pause and settings (I-24)

Launch the build in PowerShell. The variable isolates `settings.cfg` for processes started from this window. The usual directory is `%USERPROFILE%\AppData\LocalLow\Kvartal\Kvartal01`. Resume or close the player to save changes.

```powershell
$env:KVARTAL_SETTINGS_DIR = Join-Path $env:TEMP ("kvartal-i24-" + [guid]::NewGuid())
$player = '.\unity\Kvartal01\Build\Win64\Kvartal01.exe'
Start-Process $player -Wait
```

1. On foot, note camera rotation for a repeatable mouse movement and listen to the yard. Press **Esc**. Expect **1×** and **100%** on first launch. Try **W**, **E**, **B** and menu clicks. While paused, both camera and player must stay still. No shots or resets may occur.
2. Set about **2.5×** and **25%** and resume. The cursor should hide, the same movement should turn the camera farther, and ambience or footsteps should sound quieter. Enter the Niva (**E**) and switch to the cabin (**C**). Press **Esc** while moving. The car must freeze with the cabin view intact. Resume or press **Esc**. You should still be driving and controls should respond.
3. Close the EXE fully. Run `Start-Process $player -Wait` again in the same shell. Check the camera and audio immediately. The menu should retain both values. Compare the same sound at **0%** and **100%**, resuming each time.
4. Close the EXE, corrupt the file as shown and reopen the player. Expect **1×** and **100%**. Change the settings and resume. Verify that the next launch reads the new values.

```powershell
Set-Content (Join-Path $env:KVARTAL_SETTINGS_DIR 'settings.cfg') "[view]`nsensitivity=NaN`n[audio]`nMaster=broken"
Start-Process $player -Wait
```

<a id="м4--два-прохода-песочницы"></a>
## M4 · two sandbox passes

Baseline `f10b43420f7973f86d8d3de3e951271359f04bdc` includes [#166](https://github.com/rullina/kvartal01/pull/166). Unity 6000.3.30f1 built Win64 and passed 58 EditMode tests. Under Wine the embedded smoke test drove 15.42 m and verified deformation and reset through direct adapter calls. [Baseline CI](https://github.com/rullina/kvartal01/actions/runs/50433138935/job/155611369223)

| Step | Baseline evidence | M4 must also verify |
|---|---|---|
| Yard → school → yard | EditMode capsule clearance | Continuous player movement through the entrance both ways |
| Adult NPCs and crate | EditMode checks three markers and the crate Rigidbody | Pass live NPCs, push the crate and restore it with B |
| Entry, camera, departure | Embedded smoke covers entry, both views and handling | Send window input after returning from school and drive along the south driveway |
| Light and heavy impact | Smoke calls `ApplyImpactUnity` and compares meshes | Drive between two PhysX impacts against the barrier. Measure impulses and increasing vertex displacement |
| Stop, exit and walk | Smoke and F1 measure exit and walking | Repeat at the barrier after both impacts |
| B and second pass | F1 checks scene reload and range reset | Complete both passes in one process. Check player, car, mesh and crate after each B |
| Provenance | Player SHA and local log time | Verify SHA, current launch ID, checkpoint order, fresh scenes and frames |

Build Win64 as above and supply that exact SHA. On an active Windows desktop use Python 3.10+ and Pillow.

```powershell
py -m pip install Pillow
py -B tools/unity-demo/test_check_demo06_win64.py
py -B tools/unity-demo/check_demo06_win64.py --route m4 --source-sha $sha `
  --player unity/Kvartal01/Build/Win64/Kvartal01.exe --out builds/m4/windows
```

On Linux run Win64 under Wine on a separate X11 display. Install Wine, Xvfb, xauth, xdotool, ImageMagick, Pillow and the Mesa software driver. Use a fresh output directory for every run.

```sh
sha=$(git rev-parse HEAD)
LIBGL_ALWAYS_SOFTWARE=1 WINEDLLOVERRIDES='mscoree,mshtml=' WINEDEBUG=-all \
  xvfb-run -a -s '-screen 0 640x480x24' python3 -B tools/unity-demo/check_demo06_win64.py \
  --route m4 --source-sha "$sha" --player unity/Kvartal01/Build/Win64/Kvartal01.exe --out builds/m4/wine
```

`route.jsonl` records pass, checkpoint and measured state. `player.log` records SHA, launch ID, contacts and scene generations after B. On failure the check exits nonzero and saves a frame if the window is accessible. Unity CI prints `route.jsonl` and startup, scene load, contact and reset lines from `player.log`. Full files are in `RUNNER_TEMP/kvartal-m4`. Share builds and frames through any convenient storage. Remove secrets and personal information before publishing logs.

To rebuild only the main project and run M4 immediately, dispatch Unity CI on the branch containing the check.

```sh
gh workflow run unity.yml --ref unity/m4-sandbox-win64 -f gameci=true -f m4=true
```

<a id="w-11--время-кадра"></a>
### W-11 · frame time

Build Win64 from the current commit and run this PowerShell command. Repeat after replacing assets and rebuilding. Keep PC, resolution, quality and sync mode constant.

```powershell
py -B tools/unity-demo/check_demo06_win64.py --route m4 --frame-times --source-sha (git rev-parse HEAD) --player unity/Kvartal01/Build/Win64/Kvartal01.exe --out "builds/m4/$(Get-Date -Format yyyyMMdd-HHmmss)"
```

`--frame-times` with `--route m4` sets `KVARTAL_M4_FRAMES=1` for the child player only. Ordinary launches, unflagged M4, F1 and `-kvBench` skip collection. Read both passes, SHA, launch, configuration, mean FPS, p50/p95/p99 and maximum ms in `frame-times.json`. Locate the peak in `frames.json` by `max_frame`. Unity exposes frame N’s duration as `unscaledDeltaTime` in N+1. The collector stores N and writes after the second B. Check glass separately. Wine validates collection. Assess performance on a Windows PC.

- Use completed `route.jsonl` checkpoints, excluding the left frame and including the right. Walking covers `yard_spawn → driver_door` and `car_exit → on_foot`. Driving covers `camera → stopped` minus impacts.
- Each `KV-ROUTE CONTACT` window runs from 250 ms before impact frame start to 500 ms after it. Include whole driving frames intersecting the window. Pause stops the clock. Missing frames, a different launch, empty sections or overlapping samples invalidate the run.
- `startup_ms` measures Unity launch to collector setup. `excluded` covers loading through the first `STATE`, warm-up to `yard_spawn`, boarding and exit, waiting for B and reloading from `on_foot` until scene change. Count pauses, focus loss and pause boundary frames separately.

Run `python3 -B tools/unity-demo/test_check_demo06_win64.py --example` without Unity. Only the second pass’s heavy impact spikes to 100 ms at frame 520. Its 34 frames give p50 and p95 of 20 ms and p99 of 73.6 ms. The other seven gameplay sections peak at 20 ms.

### First successful M4 run

Unity 6000.3.30f1 built Win64 at `d24ea86a3ad8ac88fe7d8e787b77a98c996d45cb`. Both passes ran in one process without arguments on Ubuntu 24.04, Wine 9.0, Xvfb and llvmpipe. The log confirmed 30/30 checkpoints. [Build and run](https://github.com/rullina/kvartal01/actions/runs/50443313922/job/155644570145)

| Check | Pass 1 | Pass 2 |
|---|---:|---:|
| Start, enter, pass three adult NPCs | Nearest NPC 1.48 m | Nearest NPC 1.49 m |
| Push crate and return to yard | Moved 0.39 m | Moved 0.39 m |
| Door, entry, cabin, reverse along driveway | Passed | Passed |
| PhysX impulse, light → heavy, N·s | 6 706 → 15 441 | 6 442 → 15 447 |
| Peak vertex displacement, m | 0.186 → 0.430 | 0.177 → 0.430 |
| Stop, exit and walk with Niva stationary | Walked 1.37 m | Walked 1.32 m |
| B resets player, Niva, body mesh and crate | Generation 1, body offset 0 m | Generation 2, body offset 0 m |

### M4 recheck in PR #169

The [branch run](https://github.com/rullina/kvartal01/actions/runs/50449499526/job/155664236554) logged player SHA `fc5aa335dc46f0565c899db6f1fc19f30d4f34ac`. The [full PR run](https://github.com/rullina/kvartal01/actions/runs/50449492029/job/155664300197) logged GitHub’s temporary merge `930a1a2a6c2113f1e9682a74864f9b77ef478c14`. Both used Unity 6000.3.30f1, Ubuntu 24.04, Wine 9.0, Xvfb and llvmpipe.

After check fixes, [Unity CI](https://github.com/rullina/kvartal01/actions/runs/50478299597/job/155754687548) repeated M4 in the same environment. Startup lines confirmed `42acab66ca069a5271587d126c34535e8dc3e850`.

The [full PR rerun](https://github.com/rullina/kvartal01/actions/runs/50478293423/job/155754691303) built merge `87ec389dae1e538a3aebc660e37633cdcab8b55c` and passed 58 EditMode tests, M4 and a separate embedded smoke test.

| Build | Pass | Points | PhysX impulse, N·s | Peak vertex displacement, m | After B |
|---|---:|---:|---:|---:|---|
| `fc5aa33` | 1 | 15/15 | 6 681 → 12 998 | 0.183 → 0.430 | Generation 1 |
| `fc5aa33` | 2 | 15/15 | 7 863 → 13 011 | 0.222 → 0.430 | Generation 2 |
| `930a1a2` | 1 | 15/15 | 7 863 → 13 011 | 0.222 → 0.430 | Generation 1 |
| `930a1a2` | 2 | 15/15 | 7 863 → 13 016 | 0.222 → 0.430 | Generation 2 |
| `42acab6` | 1 | 15/15 | 7 863 → 13 011 | 0.222 → 0.430 | Generation 1 |
| `42acab6` | 2 | 15/15 | 7 863 → 13 016 | 0.222 → 0.430 | Generation 2 |
| `87ec389` | 1 | 15/15 | 7 863 → 13 016 | 0.222 → 0.430 | Generation 1 |
| `87ec389` | 2 | 15/15 | 7 863 → 13 016 | 0.222 → 0.430 | Generation 2 |

Each run sent normal window input to one `Kvartal01.exe` without arguments. It checked school entry and exit, passage by three adult NPCs, crate movement, boarding, camera switching, two barrier contacts, stopping, exit and walking. Each B restored player and Niva positions, car and view directions, crate pose and original body mesh. Contacts reset to zero. Both scene reloads kept the same launch ID.

The check rejected all three changes to the `42acab6` recording.

- Wrong expected SHA produced `Unexpected player revision or mode` with the player startup line.
- Removing `strong_contact` from pass 2 produced `Missing or out-of-order checkpoint: pass 2, strong_contact`.
- Injecting a contact from `fc5aa33` with the correct current SHA produced `Stale KV-ROUTE CONTACT from a different launch`.

On a copy of `930a1a2`, the old script accepted a reduced `impulse` in `strong_contact`. The check now compares both impulses directly. Unity CI prints the raw `KV-ROUTE SESSION` lines needed for replay verification. All 7 Python tests passed.

**Manual route.** Launch `Kvartal01.exe`. Walk to the west side entrance, pass the adults and push the crate by the entrance. Return to the driver’s door. Press **E**, then **C**. Hold **S** to reverse down the driveway. Tap the barrier, pull farther forward (**W**), then accelerate in reverse for a harder impact. Stop with **Space**, exit with **E** and walk along the lot. Press **B**, inspect the yard, body and crate, then repeat. Check native controls, sound and GPU FPS on the owner’s PC.

## Classroom and adult NPCs in the shared scene

From the yard, follow the short corridor through the open door to room 203. The frame, open leaf and furniture come from the existing catalog. Room and corridor have separate lighting. On each M4 pass the player stops in one NPC’s path. The script checks the detour and two arrivals by coordinates, then verifies crate movement and reset after B. [Models and materials](../../credits/demo-yard.md)

Three adults use the I-21 prefab. One walks between two NavMesh points around the stationary player. A shot within 28 m sends each adult to a spot hidden from the muzzle (`Actors/Civilian/CivilianMind.cs`); 30 quiet seconds calm them. Physics poses use the existing rig. B rebuilds navigation and spawns NPCs at their original markers. [I-21](https://github.com/rullina/kvartal01/pull/172) · [I-26](https://github.com/rullina/kvartal01/pull/177) · [Model and clips](../../credits/people.md)

<a id="остекление-нивы-в-заезде--w-03"></a>
## Niva glazing during driving · W-03

A hard frontal impact transfers load from the front body to the windshield. It first shows cracks. A repeat hit leaves it in place with denser cracks. A minor bumper impact leaves the material unchanged. Side windows still crack and then disappear. [W-03 baseline](https://github.com/rullina/kvartal01/pull/174)

After two M4 passes the automated check enters the reset Niva, selects the cabin view and drives twice into the north barrier using normal input. It checks PhysX contacts, glass state and renderer material, captures three cabin views and verifies that B restores the original glass. The embedded smoke test checks side glass separately.
