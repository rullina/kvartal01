# From the menu to Room 203

[rullina/kvartal01](https://github.com/rullina/kvartal01) · [Issue #7](https://github.com/rullina/kvartal01/issues/7) · [PR #9](https://github.com/rullina/kvartal01/pull/9) · Branch `unity/first-route`

The owner accepted the classroom and corridor on Win64. [PR #6](https://github.com/rullina/kvartal01/pull/6) merged into `main` at [`05f2f8a`](https://github.com/rullina/kvartal01/commit/05f2f8a9ff18ba42bdc2fac5c7ef134b60234c4f). The route reuses the [room data](reference/slice.json) and [furniture layout](Unity/Assets/Layout203.json). **Windows acceptance for the route remains open.** The project lives in `tools/unity203/Unity`. The [standalone classroom test](README.md) remains available. Work under `unity/` on main proceeds separately.

## Choose the interface language

Launch the built player with `KvartalRoute.exe --route-english` for English menus, objectives, checkpoint notices and errors. Omit the flag for Russian. Both modes use the same save, controls and settings. Signs and recordings keep their original language.

Check both modes with the same checkpoint. Confirm the title, settings, door prompt and waypoint distance fit. Resume at Block A and the main stairs. Check the room 203 completion message. For save failure tests, use a disposable verification directory. Leave personal saves alone.

## Walk the route

1. Choose **Новая игра** (New Game). After loading, ride 17 m in 6.4 s and wait for the trunk to open. Control passes to the player in the courtyard after 1.65 s.
2. To skip, press **Space**, **E** or **Enter**. The first press parks the car. After 0.9 s, press again to exit. The game discards early presses. Holding a key never counts as another press. Without a second press, the normal exit sequence runs.
3. Follow the ramp into Block A, go straight to the corridor and turn left. Turn toward the stairs immediately for the direct route. For the detour, continue to 103, enter, return to the corridor and walk back to the stairs.
4. Climb both flights, turning on the landing. Turn left on the second floor and enter 203. Look for “Маршрут пройден” (Route complete) past the threshold. You can keep walking around the room.

**Controls.** Use WASD and the mouse, Shift to run and E for the door under the crosshair. Esc opens pause and settings. Press B while walking or paused to retry from the last checkpoint. Menus support the mouse, arrows and Enter. Default FOV is 94° horizontal, about 62° vertical at 16:9. Adjust sensitivity, Y inversion, volume and pointer visibility in settings.

**Saving.** The route uses one local file, `kvartal-01-route.slot`, under `Application.persistentDataPath`, independent of Godot saves. The first checkpoint records the exit from the car. The second triggers on approach to the stairs after 103 or on the first flight on the direct route. Save position, view, entry into 103 and door states. Retry restores chairs to their original positions. From the menu, **Продолжить** (Continue) reads the file and gives immediate control on foot. A corrupt slot disables Continue. If writing fails, retry still works until the current game ends.

## Cloud checks

Run from the branch root. To regenerate the reference, follow the [archive instructions](https://github.com/rullina/kvartal01/blob/archive/godot/tools/unity203/ROUTE.md). The PhysX test requires Linux x86-64, .NET SDK 8, curl and sha256sum. First run downloads MagicPhysX 1.0.0 and its matching native library and checks SHA-256. Unity uses neither dependency.

```sh
python3 tools/unity203/verify.py tools/unity203/reference
pwsh -NoProfile -File tools/unity203/RunRoute.ps1 -CheckOnly
sh tools/unity203/route-check/check.sh
```

For an optional compilation check with Unity 6000.3.30f1 managed assemblies, set `UNITY_MANAGED` to `Editor/Data/Managed` or the directory containing extracted UnityEngine and UnityEditor modules.

```sh
bash tools/unity203/route-check/compile.sh "$UNITY_MANAGED"
```

### Results on 17 December 2026

Both rides ran with each walking route. The table shows horizontal distance from control handoff to the stop in 203. The Godot test reaches Z = 6.40 beyond the threshold and Z = 5.60 when entering 103. C# goes deeper, to Z = 7.24 and Z = 6.24 respectively. Reports use Godot’s Z sign.

| Ride | Route to stairs | Godot 4.6.2 | C# with PhysX 5 | PhysX steps | Capsule repositionings en route |
|---|---|---:|---:|---:|---:|
| Full | Direct | 47.418 m | 48.311 m | 1,269 | 0 |
| Full | Via 103 | 68.472 m | 70.641 m | 1,807 | 0 |
| Skipped | Direct | 47.418 m | 48.311 m | 1,269 | 0 |
| Skipped | Via 103 | 68.472 m | 70.641 m | 1,807 | 0 |

- The Godot test opened the menu, sent keyboard events, turned the player and checked the active camera and actual room name. After entering 203 it checked pause, B, return to menu and loading the stairs checkpoint. Maximum steps were 0.0582 m horizontally and 0.0305 m vertically.
- Linux tests exercised the C# classes shared by Unity and the test app (`RouteRun`, `RoutePlan`, `RouteSave`, `RouteWalk`) with the native PhysX 5 capsule controller. They used 164 route colliders, two car bodies and 350 obstacles from the 356 boxes in #6, excluding five posters and the open door. Chairs stayed fixed. Maximum steps were 0.0580 m horizontally and 0.0290 m vertically. No coordinate resets occurred before explicit retry.
- Movement and save tests checked 273 conditions, including early input at ticks 0 and 53, a second skip at 54, automatic exit at 99, freezing during the ride, parking and walking, retry, loading both checkpoints in a fresh session, returning from 203 to the courtyard, wall contact, file corruption and write failure. Stairs saves differed from the reference by less than 1 cm on both routes.
- Geometry from #6 and two camera projections passed with a maximum projection error of 0.106 pixels. All 32 input hashes passed. The Niva model contains 33 nodes, 46 surfaces and 74,933 triangles. Roslyn compiled three C# assemblies with Unity 6000.3.30f1 modules targeting .NET Standard 2.1.
- Input, Roslyn and PhysX checks passed again in a clean copy with a space in its path. Two PhysX runs produced byte-identical logs. Godot smoke (12) and regression (45) tests exited with code 0. Import produced no SCRIPT ERROR or Parse Error. The first import reported TGA files from FBX and a duplicate animation. Some tests logged ObjectDB, resources still in use and PagedAllocator on exit.
- `SliceImport.Create` imports the classroom with its layout, door leaf, materials, camera and movable chairs. Only `RouteScene` controls the route scene. Only this scene omits `Room203`, which resets the player after a fall. The slice reproduces the courtyard, corridors, 103 and stairs for traversal. It excludes the rest of the district, crowds, inventory, driving controls and the story after 203.

## Windows verification

The first run at `108041d` stopped with `Menu scene`. At `55fb3dd`, both scenes imported and the Win64 EXE built and launched. At `daca219`, RT-05 and the first direct run to 203 passed, including retry and loading the stair checkpoint. The 103 detour stopped when the player tried closing the door from within its swing.

To repeat, use activated Unity 6000.3.30f1 with Windows x64 Mono and graphics output. Close the project in the Editor and run from the branch root.

```powershell
powershell -NoProfile -File tools\unity203\RunRoute.ps1
```

For a custom Editor location add `-Editor 'path\to\Unity.exe'`. You can also start `tools\unity203\RunRoute.cmd`. The script verifies inputs, creates scenes, builds Win64 and launches the Player twice. Import overwrites `Unity/Assets/GeneratedRoute`. Source assets come from the worktree. Scenes, Player, test slot, logs and captures stay local. The script has no upload step.

After batchmode, check for `Imported first route` in `editor.log` and both scenes in `Assets/GeneratedRoute`. Open the project in the Editor and run **Kvartal → Import first route**. Open each saved scene separately. Inspect Hierarchy and **Window → Rendering → Lighting → Environment**.

| Scene | Only root | Lighting |
|---|---|---|
| `RouteMenu.unity` | `FirstRoute` with `RouteGame`, child `TitleView` containing the backdrop geometry and camera | `Evening.mat`, `Evening` sun, flat ambient light, fog off |
| `RoutePlay.unity` | `Block A` with `RouteScene` | `Overcast.mat`, `Morning` sun, three-color ambient light, linear fog |

Build scenes in order, `RouteMenu` first and `RoutePlay` second.

| Check | Expected behavior |
|---|---|
| RT-01…05 | Main menu, loading, both ride variants, delay and handoff to player camera |
| RT-06…07 | Pause in three phases and four uninterrupted walks using the real CharacterController |
| RT-08…11 | Retry, exit to menu, read both checkpoints, open and close both doors and walk from the courtyard checkpoint to 203 |
| RT-12 | A second Player process reads the test stair slot, reaches 203 and descends to the courtyard. |

In the new `tools/unity203/Run-Route-*` directory inspect `editor.log`, `player.log`, `cold.log`, reports `route.txt` and `cold.txt` and 13 local frames. Require both a zero exit code and confirmation of individual scenarios. Tests use the same menu and movement commands with a separate `verify-route.slot` file.

Check the three lines before the RT-05 result in `route.txt`. Expect `eye` at 1.59 m above the feet. The `lid` line reports local trunk lid orientation and angular deviation from the 100.554° open pose. The engine audio source on the `engine` line should report `isPlaying=False`.

In RT-10 the automated player approaches door 103 from the corridor and stops at `outside103` (X=1.50 m, Z=3.35 m in route coordinates). From there it aims at the door leaf, closes and reopens it, then walks into the room at normal speed. Check Unity coordinates, direction, movement and door layer on the `Door 103 after close/open` lines. Expect `direction=0 moving=False layer=0` when closed and a nonzero direction with `moving=False layer=9` when open.

For manual verification, run `KvartalRoute.exe` without flags. Check mouse and keyboard input, holding skip, Alt+Tab, pause, both flights and the landing turn, openings and chairs, B retry and **Продолжить** after closing and restarting the game. Assess Cyrillic and sign legibility, lighting, seams, engine and footstep sounds through headphones and FPS on a real GPU. The standalone Win64 results from #6 apply only to the classroom.
