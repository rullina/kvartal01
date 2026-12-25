# I‑13 · Two Fighters · Integration checks

Sol is recommended for single-chat continuation. [Journal #203](https://github.com/rullina/kvartal01/issues/203) · [Rules](../../AGENTS.md) · [Handoff format](../map/UPDATE.md). Work code `work-i13-duo`. Before starting, check the handoff status and latest PR. If the work is already on main, use the merge result. Do not reapply base `a1f2574` or the five workstream patches.

## Integrated components

CourtyardNiva’s `-kvDuo` mode combines [ARSA](duo-arsa.md) #286, [Open Delirium++](duo-open.md) #287, [courtyard](duo-yard.md) #288, [combat](duo-combat.md) #289 and [panel](duo-panel.md) #290. All five archives were checked. Patch #288 applied to `18677ba` reproduced the author’s tree `6e9f79e`. The last delivery supplied additional instructions and a route report. The 125 EditMode and 30 M4 checks cover the author’s revisions. Check Actions by SHA for the integrated version.

* The camera updates aim before the single D1 call. Under Wine the old Input Manager sees clicks while the new system sees mouse motion. Duo alone combines button states before calling D1. The test mouse retains priority. Enable `-duoTrace` to monitor input. In DUO INPUT, new and legacy list left click, aim, R, F, E and W in order. DUO HIT reports the surface and DUO CONTACT the specific engine’s response.
* Both D2 models face −Z. Arm positions derive from the joints of each model’s own physical body. Colliders and impulses remain in physics coordinates. Standing wrist-to-hand-center distance fell from 0.27–0.48 to 0.076–0.088 m. The hand center is offset from the wrist.
* Each physics step stores bodywork position and velocities, center of mass and four local wheel poses. Both copies receive the same recording offset toward their respective fighters. Replay renders without resimulating the car. The recording omits mesh damage history, glass, instruments and steering wheel state.

## Reproduction

Use a restricted Win64 Mono build from Unity 6000.3.30f1 following the [project instructions](ci.md). Copy the player folder. Run the first command from the repository root and the executable from that copy. Install Git, Rust with the x86_64-pc-windows-gnu target and MinGW-w64. [Versions and licenses](../../credits/i13-zvezda.md). Do not publish the player, DLLs, models or frames.

```sh
python3 tools/unity-i13/native.py /path/to/Win64 /path/to/work
# From the Win64 folder
Kvartal01.exe -kvDuo -duoCheck -logFile duo.log
# From the project root
python3 tools/unity-i13/duo-check.py /path/to/Win64/duo.log
```

Local checks used Wine 10 with software graphics on a copy of [player 3a8bb8e](https://github.com/rullina/kvartal01/actions/runs/50794027398/artifacts/17436378292). Roslyn rebuilt DemoPistol, Vehicles.NivaPilot, Zvezda and DemoRange against Managed. In two runs both systems accepted a shot at step 8 and a punch at 28. Step 180 checked four arms and stance. After swapping sides and a prescribed 30 km/h drive, Z displacement at step 250 was 6.02 and 6.10 m. Input and trajectory were scripted. The earlier `-kvI13 -probe` mode also passed separately.

Windowed Wine checks with `-kvDuo -duoTrace` confirmed aiming, separate hits on both D2 models, reload 8/40 → 7/40 → 8/39, a miss, reset and entering the Niva. ARSA accepted a point-blank F strike during raw input diagnostics. The shared scene drive reached 6.41 m/s, braked and allowed exit. Driving centrally between the fighters produced no contact. F2 showed two moving copies. Recorded wheel travel and rotation changed while the original remained stationary.

The checked assets catalog contained no standalone application by the author with this Niva and PM. physics-lab-v0-3 has a separate WheelCollider example. The project’s control Niva traveled 16.07 m, reached 7.19 m/s before braking and demonstrated deformation and reset. The test triggered rollover. The PM loaded fp_pistol, pm and the Idle, Fire and Reload_easy clips. Loaded clips alone cannot establish audibility.

## Remaining checks for Sol

1. Verify PR HEAD and CI. Use a clean Unity build for standard checks. On Windows with a physical mouse and sound, check one shot per press, wall impact, miss, aim, R, F nearby and out of reach, B and pause. Confirm the weapon stays silent with F2 open and in the car.
2. Follow the [courtyard route](duo-yard.md), then drive into each fighter separately. Swap sides and compare free contact with recorded replay. Note wheel travel, bodywork impact effects and rollover behavior. Keep automated driving separate from manual results.
3. Record SHA, input, accepted contact count, deviations, FPS and listening results. For a module defect, identify its original issue. A single displacement measurement cannot select the engine. Acceptance remains with the owner.

The handoff includes instructions, an integration patch, reproduction scripts, text excerpts from runs and checksums. A clean build from Git requires none of the original five task archives.
