# Godot ↔ Unity parity harness (U-03)

See [rullina/kvartal01](https://github.com/rullina/kvartal01), U-03 in `docs/unity/parity-table.md` and the [test map](../../docs/unity/test-map.md).

## Tools and recorded checks

| File | Purpose | Evidence |
|---|---|---|
| `points.json` | 17 camera points collected manually from `tests/shots/*.gd`. Includes pose, `yaw`/`pitch`, `look_at`, FOV, `k`, `settle` and `prep`. Resolve the missing `roof_night` position from `RoofSpawn`. Treat the `fire_203_collapse` target as a placeholder until `prep` runs. | `check_parity.py` checks IDs and membership. |
| `export_points.sh`, `.gd`, `.tscn` in the archive | Export Godot poses headlessly to `points.exported.json`. With `--with-prep`, run each setup in order before reading poses. | Godot 4.6.2 on Linux |
| `check_parity.py` | Compare `test-map.md` and `points.json` with `tests/reference/parity.json`. | See export results below. |
| `compare.py`, `test_compare.py` | Use ImageMagick to produce Godot, Unity and difference panels in `*_pair.jpg`, changed-pixel fraction, brightness, load and PR text in `comment.md`. | Three synthetic frame tests passed. |
| `Run-Parity.ps1` | Prepare Godot frames, build and launch the Unity runner, then compare on Windows. | Point selection tested in PowerShell 7 on Linux with Editor and Player stubs. |
| `unity/Kvartal01/Assets/Kvartal/Parity/` | `Kvartal.Parity` Player runner, JSON models, camera math, `IParityHooks`, Editor build and EditMode tests | JSON models and poses checked with repository Unity stubs. |

## Points and coordinate conversion

Use the units and axes of format 1 in `tools/unity203/FORMAT.md` (PR #9). Apply `S = diag(1, 1, −1)` to get `(x, y, −z)`. FOV is vertical.

- `player` places the feet at `pos`, raises the camera by `eye_height = 1.59` and uses `Quaternion.Euler(−pitch°, −yaw°, 0)`. At 1024×576, `Settings.vertical_fov` gives 62.1974° with the standard settings.
- `free` puts the camera at `pos` with `LookRotation(S·(look_at − pos))`. Default FOV is 70°.
- Use `[]`, `0.0` or `{}` for empty JSON values. Unity’s `JsonUtility` handles `null` poorly.
- `sky.set_time(k)` freezes the sky at time of day `k` for capture.

Both export modes retain `prep.id` and `prep.note` from `points.json` by point ID. Unity passes them to `IParityHooks.Prep` and lists any missing preparation in `metrics.json`. The `prep_resolved` flag indicates that Godot ran setup during pose export. The export stores the engine version in `godot_version` and player camera parameters at the JSON root.

## Export with Godot 4.6.2

On `main`, run `python3 tools/unity-parity/check_parity.py` against saved data. Run the entire block below in the [separate archive checkout](../../tests/reference/README.md).

```sh
godot --headless --path . --import
mkdir -p tools/unity-parity/out
sh tools/unity-parity/export_points.sh tools/unity-parity/out/plain.json
sh tools/unity-parity/export_points.sh --with-prep
sh tools/unity-parity/export_points.sh tools/unity-parity/out/prep-repeat.json --with-prep
cmp tools/unity-parity/points.exported.json tools/unity-parity/out/prep-repeat.json
python3 tools/unity-parity/check_parity.py --points tools/unity-parity/out/plain.json
python3 tools/unity-parity/check_parity.py --points tools/unity-parity/points.exported.json
```

Without a filename, export writes `tools/unity-parity/points.exported.json`. Both modes read `roof_night` from `RoofSpawn`. For `fire_203_collapse`, use `--with-prep` to aim at the center of the hole in the floor. Plain export keeps the original target from `tests/shots/zz_school_fire.gd`.

At `108041d`, Godot 4.6.2 on Linux produced 17 points and nine `prep` entries per file. `check_parity.py --points` confirmed the point set and 54 mapped cases, including 15 smoke cases. Two `--with-prep` exports produced byte-identical JSON.

| Point | Godot `pos` | Orientation and vertical FOV |
|---|---|---|
| `room_203` | `(-5.28, 4.43, 9.04)` | `yaw=0.65`, `pitch=0.055`, 62.1974° |
| `corridor_night` | `(-20, 4.4, 4)` | `yaw=-1.5708`, `pitch=0`, 62.1974° |
| `yard_morning` | `(30, 3.2, 31)` | `look_at=(-5, 4, 14)`, 70°, `k=1` |
| `roof_night` | `(-18.5, 8.853, -4.5)` | `RoofSpawn` + 0.05 m along Y, `yaw=1.5708`, `pitch=-0.05`, 62.1974° |
| `fire_203_collapse` | `(-6.9, 6, 7.2)` | `look_at=(-2.4, 4.4, 11.9871)` after prep, 75°. Original target `(-2.4, 4.4, 9.8)` |

The C# stub runner processed both files and passed all nine IDs and descriptions to `IParityHooks.Prep`. `compare.py` read the export and paired synthetic PNGs in export order.

## Compare frames in one command

Requires the U-00 Unity project and U-01 world.

```powershell
.\tools\unity-parity\Run-Parity.ps1 -GodotProject ..\kvartal01-godot  # room_203, corridor_night, yard_morning
.\tools\unity-parity\Run-Parity.ps1 -Only beams_night -GodotShots C:\path\to\CI-frames
```

`Run-Parity.ps1` supplies the same file to the runner and `compare.py`.

1. An explicit `-Points` takes priority. Stop if that file is missing.
2. Otherwise, use the adjacent `points.exported.json` if it has schema 1, unique IDs, valid camera poses and the required default `prep` data.
3. Warn and use `points.json` for an incompatible export. Use it directly if no export exists.

Find `comment.md` and `*_pair.jpg` (Godot, Unity, difference) in `parity-out\Run-<time>\report`. See `compare.py --help` for options and the threshold. Differences between engines are expected. Use the score to flag major lighting or viewpoint changes. A person decides from the images.

In `report.json`, use `row.get("status_en", row["status"])` for display. New reports include the same English result as the Markdown table. Older reports have only `status`. Keep using `status` for existing comparisons. A missing frame or size mismatch counts as unmatched. A value exactly at either limit passes if the other value also passes.

## Unity metrics

The runner writes the `tests/shots.gd` keys `ms`, `draws`, `prims` and `mem_mb` to `metrics.json`. `ProfilerRecorder` counters require a Development Build. The names “Draw Calls Count” and “Triangles Count” remain unverified. Exclude video memory because the engines measure it differently.

## Outside the original PR

- Unity batchmode smoke CI required U-00, a license in secrets and U-91.
- Unity Editor, Win64 build and launch, and visual comparison of real Godot and Unity frames remained untested. This stage used synthetic PNGs.
- Moving `IParityHooks` to `Kvartal.Contracts` depended on U-00. U-00 was responsible for `.meta` files for `Assets/Kvartal` and `Assets/`. This stage supplied only those for `Parity`.
