# I-13 · ARSA and the Niva · #231

[rullina/kvartal01](https://github.com/rullina/kvartal01/issues/231) · base `2f5afcf` · [method](i13-zvezda.md) · [sources](../../credits/i13-zvezda.md).

In the straight run at 79.97 km/h, peak D2 point penetration fell from 2.901 to 0 cm. Peak native center penetration stayed at zero and the pelvis followed the same path. Keep testing this variant separately until the owner reviews it.

## Why the arm entered the bodywork

In `segments.csv` at step 741, substep 3, slot 14 maps to ARSA part 5. Its center is 9.564 cm outside the lower box. In `Officer.Apply` a fixed world-space vector influences elbow bend. After IK the upper arm midpoint was 2.901 cm inside. Sampling only step ends gives a peak of just 2.374 cm for the entire run.

The `pose` variant blends both arms into ARSA orientation over 0.1 s. In the 1.78 m profile, the shoulder and elbow joints lie ±15 cm from the upper arm center along its local Y axis. The clavicle and upper arm rotate toward these joints. The forearm points at the original hand target. Bone lengths stay fixed. Rotation calculations use no car geometry, arm translation or extra impulse. At 741/3 the new upper arm midpoint is 8.705 cm outside. Targeting the native forearm endpoint left 1.330 cm of hand penetration on direct30, so the D2 hand target remains.

## Isolating factors on direct80

| Variant | Change from preceding row | D2, cm | Center, cm | Pelvis, m |
|---|---|---:|---:|---:|
| baseline | Static boxes, 1/60 s | 31.693 | 31.693 | 2.4850 |
| split | Four poses, 1/240 s | 10.983 | 2.139 | 24.3564 |
| panels | Two zero-mass bodies with zero velocities | 9.519 | 0 | 9.3869 |
| linear | Apply center-of-mass velocity to both boxes | 4.888 | 0 | 37.3463 |
| moving | Add rotation and the ω × r term to each box center’s velocity | 2.901 | 0 | 15.6836 |
| pose | Change only the mapping to D2 | 0 | 0 | 15.6836 |

Changing the contact type alone eliminates center penetration in this run. Linear velocity alone produces the longest throw. This comparison is sequential, so rotation is measured with translation enabled. Both split and moving changed pelvis position 960 times in 960 calls.

## Matrix

Values are peak displayed point penetration in cm across all substeps and seeds 1301–1303. The last column gives maximum pelvis displacement from the start. ARSA’s native constructor receives no seed. Repeated runs test reproducibility without creating three independent bodies.

| Run | baseline | split | moving | pose | Pelvis in moving and pose, m |
|---|---:|---:|---:|---:|---:|
| direct80 | 31.693 | 10.983 | 2.901 | 0 | 15.6836 |
| edge80 | 5.128 | 0 | 0 | 0 | 0.9436 |
| direct30 | 7.509 | 5.400 | 3.861 | 0 | 10.6196 |
| pass | 0 | 0 | 0 | 0 | 0.0443 |
| 30, −0.88 m | 0 | 0 | 0 | 0 | 3.0862 |
| 30, +0.88 m | 0 | 0.781 | 0 | 0 | 2.4882 |
| 30, −10° | 2.730 | 6.478 | 4.688 | 0 | 16.6893 |
| 30, +10° | 7.190 | 4.297 | 4.162 | 0 | 11.1310 |
| 80, −0.88 m | 0 | 0 | 0 | 0 | 1.9573 |
| 80, +0.88 m | 5.128 | 0 | 0 | 0 | 0.9436 |
| 80, −10° | 33.858 | 10.253 | 1.087 | 0 | 14.9163 |
| 80, +10° | 31.925 | 8.813 | 0.615 | 0 | 12.2073 |

Standard edge80 matches +0.88 m and was repeated separately. For oblique approaches the road and car rotate around the fighter’s starting position. Otherwise a start 174 m away falls outside the 44 m road width. CSV shows at most 0.1 mm of axis deviation at contact. Each of 138 collisions logged one impact event and 240 steps starting at contact. All 12 near passes had zero events and the standard window. At −10° and 80 km/h the right hand center penetrates 2.24 mm in both variants (slot 20, 759/2). This is a native contact limitation. No D2 peak regressed relative to moving. Point measurements cannot exclude mesh surface intersections.

## Motion quality and limits

On direct80 the pelvis travels forward 15.04 m in 0.67 s and drops to 0.17 m, reaching the ground threshold at step 761. Its height is 0.18 m at 1.52 s and 0.55 m at 4 s. Every pose collision produced a fall. None showed stable recovery within 4 s. Peak pelvis speed between step ends was 25.93 m/s against a car speed of 22.21 m/s. The slide flag and abrupt right forearm rotation on landing persist (86.5° at step 765 versus 97.6° in moving). At 30 km/h and −10° the throw exceeds the straight 80 km/h run. Pose mapping leaves this unresolved. Overall motion realism remains unconfirmed.

## Verification and playback

On a separate Courtyard 76927f3 Win64 Mono copy under Wine, run `-kvI13 -probe`, `-kvI13 -pairs`, `-kvI13 -carStudy` and `-kvI13 -p7ArsaMatrix` separately. Use `-kvI13 -movingCar -p7ArsaPose` for free driving and replay. This mode applies rotations in LateUpdate once per displayed step. The matrix samples after each substep before the next adapter call and at step end. The standard series remains the control.

```bash
python3 tools/unity-i13/check.py "$RUNS/pairs.csv"
python3 tools/unity-i13/check_cars.py "$RUNS"
python3 tools/unity-i13/arsa/check_matrix.py "$RUNS"
python3 tools/unity-ci/check_repo.py guard
python3 tools/unity-status/build_status.py --check
```

Before and after the patch, pairs.csv, cars.csv and segments.csv matched byte for byte. The extended check reads arsa.csv, arsa-hip.csv and arsa-joints.csv. GameCI, EditMode, native Windows, physical GPU, free controls and the owner’s visual mesh review remain unverified.
