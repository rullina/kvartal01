# U-80 / U-13 · Unity adapter for cutscenes, subtitles and choices

In [rullina/kvartal01](https://github.com/rullina/kvartal01), this stage left `Timeline`, `SkipHold`, `StoryOverlay`, `OverlayLayout` and `SpeechService` unchanged in `unity/Kvartal.Story/`. It added Unity adapters and the choice panel logic (`choice_panel.gd`, U-13) in `unity/Kvartal01/Assets/Kvartal/Story/Cutscenes/`. See `unity/Kvartal01/Tests~/StoryCutscenes/`.

**Recorded checks.** Linux `dotnet test` exercised `ChoicePanelState`, `StoryOverlayPresenter` and the adapters using minimal stubs (`Tests~/StoryCutscenes/Stubs/UnityStubs.cs`) based on Unity 6, uGUI 2.0 and Input System 1.x documentation. See unverified items below.

## Components

| File | Behavior |
|---|---|
| `Logic/ChoicePanelState.cs` | Ports `scripts/story/choice_panel.gd`. Normal mode shows “YARIK” («ЯРИК») / “KILL THEM ALL” («УБИТЬ ИХ ВСЕХ»). Roll call (`rollcall`) shows “STADIUM / INCOMING” («СТАДИОН   /   ВХОДЯЩИЙ») / “ACCEPT CALL” («ПРИНЯТЬ ВЫЗОВ»). Confirm by checking the box or pressing `Space`, `Enter` or `NumpadEnter`. After 0.28 s, `Confirmed` fires once. Pausing stops the timer. |
| `Logic/OverlaySnapshot.cs` | `StoryOverlayPresenter` builds `OverlayRenderState` from `StoryOverlay` and `OverlayLayout` with 4.3% letterbox bars, a skip panel, an objective outside cutscenes, an `E` prompt and subtitles with the speaker’s name in uppercase. |
| `Unity/StoryAxes.cs` | Flips Z from Godot (`−Z` forward) to Unity (`+Z` forward) and converts dB to linear `AudioSource.volume`. |
| `Unity/UnityTimelineHost.cs` | Implements `ITimelineHost`. Switches `storyCamera` / `playerCamera`, synchronizes `nearClipPlane`/`farClipPlane`, applies `SetCamera` with a `Z` flip and `LookAt`, and saves and restores world state via `IStorySceneBridge`. |
| `Unity/UnityAudioAdapters.cs` | Provides `UnityVoiceOutput` (`IVoiceOutput`) and `UnityStorySfx` (`Kvartal.Contracts.ISfxService`, `ISoundHandle`). A missing voice key returns `null`. Never substitute synthetic speech. Subtitles remain mandatory. |
| `Unity/StoryInputPoller.cs` | Polls `Keyboard.current` (Input System). A visible choice panel gets `Space`/`Enter`/`NumpadEnter` first. Then `Timeline.HandleKey` handles `Space` holds or taps and physical `E` for prompts. |
| `Unity/StoryOverlayBehaviour.cs` | Renders letterbox bars, skip progress, objective, prompt and subtitles in uGUI. |
| `Unity/ChoicePanelBehaviour.cs` | Wraps the choice panel in uGUI with a `Toggle`, headings and `ChoicePanelState` synchronization. |
| `Unity/StoryDirectorBehaviour.cs` | A `MonoBehaviour` calls `Timeline.Tick` in `FixedUpdate`. `Update` polls input, advances `ChoicePanelState` and refreshes the overlay. `OnApplicationFocus(false)` calls `Timeline.FocusLost()`. |

## Bootstrap setup (U-00)

```csharp
var host     = new UnityTimelineHost(storyCamera, playerCamera, sceneBridge);
var voice    = new UnityVoiceOutput(voiceSource, voiceClipMap); // No synthetic speech
var sfx      = new UnityStorySfx(ResolveSfxClip, RentAudioSource);
var speech   = new SpeechService(voice);
var timeline = new Timeline(host, sfx, speech);
var choice   = new ChoicePanelState();

var director = gameObject.AddComponent<StoryDirectorBehaviour>();
director.Bind(timeline, choice, overlayView, choiceView);
```

## Owner rules

- `build-32` stayed untouched.
- Never synthesize Yarik’s voice. If the clip is missing, `UnityVoiceOutput.Play` returns `null`. `SpeechService` always displays subtitles through `StoryOverlay`.
- The choice panel retains the exact wording of `scripts/story/choice_panel.gd` without softening it or adding story decisions.

## Unverified

- Build and launch in the Unity 6 Editor (URP) with uGUI 2.0 / TMP and `com.unity.inputsystem`.
- Long subtitle wrapping with the actual font (`ITextMeasurer` using `TextGenerator`/`TMP_Text`).
- Windows, GPU, FPS, actual volume and 3D sound localization on headphones.
