# Unity editor commands in English

In `unity/Kvartal01`, follow the path for each action. Slashes separate menu levels. Pass the exact path to `EditorApplication.ExecuteMenuItem`.

## Project and builds

| Action | Unity menu path |
|---|---|
| Configure URP and Player settings | `Kvartal/Set up project (URP, Player settings)` |
| Build the enabled scenes in Build Settings for [Win64](first-run.md) | `Kvartal/Build Win64 in Build/Win64` |
| Generate the URP [benchmark scenes](render-bench.md) | `Kvartal/Benchmark/Create benchmark scenes (URP)` |
| Open the [world import](world-importer.md) window | `Kvartal/World/Import world export…` |
| Open the [courtyard visual demo](visual-demo.md) in URP | `Kvartal/Visual Demo/Open courtyard (URP)` |
| Build the courtyard visual demo as a standalone Win64 player | `Kvartal/Visual Demo/Build standalone Win64` |

## Previews and checks

| Action | Unity menu path |
|---|---|
| Open the [checkpoint preview](checkpoint-preview.md) | `Kvartal/Checks/Open checkpoint test scene` |
| Prepare models for the D1 range | `Kvartal/Checks/D1 - Prepare models` |
| Open the Niva test track with URP and `assets/vehicles/niva/niva_v2.glb` available | `Kvartal/Niva/Open test track` |
| Open the [navigation passage test](navigation-passage.md) | `Kvartal/Navigation/Open passage test` |
| Build the navigation passage test for Win64 | `Kvartal/Navigation/Build passage test for Win64` |
| Open the [school fire and smoke preview](school-fire-preview.md) | `Kvartal/School/Open fire and smoke test` |
| Build the school fire and smoke preview for Win64 | `Kvartal/School/Build fire and smoke test for Win64` |
| Open the [footstep preview](footstep-preview.md) | `Kvartal/Audio/Open footstep test scene` |
| Outside Play Mode, assign [local WAV files](reports/05-e-audio/README.md) for Editor playback only | `Kvartal/Audio 05-E/Link local WAV files` |
| Open the [I-13 officer impact lab](officer-impact-lab.md) | `Kvartal/Labs/I-13 · Open` |
| Build the I-13 lab for Win64 | `Kvartal/Labs/I-13 · Build Win64` |
| Create the [DuoPanel preview](duo-panel.md) in Play Mode when none exists | `Kvartal/I-13/Test DuoPanel` |
| Pause or resume the active preview in Play Mode | `Kvartal/I-13/Pause DuoPanel` |
| Show or hide settings for the active preview in Play Mode | `Kvartal/I-13/DuoPanel settings` |
| “Verify imports” (FPS lab). For validation, run the [EditMode test](fps-viewmodel-lab.md#setup) instead. | `Kvartal 01/FPS Lab/Verify imports` |
| Create and open the FPS lab scene after staging the licensed assets | `Kvartal 01/FPS Lab/Build and open scene` |

## Optional asset tools

[Integrate the Editor scripts](../../tools/unity-assets/README.md#integrate-after-u-00) before looking for these commands. Applying the explicit mapping changes import settings and reimports the character models.

| Action | Unity menu path |
|---|---|
| Check Rocketbox avatars | `Kvartal/Assets/Проверить аватары Rocketbox` |
| Create Rocketbox materials | `Kvartal/Assets/Создать материалы Rocketbox` |
| Apply the explicit Humanoid bone mapping | `Kvartal/Assets/Применить явную карту Humanoid` |
| Import animation clips from JSON | `Kvartal/Assets/Импортировать клипы из JSON` |
| Compare the Godot and Unity skeleton rest poses | `Kvartal/Assets/Проверить покой скелета (Godot против Unity)` |
