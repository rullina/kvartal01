# I-13 · Comparing ARSA and Open Delirium++ on D2

[Atlas team](https://rullina.github.io/kvartal01/#development?team=work-i13-zvezda) · [Experiment handoff](https://github.com/rullina/kvartal01/blob/b905cff239c5bb7069be26e3437e28088f50b695/docs/unity/i13-jarvis-handoff.md) · [Terms of use](https://github.com/rullina/kvartal01/blob/3a8bb8e9dce68eeb359bff014d2db4951c333571/credits/i13-zvezda.md)

**Across 12 vehicle scenarios, ARSA with arm correction kept all sampled D2 points outside the bodywork at step ends. Open++ sweep showed penetration in six scenarios.** Both engines still flagged sliding in 10 of 12 scenarios. Point measurements cannot rule out mesh intersections with the car.

This comparison covers two experimental modes. The owner chooses the engine after testing standard modes on Windows. Review the corrected recording in the owner’s archive. The player, libraries, models and images remain with the owner.

## Versions checked

| Material | Coverage | Limits |
|---|---|---|
| [Win64 3a8bb8e](https://github.com/rullina/kvartal01/tree/3a8bb8e9dce68eeb359bff014d2db4951c333571) · Unity 6000.3.30f1 | Drive, standard pairs, free exchange, 24 vehicle runs and two matrices | Wine 10, Xvfb, software rendering. Building facades obscure the car scenes in the original capture |
| [Cameras 18677ba](https://github.com/rullina/kvartal01/commit/18677ba2370f1c256646716164fa2c7f77b18440) | Recaptured on a copy of the same Win64 build, replacing only the locally rebuilt `Kvartal.Zvezda.dll` | [GameCI Win64](https://github.com/rullina/kvartal01/actions/runs/50870399534/attempts/2) passed separately on the second attempt. Matrices come from the original run |
| `right30` diagnostics | Recorded BoxCast parameters and positions of 21 spheres on a separate copy | Three scenarios, baseline mode, seed 1301. Standard measurements excluded tracing |

The trials ran under Wine. On receipt, the reviewer verified SHA-256 for all 7,830 files, repeated calculations from logs and CSV, checked JPEGs and opened the recording offline in Chromium. This review did not rerun the game.

## Camera changes

Windowed facades begin 7.92 m from the street centerline. In car scenes the camera X coordinates moved from −15.37 and −10.865 m to −7.25 and −5.125 m. Both engines use identical positions. The change remains on `bodies/i13-camera-check`.

The original recording passed the [completeness check](https://github.com/rullina/kvartal01/issues/235). At `direct80` frame 723 the side view shows a solid wall and a high-contrast facade hides contact in the oblique view. Additional test [#279](https://github.com/rullina/kvartal01/issues/279) detects low color variation or a wide horizontal band through the frame center. All six tests passed. The control sample reproduced 56 detections out of 80 and zero false alarms across 24 `clean` and `miss` images.

| Test #279 detections | Original capture | Corrected capture |
|---|---:|---:|
| Side camera in car scenes | 1,332 of 1,332 | 0 of 1,332 |
| Oblique camera in car scenes | 1,318 of 1,332 | 0 of 1,332 |
| Other scenes, including free exchange | 0 of 1,096 | 0 of 1,096 |
| **Total** | **2,650 of 3,760** | **0 of 3,760** |

Reviewing the remaining 14 original oblique car images revealed occlusion in all six unique images. An unflagged frame alone cannot prove visibility. Manual review of both cameras on both corrected tracks at frame 723 in `direct80` and `edge80` confirmed the car and D2 were visible. Review also covered frame 40 in `clean` and `miss`. A strong impact can still send the character out of frame.

The corrected capture contains 9 pairs, 18 tracks and 3,760 JPEGs at 480 × 270. In Chromium all 36 final views and four CSV downloads matched the source files. Checks for [#268](https://github.com/rullina/kvartal01/issues/268) rejected an extra exchange frame 237, early termination at frame 768, an overrun at frame 1501 and a corrupt JPEG.

| Scenario | Last frame | Last step |
|---|---:|---:|
| Duel and PM | 270 | 269 |
| Free exchange | 240 | 239 |
| Straight and side impacts at 80 km/h | 962 | 961 |
| Straight impact at 30 km/h | 593 | 592 |
| Near pass | 769 | 768 |

Frame number equals step number plus one. For near passes, 12 independent Open++ runs confirm steps 0–768. The pairs log omits Z, so the exact threshold crossing cannot be verified from it.

## Driving and reproducibility

The CourtyardNiva log contains `KV-PLAYABLE PASS` and `KV-NIVA PASS`. The car traveled 16.07 m, reached 7.19 m/s before braking and turned 5.6°. Checks covered entry and exit, four wheel contacts, both cameras, blocking exit in motion, continuing on foot, damage and rollover.

**Niva labels need a separate check.** Four images show empty prompt backgrounds. The log contains 1,548 lines with `LegacyRuntime` and 56 reporting a missing `FontAsset`. The [HUD style](https://github.com/rullina/kvartal01/blob/3a8bb8e9dce68eeb359bff014d2db4951c333571/unity/Kvartal01/Assets/Kvartal/Vehicles/NivaPilot/NivaPilot.cs#L459-L500) inherits the IMGUI font. Individual warning call stacks are unknown. Repeating [#278](https://github.com/rullina/kvartal01/issues/278) confirmed that `KvartalPauseFont` includes 66 Russian letters, including “Ёё”, but lacks “·” (U+00B7). For the next build, consider adding the glyph and assigning the font explicitly to the HUD style. Then repeat `-nivaCheck`, compare the log and four images, and check the pause menu separately on a normal launch.

Standard modes covered 14 scenarios × 3 repeats × 2 engines. All 84 rows matched byte for byte with and without recording. The SHA-256 of `pairs.csv` is `28160c124fac758d64e96d50ab455b4373ad188e269ca2857db5369c20464d4a`. Moving the cameras preserved all five CSV files, including two free exchanges, 24 drives and 62,590 samples. [#269](https://github.com/rullina/kvartal01/issues/269) separately checked free PM input.

## Experimental modes

The original player passed checks for 150 ARSA and 144 Open++ runs. The 144 comparable combinations covered four mode pairs and three seeds, 1301–1303. Each mode’s summary metrics matched across seeds. The table counts each scenario once.

| Metric | [ARSA pose](https://github.com/rullina/kvartal01/blob/3a8bb8e9dce68eeb359bff014d2db4951c333571/docs/unity/i13-p7-arsa.md) | [Open++ sweep](https://github.com/rullina/kvartal01/blob/3a8bb8e9dce68eeb359bff014d2db4951c333571/docs/unity/i13-p7-open.md) |
|---|---:|---:|
| Scenarios with D2 points inside the bodywork at step end | 0 of 12 | 6 of 12 |
| Peak depth at step end | 0 cm | 17.8815 cm |
| Peak body center depth reported by the engine | 2.24 mm | 178.815 mm |
| Scenarios with a slide flag | 10 of 12 | 10 of 12 |
| Pelvis displacement in a straight 80 km/h impact | 15.6836 m | 31.8972 m |

Center sampling rates differ. ARSA includes substeps, while Open++ LEAD records final solves. At −10° and 80 km/h the ARSA right hand center penetrated the bodywork by 2.24 mm at step 759, substep 2, slot 20. Open++ flagged `jump` in that scenario.

### Why right30 contact starts on different steps

Check [#274](https://github.com/rullina/kvartal01/issues/274) reproduced all 72 rows from the earlier lab. In `direct30` and `left30` both engines make contact at step 353. In `right30` ARSA makes contact at step 354 at 30.03 km/h and Open++ at step 353 at 30.04 km/h. This difference repeated across all four mode pairs and three seeds.

In the diagnostic run, motion parameters, orientation and box dimensions matched to logged precision at steps 352 and 353. At step 353 the Open++ left thigh sphere (slot 1) entered the box’s path. The nearest ARSA sphere stayed 4.65 mm clear. At step 354 the first ARSA contact was the left hand (slot 16). Swapping sphere sets transferred the outcome with the spheres. This explanation was checked only for baseline with seed 1301.

## Owner checks on Windows

1. In the [prepared Win64 build with both DLLs](https://github.com/rullina/kvartal01/blob/3a8bb8e9dce68eeb359bff014d2db4951c333571/docs/unity/i13-zvezda.md), run `Kvartal01.exe -kvI13`. Switch engines with Tab.
2. Compare blocking and missing, using the PM in motion, holding the right mouse button through B, pressing it again and reloading with R. Assess headphone audio, controls, smoothness and FPS.
3. For a separate vehicle experiment add `-movingCar -p7ArsaPose -openSweep`. The owner retains engine selection and acceptance authority.
