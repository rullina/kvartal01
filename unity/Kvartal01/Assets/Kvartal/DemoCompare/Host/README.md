# DemoCompare · Combat room

Flat Lab displays the SpatialNeglect S.W.A.T. Operator and Rocketbox Male_Adult_01. Each actor has an independent native world and reset. ARSA drives both skins from 17 native body part poses. Open Delirium++ uses native LEAD with the same models, camera and lighting. The menu reports loading errors. See [model sources](../../../../../../credits/demo-compare-models.md).

## Arena (default at start)

- Both engines at once: ARSA squad on screen left, Open Delirium++ on screen right, the courtyard Niva between them.
  Armored 110 kg, civilians 75 kg. One native world per fighter: fighters do not collide with each other.
- `Tab`: settings panel (squads, push and damage per surface, car, body physics per engine), saved to
  `demo-arena-settings.json` in `Application.persistentDataPath`. Body and squad changes rebuild the fighters.
- `F` drive, `F1`/`F2` stand ARSA/Open up, `R` rebuild. Menu buttons ARSA/Open still open the two-fighter room.
- Health is per fighter, down at 10, same rule on both engines. Car damage is applied once per contact by the room.
- Needs an ARSA bridge built from `tools/demo-compare/arsa/native` (the kit DLL lacks the settings exports; CI builds it)
  and the car prefab (`RoomTools.PrepareCar`, run by the open and build menus).
- Unattended check: `-kvRoomShots <dir> -kvRoomArena`.

## Run on PC

- For the cloud build, extract the whole ZIP and run `DemoCompare.exe`. CI uses `Kvartal.DemoCompare.Host.Editor.RoomTools.BuildRoomOnlyWin64`. The arena opens directly.
- In Unity 6000.3.30f1 select **Kvartal → DemoCompare → Open Room** before Play Mode. This prepares the arms and weapons prefab from local D1 resources and the arena car from the courtyard model.
- For a separate Win64 build use **Kvartal → DemoCompare → Build Standalone Win64** or `Kvartal.DemoCompare.Host.Editor.RoomTools.BuildWin64`. This leaves EditorBuildSettings intact. From the project directory run `Build\DemoCompare\Win64\Kvartal01.exe -kvDemoCompare`.
- In the multi-scene build the demo creates no objects without its flag. `-kvDuo` and `-kvI13` take priority. A build without the scene reports an error for the flag.
- Select ARSA or Open Delirium++ for the two-fighter room. Reset opens another session with the same backend. Check the reported SDK SHA, controls and any failure reason. An unbound adapter has an unverified SHA. Session changes preserve scene lights, walls and camera and restore the starting camera pose and 55° vertical FOV (A1/C1).

### Native dependencies

Follow the [ARSA bridge instructions](../../../../../../tools/demo-compare/arsa/README.md) on the Unity host. For Linux Editor add `native/target/release` to `LD_LIBRARY_PATH` at launch. On Windows place the local `kv_dc_arsa.dll` in `Assets/Plugins/x86_64` and enable Windows x86_64 in the plugin importer. Keep binaries local. For Open set `KV_DEMOCOMPARE_OPEN_LIBRARY` before starting Editor or Player. See [Open SDK revision and platform hashes](../BackendOpen/OpenSdk.cs) and the [engine probe](../../../../../../tools/demo-compare/probe/Program.cs).

## Two-fighter room controls

Expect two actors and a centered crosshair. Press Tab to toggle camera control and the menu. Move with WASD and look with the mouse.

- Press 1 and hold LMB to grab the nearest part. Release LMB or open the menu with Tab or Esc to let go.
- Press 2 and click LMB for one native shove.
- Press 3 for the default M1911, 4 for the AKX200 or 5 for the knife. Use LMB to act, RMB to aim and E to reload. The HUD shows ammo.
- F1 resets Tactical. F2 resets Civilian. R resets both actors, camera and weapons.

## Hit feedback

Both backends advance each projectile in tick segments. Test the nearest room surface and native parts of both actors. Check front plate triangles against occluding body parts. Each projectile resolves one contact. Plate hits transfer impulse to the torso and emit sparks and gear audio. Exposed hits apply impulse at the native hit part and play a muted impact. Staging [Volumetric Blood Fluids](../../../../../../credits/volumetric-blood-fluids.md) enables the Blood1 effect on exposed hits. Without the package the room uses procedural feedback. Floor and wall contacts leave actors stationary.

Reset with R before each single-shot check. Test the center of the vest plate, exposed forearm, Civilian alone and the gap between actors. Compare the contact readout, stance and falls after separate grabs and shoves. Repeat after ARSA → Open → ARSA. Check import, first-person arms, weapons and sound in Unity. The local ARSA bridge must export `kda_probe`, `kda_strike` and `kda_plate_impact`.

## Host integration

Pass `DemoCompareRoom.Bind` a factory for the selected backend only. Keep the physics contract unchanged. Return a `RoomLease` after successful B1 and SDK initialization. The lease owns session disposal, subscriptions and actual adapter metadata. Release partially acquired resources and report initialization failures. Report the loaded SDK hash. Never substitute a reference hash. Run on the Unity main thread.

Mount C1–C3 and D1/D2 under the session root. Share one presentation layer across engines. Accept queued events only when `Selection.Accepts(capturedGeneration)` succeeds. Late callbacks retain their original generation. Follow B1 for command and event IDs, confirmation, native snapshots and E1. Invalidate the old session before Dispose. Deactivate its root before deferred Destroy, then open the selected backend. Cleanup failure blocks reopening. Never silently revert to the previous engine.

## Verification

For the Win64 room checks, run `-kvRoomShots <dir> -kvRequireVbf` with ARSA, then add `-kvRoomOpen` for Open. Verify that exposed hits activate the KriptoFX mesh with a supported shader and plate hits leave it inactive. Run the separate arena check with `-kvRoomArena`. Use the staged package for these checks.

Run from this directory with .NET 8.

    dotnet run --project Tests~/Check.csproj -c Release
    dotnet build Tests~/UnityRuntimeCompile.csproj -c Release

The first check uses two test resource owners without physics. The second compiles runtime scripts against the UnityEngine 2021.3 subset used by CompileCheck. Verify Unity 6 import separately.

Run `Kvartal.DemoCompare.Host.Tests.RoomEntryTests` in the EditMode Test Runner. It enters Play Mode and opens the real scene to test failure handling, camera and light persistence, ownership changes and generation isolation. On Windows also test default startup, `-kvDuo` and `-kvDemoCompare`, switch ARSA → Open → ARSA, reset twice and test one missing adapter and a late event. Compare the same input sequence against real snapshots. Inspect visuals and listen to audio. Keep DLLs and builds private.

### Candidate compatibility regression (.NET only)

Set `SourceRoot` to the checkout containing Contracts, ActorState and AudioView. The test references the original B1, D1 and D2 sources. The recorded run used
B1 `fb99902fd78eff9e05699d178c06c6a9767074d2`,
D1 `c470da0d7291e82bbdf4c59171e72a274fe1adde`,
D2 `ac094fdd86c3c53f3d8be5f2678c5f8513ca9e61`.
Omit the property when all components share one source tree.

    dotnet run --project Tests~/Candidate/Candidate.csproj -c Release -p:SourceRoot=/path/to/DemoCompare

The 19 checks use those types and two test backends. They cover duplicate contact delivery, no effect on misses or repeated commands, stale event rejection by host generation and B1 epoch, ID reuse across sessions and different snapshots for identical input. Supply the test ID separately. B1 reports no eventId, material, detachment or Action confirmation. The example defines no E1 protocol and enables no runtime feature before B1 approval.
