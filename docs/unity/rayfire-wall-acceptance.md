# Destructible wall acceptance · I-07 / #109

RayFire wall passed acceptance in rullina/kvartal01 on fresh Win64 build `b456f2dd31692b2a695a1b7cb01d1aae9fa448de`. The test body uses S1 lab scene and RayFire import. Built-in fracture `own` tested separately at `19912647dbee4e34e05dbf0d25c3e5c54bd3f7f1`. Only board and summary changed between SHAs. [Acceptance record in #109](https://github.com/rullina/kvartal01/issues/109#issuecomment-7839241515) · [Lab #111](https://github.com/rullina/kvartal01/pull/111) · [Drive #116](https://github.com/rullina/kvartal01/pull/116) · [Compare commits](https://github.com/rullina/kvartal01/compare/b456f2dd31692b2a695a1b7cb01d1aae9fa448de...19912647dbee4e34e05dbf0d25c3e5c54bd3f7f1)

## RayFire drive

### Fresh Windows build acceptance

18 December 2026, Windows 11, RTX 3060, Direct3D 11, PhysX 4.1.2. Fresh build from a separate checkout at `b456f2dd31692b2a695a1b7cb01d1aae9fa448de` using `FirstRun-Unity.cmd -CarDemo -Editor "<Unity 6000.3.30f1\Editor\Unity.exe>" -RayFire "<local RayFire 2.13.unitypackage>"`. Build log confirmed scene `RayFireCar.unity`, URP materials and `KVARTAL-BUILD: Succeeded`. SHA in `rayfire-car.txt` matched HEAD.

Automated drive ran from the same checkout.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\unity-project\Test-CarPlayer.ps1
```

Script exited 0. Light contact at 2.00 m/s preserved wall (`run=1 check=light_ok`). Four hard impacts at 14.30 / 16.80 / 16.80 / 16.80 m/s each produced 60 dynamic fragments. Log contains four frame pairs and three resets. Final result `run=4 check=passed`. Acceptance record reports starting frames of runs 2–4 confirmed wall restoration. Three frames from first impact and reset follow.

[Drive log](evidence/i07-rayfire-win64-b456f2d/runs.log) · [Before impact](evidence/i07-rayfire-win64-b456f2d/1-start.png) · [After impact](evidence/i07-rayfire-win64-b456f2d/1-impact.png) · [After first reset](evidence/i07-rayfire-win64-b456f2d/2-start.png)

### Previous checks

Manual run with `build_local=true` passed 26 tests and checked packaging in Windows PowerShell. Job `RayFireCar.exe` skipped because `LOCAL_MODE` was empty. Fresh Win64 acceptance passed later on PC. [Actions run](https://github.com/rullina/kvartal01/actions/runs/50212514460)

Win64 launch at `b604866` showed a black screen. Log recorded Unity 6000.3.30f1, D3D11 and PhysX initialization and normal exit before the RayFireCar scene startup line. Fresh build `b456f2d` with URP materials and RayFire 2.13 confirmed scene load, contacts and resets. [Run history in PR #116](https://github.com/rullina/kvartal01/pull/116)

### Replay the packaged reference

The owner confirmed that the wall broke in the working build. The source checkpoint is `b456f2dd31692b2a695a1b7cb01d1aae9fa448de`. To replay without a dedicated Windows runner, obtain the complete built `Build/RayFireCar` directory with `RayFireCar.exe`, `RayFireCar_Data`, libraries and `rayfire-car.txt`. GitHub hosts the source and launch scripts. See the [reference branch](https://github.com/rullina/kvartal01/tree/unity/rayfire-car-working-20261218) and [working drive confirmation](https://github.com/rullina/kvartal01/pull/116#issuecomment-7827356978).

Check the SHA in `rayfire-car.txt`. For a Debian cloud environment with Wine 10.0 and Xvfb, run this command from a copy of the build directory.

```sh
check_id=$(python3 -c 'import uuid; print(uuid.uuid4().hex)')
mkdir "check-$check_id"
LIBGL_ALWAYS_SOFTWARE=1 timeout 210s xvfb-run -a -s '-screen 0 1280x720x24' \
  /usr/lib/wine/wine64 ./RayFireCar.exe -kvCarCheck "$check_id" -force-d3d11 \
  -screen-fullscreen 0 -screen-width 1280 -screen-height 720 \
  -logFile "check-$check_id/player.log"
```

In `check-*/runs.log` verify the SHA, RayFire version, `run=1 check=light_ok`, four impact lines with nonzero body counts, three resets and `run=4 check=passed`. Check start and impact frames for a visible wall before contact and visible debris after hard impacts. Wine replay still requires the packaged build.

### Build from source on a PC

Switch to `unity/rayfire-car-repro` and run the command below from the repository root. It creates a fresh worktree at `b456f2d`, performs the standard `-CarDemo` import and build, then runs the automated drive. Use Windows x64 with an active graphical session, Git, Windows PowerShell, activated Unity 6000.3.30f1 with Windows Build Support (Mono) and a local RayFire 2 v2.13 `.unitypackage`. The original Linux environment lacked the package and editor. A fresh replay requires that PC setup. See the [branch instructions](https://github.com/rullina/kvartal01/blob/unity/rayfire-car-repro/docs/unity/rayfire-reference-run.md).

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\unity-project\Test-RayFireReference.ps1 -RayFire "D:\Packages\RayFire.2.v2.13.14.Sep.2026.unitypackage"
```

If you already have the EXE built at that SHA, run only the check from the pinned worktree root. It compares `rayfire-car.txt` with `HEAD`.

```bat
powershell -NoProfile -ExecutionPolicy Bypass -File tools\unity-project\Test-CarPlayer.ps1
```

Import and build logs are under `unity/Kvartal01.RayFireSpike/Logs/car-*/rayfire/` in that worktree. Find the replay results, `player.log` and frames in `unity/Kvartal01.RayFireSpike/Build/RayFireCar/check-*`. Compare start frames 2–4 and impact frames 1–4.

## Built-in Unity fracture

GameCI built Win64 from `1991264` in Unity 6000.3.30f1 with zero build errors or warnings. Player ran on Linux under Wine 10.0, D3D11, Mesa software rendering and Xvfb 960 × 540. `-kvSpikeData` data came from `unity/Kvartal01/Assets/Kvartal/School/Fracture/Data` at the same commit. [GameCI build](https://github.com/rullina/kvartal01/actions/runs/50212807080) · [Win64 archive](https://github.com/rullina/kvartal01/actions/runs/50212807080/artifacts/17190004337)

```sh
/usr/lib/wine/wine64 /bench/player/Kvartal01.exe \
  -force-d3d11 -screen-fullscreen 0 -screen-width 960 -screen-height 540 \
  -kvFractureSpike -kvSpikeProviders own -kvSpikeData 'Z:\bench\data' \
  -kvSpikeOut 'Z:\bench\results' -kvSpikeRun r2 \
  -logFile 'Z:\bench\results\player-r2.log'
```

PhysX 4.1.2 Player completed all scenarios three times (`r2`–`r4`). Body and fragment counts matched across runs. Excluded first run `r1` due to low disk space warning.

| `own` scenario | Initial bodies | Peak bodies | Final fragments | Median p95 frame time, ms |
|---|---:|---:|---:|---:|
| Wall impulse (`wall_blast`) | 0 | 29 | 29 | 35.61 |
| Wall repeated shots (`wall_shots`) | 0 | 1 | 1 | 34.35 |
| Window shot (`window_shot`) | 0 | 0 | 34 | 34.58 |

Window counts shard triangles with zero physics bodies. Frame times reflect software rendering in this environment. Rerun both providers in one environment for comparison with RayFire. [Player log](evidence/i07-own-1991264/own-player.log) · [Nine scenario runs](evidence/i07-own-1991264/own-results.json)

The same build captured frames with `-kvSpikeWatch -kvSpikeScenarios wall_blast -kvSpikeFrames 170`. Start and end show a pink platform and empty panel. Log recorded a `LegacyRuntime` font load error. `UnitySchoolWallBehaviour` stores cell geometry and colliders. `UnityDebrisManager` creates physics bodies without renderers. Visible debris acceptance remains open. [Scene start](evidence/i07-own-1991264/own-start.png) · [Scene end](evidence/i07-own-1991264/own-end.png)

## Lab code checks

Linux, .NET SDK 8.0.428, same SHA.

```sh
dotnet test 'unity/Kvartal01/Tests~/FractureSpike'
dotnet test 'unity/Kvartal01/Tests~/Destruction'
dotnet test 'unity/Kvartal01/Tests~/DestructionUnity'
dotnet run --project 'unity/Kvartal01/Tests~/Fracture'
```

Passed 26, 38 and 9 tests respectively, plus 525 `Fracture` checks. [Issue #109](https://github.com/rullina/kvartal01/issues/109)
