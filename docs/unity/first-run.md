# First Unity run on Windows (U-00c)

In [rullina/kvartal01](https://github.com/rullina/kvartal01), `FirstRun-Unity.cmd` builds `unity/Kvartal01` for Win64 with Unity 6000.3.30f1 and URP 17.3. It includes every enabled scene in Build Settings. `Boot` starts first, followed in the list by `CharacterReactionDemo`. For `CourtyardNiva`, follow the [courtyard and Niva build guide](courtyard-niva-demo.md#build-and-verify). The playable route to room 203 has a [separate project and verification command](../../tools/unity203/ROUTE.md).

For setup, find [Unity editor commands](editor-menus.md) by action or exact path. For a playtest, search [English prompts and scene labels](game-text.csv). For prologue speech, use the [recording sheet](../../Yarik-32.md).

## Read game text in English

The main Unity project displays English prompts. Look up older labels by file and original text in the source column. The English column includes current labels and translations of historical examples. The same word can mean a fighter’s stance in `ReactionDemo.cs` and a ring post in `DuelStage.cs`. Use `RouteUI.cs` for the room 203 pilot, `Route.cs` for objectives, `NivaPilot.cs` for driving and `OfficerPanel.cs` for I-13.

List driving controls from the repository root in PowerShell. The current seated prompt includes **R** to put the car back on its wheels. The [older prompt](https://github.com/rullina/kvartal01/blob/74e1267b4f1ecb55369464dbc4f42e3721ad19a7/unity/Kvartal01/Assets/Kvartal/Vehicles/NivaPilot/NivaPilot.cs) omits **R**.

```powershell
Import-Csv docs/unity/game-text.csv | Where-Object file -eq 'NivaPilot.cs' | Select-Object en
```

The CSV documents labels. It does not control game language, recordings or timing. Preserve save keys and historical fixtures. Change scene paths together with their producers, lookups and tests. For example, `DuoYard.cs` finds objects by name and `Route.cs` recognizes both English and legacy stair labels.

When a label changes, add the new file and source pair. Retain the old row for earlier builds. Copy the exact source literal without enclosing quotes. For JSON, decode strings and write line breaks as `\n`. Preserve spaces at fragment boundaries, format expressions in braces, units and key bindings. Keep one row per file and source string.

## Run from the repository root

Install **6000.3.30f1** with Windows Build Support (Mono) through Unity Hub. Sign in and activate your license. Install .NET SDK 8 if you also want the logic tests.

```bat
git pull
FirstRun-Unity.cmd
```

You can also double-click the launcher. Choose a variant as needed.

| Command | Effect |
|---|---|
| `FirstRun-Unity.cmd -CheckOnly` | Check the environment and show the plan only. |
| `FirstRun-Unity.cmd -Bench` | Also compare URP and HDRP. See `render-bench.md`. |
| `FirstRun-Unity.cmd -Publish` | Also commit and push the report and Unity-generated project files to a new GitHub branch. |

To run without the wrapper, use `powershell -ExecutionPolicy Bypass -File tools\unity-project\First-Run.ps1 [options]`. Other options include `-Editor "path\Unity.exe"`, `-SkipDotnet`, `-SkipUnityTests`, `-SkipBuild`, `-BenchSeconds 60`, `-BenchRes 1920x1080,2560x1440` and `-BenchApis d3d12,d3d11`.

### RayFire 2

Close the editor if it has `unity/Kvartal01` open. To install the owner's package and check the import without building, run this example from the repository root with your local package path.

```bat
FirstRun-Unity.cmd -RayFirePackage "C:\path\to\RayFire.2.v2.13.14.Sep.2026.unitypackage" -SkipDotnet -SkipBuild
```

The script imports into `Assets/RayFire`, checks compilation and runs EditMode tests. See `unity-rayfire.log` in the local report directory. Git ignores `Assets/RayFire/` and `Assets/RayFire.meta`. **Use a separate checkout without local RayFire for `-Publish`.**

## Steps and outputs

| Step | Action | Output |
|---|---|---|
| 1 | Record system and version details. Locate the required `Unity.exe` via Hub, a second drive, `-Editor` or `UNITY_EDITOR`. | Report |
| 2 | Configure Git's `UnityYAMLMerge` driver for `.unity`, `.prefab` and `.asset` per `.gitattributes`. | `git config` |
| 3 | Run `dotnet test` or `dotnet run` for applicable projects under `unity/`. | `dotnet-*.log` |
| 4 | Resolve packages, compile and run `ProjectBootstrap.Run` in batch mode. Set up the URP asset in `Assets/Kvartal/Rendering`, Linear color, D3D12 then D3D11, Mono and frame timing. | `unity-import.log` |
| 5 | Run EditMode tests including `Kvartal.Parity.Tests`, `Kvartal.Bootstrap.Tests` and `Kvartal.Story.FreeRoam.Tests`. | `editmode-results.xml` |
| 6 | Build `unity\Kvartal01\Build\Win64\Kvartal01.exe` from the enabled scenes. | `unity-build.log` |
| 7 | With `-Bench`, copy the project per variant, generate scenes, build and run each Player and write `BENCH.md`. | `bench\` |
| 8 | Write `REPORT.md` under `unity\Kvartal01\Reports\first-run-<timestamp>\` and create the adjacent ZIP. | Local `Reports/`, ignored by Git |
| 9 | With `-Publish`, push reports under `docs/unity/reports/` and project changes including `.meta` files, `packages-lock.json` and URP assets. | GitHub branch `unity/first-run-<timestamp>` |

Independent steps continue after a failure. A failed project import skips dependent EditMode tests and the Win64 build. For compilation failures, check `REPORT.md` for `error CS…` lines. EditMode requires **exit code 0, readable result XML, at least one pass and zero failures**. If any step records `FAIL`, the script exits with code 1 after writing the report.

## Project layout

- `Packages/manifest.json` includes URP 17.3.0, Input System 1.14.2, Test Framework 1.6.0, uGUI 2.0.0, physics, cloth, particle and `screencapture` modules. Local packages `Kvartal.Story`, `Kvartal.Doors` and `Kvartal.SoundDsp` (`file:../../…`) share source with .NET tests. Each has `package.json` and an `.asmdef`. The 6.7 LTS benchmark awaits confirmed package versions.
- `unity/Directory.Build.props` sends .NET `obj` and `bin` output to `unity/.dotnet-obj`. Unity skips dot directories. Otherwise `obj/*.AssemblyInfo.cs` inside a local package breaks Unity compilation.
- `ProjectSettings/` holds the editor version, `TagManager.asset` and scene list. For `Kvartal.*` layers, add 7 to the Godot layer number as described in `docs/unity/layers.md`. Unity creates remaining settings on first open.
- `Kvartal.Bootstrap.PhysicsSetup` applies the collision matrix at startup regardless of the saved `DynamicsManager.asset`. Both `PhysicsSetup` and `Kvartal.Contracts.LayerMatrix` currently list the pairs.
- Assemblies include `Kvartal.Core.Ballistics` (engine references for `UnityBulletWorld.cs`) and `Kvartal.Weapons`. `Kvartal.Contracts` allows UnityEngine references for `Vector3` conversion in `UnityAxes.cs`. Conditional compilation excludes this code from pure logic tests.
- After adding files, run `python3 tools/unity-project/gen_meta.py`. It creates missing `.meta` files with stable GUIDs (MD5 of the path), preserves existing GUIDs and sets the Input System 1.14.2 importer for `.inputactions`.
- `Assets/Kvartal/Input/Kvartal.inputactions` uses physical keys such as `<Keyboard>/w`, including on a Russian keyboard layout. Menu rebinding (`Settings.Keys` via `ApplyBindingOverride`) remains unimplemented.
- Keep `Library`, `Temp`, `Reports`, `Build`, project-root `*.csproj` and other ignored files out of Git. Commit `packages-lock.json` once the first run creates it.

## Scope of the original checks

On Linux, Roslyn compiled the project against Unity 6000.3.30f1 managed libraries, Input System 1.14.2 and NUnit from com.unity.ext.nunit 2.0.5. Checks covered assembly references, manifests, Boot scene and settings YAML, GUID uniqueness and `.meta` coverage. PowerShell 7 with a simulated editor distinguished success, import failure, a nonzero Unity exit and a fully skipped test suite. The older `compile-check` helper targets the 2021.3 API and lacks Unity 6 FrameTiming fields.

Those checks left actual Unity import, package resolution, URP assignment, EditMode execution, Windows PowerShell 5.1, Win64 build and launch, URP/HDRP measurements and audio unverified.

## Recovery

- For “No valid Unity Editor license”, sign in to Unity Hub, activate a Personal license and retry.
- For package errors, check connectivity, Unity Hub and the `resolving packages` line in the report.
- For `error CS…` in Kvartal code, send `REPORT.md` or use `-Publish` subject to the checkout restriction above.
- For stale `obj` errors under `unity/Kvartal.*`, remove the old .NET `obj` and `bin` directories in `unity\Kvartal.Story`, `unity\Kvartal.Doors` and `unity\Kvartal.SoundDsp`, then retry.
