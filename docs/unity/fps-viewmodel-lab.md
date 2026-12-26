# Kvartal 01 FPS lab

Open the standalone scene in Unity 6000.3.30f1 with URP 17.3.0. The M1911, AKX200 and Dubinin knife share one camera and one KINEMATION arm model. A hidden knife rig drives blade animation and rotation through `weapon_r`. The ring center follows the right glove's index finger.

## Setup

Download both [FPS Animation Pro 1.3.0 release files](https://github.com/rullina/assets/releases/tag/fps-animation-pro-1.3.0) to your licensed asset directory. Run from the repository root with Python 3.11 or later.

```sh
python tools/fps-viewmodel-lab/stage.py <package-directory>
```

The script checks source SHA-256 values and extracts the required models, clips, textures, materials and KINEMATION sounds with original GUIDs. Unity creates the scene and knife material under the Git-ignored `Assets/FpsViewmodelLabLocal/`. Use a clean checkout if full packages with those GUIDs already exist.

In the Unity Test Runner’s EditMode tab, run `ImportedClipsMatchTheirModels` in `Kvartal.FpsViewmodelLab.EditMode`. This [test](../../unity/Kvartal01/Assets/Kvartal/FpsViewmodelLab/Tests/Editor/FpsViewmodelLabChecks.cs) calls `ValidateImport()`. If `Assets/FpsViewmodelLabLocal` is missing, Unity skips the test. Stage the assets and rerun it before relying on the result.

The **Квартал 01 → FPS-стенд → Проверить импорт** label means “Verify imports”, but the [menu attribute](../../unity/Kvartal01/Assets/Kvartal/FpsViewmodelLab/Editor/FpsViewmodelLabScene.cs) is on `MakePlayable(Item[])`, a clip conversion helper. After the test passes, choose **Квартал 01 → FPS-стенд → Собрать и открыть сцену** to build and open the scene. Press Play.

Manual Unity CI with `fps_viewmodel_lab=true` runs the EditMode assembly in GameCI. It downloads sources using the repository secret `FPS_LAB_ASSETS_READ_TOKEN` with `Contents: read` on `rullina/assets`.

| Control | Firearm | Knife |
|---|---|---|
| 1 / 2 / 3 | M1911 / AKX200 / knife | |
| Left click | Fire. Hold for an AKX200 burst. | Draw |
| R | Tactical reload | |
| T | Empty reload | |

R assumes a chambered round. Firing can resume after the magazine swap. T assumes an empty chamber, so the animation also chambers the first round after the swap. Each key triggers its animation immediately.

## Single-screen acceptance

1. Run `1 → 2 → 3 → 1` and save a Game View frame per item. Check gloves and sleeves and confirm no other models remain active.
2. Run both reloads on each firearm. Check magazine and hand positions, return to idle and audio synchronization.
3. Check blade placement in the hand after selecting the knife and again after drawing it with a left click.
4. Fire single M1911 shots and an AKX200 burst, then release the mouse button. Check arm recoil, moving parts and sound. The lab uses the M1911's referenced KINEMATION shot clip from the X18 folder. Knife clips are muted.

See [sources and terms](../../credits/fps-viewmodel-lab.md) and the [original handoff](fps-viewmodel-handoff.md).

To capture three frames automatically, run EditMode with graphics enabled and pass `-kvFpsCapture <directory>`. Use absolute paths and keep captures outside Git.

```sh
Unity -batchmode -projectPath <path-to-unity/Kvartal01> -runTests -testPlatform EditMode \
  -assemblyNames Kvartal.FpsViewmodelLab.EditMode -testResults <xml-path> \
  -kvFpsCapture <capture-directory>
```

## Win64 build

Stage both packages and run Unity 6000.3.30f1 with Windows Build Support (Mono).

```sh
Unity -batchmode -quit -projectPath <path-to-unity/Kvartal01> -buildTarget Win64 \
  -executeMethod Kvartal.FpsViewmodelLab.FpsViewmodelLabScene.BuildWin64
```

Unity writes `Kvartal01FpsLab.exe` under `Build/FpsViewmodelLab/Win64/` in the project. Transfer the entire Win64 folder with the EXE. The player opens directly in the lab scene.
