# I-13 · Player combat in Two Fighters

The PM uses one standard `D1Session`/`D1View` pair. Left-click to fire, right-click to aim and press R to reload. On foot, F triggers one swing and hides the PM for its duration. Afterward the normal draw sequence restores the PM with the same magazine and reserve. F cannot interrupt a reload already in progress. Each new swing requires a fresh F press. Left click, right click and R held during the draw remain blocked until release as usual.

## Integration

1. The coordinator creates one `DuoCombat` only for `-kvDuo`. Bind the standard `D1Session` to the camera through `BindGameplay(view, feet, D2Encounter.BulletMask, health)` with the usual `D1View.artPrefab`. Connect `CameraKick` to the camera owner’s recoil mechanism following `CourtyardRange.Start` and `ApplyRecoil`.
2. Pass the same `view` and `session` to `combat.Bind(view, session, OnPunch)`. The callback `OnPunch(Segment segment, Vector3 origin, Vector3 point, Vector3 direction)` receives the specific segment, glove center at swing start, point on the segment surface and unit direction of glove movement in world space. The coordinator maps `Segment` to the fighter and handles the impact.
3. Call `combat.Tick(ready)` once per frame after positioning the camera and updating both fighters’ segments. For this session it replaces `session.TickAfterView(ready)`, for example when following [`CourtyardRange.AfterView`](../../unity/Kvartal01/Assets/Kvartal/DemoRange/CourtyardRange.cs). `DuoCombat` makes the sole `TickAfterView` call. `D1Session.FixedUpdate` still owns the bullet step.
4. Set `ready` only on foot with input active. Call `Tick(false)` on the frame that enters pause and on vehicle entry. The original `NivaPilot.LateUpdate` returns early at `pauseMenu.BlocksInput(frame)` before `ViewReady`. Coordinators relying on this event must call `Tick(false)` in that branch or obtain an equivalent call from the pause owner. Include `health.IsDowned` in the readiness check if available. The reset owner handles B. In that branch call `combat.ResetDuo()` beside `session.ResetSession()` and disable input for that frame. E still enters and exits the Niva, C switches views and F guards only in the separate `-kvI13` duel scene.

### Layers and events

`Officer` segments already use layer 9 (`Kvartal.Hitbox`) with `SphereCollider.isTrigger = true`. Keep the normal courtyard PM mask `D2Encounter.BulletMask`, which includes layers `0, 8, 9, 10, 11` (`0xF01`). If copying `Bench.Pistol.ResetPistol`, its lab mask includes only `8, 9`. For the courtyard pass `D2Encounter.BulletMask` to add layers `0, 10, 11` and preserve bit `1 << 9`. Retain any existing session binding with the correct mask.

For bullets, set `onHit` on each `Segment` through the `shot` parameter when creating `Officer`. Bind the handler to the specific fighter. The standard path is `D1Session.BindGameplay` → `UnityBulletWorld` → `BulletSimulator` → `Segment.BulletHit` → `onHit`. Use `HitLanded` for diagnostics only. Triggering another reaction there would duplicate the event.

For F, consider only active spherical `Segment` targets on layer 9. Solid obstacles on layers 0, 8 and 10 block access. Sweep the glove sphere from its previous to its current extension point using `P7DuelSweep.ContactTime`, deriving both poses from the current frame’s camera. Choose the earliest visible contact. Obstacles win ties. Retraction produces no contact. Sample fighter spheres from current PhysX state after the pose update without separate interpolation of fighter motion between frames.

### First-person view

`assets/weapons/pistol/fp_pistol.glb` contains five `FPS_Pistol` clips, `Idle`, `Walk`, `Fire`, `Reload_easy` and `Reload_full`. `D1ModelSetup` uses `Idle`, `Fire` and `Reload_easy`. The `Male_Adult_01` FBX metadata configures `rb_m_idle_neutral_01` and `rb_m_walk_neutral`. None of the checked clips contains a punch. Use five parts per glove from `Bench.Hand` (FighterSkin geometry, StandingDuel #221) and `Bench.Duel` motion. The left glove moves from `(-0.18, -0.16, 0.34)` to `(0, -0.02, 0.86)` over 10 ticks of 1/60 s and retracts over 16 ticks. The right glove stays in its starting pose. This moves the gloves without a skeletal arm clip. The first F press creates them. They hide on completion, B, pause or vehicle entry.

## Checks without the coordinator’s build

Run from the repository root with .NET SDK 8.

```sh
dotnet run --project unity/Kvartal01/Assets/Kvartal/DemoPistol/Tests~/D1LoopCheck.csproj
dotnet run --project tools/unity-i13/duo-combat/DuoCombatCheck.csproj
```

In Unity 6000.3.30f1 run `DuoCombatContactTests` in EditMode via Test Runner or the command below. The fixture creates two standard `Segment` targets and a wall, feeds scripted input frames to the new module and checks actual Unity contact, glove position and cancellation. Fighter DLLs are unnecessary.

```sh
Unity -batchmode -nographics -projectPath "$PWD/unity/Kvartal01" \
  -runTests -testPlatform EditMode -testFilter Kvartal.I13.Tests.DuoCombatContactTests \
  -testResults "$PWD/duo-combat-editmode.xml" -logFile "$PWD/duo-combat-editmode.log"
```

### Combined courtyard checks

1. Start `Kvartal01.exe -kvDuo`. Shoot each fighter separately, then miss both. Expect exactly one bullet per click, one event for the correct fighter per hit and zero for a miss. Check right-button aim, recoil and R after firing.
2. Approach each fighter. Aim the left glove at the nearest accessible segment and press F. Expect one visible animation and one event. Repeat out of reach and with an obstacle between camera and segment. Expect zero events in both cases.
3. During a swing, press B or pause. Separately, enter the Niva with E. Confirm no unfinished strike counts. Exiting with F held must not start another swing. Release and press again, wait for the PM draw and repeat firing and R.
4. Launch standard CourtyardNiva and `-kvI13` separately and verify their original controls and firing.
