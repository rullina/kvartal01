# I-13 · Zvezda · Two D2 configurations

[rullina/kvartal01, PR #230](https://github.com/rullina/kvartal01/pull/230) · [Sources and terms](../../credits/i13-zvezda.md). The original test was for the owner alone and prohibited publishing the player, DLLs, models and frames. Check current sharing rules and licenses before distribution. At `525e908`, StandingDuel from PR #221 was absent. The test uses FighterSkin glove dimensions and separate exchange logic. The available materials did not include `Delirium-ARSA.html`.

## Launch

The standard [GameCI](ci.md) build opens CourtyardNiva without flags. Add both DLLs to a separate local copy of Win64. Install Git, Cargo with the x86_64-pc-windows-gnu target, and MinGW-w64.

```sh
rustup target add x86_64-pc-windows-gnu
python3 tools/unity-i13/native.py /path/to/Win64 /tmp/i13-src
cd /path/to/Win64
./Kvartal01.exe -kvI13
```

On Windows, start in the game folder. The standalone check without the editor uses `Courtyard.exe` from `76927f3` with `-kvI13`. From the repository root, run `pack.py` and `compile.py` in `tools/unity-i13` against a separate extracted copy of Courtyard. Install Python with NumPy and SciPy and set `DOTNET_ROOT` for SDK 8. Pass the player directory to `pack.py`. Pass the player directory and the ARSA and Open-Delirium-PlusPlus directories prepared by `native.py` to `compile.py`. LocalArt reads the same D2 mesh and bones and the PM, hands and car GLBs from the prepared data. This version simplifies materials, generates audio procedurally and disables bodywork damage. Without the flag it opens the earlier visual courtyard.

1. Press **1** for the duel. Move with WASD, look with the mouse, left-click for a straight punch and hold the right button or F to guard.
2. Press **2** for the PM. Move with WASD, look with the mouse, aim with the right button, fire with the left and reload with R.
3. Press **3** for the Niva. Hold W for about 12 game seconds, steer with A/D and brake with Space. V toggles the side view.
4. Tab switches engines and restarts. B resets the experiment. T replays the current input from the start by resimulating it. P pauses. G switches between 1× and 0.25×. Esc opens the menu or exits. F8 overwrites `Runs/pairs.csv`.

## Verify

```sh
# In the player directory, use Courtyard.exe for the standalone version.
wine Kvartal01.exe -kvI13 -probe -logFile probe.log
wine Kvartal01.exe -kvI13 -pairs -film -logFile pairs.log
wine Kvartal01.exe -kvI13 -exchange -logFile exchange.log
# From the project root
python3 tools/unity-i13/check.py /path/to/Win64/Runs/pairs.csv
dotnet run --project unity/Kvartal01/Assets/Kvartal/DemoPistol/Tests~/D1LoopCheck.csproj
```

Select `Kvartal.I13.Tests` in EditMode. Linux CI runs `tools/unity-i13/smoke.sh` to prepare DLLs and run probe and pairs without captures. Use `-film` to save PNGs of the first pair of selected trials. Separately, `-exchange` records free combat with a recorded command sequence and normal AI. Both require graphics output. Missing DLLs produce an explicit error and exit code 2 in automatic mode.

## Test conditions

Use separate Win64 copies, Runs outputs and DLL directories. Start the baseline with `-kvI13`. Without that flag CourtyardNiva must still open. Match inputs, chassis speed, seed and step. Enable experimental extensions with separate flags. Keep owner checks distinct from automated checks.

* Use one arena and D2, a 1/60 s step, 45 settling steps and seeds 1301–1303. `Runs.Script` controls the pairs. Identical inputs can hit different bones. Record the step, `slot` and `native`. Frame N shows the result of step N−1. For a miss, measure from `action`.
* A uses the native C ABI and its own simulation. MapA reuses spine segments and interpolates clavicles. NativeBody retains the original 1.78 m, 75 kg, muscle 1 profile via `baseline`. Working mass is 77.69 kg. B uses the hybrid SDK without GTA files, 21 segments, LEAD, default balance and Z up. Profile values are preliminary. Both preserve D2 bone lengths and map two spine positions to Spine1. IK directs the forearms during guards and counters. A shared offset controls the approach.
* PhysX checks the glove path. Bullets use `D1Session.BindGameplay` and `IBulletTarget`. Each action ID transfers one impact. Straight punches, blocks and PM shots apply impulses of 11, 3 and 7.5. Scores of 12, 0 and 25 are tracked separately. There is no forced fall or recovery clip.
* NivaPilotCar accelerates automatically from 174 m or 40 m. The first BoxCast activates two bodywork surfaces. ARSA updates static boxes. Open++ also receives velocity. Gameplay applies no repeated pushes. `depth_m` samples segment centers after the step. The `penetration` flag starts at 8 cm. Intersections between samples are possible. The fighter exerts no reaction on the car.
* `reaction_s` measures when pelvis displacement or a point’s displacement relative to the pelvis exceeds 2.5 cm, including IK. `hip_max_m` includes the approach from the start. `ground_frame` uses pelvis, chest or head heights of 21, 22 or 14 cm respectively. `fall` requires the pelvis below 50 cm. Recovery requires 30 stable supported steps with the pelvis above 80 cm and the head 53 cm above the pelvis. `not_observed` means recovery fell outside the window. `slide` marks a support foot moving more than 4.5 cm in one step near the floor. `jitter` marks four abrupt reversals of pelvis displacement. Review these flags visually.

## Contact checks

Start from [e979f90](https://github.com/rullina/kvartal01/commit/e979f90aab652494957972a5cf873d2214d2ed2b). Rebuild ARSA with `native.py` because older DLLs lack `kv_car_moving`. Car behavior stays unchanged in the main scene and normal test mode. With `-kvI13`, add `-movingCar` to enable the experiment only in free driving and its replay. F8 saves the control set.

```sh
# In a separate Win64 copy. Use Courtyard.exe for the local player.
wine Kvartal01.exe -kvI13 -probe -logFile probe.log
wine Kvartal01.exe -kvI13 -pairs -logFile pairs.log
wine Kvartal01.exe -kvI13 -carStudy -logFile carStudy.log
# From the rullina/kvartal01 root
python3 tools/unity-i13/check.py /path/to/Win64/Runs/pairs.csv
python3 tools/unity-i13/check_cars.py /path/to/Win64/Runs
```

`Runs/cars.csv` contains 24 runs across four scenarios, both engines, seed 1301 and three variants. Here `pair` identifies the variant. After the first BoxCast the chassis continues at 1/60 s per step. Simulate the body for 240 steps including contact. A single gameplay contact can be followed by further touches.

1. **baseline** repeats the original pair. ARSA uses static boxes. Open++ uses boxes with chassis velocity.
2. **split** supplies four intermediate body poses at 1/240 s intervals from the previous position to the current one. This is a separate experiment. The previous handoff’s I13-four-steps patch was absent.
3. **moving** keeps four calls. ARSA receives two zero-mass bodies with prescribed poses, center velocities and rotation. Open++ receives each box’s velocity and angular velocity via `nm_world_set_box_spins`. Both engines add the cross product of angular velocity and the radius vector to center-of-mass velocity. The chassis receives no reaction impulse. ARSA also changes the collider pair type, so the test cannot isolate velocity alone.

For every call, `Runs/segments.csv` records the pelvis and all points inside or within 18 cm of the boxes. `frame` starts at zero and `sub` at one. Box 0 is the lower bodywork and box 1 the cabin. `display_m` measures D2 target-center depth and `raw_m` the corresponding part center before interpolation and IK. Positive values indicate penetration, negative values a gap along a separating axis. One ARSA part can map to several targets. These geometric probes cannot determine mesh intersection area. `flags_sdk` contains Open++ contact bits for any object or −1 for ARSA. `hip_changed` compares pelvis positions before and after each call.

[LEAD accumulates time](https://github.com/lucsss86/Open-Delirium-PlusPlus/blob/2ff3653bf97b6edf44e1572fbdea45a8fd4b871c/crates/delirium-sdk/src/lib.rs#L1251-L1262). Across 960 calls at 1/240 s, the pelvis updated 240 times. Use only the final sample per step for Open++ and all four for ARSA. In `cars.csv`, `depth_m` still samples the end of the step, so the peak within the step may be higher.

### Straight run at 79.97 km/h in local Win64 under Wine

| Engine and variant | Peak D2 point depth, cm | Peak engine center depth, cm | Peak pelvis displacement, m |
|---|---:|---:|---:|
| ARSA baseline | 31.69 | 31.69 | 2.49 |
| ARSA split | 10.98 | 2.14 | 24.36 |
| ARSA moving | 2.90 | 0 | 15.68 |
| Open++ baseline | 17.71 | 17.71 | 28.15 |
| Open++ split | 17.71 | 17.71 | 28.15 |
| Open++ moving | 17.64 | 17.64 | 30.99 |

ARSA’s baseline peak occurred at the left shin on step 725. With moving boxes the remaining penetration was at the D2 left upper arm on step 741, substep 3. Its native center was outside at that instant. The maximum measured at step ends was 2.37 cm across the run. In Open++ the right foot entered the bodywork at step 724. At 30 km/h both engines placed D2 hand points inside the boxes while engine centers stayed outside. All six near passes were contact-free.

The moving mode remains experimental. Next compare post-IK arm motion with the D2 mesh and separately test the Open++ foot against the front face. One initial state cannot establish which engine to choose.

### PM after reset

The prompt “Drawing PM” (“Достаю ПМ”) stays visible until ready. Steps start at zero. In `-probe`, an early press at step 13 leaves 8 rounds. A new press while aiming at step 14 leaves 7. Reset clears the active bullet and restores 8/40. `I13 INPUT` logs the step, actual aim state, attempt result, magazine and reserve. On Windows, start each version from a clean reset in scene 2. Walk around the fighter and check both mouse axes, aim, fire, reload, reset and sound. Scripted Wine input confirmed movement, aiming, ammunition use and refilling. Human free aim and sound remain unverified.

### GameCI comparison

The [Kvartal01 Unity job](https://github.com/rullina/kvartal01/actions/runs/50657253369/job/156312031172) passed at PR head `e979f90`. The player log identifies test merge `9e617da`. EditMode, Win64, two M4 passes, a 16.07 m CourtyardNiva drive, both D2 checks and 84 trials passed. Cases included shots at three zones, a miss, an obstacle and reload. All 84 log rows matched local results before and after the change. The additional drives, PM prompt and extended probe ran in local Win64 Mono under Wine. That GameCI run predated those changes.
