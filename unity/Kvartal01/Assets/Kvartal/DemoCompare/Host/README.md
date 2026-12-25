# DemoCompare · Test room

Flat Lab shows SpatialNeglect S.W.A.T. Operator and Rocketbox Male_Adult_01 in one room.
Both skins follow native positions and rotations of 17 ARSA body parts. Each dummy has its own native world for independent physics and reset. Selecting Open Delirium++ connects native LEAD to the same models, camera and lighting. The room displays the reason for any load failure.
See [model provenance](../../../../../../credits/demo-compare-models.md).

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

## Desktop launch

- In Unity 6000.3.30f1 select **Kvartal → DemoCompare → Открыть комнату** before Play Mode. This prepares the arms and weapon prefab from D1 sources in local Resources.
- To build standalone Win64 without changing EditorBuildSettings, select **Kvartal → DemoCompare → Собрать отдельный Win64** or invoke `Kvartal.DemoCompare.Host.Editor.RoomTools.BuildWin64` from the command line.
  Launch from the project directory with `Build\DemoCompare\Win64\Kvartal01.exe -kvDemoCompare`.
- Without the flag the lab creates no objects. `-kvDuo` and `-kvI13` take precedence. In a regular build without the dedicated scene, the flag only reports an error.
- Select ARSA or Open with the buttons. **Сброс** opens a new session with the same selection. The UI shows the reported SDK SHA and capabilities or the rejection reason. Without an adapter, the SHA remains unverified. The scene retains lights, walls and camera across switches. The camera returns to the same starting pose and 55° vertical FOV (A1/C1).

### Native modules

Build the bridge on the Unity host following [Bookish 316's instructions](../../../../../../tools/demo-compare/arsa/README.md).
For Linux Editor add `native/target/release` to `LD_LIBRARY_PATH` for the session. On Windows place the locally built `kv_dc_arsa.dll` in the Unity project's `Assets/Plugins/x86_64` and enable Windows x86_64 in plugin import settings. Keep binaries local.
For Open set `KV_DEMOCOMPARE_OPEN_LIBRARY` before launching Editor or Player.
See [Open version and hashes](../BackendOpen/OpenSdk.cs) and the [engine probe](../../../../../../tools/demo-compare/probe/Program.cs).

Play should show two dummies. `Tab` switches between camera and menu.
Move with `WASD` and look with the mouse. The crosshair stays centered.

- Select `1` and hold the left mouse button to grab the nearest part. Release the button or open the menu with `Tab` or `Esc` to let go.
- Select `2` and left-click for one native shove.
- `3` selects the first-person pistol, the default on entry. Left-click fires, right-click aims and `E` reloads. The screen shows ammunition.
- `F1` resets the operator and `F2` the civilian. `R` resets both dummies, camera and weapon.

Both backends simulate projectile flight after firing. Each tick tests the segment against the nearest room surface and both dummies' native parts. Front plate triangles compete with any body parts blocking them. A plate hit transfers impulse to the torso with sparks and a gear sound. An exposed hit starts the impulse at the natively confirmed part and produces dust and a duller sound. Wall and floor contacts leave dummies still. Each projectile processes one contact.

Start each trial with `R` and issue one shot. Capture hits on the center vest plate, exposed forearm and civilian alone, plus a shot through the gap. Check the bottom contact line and each dummy's stance and fall after independent grabs and shoves. Repeat after ARSA → Open → ARSA. Check import, first-person arms and weapon appearance and sound in Unity. ARSA requires a new local bridge exporting `kda_probe`, `kda_strike` and `kda_plate_impact`.

## Lead integration

`DemoCompareRoom.Bind` takes a factory responsible **only for the selected backend**. This composition point leaves the physics contract unchanged. Only after B1 and the real SDK initialize successfully may the factory return a `RoomLease` responsible for session and subscription cleanup and actual adapter metadata. On failure release partially acquired resources and report rejection. Never substitute the research reference SHA for the loaded SDK's SHA. Call on Unity's main thread.

Mount shared C1–C3 and D1/D2 under the supplied session root as one presentation layer for both engines. Accept queued events only when `Selection.Accepts(capturedGeneration)`. Never give a late callback the new generation. Follow the agreed B1 schema for command and event IDs, confirmation, native snapshots and E1. On switch invalidate the old session before Dispose, deactivate its root before deferred Destroy and then open the new backend. Cleanup failure blocks reopening. Never silently restore the old backend when the selected one is unavailable.

## Checks

From this directory with .NET 8, run both checks.

    dotnet run --project Tests~/Check.csproj -c Release
    dotnet build Tests~/UnityRuntimeCompile.csproj -c Release

The first uses two test resource owners without physics. The second compiles runtime scripts against the same limited UnityEngine 2021.3 subset as CompileCheck. **Unity 6 import remains separate.**

In EditMode Test Runner, `Kvartal.DemoCompare.Host.Tests.RoomEntryTests` enters Play Mode and opens the actual scene. It checks rejections, camera and light persistence, test owner changes and generation isolation. After integration verify separately on Windows. Launch without flags, with `-kvDuo` and then with `-kvDemoCompare`. Switch ARSA → Open → ARSA. Exercise two resets, one deliberately missing adapter and one late event. Compare real snapshots for the same input sequence. Verify visuals and sound directly alongside logs. Never publish DLLs or builds.

### Candidate compatibility regression (.NET only)

The test contains no separate B1, D1 or D2 source copies. Point `SourceRoot` at a working tree containing their Contracts, ActorState and AudioView directories. The tested combination was
B1 `fb99902fd78eff9e05699d178c06c6a9767074d2`,
D1 `c470da0d7291e82bbdf4c59171e72a274fe1adde`,
D2 `ac094fdd86c3c53f3d8be5f2678c5f8513ca9e61`.
Omit the extra parameter after assembling all components locally in one tree.

    dotnet run --project Tests~/Candidate/Candidate.csproj -c Release -p:SourceRoot=/path/to/DemoCompare

The 19 checks use actual source types and two **test** backends. They deliver one contact twice, confirm no effect on a miss or repeated command, and reject a late event via host generation and B1 epoch. A new session accepts the same ID. Identical commands produce different test snapshots. The test ID arrives separately because B1 reports no eventId, material, detachment or action confirmation. The example leaves E1 protocol open and enables nothing at runtime before B1 agreement.
