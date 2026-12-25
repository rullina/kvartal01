# A1 · Phoria 3.8.2 dummy grab during camera rotation

**DemoCompare reference.** Grab stays empty on a miss. A selected dummy stays held through camera rotation until release. These measurements came from the official PC package's game scene. **Rendered pixels and physical input on a graphics PC remain unverified.** Never use displacement values to rank SDKs.

## Version and measurement limits

- [PC release v3.8.2](https://github.com/lucsss86/PhoriaSandbox/releases/tag/v3.8.2), [project tag](https://github.com/lucsss86/PhoriaSandbox/tree/10cbed588e415917010e86356b0092f3fca26042) `10cbed588e415917010e86356b0092f3fca26042`. Linux x64 archive `Phoria-3.8.2-Linux-x64.tar.gz`, 176,997,955 bytes. Computed SHA-256 matched official asset #922334288, `8fb9aa282d3e06610fe079dca34cee7f9417c05510deae863da5ec84a9282e90`.
- `Phoria.pck` SHA-256 was `a6ec650c2c290053e0b61b9a5d8543d61913fc6c5416eb32445cee3d80aa51d8`. The [tagged project.godot](https://github.com/lucsss86/PhoriaSandbox/blob/10cbed588e415917010e86356b0092f3fca26042/project.godot#L16-L24) still says 3.8.0. Both tag **and** downloaded archive digest identified the release. No older release was run for comparison.
- **Stock startup on Debian 13 x86_64.** Two launches of the original `Phoria.x86_64` used separate empty profiles and `--headless --max-fps 60 --quit-after 750`. One reached Playroom (world and UI 928 ms, native initialization 23 ms, ready 1025 ms). The other failed before ready with resource preload errors including `ragdoll_rig.tscn` and a `studio.gd` compile error. Both exited 0, but **only one started successfully**. The discrepancy remains unexplained.
- **Instrumented runs R1–R3.** Used the original PCK and native Linux libraries from the same archive unchanged. [Official Godot 4.7.2](https://github.com/godotengine/godot/releases/tag/4.7.2-stable), same revision `ed1daf0bf`, ran an external [probe](observe.gd.txt) that opens `res://main.tscn`, applies wrapper settings, sends mouse events to the normal handlers and reads state. It skips menus and the window manager. The release ELF rejects a replacement start scene, so these runs **did not exercise manual ELF startup**. No rebuild or physics substitution. Headless used Dummy, leaving image and audio unevaluated. Resource cleanup produced warnings and errors on exit.

## A1-GRAB · Playroom / Fred

For manual desktop verification, choose the Playroom map (“Room”), Playroom mode and Play. Keep one Fred and select Grab. The probe started at 1280×720 with an orbit camera (yaw 0.35 rad, pitch 0.18 rad, distance 4.8, FOV 55°). Applying **Euphoria Studio**, Violence level **0**, disabled blood and voxel flags. Native runtime reported core 903 and ABI 100. Physics ran at 60 Hz. Timing began after 12 settling ticks.

| Tick / simulated time | Action and observation | R1 / R2 / R3 |
|---|---|---|
| 0–2 / 0–0.033 s | Left-clicked empty space (960, 180). The queued request ran. No grab, ID = −1. | miss / miss / miss |
| 8–10 / 0.133–0.167 s | Left-clicked the projected dummy part near (542.46, 413.80). After two ticks, actor 0, part 0 was held. | accepted / accepted / accepted |
| 10–22 / 0.167–0.367 s | Kept left held, held right and moved 28 px right. Same actor and part, visible scene-tree node, 147-value pose packet. Δyaw ≈ −0.16639 rad, node displacement ≈ 0.03229 units. | held / held / held |
| 22 / 0.367 s | Released right, then left. Empty grab selection, ID = −1. | released / released / released |
| 28–30 / 0.467–0.500 s | Called the Reset here button handler. It replaced the instance, leaving exactly one dummy, no prior grab and unchanged style. | reset / reset / reset |

Confirmed 3/3 accepted selections, **0/3 false grabs** after processed misses, 3/3 holds through camera movement and 3/3 releases and resets. Simulation ticks measure neither input latency nor FPS. `is_visible_in_tree()` confirms a scene flag only. Screen artifacts remain unchecked. [Raw measurement rows](observations.jsonl) exclude screenshots, media, code and third-party model data.

## Game and SDK responsibilities

- **Godot wrapper.** Selects map, tool, style and effects level, converts screen input to a camera ray, stores the held part ID and handles orbit and reset. The [pointer handler](https://github.com/lucsss86/PhoriaSandbox/blob/10cbed588e415917010e86356b0092f3fca26042/scripts/studio.gd#L2349-L2381) calls native hit testing and [returns before actor selection on a miss](https://github.com/lucsss86/PhoriaSandbox/blob/10cbed588e415917010e86356b0092f3fca26042/scripts/studio.gd#L2479-L2492). See [motion and release](https://github.com/lucsss86/PhoriaSandbox/blob/10cbed588e415917010e86356b0092f3fca26042/scripts/studio.gd#L1967-L2009) and [selected object reset](https://github.com/lucsss86/PhoriaSandbox/blob/10cbed588e415917010e86356b0092f3fca26042/scripts/studio.gd#L3741-L3754).
- **Open Delirium++.** Tests intersections with dummy parts and maintains pose and physics response. In [soft grab mode](https://github.com/lucsss86/PhoriaSandbox/blob/10cbed588e415917010e86356b0092f3fca26042/scripts/studio.gd#L2548-L2584) the wrapper computes the force and the SDK applies it and returns transforms. [Visual nodes](https://github.com/lucsss86/PhoriaSandbox/blob/10cbed588e415917010e86356b0092f3fca26042/scripts/studio.gd#L889-L911) receive poses from the native runtime. A sustained grab, a single shove and a release are separate events. Measure each independently.
- **Tagged settings reviewed in code.** [Gameplay](https://github.com/lucsss86/PhoriaSandbox/blob/10cbed588e415917010e86356b0092f3fca26042/scripts/presentation_settings.gd#L336-L354) disables both effects groups at level 0, allows the first at 1 and both at 2, subject to individual toggles. [Lighting style](https://github.com/lucsss86/PhoriaSandbox/blob/10cbed588e415917010e86356b0092f3fca26042/scripts/presentation_settings.gd#L18-L25) is separate. Levels 1 and 2 were untested. For A2, align initial input and view separately from behavior settings. Phoria's sustained grab differs from ARSA's single shove and automatic recovery.

## Reproduce

Extract the official Linux archive and keep all files together. Add the official Linux x86_64 Godot 4.7.2 binary and the project probe from `observe.gd.txt` as `observe.gd` in the same temporary directory. Run there.

```sh
sha256sum Phoria-3.8.2-Linux-x64.tar.gz Phoria.pck
./Godot_v4.7.2-stable_linux.x86_64 --version
run_dir=$(mktemp -d)
for i in 1 2; do
  mkdir "$run_dir/boot-$i"
  XDG_DATA_HOME="$run_dir/boot-$i" timeout 45 ./Phoria.x86_64 \
    --headless --max-fps 60 --quit-after 750 > "$run_dir/boot-$i.log" 2>&1
  grep -E 'startup: ready|Failed to load script' "$run_dir/boot-$i.log"
done
for i in 1 2 3; do
  mkdir "$run_dir/probe-$i"
  XDG_DATA_HOME="$run_dir/probe-$i" timeout 75 ./Godot_v4.7.2-stable_linux.x86_64 \
    --headless --main-pack Phoria.pck --fixed-fps 60 --script "$PWD/observe.gd" \
    > "$run_dir/probe-$i.log" 2>&1 || exit 1
  grep '^A1 ' "$run_dir/probe-$i.log"
  grep -q '^A1 30 reset .*"replaced":true' "$run_dir/probe-$i.log" || exit 1
done
```

For visual acceptance, repeat the miss, grab and rotation on desktop before releasing. Check that the dummy stays visible without jumping, then press Reset here. Native Windows, image quality, sound and FPS were untested. No game assets were ported.
