# I-13 · Open++ · Vehicle impact on D2

[Task #232](https://github.com/rullina/kvartal01/issues/232) · Astra · High · rullina/kvartal01, base `2f5afcf` · [method](i13-zvezda.md) · [versions and terms](../../credits/i13-zvezda.md).

## Result

In the straight 79.97 km/h impact with Open Delirium++ hybrid in LEAD mode, experimental `sweep` eliminated right foot center penetration into the lower box at the sampled steps. Peaks across all parts fell by 71.8% and 73.8%. Maximum pelvis displacement increased by 0.9071 m. The mode remains behind a separate flag.

| direct80 · seed 1301 | D2, cm | Native center, cm | Right foot, cm | Pelvis, m | Pelvis below 0.5 m | Ground |
|---|---:|---:|---:|---:|---:|---:|
| baseline | 17.7102 | 17.7102 | 17.7102 | 28.1522 | 760 | 765 |
| split | 17.7102 | 17.7102 | 17.7102 | 28.1522 | 760 | 765 |
| moving | 17.6366 | 17.6366 | 17.6366 | 30.9901 | 761 | 766 |
| sweep | 4.9784 | 4.6158 | 0 | 31.8972 | 779 | 783 |

After the change the D2 peak occurs at the head (728) and the native peak at the left foot (725). Centers are measured against the chassis’s actual final pose. Mesh contact area and depth between solves remain unknown. Fall and recovery criteria come from Runs.Tick. Ground means the first frame meeting the height thresholds. No recovery occurred within 240 steps on direct80. In sweep at 1, 2 and 3 s after the first sample, pelvis heights were 0.279 / 0.170 / 0.163 m and displacements from the start were 19.754 / 29.921 / 31.892 m. Final pelvis height was 0.150 m. The slide flag persisted.

## Why four calls were insufficient

At scale 1, [step_agent](https://github.com/lucsss86/Open-Delirium-PlusPlus/blob/2ff3653bf97b6edf44e1572fbdea45a8fd4b871c/crates/delirium-sdk/src/lib.rs#L1251-L1262) accumulates dt up to 1/60 − 0.00001 s. LEAD consumes all accumulated time. In moving, frames 722–961 show exactly 240 pelvis changes over 960 calls, always on the fourth call. After Physics.Simulate, the lab sends each pose to nm_world_set_boxes before calling the agent. The SDK creates obstacles with last=None and frame_end=false. The solve uses the last pose. The first three samples compare the old body with the advancing car.

In moving at frame 724, slot 6 and box 0 show depths of 0.788 / 10.053 / 19.319 / 17.637 cm. Only the last contributes to the peak. Center height is 0.647049 m. The SDK shape’s bounding sphere gives a lower ground clearance bound of 0.499193 m. The center lies inside the lower box at a depth equal to the distance to its front face. At 723 and 725 the center is outside, although flags_sdk is 36 on all three steps. This is a geometric diagnostic. The solver flag supplies no specific contact ID.

Axes were checked using S(x,y,z) = (x,z,y). Position and linear velocity transform by S, angular velocity by −S and quaternion by (−x,−z,−y,w). Then (−Sω) × (Sr) = S(ω × r). The original signs are correct.

## How sweep works

For an airborne unsupported body with pelvis height at least 0.5 m, estimate whether the lower box’s front face crosses either foot’s last position within 1/60 s. Keep the final pose if the center is already inside at the estimated step start. Otherwise select the earlier crossing and shift both boxes backward along the lower box’s velocity until the foot center has 2 cm clearance. The margin is empirical. The estimate holds orientation constant. At frame 724 the shift corresponds to 15.38 ms and the right foot clears the actual bodywork by 11.02 cm after solving. The change applied on four direct80 steps.

Input, BoxCast, speed, dimensions, rotation, LEAD period and call count stay fixed. There is no extra Hit, fighter pose substitution or output interpolation. This approximates contact timing. Continuous checking in the SDK would require both car poses and relative part motion inside the solver.

## Reproduce

Build a separate copy using the [lab instructions](i13-zvezda.md). The run used local Courtyard 76927f3, Unity 6000.3.30f1 Mono, Wine 10 and Xvfb. For free driving use `-kvI13 -movingCar -openSweep` and select Open++. Standard modes retain their behavior without the new flag.

```sh
# From the player directory. For GameCI use Kvartal01.exe.
export RUNS="$PWD/Runs"
for mode in probe pairs carStudy openStudy
do
  wine64 Courtyard.exe -batchmode -nographics -kvI13 "-$mode" -logFile "$mode.log" || exit 1
done
# From the rullina/kvartal01 root
python3 tools/unity-i13/check.py "$RUNS/pairs.csv"
python3 tools/unity-i13/check_cars.py "$RUNS"
python3 tools/unity-i13/open/check_open.py "$RUNS"
python3 tools/unity-ci/check_repo.py guard
python3 tools/unity-status/build_status.py --check
```

In open.csv each row represents a variant and seed. In open-path.csv each row represents a solved step. Pelvis X and Z are relative to the start and Y to the floor. foot_m and front_m are signed. back_s is the time offset. Scenarios left/right set X = −0.88/+0.88 m. right80 repeats edge80 geometry. In yaw−/yaw+ the road and car rotate −10°/+10° around the fighter’s start without lateral offset. Impact speeds are 30.04 and 79.97 km/h. In pass the run ends at Z > 15 m on step 769.

## All runs

Cells give D2 / native center peaks in centimeters. For each setup seeds 1301, 1302 and 1303 matched to the recorded precision. Both peaks match between baseline and split, so they share a column.

| Run | baseline and split | moving | sweep | Pelvis in sweep, m |
|---|---:|---:|---:|---:|
| direct80 | 17.710 / 17.710 | 17.637 / 17.637 | 4.978 / 4.616 | 31.8972 |
| edge80 | 0.000 / 0.000 | 0.000 / 0.000 | 0.000 / 0.000 | 2.2315 |
| direct30 | 6.212 / 0.000 | 6.470 / 0.000 | 6.470 / 0.000 | 16.7936 |
| pass | 0.000 / 0.000 | 0.000 / 0.000 | 0.000 / 0.000 | 0.0935 |
| left30 | 0.000 / 0.000 | 0.000 / 0.000 | 0.000 / 0.000 | 2.9222 |
| right30 | 0.000 / 0.000 | 0.000 / 0.000 | 0.000 / 0.000 | 3.4786 |
| yaw-30 | 9.861 / 0.000 | 7.934 / 0.000 | 7.934 / 0.000 | 14.2677 |
| yaw+30 | 1.839 / 0.000 | 1.837 / 0.000 | 1.837 / 0.000 | 16.7138 |
| left80 | 0.000 / 0.000 | 0.000 / 0.000 | 0.000 / 0.000 | 14.1511 |
| right80 | 0.000 / 0.000 | 0.000 / 0.000 | 0.000 / 0.000 | 2.2315 |
| yaw-80 | 11.636 / 11.574 | 17.881 / 17.881 | 17.881 / 17.881 | 6.9913 |
| yaw+80 | 29.719 / 30.141 | 26.599 / 28.528 | 16.334 / 16.334 | 28.0305 |

Each of 132 collisions logged one event. The 12 pass runs logged none. No recovery occurred within four seconds of impact. At −10° and 80 km/h the left foot still penetrates (frame 730) and the jump flag persists. At +10° and the same speed the remaining peak exceeds 8 cm. An earlier version selected poses while support remained and drove the pelvis underground on oblique approaches. That version was rejected. The current check verifies support before shifting and rejects any increase in the three peaks relative to moving.

Win64 under Wine passed probe, 84 pairs runs, 24 carStudy trials and 144 openStudy drives. Standard pairs.csv, cars.csv and segments.csv matched the base byte for byte. All 11 geometry checks passed via NUnitLite on .NET 8 with the lab assembly. The coordinator’s combined build, Unity EditMode and manual Windows checks of D2 appearance, sound and performance remain open. Deliver CSV and graphs to the owner separately from Git.
