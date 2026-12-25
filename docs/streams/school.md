# School

- The owner prohibits child victims at school. All victims must be adults.

- Unity cloth pilot #65 covers one window in room 203. The data, provider contract and [S3 and S5 measurement procedures](../unity/physics-cloth.md#данные-и-протокол-пилота) are ready.

## Fire

**W‑05 / I‑18, Unity.** The standalone `FireRoom` scene shows fire spreading from the wall to the ceiling and window, smoke, falling glass and replay with R. Acceptance checks use a door the player can walk through and views from the courtyard and inside the room. [Launch and checks](../unity/school-fire-preview.md)

At `8b8d01e`, a standalone `FireRoom.exe` build passed two routes under Wine with Direct3D 11. Both confirmed entry before the glass fell, exit afterward and reset with R. The player confirmed that flames and smoke contributed to the courtyard view. Next, assess effect visibility and frame time on the owner’s PC. [Player log](https://github.com/rullina/kvartal01/actions/runs/50469175198/job/155726046819)

## U-23 · Destruction in Unity

The step 4 adapter connects walls, windows, barricades, debris and `IFractureProvider`. Glass breaks in one hit under decision #91. Check scenes, colliders, effects and the debris budget on a PC. [Adapter guide](../unity/school-destruction-adapter.md).

For I-07, fresh Win64 build `b456f2d` with RayFire 2.13 passed wall acceptance on Windows 11 with an RTX 3060. A light touch left the wall intact. Four hard impacts each produced 60 visible physical fragments. Three resets restored the wall. In three runs of the standard `own` probe at `1991264`, the Unity 6000.3.30f1 player under Wine recorded up to 29 physics bodies from an impulse on the wall. The `own` frames show a pink platform. [Frames, log and launch](../unity/rayfire-wall-acceptance.md)

To import RayFire 2.13 locally into `unity/Kvartal01`, pass `-RayFirePackage` on first run. [Import and PC checks](../unity/first-run.md#rayfire-2)
