# Unity editor commands in English

Find the action in the left column. In `unity/Kvartal01`, follow the exact menu path on the right. Each slash separates menu levels. These translations cover commands with Russian labels. Keep the original paths in calls to `EditorApplication.ExecuteMenuItem`.

## Project and builds

| Action | Unity menu path |
|---|---|
| Configure URP and Player settings | `Kvartal/Подготовить проект (URP, настройки игрока)` |
| Build the enabled scenes in Build Settings for [Win64](first-run.md) | `Kvartal/Собрать Win64 в Build/Win64` |
| Generate the URP [benchmark scenes](render-bench.md) | `Kvartal/Замер/Построить сцены замера (URP)` |
| Open the [world import](world-importer.md) window | `Kvartal/Мир/Импортировать выгрузку мира…` |
| Open the [courtyard visual demo](visual-demo.md) in URP | `Kvartal/Visual Demo/Открыть двор (URP)` |
| Build the courtyard visual demo as a standalone Win64 player | `Kvartal/Visual Demo/Собрать отдельный Win64` |

## Previews and checks

| Action | Unity menu path |
|---|---|
| Open the [checkpoint preview](checkpoint-preview.md) | `Kvartal/Проверки/Открыть полигон контрольной точки` |
| Prepare models for the D1 range | `Kvartal/Проверки/D1: подготовить модели` |
| Open the Niva test track with URP and `assets/vehicles/niva/niva_v2.glb` available | `Kvartal/Нива/Открыть полигон` |
| Open the [navigation passage test](navigation-passage.md) | `Kvartal/Навигация/Открыть проверку прохода` |
| Build the navigation passage test for Win64 | `Kvartal/Навигация/Собрать проверку прохода Win64` |
| Open the [school fire and smoke preview](school-fire-preview.md) | `Kvartal/Школа/Открыть пробу огня и дыма` |
| Build the school fire and smoke preview for Win64 | `Kvartal/Школа/Собрать пробу огня и дыма Win64` |
| Open the [footstep preview](footstep-preview.md) | `Kvartal/Звук/Открыть полигон шагов` |
| Outside Play Mode, assign [local WAV files](reports/05-e-audio/README.md) for Editor playback only | `Kvartal/Звук 05-E/Подключить локальные WAV` |
| Open the [I-13 officer impact lab](officer-impact-lab.md) | `Kvartal/Стенды/I-13 · Открыть` |
| Build the I-13 lab for Win64 | `Kvartal/Стенды/I-13 · Собрать Win64` |
| Create the [DuoPanel preview](duo-panel.md) in Play Mode when none exists | `Kvartal/I-13/Проверка DuoPanel` |
| Pause or resume the active preview in Play Mode | `Kvartal/I-13/Пауза DuoPanel` |
| Show or hide settings for the active preview in Play Mode | `Kvartal/I-13/Настройки DuoPanel` |
| “Verify imports” (FPS lab). For validation, run the [EditMode test](fps-viewmodel-lab.md#setup) instead. | `Квартал 01/FPS-стенд/Проверить импорт` |
| Create and open the FPS lab scene after staging the licensed assets | `Квартал 01/FPS-стенд/Собрать и открыть сцену` |

## Optional asset tools

[Integrate the Editor scripts](../../tools/unity-assets/README.md#integrate-after-u-00) before looking for these commands. Applying the explicit mapping changes import settings and reimports the character models.

| Action | Unity menu path |
|---|---|
| Check Rocketbox avatars | `Kvartal/Assets/Проверить аватары Rocketbox` |
| Create Rocketbox materials | `Kvartal/Assets/Создать материалы Rocketbox` |
| Apply the explicit Humanoid bone mapping | `Kvartal/Assets/Применить явную карту Humanoid` |
| Import animation clips from JSON | `Kvartal/Assets/Импортировать клипы из JSON` |
| Compare the Godot and Unity skeleton rest poses | `Kvartal/Assets/Проверить покой скелета (Godot против Unity)` |
