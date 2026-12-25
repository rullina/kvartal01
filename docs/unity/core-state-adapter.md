# U-10 Unity state adapter for settings, chapters, saves, objectives and menus

[rullina/kvartal01](https://github.com/rullina/kvartal01) uses the input and pause adapter from PR #67 (`Core/Controls`). This stage left `Settings`, `CheckpointStore`, `Objectives`, `Route`, `Chapter` and `MenuFlow` unchanged in `unity/Kvartal01/Assets/Kvartal/Core/State/`. The adapter is in `unity/Kvartal01/Assets/Kvartal/Core/StateUnity/` and its tests in `unity/Kvartal01/Tests~/CoreStateUnity/`.

**Recorded checks.** Linux `dotnet test` exercised the adapter against minimal stubs (`Tests~/CoreStateUnity/Stubs/UnityStubs.cs`) based on Unity 6, uGUI 2.0 and `AudioMixer` documentation. All 89 logic tests in `Tests~/CoreState` also ran. See the outstanding checks below.

## Components

The table retains the file labels from this stage. Look up the basenames directly under `StateUnity/` in the current tree.

| File | Behavior |
|---|---|
| `Unity/CoreStateAxes.cs` | Converts between Godot (`−Z`) and Unity (`+Z`) coordinates. |
| `Unity/UnitySettingsAdapter.cs` | `UnityAudioMixerAdapter` implements `IAudioMixer` via `AudioMixer.SetFloat` with mute at −80 dB. `UnityCorePaths` uses `Application.persistentDataPath` for `settings.cfg`, `quality.cfg` migration and `checkpoint.save`. `UnityCameraFovSync` applies `Settings.VerticalFov` to `Camera.fieldOfView`. |
| `UnityObjectivesAdapter.cs` | Provides `UnityGoalTarget` (`IGoalTarget`) and `UnityMarkerCamera` (`IMarkerCamera` with `Z` inversion and screen `Y` conversion). |
| `ObjectivesOverlayBehaviour.cs` | Displays the objective panel and distance marker in uGUI. |
| `Unity/UnityChapterWorld.cs` | `UnityChapterWorld` implements `IChapterWorld` with a deferred queue (`Defer`/`FlushDeferred`), checkpoint notifications and a call to `MenuFlow.ShowResult`. `IWorldSnapshotBridge` defines the world snapshot contract. |
| `Unity/UnityMenuUiBehaviour.cs` | Implements `IMenuUi` from `Core/Controls/Logic/PauseHost.cs` in uGUI. Provides `Title`/`Confirm`/`Pause`/`Death`/`End` screens, settings, `Chapter.Summary()` and the `MenuFlow.Status` line. |
| `Unity/CoreStateBehaviour.cs` | A `MonoBehaviour` runs `FlushDeferred`, advances `Chapter.Tick` in real time during Q slow motion and stops it on pause (`Time.timeScale == 0`). It ticks `Route`, connects `Route.Reached` to `Chapter.Checkpoint` and `Settings.Changed` to camera FOV, and saves the slot on exit (`OnApplicationQuit`). |

## Bootstrap setup with PR #67 (U-00)

```csharp
var mixer      = new UnityAudioMixerAdapter(audioMixer);
var settings   = new Settings(mixer);
UnityCorePaths.ConfigureAndLoad(settings); // settings.cfg + quality.cfg migration + checkpoint.save

var objectives = new Objectives();
var route      = new Route(objectives);
var chWorld    = new UnityChapterWorld(snapshotBridge);
var chapter    = new Chapter(chWorld);
var actions    = new ActionState(settings);
var gate       = new TimeScaleGate(new UnityTimeScale());
var menu       = new MenuFlow(new PauseHost(menuUi, gate, new UnityCursor(), actions), settings);

menuUi.Bind(chapter, objectives, menu);
coreStateBehaviour.Bind(settings, objectives, route, chapter, chWorld, menu,
    new UnityCameraFovSync(settings, playerCam), new UnityMarkerCamera(playerCam),
    objectivesOverlay, menuUi, ReadRouteInput);
```

## Owner rules

- `build-32` stayed untouched.
- Subtitles (`Settings.Subtitles`) default to on. Never synthesize Yarik’s voice.
- Story decisions and checkpoint text stayed unchanged.

## Outstanding at this stage

- Integrate `Game.unity`, the loading screen (`loading.gd`), dynamic quality (`quality.gd`) and the uGUI settings panel prefab in the Unity Editor.
- Port `fps_floor`, `colorblind` and `crosshair` from #95 to the C# `Settings` model.
- The Unity 6 Editor (URP), exposed `AudioMixer` parameters, Windows, GPU, FPS and headphone audio were untested.
