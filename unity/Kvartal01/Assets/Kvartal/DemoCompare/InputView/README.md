# DemoCompare · Camera and input (C1)

D3 adds this standalone presenter only at DemoCompare entry. Normal game startup creates nothing. Leave the game controller, courtyard, `-kvDuo`, physics and effects untouched. The code and simple HUD icon geometry are original.

## Integration

Create `InputViewPresenter` on an active mode object and call `Begin(dedicatedCamera, onIntent, verticalFov, moveSpeed, degreesPerPixel)`. Use a session-owned perspective camera separate from the game camera. Restore identical starting transforms and settings for both runs. Keep the parent stationary. The session controls horizontal movement without simulating walls, physics or characters.

Default vertical FOV is 55° per [A1-GRAB Phoria 3.8.2](https://github.com/rullina/kvartal01/blob/b427fa8d01035410dfda509486aef6d1f7887dbf/docs/unity/demo-compare/phoria/README.md). C1 defaults to 3.5 units/s and 0.12°/pixel. Both values are configurable and were not measured in Phoria. A1 recorded an orbit camera. C1 provides a free camera without simulating grab response. The icon stays independent of camera rotation and backend replies. Changing the view never repeats a command. Limit movement steps to 0.1 s, pitch to ±85° and roll to zero.

## PC input

Move with WASD and rotate with the mouse. Keys 1 and 2 select Marker and Probe. LMB submits one request. The lower-right silhouette indicates the selected item only. Call `SetMenuOrPause(true)` for menu or pause, `SetMenuOrPause(false)` on return and `End()` on exit. Focus loss and zero timeScale block actions. Require button release after a block or session start. Allow at most one discrete action per input frame.

## Contract

`InputViewMode.Sample` returns zero or one local `ViewIntent` per frame with the selected item, world camera pose and session sequence number. Identical timed device frames yield identical sequence numbers regardless of consumer. Use the agreed #315 adapter for `IDemoBackend` and final commandId assignment. Submit the same command to both backends. Never infer a hit from a click or substitute another controller or backend.

## Verification

Run Unity Test Runner → EditMode → `InputViewModeTests` to cover both sequences, movement, button transitions, pause and menu. In D3 replay identical input on both backends. Check camera motion, commandId order, cursor restoration on exit and correspondence with A1 in the live demo.

## Offline checks

Run `python3 Check~/verify.py` with Python 3 and .NET SDK 8 for six editor-free C1 tests. Adjacent B1 sources or `--contracts /absolute/path/to/Contracts` add two independent B1 test sessions. The probe was checked against [B1 fb99902](https://github.com/rullina/kvartal01/tree/fb99902fd78eff9e05699d178c06c6a9767074d2/unity/Kvartal01/Assets/Kvartal/DemoCompare/Contracts). Feed identical frames to C1 and compare B1 `(Epoch,Tick,Sequence)`, the game segment, two independent outcomes and duplicate rejection. Unity ignores the test doubles and conversion in the `~` folder. Test UI and native plugins separately.
