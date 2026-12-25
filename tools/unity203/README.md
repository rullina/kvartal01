# Kvartal 01 · Room 203

[Original school](https://github.com/rullina/kvartal01/tree/9ecc86c7140791e254ae2bcfbd655150d6579f03) · [Format 1](FORMAT.md) · [Measurements](RESULTS.md)

**For the route from the menu through the courtyard and stairs, run `RunRoute.cmd` and follow the [controls and checks](ROUTE.md).** The following test covers the classroom separately.

The slice includes the classroom and three meters of corridor outside the door. The branch started from rullina/kvartal01 main with rules read at 00f7145. Export, Jolt checks and screenshots use a separate worktree at 9ecc86c. Shared game files stayed unchanged.

## Run on Windows

1. On branch `unity/room203`, open `tools\unity203`. Use activated Unity 6.3 LTS with Windows x64 Mono support and graphics output. The project targets `6000.3.30f1`. Close this project in the Editor.
2. Run `Run203.cmd`. It stages scene data and both cameras from `reference`, checks the SHA-256 hashes of three PNGs from `assets/satire`, then builds and tests. Local differences stop the script. Save modified files outside `StreamingAssets/203` and retry. The PC needs neither Godot nor Python.
3. Open `tests.txt` in `Run-<date-time>`. Compare `room_203.png` and `room_203_overview.png` with their namesakes in `reference`. The overview should show the map left of the door. In `room_203_board.png`, check that the text fits the board and the portraits remain visible. The room_203_curtain.png shot uses the capsule position near the window after it reaches the south wall. Test the passage manually in `Room203.exe`. Find available logs and frames in `results.zip`. On failure, start with `editor.log` or `player.log`. An EXE alone cannot establish success.

Supply -Editor for a nonstandard Editor path. If Windows PowerShell blocks launch from CMD, run the script in your current PowerShell session.

```powershell
.\Run203.ps1 -Editor 'D:\Unity\Editors\6000.3.30f1\Editor\Unity.exe'
```

Use `.\Run203.ps1 -CheckOnly` to verify inputs without launching Unity. Otherwise the script starts the Editor with `-batchmode -buildTarget Win64 -executeMethod Build203.Run`, then runs the built Player with `--verify203`. It omits `-nographics` and exits with a nonzero code on error. Each run creates a fresh build and results directory. Reimport replaces the generated scene and resources in `Unity/Assets/Generated203`. For manual import, select **Kvartal → Import 203** in the Editor. Find the scene at `Assets/Generated203/Room203.unity`.

### Controls and checks

- Move the capsule with WASD and the mouse. E toggles the door near the opening. Esc releases the mouse and left click recaptures it. The scene ends beyond the short corridor. Falling returns the player to the corridor.
- TS-01 checks meshes, boxes, opening edges, furniture counts, PNG loading and UV orientation. TS-02 captures four 1024×576 frames, checks projected landmarks and rejects blank images. Judge lighting similarity visually.
- TS-03 tests a 10 cm drop over 60 ticks. TS-04 checks the threshold, three straight round trips to Z=12.8 and a straight round trip to Z=7.2 without moving chairs. TS-05 requires contact with a specific obstacle and clearance of 0.29 ± 0.03 m.
- Movement logs use Godot’s Z sign. In Unity the corridor start is at Z=−5, the threshold at −6 and the room at −7.2.

## Verify data or transfer to a PC

From the rullina/kvartal01 root on `main`, check the saved data without either engine and package a small transfer archive. Extract the entire archive, keeping `assets` and `tools` in the same relative locations.

```sh
python3 tools/unity203/verify.py tools/unity203/reference
git archive -o ../Room203.zip HEAD tools/unity203 credits/school.md assets/satire/banner.png assets/satire/map.png assets/satire/portrait.png
```

## Re-export

The archive contains the [exporter and commands](https://github.com/rullina/kvartal01/blob/archive/godot/tools/unity203/README.md#повторить-экспорт). The verification command above suffices for the saved reference on main.

## Implementation

| File under Unity/Assets | Purpose |
|---|---|
| SliceData.cs, SliceImport.cs | Read and convert data, construct the scene and primitives, resolve texture references |
| Editor/Build203.cs | Save materials, meshes and scene, build Win64 |
| Room203.cs, ChairPush.cs | Controls, chair movement, tests and captures |
| Room.shader, Glass.shader | Approximate materials in the Built-in Render Pipeline |
