# U-81 · Free-roam arrival and exit from the Niva

[rullina/kvartal01 #50](https://github.com/rullina/kvartal01/pull/50) ported the free-roam opening from [free_roam.gd](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/arrival/free_roam.gd) and [niva.gd](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/arrival/niva.gd). [#27](https://github.com/rullina/kvartal01/pull/27) covers the scripted `--rollcall` prologue. The separate pilot in [#9](https://github.com/rullina/kvartal01/pull/9) covers school geometry and physical traversal.

## Integration in the shared scene

See [Story/FreeRoam](../../unity/Kvartal01/Assets/Kvartal/Story/FreeRoam). The model uses meters, Godot axes and radians. The adapter mirrors Z and reverses the signs of X and Y angles. FOV is vertical. Only one component may advance the route clock.

1. Add `ArrivalView`. Assign two distinct cameras, the car root (nose toward Unity +Z) and body, trunk and wheel pivots with zero local rotation at rest. Apply mesh rotations to child nodes. Call `view.Bind(route, input, host)` once before starting. Pass `Chapter.Restoring` to `Route.Restoring` and connect `Route.Reached` to `Chapter.Checkpoint`.
2. For a new game, call `view.Begin()` after loading. Use `ArrivalStart.SkipDrive` or `ArrivalStart.DriveNiva` for technical starts. `IArrivalHost.BeginDrive` must disable player controls and the HUD, set daylight to k=0.11 and start the engine if requested. When `Flow.ShowHint` is true, get the key label from `Settings.KeyName(K.Space)`.
3. Before processing gameplay input, update the pause, loading and scene change flags in `RouteInput`. Pass E, Enter and Space events to `view.Flow.Key(settings.Code(physicalKey), pressed, echo)`. Consume the event if the result is true, even on an early second press. The first press parks the car. A fresh press can advance the sequence from 0.9 s after parking. Without input, the drive takes 6.4 s and the reveal lasts 1.65 s.
4. Update the same `RouteInput` instance with player and room sensor data in Godot coordinates. After the player gets out, `Driving` indicates whether they are back behind the wheel. Call `view.Flow.Tick(Time.deltaTime)` once per frame. It already calls `Route.Tick`. Stop calling it when another mode takes over. Create a fresh scene instance for each new start.
5. The host forwards `Motor` and `SetLights` to the car components. On `ParkAndInstallSeat`, install the chassis. If the engine was running, play the shutdown and trunk sounds. The chassis now controls car position. In `SpawnOnFoot`, synchronously reset velocity, set the player’s feet and view from the supplied Unity coordinates, enable controls and HUD, and issue the starting AK-74M and PM. In U-11, pass the jump button state to `BlockHeldJump`. After the host returns, U-10 captures the `yard` checkpoint. In DriveNiva mode, `RequestSeat` follows. The first nonempty room name while on foot triggers `BuildingHint`.
6. For retry or continue, call `view.Restore(point.Id)` from `IChapterWorld.Restore` and skip Begin. The host restores the chassis, player, room, HUD, inventory and control state from the slot. For `stairs`, the route already counts the building as entered. Do not repeat exit signals, reposition the player beside the car or write `yard` again.

## Checks from the repository root

The original sequence requires .NET SDK 8, Godot 4.6.2, Python 3 and timeout. Use the Godot archive for the historical scripts. For the last command, set UNITY_MANAGED to Editor/Data/Managed for version 6000.3.30f1. The second argument is optional. To compile EditMode tests, supply nunit.framework.dll from com.unity.ext.nunit 2.0.5.

```sh
T=unity/Kvartal01/Tests~/FreeRoam
dotnet run -c Release --project "$T"
godot --headless --path . --import
sh "$T/reference.sh"
git diff --exit-code -- "$T/drive.json" "$T/skip.json"
godot --headless --fixed-fps 30 -s res://tests/free_roam.gd -- --arrival --nomouse --noload --skip-check
sh tools/ci-smoke.sh
sh tools/regression.sh
bash "$T/compile.sh" "$UNITY_MANAGED" "$NUNIT_DLL"
```

- 389 C# checks passed, covering thresholds at 30, 60 and 120 Hz, rebinding, early input, pause, events and U-10 saves. Checks for both routes to the stairs used room data and coordinates. Physical traversal belongs to pilot #9.
- A repeat Godot export was byte-identical. Synchronous calls to the real script in a loaded scene with a separate temporary slot yielded 14 frames for the full drive and 7 for the skipped drive. Physics did not advance between samples. Position, angles, lights, view direction and FOV used a tolerance of 0.00001. R07 also passed in the normal Godot loop.
- Roslyn C# 9 with .NET Standard 2.1, Unity APIs and Unity NUnit compiled State, the model, the adapter and the tests. Two EditMode tests still needed an Editor run.

On base 05f2f8a, import, 13 quick checks and 48 full Godot checks passed. Exit logs sometimes reported ObjectDB, resources still in use and PagedAllocator. ballistics_vectors produced a Jolt warning. With failures=0, weapons_vectors logged Lambda capture (61) and material is null (28). Rerunning on clean base 05f2f8a produced the same counts.

## Windows acceptance

Connect the host, input and nodes in the shared scene. In Unity Test Runner, run EditMode → Kvartal.Story.FreeRoam.Tests. On Win64, check both cameras and ensure only one AudioListener is active. Verify stopping and sounds, lighting, lid and wheel rotation, early and allowed skips, no jump while holding Space, pause, both routes, and retry and continue from both yard and stairs. Separately assess visuals, headphone audio and GPU FPS. Cloud checks did not run Unity.
