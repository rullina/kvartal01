# I-13 · Rifle grip and balance

Open `Assets/Kvartal/OfficerImpactLab/OfficerImpactLab.unity` in rullina/kvartal01 with Unity 6000.3.30f1. Use the Project window or **Kvartal → Стенды → I-13 · Открыть**, then press Play. The scene uses URP 17.3.0. With both input systems enabled, the build uses Unity’s built-in input events. With legacy input disabled it uses Input System 1.14.2. The panel uses [Kvartal Pause Regular](../../credits/core.md). [Task #218](https://github.com/rullina/kvartal01/issues/218) · [Asset credits](../../credits/officer-impact-lab.md)

- One second after launch, B50 plays once in **D2 / Баланс** (Balance). Autoplay writes no CSV. Changing takes or resetting cancels it.
- **1** selects standard D2. **2** enables physical drives for B50. **B** toggles the block. **Q** and **E** move it along X in 15 cm increments up to ±90 cm. Switching variants preserves its position. Disabling the block clears the offset.
- **T** switches between 1× and ¼× speed. **P** pauses or resumes. Press **period** or **Step** (**Шаг**) to advance one tick and stay paused. The physics step stays at 1/60 s.
- Use the arrow keys to cycle through the original D2 matrix. **Impulse** (“Импульс”), **Impulse with block** (“Импульс с тумбой”) and **Control** (“Контроль”) open A01 with game damage disabled.
- Space starts the selected take. R repeats it with identical inputs. Backspace clears hits, projectiles, pose, tactics and counters and returns the fighter to the start of that take.
- C switches between side and player-eye views. Turquoise markers show the pelvis and barrel axis. Orange markers show the hit and grip gap. A green foot marker indicates PhysX contact or a sole geometrically close to the floor. Amber indicates contact or overlap with the block. Gray means neither test found support.
- The panel below the scene shows the fighter’s actions by tick. In impulse trials, kinematic D2 maintains its original pose or walk. For manual takes the CSV path appears below the controls.

## Win64

Build from the clone root in PowerShell.

```powershell
$unity = "C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe"
Start-Process -Wait -FilePath $unity -ArgumentList @(
  "-batchmode", "-quit", "-projectPath", "`"$PWD\unity\Kvartal01`"",
  "-executeMethod", "Kvartal.OfficerImpactLab.Editor.OfficerLabBuild.BuildWin64",
  "-logFile", "`"$PWD\officer-build.log`""
)
```

Run the standalone scene manually.

```powershell
& ".\unity\Kvartal01\Build\OfficerImpactLab\Win64\OfficerImpactLab.exe"
```

<a id="сравнение-b50"></a>
### B50 comparison

In PowerShell at the project root, record five takes through the end of recovery. HTML generation requires FFmpeg with libx264.

```powershell
$dir = Join-Path $PWD ("B50-" + (Get-Date -Format yyyyMMdd-HHmmss))
$exe = ".\unity\Kvartal01\Build\OfficerImpactLab\Win64\OfficerImpactLab.exe"
Start-Process -Wait -FilePath $exe -ArgumentList @(
  "-screen-fullscreen", "0", "-screen-width", "960", "-screen-height", "540",
  "-kvOfficerCheck", "`"$dir`"", "-kvB50", "-kvB50Full", "-kvOfficerSource", (git rev-parse HEAD)
)
py -3 tools\unity-demo\officer_b50_report.py "$dir" "$dir\B50.html"
```

Add `-kvB50Full` to `-kvB50` to capture both views on every tick from −24 through 360, giving 385 frames per camera. The first two videos compare active and standard fighters on open ground and with a 0.84 × 0.65 × 0.42 m block centered at (0, 0.325, 0.92), respectively. Two more pairs show how geometry affects the active fighter. The fifth take, `active-offset`, shifts the block −45 cm along X. The offline HTML viewer lets you hide labels, slow playback, jump to contact or select any tick on the graph.

Omit `-kvB50Full` for four short side recordings of 168 frames each plus measurements for the fifth take. Use `-kvOfficerNoVideo` for measurements alone. Check them with `py -3 tools\unity-demo\officer_b50.py "$dir"`. Add `--data-only` for an archive containing CSV and settings without the source JPEGs. Repeat capture in a new directory. From the clone root, run `py -3 tools/unity-demo/officer_b50.py "$repeat" --match "$dir"` to compare every input, frame and event row with the reference.

In `events.csv`, `contact` records the segment, point and body-side normal. In `ticks.csv`, positive elevation change means upward movement. The full rotation angle includes lateral deviation. Both hand gaps measure wrist-to-weapon distances at the grip points. The visible D2 skeleton reads the pose before the PhysX step. Physical bodies are sampled afterward. For each variant, `summary.csv` lists separate maxima for the first 12 ticks after impact, the entire fall and recovery. For the active variant’s first 12 ticks, thresholds are 5° per tick for the axis, 3 cm for each hand and 4 cm per tick for the pelvis.

**D2 / Баланс** applies only to B50. Both variants receive the standard fall command, 44 N·s to the chest segment and 13 N·s to the pelvis. The active rig’s joints target the initial aiming pose and reduce effort as support fails. Contact points and a 0.22 s center-of-mass prediction drive the torso’s counterforce and the attempt to pull the rear foot forward. Block contacts count as support when their normals point upward. PhysX computes reaction, friction and sliding. The block has no scripted outcome.

The 3.2 kg rifle body has two forearm attachments and an angular drive relative to the chest. The visual model stays under the right hand in the hierarchy. During the fall the physical rifle sets its world pose. The palms rotate without IK pulling the wrists into place. Recovery removes the physical rifle. In active B50, after D2 blends poses, a local IK solver rotates the upper arm, forearm and hand. If the fore-end is out of reach, the right arm first brings the rifle closer while preserving barrel direction. This correction is visual. Arm colliders are already kinematic and load is unmeasured. `left_gap_before_ik_m` stores the gap before correction. `rise_ik` records whether correction ran. It stays off in other phases and in standard D2. This mode excludes full walking with stance recovery after arbitrary pushes.

With the block enabled, Balance checks clearance in front of its near face as recovery starts. For the crouched front foot it reserves a quarter of the walking cycle length plus half the foot collider diagonal. If space is insufficient, the lab moves the recovery target back along Z while preserving the pose on the floor. In `events.csv`, `rise / block_clearance` records the original target and offset vector. This constraint applies to the straight B50 path only and leaves the fall unchanged.

In `summary.csv`, `max_foot_depth_from_rise_cm` gives the maximum penetration of either foot into the block from recovery onset to the final frame. Active takes with a block require **less than 1 mm on every tick**. The original build [63c980f](https://github.com/rullina/kvartal01/actions/runs/50613385165) measured 25.93 cm with the block centered and 18.43 cm with it offset.

#### B50 Win64 measurements before the recovery target changed

[Standalone build source](https://github.com/rullina/kvartal01/commit/e975587fda2ce88ed1dae76196a63b2c7dd560f2) · [GameCI](https://github.com/rullina/kvartal01/actions/runs/50605661695)

Under Wine 10.0 at 960 × 540 on open ground, first-tick elevation changed by −29.41° for D2 and +0.22° for Balance. The table gives maximum left wrist to fore-end distances by phase. D2 does not require a grip during the fall.

| Take | Fall, cm | Recovery before IK, cm | Recovery after IK, cm | First block contact |
| --- | ---: | ---: | ---: | --- |
| D2, open ground | 76.40 | 81.15 | — | — |
| D2, block | 107.71 | 81.31 | — | Chest, tick 27 |
| Balance, open ground | 1.28 | 12.17 | 0.022 | — |
| Balance, block | 1.16 | 2.99 | 0.036 | Rifle, tick 31 |
| Balance, block 45 cm left | 1.28 | 10.58 | 0.020 | Left thigh, tick 48 |

Recovery began at tick 145. Control returned at tick 214 (3.57 s). This result covers the B50 game-triggered fall. Testing an autonomous step without a fall command remains a separate experiment. Before each take the lab waits one frame for Unity to remove old physics components. No ticks are skipped within a take.

### Original D2 matrix

Record the entire matrix in a 640 × 360 window.

```powershell
$officerRun = Join-Path $PWD ("officer-output-" + (Get-Date -Format yyyyMMdd-HHmmss))
$officerPlayer = ".\unity\Kvartal01\Build\OfficerImpactLab\Win64\OfficerImpactLab.exe"
Start-Process -Wait -FilePath $officerPlayer -ArgumentList @(
  "-screen-fullscreen", "0", "-screen-width", "640", "-screen-height", "360",
  "-kvOfficerCheck", "`"$officerRun`"", "-kvOfficerSource", (git rev-parse HEAD)
)
py -3 tools\unity-demo\officer_lab_report.py "$officerRun" --check --csv "$officerRun\trials.csv" --html "$officerRun\report.html"
```

The HTML generator embeds clips using FFmpeg. **Show fall** opens a clip of an actual gameplay hit. Use `-kvOfficerNoVideo` to record measurements alone.

Run this command from the combined player’s build folder to open I-13. Launching without arguments loads `CourtyardNiva`. [Unity CI](ci.md)

```powershell
& ".\Kvartal01.exe" -kvOfficerLab
```

## Protocol

| Parameter | Value |
| --- | --- |
| Coordinates | Unity, +Z forward, +X right, +Y up, meters |
| Step | 1/60 s, input at tick 0, 24 ticks before impact |
| A impulses | 8, 28 and 72 N·s for probes, 28 N·s for the pair. Point (0, 0.08, 0.04) in physical chest segment coordinates |
| A inputs | Right and left standing trials, walking at 1.25 m/s at phase 0.05 with left support, 0.65 with right support and held-out phase 0.30. Phase is quantized to the simulation step. CSV records the actual value |
| A geometry | Flat floor, 0.35 × 0.18 × 0.76 m block offset 0.56 m in the push direction. Check for initial overlap before applying the impulse |
| B inputs | No-hit control, 49, 50, 3 × 28 at 0.5 s intervals, another 50 at 18 ticks after recovery starts, lethal 700. Values in game units |
| Contacts | Floor and block friction 0.65, averaged across paired materials. Standard D2 solver settings 18/6 on bodies. Record actual masses, gravity and both camera settings at startup |
| Views | Two fixed positions shared across takes. Player height 1.62 m, vertical field of view 57°. Side view 43° |

**A.** To set the exact starting phase, the lab sends the same standing or walking input and phase to standard `SwatRig.Pose` and `SwatBody.Tick`. D2 remains kinematic. For a kinematic chest segment the CSV records the requested vector as rejected. Damage is disabled.

**B.** Standard AI first enters the aiming state. The incoming hit passes through `BulletSimulator`, `UnityBulletWorld` and the actual `SwatSegment` target. The `decision` record shows the game threshold outcome. Immediately after contact, before the next PhysX step, the lab reads accumulated Rigidbody force and converts it to total impulse per segment. NPC shots come from the `Discharged` event and the projectile list at that instant.

The D2 hierarchy attaches the rifle to the right hand. The animated pose brings the left hand to its support point. D2 provides neither physical left-hand support nor deliberate release. While the fighter is down or recovering, the hand gap is logged separately from intervals requiring a grip.

## Data and comparison

- `settings.json` records the Unity version, rig, bone bindings, clips, cameras, physics and run environment.
- Join `inputs.csv`, `frames.csv` and `events.csv` by take ID and tick. `trials.csv` has one row per take. `checks.csv` records the camera switch test and two full resets.
- Count the first corrective step only in a pair with a control, when the support foot trajectory diverges by at least 6 cm from the same control phase. Sliding measures horizontal movement across consecutive supported frames during the first second. Solver contacts and geometric penetration have separate fields.
- Compare barrel axis deviation at the same control tick. B also logs the maximum before control first returns because AI phases subsequently diverge. Axis recovery requires six consecutive ticks within 3°. A grip break requires a gap over 3 cm while grip is required. Grip recovery requires three consecutive ticks within tolerance.
- `frame-time.csv` gives frame p50/p95/p99 from a separate `B50` run with recording off, a fixed camera and fixed resolution. Wine with software rendering measures the runner. Native figures require a separate run on the gaming PC.

## RootMotion comparison

Unity 6000.3.30f1 loaded PuppetMaster 1.5 and Final IK 2.5 after enabling the built-in Director 1.0.0 module. The experimental branch recorded 24 D2 and 24 RootMotion takes in the same Win64 player under Wine using D2 Generic clips and 14 physical segments. [Asset credits](../../credits/officer-impact-lab.md) · [Win64 recordings](https://github.com/rullina/kvartal01/actions/runs/50601559031) · [HTML, CSV and settings](https://github.com/rullina/kvartal01/actions/runs/50602987231)

RootMotion accepted 28 N·s in the main pair. No corrective step was detected in the four geometrically comparable pairs. A02 application points differed by 2.2 mm against a 1 mm tolerance. The CSV retains that pair. In A03 clip phases matched, but before the impulse D2 rested on the left foot and RootMotion on both. In quiet stance IK reduced the maximum left-hand gap from 39.7 to 15.6 cm against a 3 cm tolerance. In B50 both variants regained control in 3.57 s. RootMotion’s barrel axis did not register a return during the take. With recording off, p95 was 22.66 ms for D2 and 25.38 ms for RootMotion.

D2 remains the baseline. Testing ARC 3.0.0 depends on package availability. A repeatable corrective step with identical impulse and geometry, maintained grip and restored aim would change the recommendation. Measurements on the owner’s PC remain open.

The experiment requires a separate build with staged RootMotion packages. [Experimental commit](https://github.com/rullina/kvartal01/tree/4140c1a2708402937a65a4660a624b897b7d6807)

```powershell
& ".\OfficerImpactLab.exe" -kvOfficerRootMotion
```

To record the matrix, add `-kvOfficerCheck` followed by the measurements folder path.
