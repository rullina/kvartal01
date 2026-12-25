# Input Actions (U-00c)

`Kvartal.inputactions` uses map `Player`. Bindings such as `<Keyboard>/w` follow **physical positions** on a US keyboard, so WASD, E, R, Z and other keys also work on the Russian layout as required (like `Settings` in `Kvartal.Core.State`).

`Kvartal.Core.State.Settings.Actions` mapping — `Move` = W/S/A/D, `Sprint` = Shift, `Jump` = Space, `Crouch` = Ctrl, `CrouchAlt` = C, `Prone` = Z, `Interact` = E, `Reload` = R, `Slot1..5` = 1–5, `Checkpoint` = B, `SlowMo` = Q. Mouse inputs include `Look`, `Fire`, `Aim`. `Pause` = Esc. `SkipStory` = Space (`SkipHold` measures the 0.85 s hold independently of Input System).

Menu rebinding (`Settings.Keys`) is absent from this file. The adapter applies it via `InputAction.ApplyBindingOverride`. Unverified in Unity.
