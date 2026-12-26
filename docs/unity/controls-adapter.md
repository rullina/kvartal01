# U-10 Input System adapter for keys and pause

[rullina/kvartal01](https://github.com/rullina/kvartal01) connects Unity to the existing `Settings`, `MenuFlow` and `K` in `unity/Kvartal01/Assets/Kvartal/Core/State/`. This stage left that logic unchanged. See `unity/Kvartal01/Assets/Kvartal/Core/Controls/` and `unity/Kvartal01/Tests~/CoreInput/` (`dotnet test`).

**Recorded checks.** 42 .NET tests covered `Logic/`. On .NET, `Unity/` compiled only against local minimal stubs (`Tests~/CoreInput/Stubs/UnityStubs.cs`) based on Unity 6 and Input System 1.x documentation. Unity was never run. The real `com.unity.inputsystem` build, Russian keyboard layout, Windows, Editor cursor, audio and FPS remain unverified.

## Components

| File | Behavior |
|---|---|
| `Logic/PhysicalKeys.cs` | Maps each Input System `Key` name to a Godot code in `K`. `Key.W` identifies a physical position, so Forward works on the Russian layout («Ц»). Left and right Shift/Ctrl/Alt/Meta share one code per modifier, as in `physical_keycode`. Keypad and OEM keys cannot be bound. |
| `Logic/ActionState.cs` | Tracks held actions through `Settings.Keys` with `IsDown`, `JustPressed`, `JustReleased`, `Axis`, `EndFrame` and `ReleaseAll`. Rebinding takes effect immediately, even while a key is down. |
| `Logic/TimeScaleGate.cs` | Pauses with `Time.timeScale = 0` and remembers the game speed. Q slow motion survives a pause. Requesting slow motion during a pause keeps the game paused. |
| `Logic/PauseHost.cs` | Implements `IMenuHost`. Pausing sets the time scale to zero, frees the cursor and releases all held actions. Delegates menu screens, objectives and retries to `IMenuUi`, supplied by Bootstrap/uGUI. |
| `Logic/InputRouter.cs` | Follows Godot order. `MenuFlow.HandleKey` gets Esc, B and settings key capture before gameplay. An open menu blocks gameplay presses but passes releases. |
| `Unity/UnityPlatform.cs` | Provides `UnityTimeScale` (`Time.timeScale`), `UnityCursor` (`Cursor.lockState/visible`), `UnityKeyTable` (maps `Key` to code via `Enum.GetNames`), `KeyboardPoller` (polls `Keyboard.current.allKeys`) and `ControlsBehaviour` (Update/LateUpdate and focus loss). |

## Bootstrap setup (U-00)

Include `com.unity.inputsystem` in `Packages/manifest.json`. In Player Settings, set Active Input Handling to Input System Package (New) or Both.

```csharp
var settings = new Settings(mixer); settings.Load();                    // settings.cfg
var actions  = new ActionState(settings);
var gate     = new TimeScaleGate(new UnityTimeScale());                 // Q slow motion via gate.SetGameScale(0.3f)
var menu     = new MenuFlow(new PauseHost(ui, gate, new UnityCursor(), actions), settings);
var router   = new InputRouter(menu, actions);
gameObject.AddComponent<ControlsBehaviour>().Bind(router);
// Read input with actions.IsDown(K.W), actions.JustPressed(K.E), actions.Axis(K.A, K.D)
```

## Integration notes

- **Pause** keeps `Update`, uGUI and keyboard polling active. It stops `FixedUpdate`, physics, scaled animations and a `Timeline` driven by `FixedUpdate`. Verify that the chapter adapter measures real time for `Chapter` using `Time.unscaledTime` or `Stopwatch`. `Time.time` is scaled. Menu audio continues during pause. If needed, `IMenuUi` sets `AudioListener.pause`.
- Frame polling produces no auto-repeat. `echo` is always `false` and `MenuFlow` ignores it.
- If a key stays down through a pause, the action remains released until the next press, as with Godot `release_action`.
- The Unity Editor can intercept Esc to free the cursor before it reaches the Game view. Check Esc in a build.
- At this stage the contracts stubs (`unity/Stubs~/UnityEngine`, PR #37) were outside `main` and lacked `Time`, `Cursor` and `InputSystem`. The test project kept its stubs separate to avoid conflicts. They can be consolidated separately after #37 merges.
- Bindings use physical keys only. `MenuFlow.HandleKey` receives 0 for the layout-dependent `keycode`.

## Outstanding at this stage

Gamepad support, on-screen key hints (`Settings.KeyName` already exists), checks on a physical Russian-layout («ЙЦУКЕН») keyboard and Input System, a uGUI implementation of `IMenuUi` and player mouse input for look and `Settings.MouseFactor` sensitivity.
