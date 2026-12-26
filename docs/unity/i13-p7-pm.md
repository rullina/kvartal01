# I-13 · PM controls

[Task #233](https://github.com/rullina/kvartal01/issues/233) · [Atlas Live](https://rullina.github.io/kvartal01/#development?team=work-i13-zvezda) · [base 2f5afcf](https://github.com/rullina/kvartal01/commit/2f5afcf122c81cd8ba0ade37b064d163acdf466e)

In scene 2, holding the right mouse button through a B reset slowed walking and camera rotation while D1 waited for a fresh press and showed aim off. After reset or scene entry the PM now waits for release. While the button stays held, movement and view use free-mode settings. A fresh press enables aiming and its settings. Filtering precedes recording free-play commands for replay.

## Control run

The standalone Courtyard Win64 Mono 6000.3.30f1 build from `76927f3` used a verified archive SHA-256 and ARSA and Open Delirium++ DLLs per the [I-13 method](i13-zvezda.md). Each variant had its own `Runs` directory under Wine 10.0 with Xvfb.

| Check | ARSA Standalone | Open Delirium++ LEAD |
|---|---|---|
| `-probe`, step 13 | 8 rounds, 0 shots. Prompt active before the step | Same |
| `-probe`, step 14 | Fresh press, aim on, 7/40, 1 active bullet | Same |
| Reset immediately after step 14 | Immediately and after 90 steps, 8/40, 0 bullets, shots or hits | Same |
| New shot and R | 7/40 and one new bullet, then 8/39 | Same |
| Audio sources with a clip | 3 after firing, 0 after B and waiting, 3 after firing again, 4 after R | Same |
| `-pairs` | Torso, arm and leg each score 25, burst 75, miss and obstacle 0 | Same |

`I13 INPUT` logs the early press as `drawing`, the fresh press as `fired` and a clean position and full magazine after reset. The audio source count reflects queued clips. Unity used emulated audio output under Wine.

`pairs.csv` (84 runs), `cars.csv` (24 trials) and `segments.csv` matched the base byte for byte. Both CSV checks passed, as did `guard`, `build_status.py --check` and `D1LoopCheck`.

### Free input under Wine

The `-p7PmInput` trace records raw input from both sources, command delta, player and camera positions, pre-shot yaw and pitch, recoil and PM state. Wine delivered movement through Legacy Input. An axis delta of ±1.8 produced ±2.52° rotation in free mode and ±1.8144° while aiming. Horizontal movement changed only yaw and vertical movement only pitch. The script compares the angle with summed accepted deltas and camera direction. Camera and player positions stayed fixed in these probes, with zero recoil and shots.

On the corrected Win64 build both engines completed a circuit around the fighter after B. Checkpoint positions below are X/Z in meters.

| Engine | Start | A | W | D | S | A |
|---|---|---|---|---|---|---|
| ARSA | 0 / −5 | −2.088 / −5 | −2.088 / 1.786 | 3.654 / 1.786 | 3.654 / −5.058 | 0 / −5.058 |
| Open Delirium++ | 0 / −5 | −2.088 / −5 | −2.088 / 1.786 | 3.828 / 1.786 | 3.828 / −5 | −0.348 / −5 |

After reset with the right mouse button held, the base showed `hold=True` and `aim=False`. The fix keeps `hold=False` and `aim=False` until release. On the same X11 display and Wine profile, both engines increased walking speed from 2.15 to 3.48 m/s and rotation for a +1.8 input delta from 1.8144° to 2.52°. A fresh right click restores aim.

Replaying synthetic input requires a dedicated X11 display with a window manager and `xdotool`.

```sh
(cd "$WIN64" && wine Courtyard.exe -kvI13 -p7PmInput -logFile pm-input.log) &
# Once the menu appears
window=$(xdotool search --onlyvisible --name '^Kvartal01$' | tail -1)
python3 tools/unity-i13/pm/check_input.py "$WIN64/pm-input.log" "$window"
```

### Commands from the rullina/kvartal01 root

Follow the [I-13 method](i13-zvezda.md) to prepare a standalone Win64 copy with `native.py`, `pack.py` and `compile.py`. Wine runs require graphics output.

```sh
(cd "$WIN64" && wine Courtyard.exe -kvI13 -probe -logFile probe.log)
(cd "$WIN64" && wine Courtyard.exe -kvI13 -pairs -logFile pairs.log)
(cd "$WIN64" && wine Courtyard.exe -kvI13 -carStudy -logFile carStudy.log)
RUNS="$WIN64/Runs"
python3 tools/unity-i13/check.py "$RUNS/pairs.csv"
python3 tools/unity-i13/check_cars.py "$RUNS"
python3 tools/unity-ci/check_repo.py guard
python3 tools/unity-status/build_status.py --check
dotnet run --project unity/Kvartal01/Assets/Kvartal/DemoPistol/Tests~/D1LoopCheck.csproj
```

## Manual Windows checks

| Check | ARSA Standalone | Open Delirium++ LEAD |
|---|---|---|
| WASD and both mouse axes in free mode and with the right button held | Untested | Untested |
| Visibility of **Drawing PM** (“Достаю ПМ”), aim and reload | Untested | Untested |
| Listen for shots, reloads and any delayed sound after B | Untested | Untested |

In scene 2, start with a clean B reset, walk around the fighter and move the mouse along each axis separately. Repeat with the right button held. Hold it through B, take a step, move the mouse, release and press again. Once ready, fire and immediately reset with B. Wait until ready, fire again and reload with R. Switch engines with Tab. Record shot and reload sounds separately and note whether any late sound followed B.
