# I-13 · Aim and loss of support

Experiment on [bodies/i13-puppet-aim](https://github.com/rullina/kvartal01/tree/bodies/i13-puppet-aim) in rullina/kvartal01. [Assets and versions](../../credits/officer-impact-lab.md) · [Standard lab](officer-impact-lab.md) · [D2 control from #220](https://github.com/rullina/kvartal01/actions/runs/50575956408) · [Original RootMotion run](https://github.com/rullina/kvartal01/actions/runs/50601559031)

The reproduction uses the available 4140c1a run from rullina/kvartal01, a separate RootMotion build from #223. Its match to the owner’s local EXE is unconfirmed. The #220 Win64 control uses SwatBody with kinematic segments while standing. In the experiment, RootMotionD2Balance feeds targets to PuppetMaster and manually calls OnPreSimulate and OnPostSimulate. Once the pose maps to the skeleton, Final IK’s IKSolverLimb brings the left hand to the fore-end. BehaviourPuppet does not select steps in this experiment.

## Reproduce the player

Use Unity 6000.3.30f1 with Windows Mono build support, Python 3 and two archives from the [owner’s collection](https://github.com/rullina/assets/releases/tag/final_lk_puppet). This example stores them in D:\I13-packages. Keep the filenames `Final.IK.v2.5.unitypackage` and `PuppetMaster.1.5.unitypackage`. The script extracts both into a separate worktree and stages the adapter and tests there. Keep extracted files out of Git.

In PowerShell at the repository root on the experiment branch, run the following commands. Choose an unused worktree path.

```powershell
git worktree add --detach ..\I13-run 1d48db2670d27228ac4c76c701aa9944cdc21296
Set-Location ..\I13-run
py -3 tools\unity-demo\stage_i13_rootmotion.py D:\I13-packages unity\Kvartal01
if ($LASTEXITCODE) { throw "Check the package import." }
$unity = "C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe"
$build = Start-Process -Wait -PassThru -FilePath $unity -ArgumentList @(
  "-batchmode", "-quit", "-projectPath", "`"$PWD\unity\Kvartal01`"",
  "-executeMethod", "Kvartal.OfficerImpactLab.Editor.OfficerLabBuild.BuildWin64",
  "-logFile", "`"$PWD\officer-build.log`""
)
if ($build.ExitCode) { throw "See officer-build.log for details." }
$player = "$PWD\unity\Kvartal01\Build\OfficerImpactLab\Win64\OfficerImpactLab.exe"
& $player -kvOfficerRootMotion -kvOfficerPairs
```

| OfficerImpactLab.exe options | Mode |
| --- | --- |
| No options | D2 |
| `-kvOfficerRootMotion -kvOfficerPairs -kvOfficerLegacy` | Original controller from 4140c1a |
| `-kvOfficerRootMotion -kvOfficerPairs` | New controller |

Check the panel’s top line. D2 means the adapter is off. The standard `Kvartal01.exe -kvOfficerLab` command from #223 opens the D2 lab. This experiment requires both packages and the separate build above. The comparison excludes the Balance branch from #227.

B50 plays on entry. **Control** (“Контроль”) selects standing and **Impulse without block** (“Импульс без тумбы”) selects a lateral push. Space starts a take, C switches cameras and R repeats. Clear **Measurement markers** (“Метки замеров”) to hide overlays.

## Record pairs

After closing the manual preview, run both passes in the same console. Keep the window size fixed. Frames and CSV files go into a directory beside the worktree.

```powershell
$run = Join-Path (Split-Path $PWD.Path) ("I13-" + (Get-Date -Format yyyyMMdd-HHmmss))
foreach ($v in "before","after") {
  $options = @("-force-d3d11", "-screen-fullscreen", "0", "-screen-width", "960", "-screen-height", "540",
    "-kvOfficerRootMotion", "-kvOfficerPairs", "-kvOfficerCheck", "`"$run\i13-$v`"",
    "-kvOfficerSource", (git rev-parse HEAD))
  if ($v -eq "before") { $options += "-kvOfficerLegacy" }
  $take = Start-Process -Wait -PassThru -FilePath $player -ArgumentList $options
  if ($take.ExitCode) { throw "The $v run stopped early." }
}
py -3 tools\unity-demo\i13-rootmotion\verify_comparison.py "$run\i13-before" "$run\i13-after"
```

Both passes use the same Generic D2Swat rig, 14 dynamic bodies totaling 73.2 kg, the same rifle profile, friction of 0.65 and a 1/60 s controller step. In the new variant, each free-fall tick after full drive release contains four PhysX substeps. Both takes apply the incoming impulse over one 1/60 s step. Each scenario starts with 24 ticks of preliminary motion. Input arrives at tick 0. Capture both views on alternate ticks through tick 144 inclusive. Camera switches do not advance physics.

- A01-control holds the target at (0, 1.40 m, 5 m) without external impact. In gameplay the target is 22 cm below the observer’s eyes. Take the shot vector from the pre-simulation shot event. Compare it with the visible barrel using axis from frames.csv on the same tick.
- A01-open applies 28 N·s along +X at local chest point (0, 0.08 m, 0.04 m). The accepted impulse is in events.csv. Kinematic D2 from #220 ignores this input.
- B50 routes a hit through BulletSimulator. Damage rules issue the fall command. This take measures the transition after that command. Autonomous detection of lost support remains an open question. The comparison ends before recovery. CSV files retain the full timeline.

In events.csv, pose/clip and pose/mapped record muzzle position and axis before and after physics. Read pose/torso for chest center and the pelvis-to-chest vector, pose/arms for the right hand and the vector from it to the left, and pose/drive for head bone center, pin weight, muscle weight and damping, in order. The final axis and pose points are in frames.csv. A hand gap after grip release is not an aiming error.

Build the offline viewer after recording. It plays the original frames without network access or codecs. Arrow keys step both takes together, C changes view and Space toggles playback. Each frame covers two ticks.

```powershell
py -3 tools\unity-demo\i13-rootmotion\view_pairs.py "$run\i13-before" "$run\i13-after" "$run\I13.html"
```

## Where the poses diverged

The swat_rifle axis runs along +Z. The local barrel tip is at z = 0.62 m, with the muzzle center at y ≈ −0.005 m. Muzzle in SwatProfile matches this geometry. The model attaches to the right hand. The left hand holds the fore-end.

SwatActor.Tick selects a clip before SwatRig solves both arms. AI fires from the current muzzle toward the target. PuppetMaster then adjusts the forearms using PhysX results. The old adapter let PuppetMaster record zero rotations while aiming, although SwatBody created its joints in the skeleton’s rest pose. One tick before the B50 hit, barrel elevation changed from +0.37° before physics to −70.07° after mapping. IKSolverLimb then corrected only the left arm. This left the bullet’s existing origin and direction untouched.

The new branch calibrates PuppetMaster in the rest pose. While aiming, it solves both arms again after physics from the current chest position within reach limits. Final IK then refines the left hand. The lower segments step in response to measured lateral chest velocity. Step height depends on width. The nearest block edge limits clearance. This step remains disabled during walking.

The original Down state already skipped animation and IK, but angular drive damping stayed at 25 even at zero stiffness. The new version reduces pinning immediately, fades springs over 0.135 s and lowers damping to 0.38. Both hands blend from the last visible grip to the physical bones over the first 0.18 s. Looser transverse elbow constraints reduce the snap back toward the original forearm axis when limits engage.

Keeping the rifle hinged at the right hand wedged it between floor and torso. Take 1a7fc4e measured 9.2 cm of collider penetration at rest. In 1d48db2 the right hand therefore releases the weapon below 40% remaining control. The rifle inherits the grip’s linear and angular velocities, capped at 5 m/s and 5 rad/s. A separate 3.2 kg body models the weapon only during free motion. Masses of all 14 fighter segments match across takes. In events.csv, `clearance/rifle_trunk` stores rifle-to-torso penetration in meters in vector_y.

## Interpret the results

[Source 1d48db2](https://github.com/rullina/kvartal01/commit/1d48db2670d27228ac4c76c701aa9944cdc21296) · [Win64 build and paired capture](https://github.com/rullina/kvartal01/actions/runs/50641150757) · [PR #228](https://github.com/rullina/kvartal01/pull/228)

Reproduction of 4140c1a was checked across all 5622 ticks of the original archive and Legacy pass. Maximum muzzle position discrepancy was 0.47 mm. The before and after videos use fresh passes from the same player. The D2 control uses original revision 9c4b650 from #220.

| Observation | D2 from #220 | Before | After |
| --- | ---: | ---: | ---: |
| Maximum angle between visible axis and target in A01-control | 1.52° | 75.65° | < 0.001° |
| Largest left-hand gap in A01-control | < 0.001 cm | 15.64 cm | 0.014 cm |
| Median angle between visible barrel and bullet across 39 shots | 1.52° | 69.33° | 0.13° |
| Right foot displacement along X in A01-open | 0.07 cm | 0.03 cm | 30.12 cm |
| Muzzle displacement from tick −1 to 0 in B50 | 0.39 cm | 31.32 cm | 3.09 cm |

A01-control covers standing without firing. Shot measurements use all B gameplay scenarios. Table angles include all three axes, while side footage shows a projection. At B50 tick −1, for example, the pelvis-to-chest angle above horizontal changes from 86.58° to 86.94°, the right-to-left wrist angle from −52.54° to +7.22° and barrel elevation from −70.07° to −0.34°. After mapping and before arm refinement the barrel angle is −2.24°. The game retains the actual bullet direction. Physics and arm refinement may already have moved the muzzle within the firing tick.

In B50 the first tick changes barrel direction by 1.82° versus 25.40° previously. Pin and muscle weights reach zero at tick 8. Both views show the hands separating, the torso moving forward and the pelvis dropping behind it. After the first local minimum near the floor, the head bone rises 0.78 cm and the pelvis 0.01 cm. Height variation for each bone stays under 0.3 mm over the final 0.4 s. This take shows no frozen stance or obvious torso rebound. The knees remain bent and the arms fold under the torso without bracing.

The rifle collider appears after physics at tick 4 with 3.39 cm of torso overlap. The first contact solve leaves 0.67 cm at tick 5. No overlap occurs from tick 6 through 144. Simplified colliders cannot rule out small fabric and weapon intersections. The check separates initial stock placement from motion after contact resolution.

Each version recorded 24 Win64 scenarios under Wine with software rendering, including three with both cameras. All 3 of 3 RootMotion import and operation checks passed, as did 99 of 99 standard [EditMode tests](https://github.com/rullina/kvartal01/actions/runs/50641154850). Offline Chromium checks cover view and scenario switches, pause and frame stepping.

## Limits and next experiment

A01-open shows one step along a prescribed trajectory. At 8 N·s the step is shorter. At 28 N·s beside the block, clearance limits it. There is no second-step planning or hand bracing. In B50 the game still decides to fall based on the hit. Recovery starts after tick 144. The rifle interpolates back into the grip over 0.65 s without a separate pickup animation. Native Windows gameplay, CPU cost of substeps and recovery quality need separate checks.

The [#213 material](https://github.com/rullina/kvartal01/issues/213#issuecomment-7878664934) suggests one ARSA experiment beside a tall wall. Use one compatible rig, identical masses and initial pose, and 20 paired impacts for both controllers. If Humanoid is required, port both variants. Set wall distance to 80 cm, lateral impulse to 72 N·s and controller frequency to 60 Hz. Do not assign a hand target. Compare time to spontaneous contact, hand contact impulse and return of control after 4 s. Repeatable weight transfer to the hand without a recovery jerk would favor ARSA. This PR left the package unchanged.
