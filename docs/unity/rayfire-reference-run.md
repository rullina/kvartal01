# Repeat the RayFire wall acceptance run on a PC

The `unity/rayfire-car-repro` branch in [rullina/kvartal01](https://github.com/rullina/kvartal01) builds the test setup at the exact commit that passed Win64 acceptance, `b456f2dd31692b2a695a1b7cb01d1aae9fa448de`. That run used Windows 11, an RTX 3060 and Direct3D 11. See the [record in #109](https://github.com/rullina/kvartal01/issues/109#issuecomment-7839241515), [log](https://github.com/rullina/kvartal01/blob/ddca20f4dc05a673ebcad56287d294cdfc8ad63d/docs/unity/evidence/i07-rayfire-win64-b456f2d/runs.log) and [report in #128](https://github.com/rullina/kvartal01/pull/128).

## Build and run the automated drive

Use Windows x64 with an active graphical session, Git, Windows PowerShell, activated Unity 6000.3.30f1 with Windows Build Support (Mono), and a local RayFire 2 v2.13 `.unitypackage` (Asset Store #342492). Allow space for a worktree and the Unity cache. Run this command from the branch root.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\unity-project\Test-RayFireReference.ps1 -RayFire "D:\Packages\RayFire.2.v2.13.14.Sep.2026.unitypackage"
```

Without `-RayFire` the script searches the Unity Asset Store cache and Downloads. If multiple versions are installed, specify the 2.13 file explicitly. For an editor outside the standard Hub directory, pass `-Editor "D:\Unity\6000.3.30f1\Editor\Unity.exe"`.

The script creates a fresh `builds/rf-*` worktree at the pinned SHA, runs `First-Run.ps1 -CarDemo` and then `Test-CarPlayer.ps1`. Unity first runs `-importPackage` in `unity/Kvartal01.RayFireSpike` inside that worktree. The courtyard build uses the main `unity/Kvartal01` project and `FirstRun-Unity.cmd` without RayFire arguments.

Find `unity-import-package.log` and `unity-build.log` in `builds/rf-*/unity/Kvartal01.RayFireSpike/Logs/car-*/rayfire/`. Check the full SHA in `rayfire-car.txt` beside the EXE. The drive writes `runs.log`, `player.log` and eight PNGs under `builds/rf-*/unity/Kvartal01.RayFireSpike/Build/RayFireCar/check-*`. Save the logs and frames you need before removing the worktree.

## Compare with the Win64 reference

- The light contact at 2.00 m/s leaves the wall intact (`run=1 check=light_ok`). Four hard impacts produce physical debris. Expect three `reset` lines and `run=4 check=passed`.
- Inspect the PNGs for visible debris after every hard impact and an intact wall at the start of runs 2–4.
- Verify Unity 6000.3.30f1, RayFire 2.13 and SHA `b456f2d…` in the Player log.
