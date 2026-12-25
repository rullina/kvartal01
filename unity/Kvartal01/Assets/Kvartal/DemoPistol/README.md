# D1 · PM, isolated range and gameplay

Input `610c445122d4c872122ee41a1b73efd75d447bba` (#144). Initial target main `2caee74f9fd645c3d754fa27bd94f9633ff8b0b5`. Checked #132 session design without merging its branch. Shared courtyard and builder unchanged. Separate range has only a target. Gameplay requires explicit binding with module 04. 06 owns the route.

## Start

Use a full checkout, Unity **6000.3.30f1**, URP 17.3.0, Input System 1.14.2, glTFast 6.16.0. Open `unity/Kvartal01` in Editor and choose **Kvartal → D1 → Open neutral range → Play**. Hold right mouse to aim. Left-click fires once per press. R starts reload. A/D switch between two range directions, Tab toggles hands, F5 fully resets the range. No HUD.

The menu extracts game models from the working tree (see [model credits](../../../../../credits/weapons.md) and [PM credits](../../../../../credits/yarik.md)). Imported copies, materials and hands prefab go to local `Assets/Kvartal/DemoPistol/LocalArt`, scene and target prefab to `Assets/Kvartal/DemoPistol/Generated/{NeutralRange.unity,PracticePlate.prefab}`. Never commit, publish or hand-edit these outputs. Source GLBs and shared files stay unchanged.

For another gameplay scene prepare models via **Kvartal → Проверки → D1: подготовить модели** in Editor. Assign generated `LocalArt/D1ViewArt.prefab` to `artPrefab` on `D1View` on the same object as `D1Session`. The prefab sits outside `Resources`. Its presence alone cannot include it in other builds. Migration preserves the GUID of an old local prefab from `Resources`. Close any old generated range and reopen via D1 menu. Prefab hides original XD and places a separate model over the hands. Importer owns all art node name bindings. Code generates range markers and basic audio feedback. Normal scenes require their regular audio service.

## Gameplay integration for 06

In [rullina/kvartal01](https://github.com/rullina/kvartal01) use current DemoPistol from #150. Take only DemoReactions and its metadata from [#157 at 9fa4ebc](https://github.com/rullina/kvartal01/tree/9fa4ebc62aeb7e16ca494ec8bfee56b99c01c305/unity/Kvartal01/Assets/Kvartal/DemoReactions) since #157 history contains an early D1. Integrator assembly references `Kvartal.DemoPistol`, `Kvartal.DemoReactions`, `Kvartal.Core.Ballistics` and `Kvartal.Contracts`. D1 itself has no dependency on 04.

Choose mode at first bind. Keep `Bind(camera, root, mask)` for the range. For the shared scene call `BindGameplay` immediately. Rebinding requires the same mode and health instance. To switch modes use another session so in-flight bullets and subscriptions cannot leak into gameplay. Vehicle entry and exit preserve binding mode.

```csharp
// Once at setup. playerRoot contains all player colliders.
// feet is the foot position. Reuse the owner's existing PlayerHealth if present.
var health = new PlayerHealth { Position = UnityAxes.ToCore(feet.position) };
var sim = session.BindGameplay(existingCamera, playerRoot, D2Encounter.BulletMask, health);

// playerHitbox is a separate player collider on layer 11 under playerRoot.
// Any existing IBulletTarget must forward contact to the same health.
var handler = playerHitbox.GetComponentInParent<IBulletTarget>();
if (handler == null) handler = playerHitbox.gameObject.AddComponent<D2HealthReceiver>();
if (handler is D2HealthReceiver receiver) receiver.Health = health;

// yard needs direct children SwatStart, Cover and Pane.
// First Install stores dependencies. Repeated calls return the existing object.
var encounter = D2Encounter.Install(yard, existingCamera.transform, sim, health);

// On each vehicle exit
encounter.AfterExit();

// Movement owner updates feet and stance before the physics step.
health.Position = UnityAxes.ToCore(feet.position);
health.Crouch = crouch01;
health.Prone = prone01;

// Once at each frame end after camera setup, including while driving
session.TickAfterView(onFoot && !paused);

// On full reset, between physics steps, before next exit
session.ResetSession();
target.ClearMarks(); // for each existing D1Target
health.Revive();
encounter.ResetEncounter();
```

- Mask 04 includes 0, 8, 9, 10, 11 and excludes shards on 12. Keep the opening to the glass clear. Player bullets exclude descendants of `playerRoot`. Return fire from `police` must see the receiver. World sight blockers use 0, 8 or 10.
- Gameplay keeps the original `UnityBulletCollider`. The nearest `IBulletTarget` in the hierarchy handles 25 game units with zone adjustment. `D1Target` retains 75 of 100. `true` suppresses generic `SurfaceImpact`. Never call `BulletHit` from `HitLanded`, a post-contact notification.
- Only `D1Session.FixedUpdate` advances the shared simulator. SWAT adds its own reply. Never add `BulletSystem` or manually call `Step` or `Officer.Tick`. On `IsDowned` the session blocks input and 04 excludes the player as a target.
- Hearing in 04 already subscribes to `sim.Discharged`. PM uses source `rifle` and one `Services.Sfx.Shot(..., "pistol")` for audio. Never also publish `GameEvents.ShotFired`, attach `BallisticsService` to this simulator or separately call `HearShot`. On reset the owner restores position and stance and removes its temporary subscriptions.
- For integration use `D1D2GameplayTests.TwoPassesWithSharedSession` from temporary branch [unity/check-03-04-ad81002-9fa4ebc](https://github.com/rullina/kvartal01/tree/unity/check-03-04-ad81002-9fa4ebc). Only that branch's 03 test assembly references 04. Run 03 tests from that branch root without building Player.

```sh
"$UNITY" -batchmode -projectPath "$PWD/unity/Kvartal01" -runTests -testPlatform EditMode \
  -testFilter 'Kvartal.DemoPistol.Editor.Tests' -testResults "$PWD/d1-d2.xml" -logFile "$PWD/d1-d2.log"
```

## Camera and controls

1. Keep one persistent `D1Session` on a separate object. Leave its component enabled across mode changes. Bind the selected mode after NivaPilot setup. Avoid extra camera, movement component, BulletSystem or second physics pass. Reference `Kvartal.DemoPistol` from the integrator assembly if needed.
2. Camera owner calls `session.TickAfterView(onFoot && !paused)` after setting camera position and orientation in every mode. NivaPilot has several LateUpdate early exits. Place a common call after **every** mode selection, including driving. Before moving the camera next frame apply `CameraKick` to the owner's stored offset/angle. Rotating Transform alone is **insufficient**. `v.x` is degrees about local X and `v.y` about Y. See range for decay.
3. Seating/pause pass false. D1 removes its FOV correction while preserving any new camera-owner FOV, hides hands, cancels reload and preserves remaining ammunition. Require a new press on exit. Full reset calls `session.ResetSession()` and `ClearMarks()` on scene-owned D1Targets. Never recreate the session on entry.

## Isolated range with Bind

Range target uses Default layer (0), mask `1 << 0`, `Practice plate` with BoxCollider, D1Target and D1Surface. D1Target may sit on the collider parent. Single material surfaces without D1Target use SurfaceImpact. Pass `D1Surface.kind = "wood"` for wood, `"metal"` for metal, `"concrete"` for concrete. D1 advances simulation once per FixedUpdate. UnityBulletWorld handles each segment without an extra input ray. Initial overlap check blocks launching inside another collider. Marked observer colliders must sit under the supplied root.

`HitLanded(BulletHitInfo)` reports the contact decision. Never invoke the target twice. `info.Position` and `info.Normal` use core axes. Convert with `UnityAxes.ToUnity` (e.g. (1, 2, −3) → (1, 2, 3)). Diagnostics include `D1Target.Hits`, `HitLandedCount` and `SegmentCount`. `DiagnosticTrace=true` enables segment coordinates hidden in normal mode. Existing gameplay rules use `rifle`, sound uses `pistol`. D1 applies 25 abstract HP only to an inanimate `D1Target` starting at 100 HP. No real damage model. External `IBulletTarget` receive no calls. Other objects show surface effects. In tests a separate visual token with 0 HP leaves plate state unchanged. Material color and sound are selected once per contact. This mode tests isolation from external targets.

## Reproduce

Run from repository root with UNITY set to full Editor path. No build upload.

```sh
dotnet run --project unity/Kvartal01/Assets/Kvartal/DemoPistol/Tests~/D1LoopCheck.csproj
"$UNITY" -batchmode -projectPath "$PWD/unity/Kvartal01" -executeMethod Kvartal.DemoPistol.Editor.D1BenchMenu.RunAcceptance -logFile "$PWD/d1-editor.log"
# Play Mode owns acceptance. Omit -quit for this command.
"$UNITY" -batchmode -quit -buildTarget StandaloneWindows64 -projectPath "$PWD/unity/Kvartal01" -executeMethod Kvartal.DemoPistol.Editor.D1BenchMenu.BuildLocalWindows -logFile "$PWD/d1-build.log"
```

On Windows launch the local isolated Player.

```powershell
# Start from a fresh checkout at the required SHA, without reusing Build/D1Range.
$exe = (Resolve-Path '.\unity\Kvartal01\Build\D1Range\D1Range.exe').Path
$dir = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid().ToString()))
$log = Join-Path $dir.FullName 'd1-player.log'
$p = Start-Process -FilePath $exe -WorkingDirectory $dir.FullName -ArgumentList ('-d1Check -d1Capture -logFile "' + $log + '"') -PassThru
if (-not $p.WaitForExit(150000)) { Stop-Process -Id $p.Id; throw 'D1 timed out' }
if ($p.ExitCode -ne 0 -or -not (Test-Path $log) -or -not (Select-String -Path $log -Pattern '^KV-D1 PASS$' -Quiet)) { throw "D1 not accepted: $log" }
```

The script queues virtual mouse/keyboard events in Input System without calling target methods. Checks include 8/40, mode switch/new press, miss, hit, nearest blocker, camera-adjacent obstruction, multiple steps, consumption/empty magazine/R, plate HP for hit, miss, both blockers, separate zero contact and full reset, plus preservation of the camera owner's new FOV. Success requires `KV-D1 PASS`. EditMode includes `D1RangeTest.InputThroughCollider`. Physical devices remain untested.

For local review use **Kvartal → D1 → Play acceptance and capture**. Hands, aiming, contact and reload PNGs and reload sequence go to `unity/Kvartal01/BenchOut/D1Evidence/`, or D1Evidence beside the EXE for standalone Player. Each run gets a new subdirectory listed in KV-D1 LOCAL EVIDENCE. Check silhouette clarity, hand placement, hidden XD, near-plane clearance, part motion, magazine swap and camera direction/return. Keep frames and recordings private. `shot-*.png` and `reload-*.png` use actual timestamps. From the frames directory run `ffmpeg -f concat -safe 1 -i shot.ffconcat -fps_mode vfr -c:v libx264 -pix_fmt yuv420p shot.mp4`. Replace shot with reload for the reload sequence. Batch PNGs stay only in a temporary run directory. Log records checksum and changed pixel count with hands and model hidden separately. Never log or publish full PNGs. Review composition and listen separately. Project Input Settings remain unchanged. Virtual devices use a temporary settings copy only on the range.

**Local video only.** D1 batch checks save `shot.mkv` and `reload.mkv` (silent MJPEG, 16 frames each with real timestamps). Windowed Player/Editor save sequences. **Kvartal → D1 → Encode local evidence (no upload)** encodes the selected folder. Verification reopens each MKV, checks timecodes and resolution and decodes all 16 frames. If /usr/bin/ffprobe is installed, cross-check duration and frame count. Report numbers and SHA only. See [CREDITS.txt](CREDITS.txt) for terms and authors.

**Editor isolation.** Play acceptance and builder use temporary additive scenes, preserving open user scenes. D1 temporarily selects its own start scene for the probe and restores the previous one. Acceptance menu exits Play automatically on PASS/FAIL. Success, failure and disable release added devices and input settings. Manual **Open neutral range → Play** creates no virtual devices.

If Untitled is open Unity prompts to save before starting. Cancel leaves scenes intact. Batch may name only a clean start scene under temporary Generated. Never save a user's dirty Untitled.
