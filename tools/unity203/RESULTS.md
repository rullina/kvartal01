# Classroom 203 and corridor · 16 December 2026

[PR #6 in rullina/kvartal01](https://github.com/rullina/kvartal01/pull/6) · [PC instructions](README.md) · [Reference 9ecc86c](https://github.com/rullina/kvartal01/tree/9ecc86c7140791e254ae2bcfbd655150d6579f03)

**Godot capture complete.** Unity 6000.3.30f1 built the classroom 203 slice for Win64. TS-01 through TS-05 passed on Windows with a GeForce RTX 3060. Manual acceptance of the corrected build remains open.

## Why the room felt cramped

![Classroom plan at a common scale](reference/plan.png)

The doorway measures 1.20 m between jambs and 2.30 m from slab to lintel, the [target minimum](../../docs/fps-rules.md). The centered 0.58 × 1.74 m capsule has 31 cm clearance on each side and 56 cm overhead. The door opens 105° without colliding with the player. Its hinge edge visually protrudes about 4 cm into the opening. The room measures 10.44 × 7.54 m inside, with a height of 3.85 m. Wall geometry, doorway, camera and player stayed unchanged.

The [check of 18 interior openings](reference/doors.log) in the original school found that the capsule fits in the center and at both jambs of all 11 openings measuring 1.20 × 2.30 m. Two 0.90 m openings serve restrooms. Each opening also had a straight 1.2 m probe in both directions at 5 cm intervals with furniture fixed. Chairs obstruct rooms 101–103, 201 and 203 at 0.65–0.70 m from the threshold. A desk obstructs 202 at 0.85 m. Static obstacles appeared in two changing rooms and by the stairs. These fixed-height overlap checks leave detours, climbing steps and group movement for separate tests.

| Check | Original school and export | Unity variant |
|---|---|---|
| Continuous straight lane along cabinets, measured by colliders | 0.72 m | 1.44 m |
| Gaps between desk rows and between outer rows and walls, door to windows | 0.76 / 1.14 / 0.89 / 1.09 m | 0.97 m each |
| Desk spacing along a row | 1.35 m | 1.17 m |
| Straight path from Z=5 to Z=7.2 and back | Chair at X=1.38 and Z=7.15 | Passed in Jolt without moving chairs |

Import applies [Layout203.json](Unity/Assets/Layout203.json). All 15 desks, 28 chairs and 356 colliders remain. The seating gap between a chair back and the next desk shrank from 39 cm to about 21 cm. Check poses, sitting and standing when porting characters. Only the 203 variant changed. The original school and format 1 files remain intact.

- **Original layout.** [Jolt](reference/physics.log) confirmed the drop from +0.10 m, slab support and stops at four walls, the closed door, a desk and a cabinet. Clearances were 0.293–0.295 m. The Z=5 → 6.52 → 5 path was clear. With fixed furniture the player stopped at 6.64. Strict TS-04 with chair movement failed in both the [school](reference/source-straight.log) and [export](reference/straight.log), stopping at 6.872 and 6.871 respectively. Course correction allowed round trips in both scenes.
- **New layout.** A [separate Jolt test](reference/layout.log) applied Unity settings to the exported boxes. With chairs fixed, three straight routes passed at X=1.22 / 1.50 / 1.78 from Z=5 → 12.8 → 5. With furniture movement enabled, the player reached Z=7.224 and returned to Z=5 with under 1 mm lateral drift and no chairs touched. TS-03 and all seven TS-05 stops passed. Jolt warned about the job queue.

## Godot 4.6.2 camera

| [Default view](reference/room_203.json) | [Door view](reference/room_203_overview.json) |
|---|---|
| ![Board and portrait](reference/room_203.png) | ![Map on left and door on right](reference/room_203_overview.png) |

Two runs produced byte-identical 1024 × 576 PNGs. The active camera was measured after rendering each frame. Foot height started at Y=4.43 and settled at Y=4.350312. Camera position was (−5.28, 5.940312, 9.04), with an eye height of 1.59 m. A horizontal FOV of 94° in Godot’s 1422 × 800 logical viewport gives a vertical FOV of **62.205299°**. Unity receives the measured basis and FOV.

In the first frame the portrait center was at (334.53, 269.07), the map center beyond the right edge and the door behind the camera. The overview placed the map center at (352.26, 202.88) and doorway center at (784.31, 282.34). After reflecting Z for 16:9, [projection checks](reference/verify.log) found a maximum error of 0.106 pixels in front of the camera against a 1-pixel tolerance. [Metrics](reference/metrics.json) reflect llvmpipe and cannot predict PC performance.

A separate Godot render from mesh.bin and slice.json matched landmarks and text orientation. Without the environment, the scene looks darker and text formatting differs. In the original, the board overlaps the portrait by about 60 cm and words extend beyond the frame. The Unity importer shortens the board edge by 68 cm and centers text within its bounds. [Plaster and linoleum materials](../../credits/school.md) tile every 2 × 2 m.

## Verification and remaining work

- Godot imported without SCRIPT ERROR or Parse Error. Outside the classroom it reported missing TGA files in FBX and a duplicate animation name. ci-smoke, hit_feedback, step_up, classrooms and door_open passed. Several tests left objects or resources on exit. [Capture](reference/shot.log) completed both views and reported one resource still in use on exit. The wrapper keeps the log entry and tolerates only that message after successful capture.
- PowerShell 7.4.13 on Linux passed the package check, including recovery of missing cameras. It rejected swapped and empty camera data. Roslyn compiled C# separately against UnityEngine 2021.3.33 and UnityEditor 2020.2.2f1 APIs, including UNITY_EDITOR code. The UNITY_6000_0_OR_NEWER branch, shaders and Windows PowerShell 5.1 remained untested.

## Windows · 17 December 2026

- Run203.cmd stopped at signature verification in Windows PowerShell. Run203.ps1 with an explicit editor path succeeded in the current PowerShell. Unity imported 683 renderers and built Win64 Mono. The editor log mentioned token refresh and TLS certificate validation. Local license validation and the build succeeded.
- The first launch failed TS-01. Unity saved embedded textures under names such as Data55. After saving them under their original names, the check confirmed five posters, 15 desks, 28 chairs and 356 colliders. Opaque geometry now occludes text, and glyph backs stay hidden. Automated tests continue when the window loses focus.
- PhysX confirmed a 1.20 × 2.30 m opening, 1.443 m clearance along the cabinets, 0.97 m side aisles, three round trips to Z=12.8 without lateral drift and a straight path to Z=7.224 without moving chairs. All seven stops registered with about 0.295 m clearance.
- Projections from both 1024 × 576 views matched the reference within 1 pixel. Corridor text no longer shows through the map in the overview. Text fits inside the frame, portraits are unobstructed, and plaster and linoleum are visible. Unity shows stronger wall contrast, more overexposure on the nearest desk and a darker corridor beyond the door than Godot. FPS and headphone audio remained unmeasured.
- The player, frames and results.zip stayed in the launch directory on D:.

### Manual acceptance pending

The owner manually confirmed that text did not show through in an earlier Win64 build. All other items remain open. Check the door, walk through the classroom and corridor, assess curtains and lighting, measure FPS and check audio through headphones.
