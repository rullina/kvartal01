# I-13 · Two Fighters panel

Module for [task #290](https://github.com/rullina/kvartal01/issues/290) in rullina/kvartal01. Base `18677ba2370f1c256646716164fa2c7f77b18440`, Unity 6000.3.30f1 URP.

## Connect to the coordinator

Add the component to an object with the same lifetime as `-kvDuo` mode. Pass the active gameplay camera and points at the tops of the fighters’ heads in engine order. After swapping or recreating fighters, call `Bind` again with current points and handler.

```csharp
using Kvartal.I13;

var panel = coordinatorObject.AddComponent<DuoPanel>();
panel.Bind(playerCamera, arsaCrown, openCrown, HandlePanelCommand);
panel.SetPaused(gamePaused);

// Call once for each setting available in the actual SDK.
panel.SetSlider(settingId, displayName, minimum, maximum, currentValue);
```

| Key | Value and coordinator action |
| --- | --- |
| `shot`, `punch` | `1`, apply the same test impact to both fighters. |
| `drive` | `1`, replay the drive. |
| `swap` | `1`, swap sides and rebind the points. |
| `reset` | `1`, reset the experiment. If the current configuration changes, pass updated values through `SetSlider`. |
| `defaults` | `1`, restore the engine authors’ defaults and pass the values actually applied through `SetSlider`. |
| `speed` | Shared speed from `0.25` to `1`. The panel starts at `1`. Preserve speed across repeated `Bind` calls and experiment resets on the same component. |
| `arsa.*`, `open.*` | New value for a specific setting. If the SDK rounds or rejects a change, return the actual value under the same ID. |

`SetSlider` adds or updates up to three rows per engine in registration order. IDs are case-sensitive. To remove a setting when engine capabilities change, call `SetSlider(id, null, 0f, 0f, 0f)`. Hide empty groups and, if no settings remain, the defaults button. `SetSlider`, `Bind` and `SetPaused` emit no command back to the coordinator.

F2 toggles the panel. Esc closes it. The coordinator processes Esc in `Update` with execution order below `100`. If `IsOpen` is true then, the panel owns Esc. After `DuoPanel.Update`, for example in `LateUpdate`, the coordinator reads `IsOpen` to manage the cursor. Block gameplay mouse input while the panel is in use. On global pause, `SetPaused(true)` hides labels and closes the panel. F2 can reopen it after resuming. Also call `SetPaused` on initial connection.

## Isolated checks

In Unity Test Runner select **EditMode → Kvartal.I13.Tests.DuoPanelTests**. Alternatively run the following from the rullina/kvartal01 root with the installed editor path.

```sh
"$UNITY_EDITOR" -batchmode -nographics \
  -projectPath "$PWD/unity/Kvartal01" -runTests -testPlatform EditMode \
  -testFilter Kvartal.I13.Tests.DuoPanelTests \
  -testResults "$PWD/duo-panel-results.xml" -logFile "$PWD/duo-panel-unity.log"
```

Open an empty scene and press Play. Under **Kvartal → I-13**, [start the DuoPanel preview](editor-menus.md#previews-and-checks) to create two points and a center marker. The handler writes `DUO-PANEL key=value` to Console. Three synthetic settings per engine exist only in this check.

1. In Game View select **1280×720**, then **1920×1080**. Check labels, colors, Cyrillic glyphs, panel placement and a clear frame center. Use Inspector to place the points together and check label separation. Move one point behind the camera.
2. With Game View focused, press F2 twice, reopen the panel and close it with Esc. Use [Pause DuoPanel](editor-menus.md#previews-and-checks) to hide the panel and labels, then try opening them while paused. Calling the menu item again restores the labels and enables F2.
3. Click each command button once. Check the five action keys and `defaults` for value `1`. Verify that labels swap and **Reset** restores initial positions. Stop and restart Play, then repeat. Reset and a repeated `Bind` should log only the original button.
4. Check shared speed and both groups, then click **Author defaults**. Expect one `defaults=1` record and test slider values of `0,5`, `0,25` and `0,75`. Use [DuoPanel settings](editor-menus.md#previews-and-checks) to hide the engine settings and check the panel. See [DuoPanel.View.cs labels](game-text.csv) for the original button text.

Performance measurements and visual review require running Unity. Geometry tests check coordinates and gaps. Reading the font checks glyph availability.
