# Input Actions (U-00c)

`Kvartal.inputactions`: карта `Player`. Клавиши заданы как `<Keyboard>/w` и т. п.: Input System называет клавиши по **положению** на раскладке США, поэтому WASD, E, R, Z и остальные работают и в русской раскладке (требование игры, как `Settings` в `Kvartal.Core.State`).

Соответствие `Kvartal.Core.State.Settings.Actions`: `Move` = W/S/A/D, `Sprint` = Shift, `Jump` = Пробел, `Crouch` = Ctrl, `CrouchAlt` = C, `Prone` = Z, `Interact` = E, `Reload` = R, `Slot1..5` = 1–5, `Checkpoint` = B, `SlowMo` = Q. Плюс мышь: `Look`, `Fire`, `Aim`; `Pause` = Esc; `SkipStory` = Пробел (удержание 0,85 с считает `SkipHold`, не Input System).

Перепривязка клавиш из меню (`Settings.Keys`) в этом файле не отражена: адаптер применяет её через `InputAction.ApplyBindingOverride`. Не проверено в Unity.
