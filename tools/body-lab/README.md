# Kvartal 01 · Body Lab

Extract the entire ZIP. Run BodyLab.exe. Use the same trial after each engine change.

- F1 ARSA, F2 Open Delirium++, F3 Unity PhysX. R restarts and applies slider values.
- 1 floor, 2 stairs, 3 wall, 4 Niva, 5 leg, 6 arm, 7 chest, 8 light push, 9 heavy push.
- Select civilian (75 kg) or armored (110 kg). Adjust mass and speed on the panel.
- Select 1, 10, 40 or 80 fighters. Right drag orbits, wheel zooms, Tab hides controls, Esc quits.
- Interactive CSV logs go to Unity's persistent data directory. Player.log records the full path.
  For unattended desktop checks use -p21 ARSA, -p21 Open or -p21 PhysX in a writable folder.
  Results appear in the player log. The CSV goes beside the executable.

Each engine gets the same boxes, scripted velocity, impulse schedule and skin.
ARSA and Open use one world per fighter. Crowd contacts between native fighters
are outside this test. PhysX uses jointed rigidbodies. All three receive a common
assisted recovery and wound controller. Scores measure the combined result.
Open LEAD accumulates pairs of 120 Hz calls internally. The host samples center
velocity at 60 Hz. The vehicle estimates the reaction from longitudinal body
momentum during contact. Ground and controller forces can affect that estimate.

The automated benchmark warms 15 frames and samples 60 rendered frames with
two fixed steps per frame, VSync off. Report Wine software rendering separately
from a physical Windows machine. A pass checks pose thresholds. Review motion by eye.

Interactive play caps catch-up at six fixed steps per rendered frame, or two
with 40 or 80 fighters. The entire scene slows under overload. The solver and
the car never take a longer step to catch up. Slider changes apply on restart.
The automated check runs each scenario at both weights and measures frame times
with the 75 kg fighter. Yellow marks the selected engine, weight, count and trial.
