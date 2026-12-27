# First-person shooter audit

The December 16, 2026 audit used `f5568a0`. The December 17 step 9 package used `aa8af01`. See the [FPS rules](fps-rules.md).

Code addressed 20 of 21 P0–P3 findings. The owner deferred healing (#4). Section 3 still requires playtesting.

**P0** blocks play or breaks core mechanics. **P1** noticeably affects the experience. **P2** covers polish. **P3** covers small fixes.

## 1. Keep these features

| Feature | Source | Why it works |
|---|---|---|
| FOV of 62° vertical ≈ 94° horizontal at 16:9 | `player.gd` | Within the 90–100° desktop range |
| Speed, jump and gravity | `player.gd` | Walking at 3.48 m/s, running at 6.0 m/s and jumping 0.89 m are within typical ranges |
| Crouch and prone with a headroom check | `player.gd` | Standing up never traps the player |
| Door prompt “E”, leaf opening into the corridor and a ghost layer for the leaf | `door_leaf.gd`, `door_use.gd` | The player clears the door |
| Enemies peek from cover, fire bursts and pause. SWAT includes a shield carrier | `police_ai.gd`, `swat_shield.gd` | Players can read the cover, peek and burst cycle |
| Hit marker, ammo count and red low-ammo warning | `hud.gd`, `ammo.gd` | Basic feedback is in place |
| Audio buses with a limiter, indoor and outdoor mixes, tails and a voice path that bypasses muffling | `buses.gd` | A basis for keeping important cues audible |
| Footsteps by distance, less frequent when crouching or prone | `player.gd` | Cadence follows movement |
| Automatic quality reduction and F11 | `quality.gd` | Fallback on slower hardware |
| Animated arms, reloads, casings and muzzle smoke | `weapons/` | Weapons feel tangible |
| Ragdolls, body weight and destructible walls | `bodies`, `school` | Physical presence reminiscent of GTA 4 and Hatred |
| Room 203 defense checkpoint that restarts the wave | `defense.gd` | A model for other scenes |

## 2. Code findings in priority order

| ID | Priority and status | Finding and change | Rule | Source | Action or target | Area |
|---|---|---|---|---|---|---|
| 1 | P0 → **done** | Openings were 1.0×2.15 m, some 0.9 m wide, for a 0.58 m capsule. Interior doors in `school.gd` now use `DOOR_W := 1.2` and `DOOR_H := 2.3`. Only restroom doors remain 0.9 m wide. Step 1 raised the rear exterior door from 2.25 to 2.30 m (`F1 + DOOR_H`) and matched the trim and `_entry_door` leaf. Static check in `tools/check_fps_audit_p0.py`. | 2, 3 | `school.gd` (`D1/D2` in `_partitions`, `_ext`, `_door_frames`) | School navmesh updated. Test armed traversal and group movement through the new openings on PC. | school |
| 2 | P0 → **done** | No settings or rebinding. Added FOV 70–110, sensitivity, Y inversion, bob, shake, subtitles, objective marker, quality, 7 audio buses and key rebinding. Test in `tests/preferences.tscn`. Step 1 aligned `downed_label` in `hud.gd` with `Settings.key_name(KEY_B)`. | 12.3 | `scripts/core/settings.gd`, `settings_panel.gd`, `hud.gd`, `player.gd` | Open settings from pause. Save values in `user://settings.cfg`. | core |
| 3 | P0 → **done** | Esc did not pause. `KEY_ESCAPE` now sets `get_tree().paused` and clears held actions. Test in `tests/pause.tscn`. | 12.4 | `scripts/core/menu.gd` | Esc opens Resume, Settings, Restart and Exit («Продолжить / Настройки / Заново / Выход»). | core |
| 4 | P0 → **deferred** | Health only drops. No regeneration, medkits or finishing move. A player left at 20 HP stays there for the rest of the chapter. | 12.6 | `player.gd` (no matches for `heal` or `regen`) | **The owner deferred medkits on December 16, 2026 and confirmed on December 17, 2026. Revisit later.** Joke proposal only. A teammate calls out where to heal (“хилься”) and throws a pile of “Кузя Лакомкин” corn puff bags (a product name, not a character). The player picks them up and eats to regain health. The author proposed the lines and packaging. Neither is approved. Needs pickup by E or contact, a bag model, eating sound, `player.heal(amount)`, a teammate throw and limited stock. The owner chooses the teammate. | core, yarik, story |
| 5 | P0 → **done** | Only a border and a number by `♥` indicated damage. Added `player.damage(amount, origin)` and `tests/feedback.tscn`. | 12.5 | `scripts/core/damage.gd`, `damage.gdshader`, `player.gd`, `hud.gd` | Show 2D direction arrows at screen edges, vignette and desaturation at `hp ≤ 30`, and a pulse on the `UI` bus. | core |
| 6 | P1 → **done** | Death used to reload the scene. Added 8 checkpoints from the courtyard through the defense of 203, a SHA-256 slot at `user://checkpoint.save` and `tests/checkpoint.tscn`. Checked in step 2. | 12.7 | `scripts/core/checkpoint_store.gd`, `chapter.gd`, `snapshot.gd` | Checkpoint the corridor run, stairs and classroom. Resume in 5–10 s. | core, school |
| 7 | P1 → **done** | No persistent objective. Added the Objective («ЦЕЛЬ») banner and a projected 3D marker with an edge arrow. Settings can disable the marker. Checked in step 2. | 8.1, 8.8 | `scripts/core/objectives.gd`, `scripts/core/settings.gd` | Show the objective («Цель: …») and optional waypoint. | story, core |
| 8 | P1 → **done** | Help stayed on screen in combat. Removed the persistent `info.text` banner. Moved bindings to Pause → Settings → Controls («Настройки → Управление»). Checked in step 2. | 12.1 | `scripts/hud.gd`, `scripts/core/settings_panel.gd` | Show help in pause or for the first 30 seconds. | core |
| 9 | P1 → **done** | HUD sizes were fixed. Set `window/stretch/mode="canvas_items"`, `aspect="expand"`, `1600×900` and dynamic `_scale_ui()` in `settings.gd`. Checked in step 2. | 12.2 | `project.godot`, `scripts/core/settings.gd` | Check `canvas_items` scaling at 1440p and 4K on PC. | core |
| 10 | P1 → **done** | Automatic quality used a fixed 38 FPS threshold. Step 2 added `FPS_FLOOR := 50.0`, `Settings.fps_floor` from `30..60` in steps of 5 and `--fps-floor=30..60`. | 10.1 | `scripts/quality.gd`, `scripts/core/settings.gd`, `settings_panel.gd` | Target 50–55 FPS. Measure on Windows before choosing the final value. | core |
| 11 | P1 → **done** | Surface sounds and run/crouch volume. Step 2 extended `grass/metal/water` with `wood` (including parquet), `glass` (including shards) and `gravel` (including dirt), 4 variants each. Asphalt and default floors keep `boot0/1`. Detection lives in `weather.gd` and `footsteps.gd`. Test in `tests/footsteps.gd`. Step 8 ported the logic and tests to Unity in `FootstepsMix.cs`, `SurfaceTables.cs` and `PlayerFootsteps.cs`. | 9.4 | `scripts/sound/footsteps.gd`, `weather.gd`, `tools/sound/steps.py`, `audio/sfx/step_*.wav` | At least 3–4 variants per surface. Running should be louder. Listen with headphones on PC. | sound |
| 12 | P1 → **done** | Hitting an enemy and taking damage shared the `hit` sample (`player.damage` and “flesh”). `hit_cues.gd` synthesizes a click, headshot and kill cues. Incoming hits sound different. | 6.5, 12.9 | `player.gd:damage`, `sound.gd:237` | Distinguish incoming damage, hit marker and kill confirmation by sound. | sound, weapons |
| 13 | P2 → **done** | Despite `floor_snap_length 0.3` and `floor_max_angle 50°`, the player could snag on debris, trim or thresholds a few centimeters high. NPCs had `_step_up`. Now `Player._step_up` clears edges up to 0.3 m, never higher. The camera follows smoothly. Test in `tests/step_up.tscn`. | 5.3 | `player.gd` | Try 0.15, 0.25 and 0.35 m thresholds in play. Match the actors’ step behavior if needed. | core |
| 14 | P2 → **done** | The rifle scaled aim sensitivity with FOV. The AK, PM and PKM kept `view_scale` at 1.0. The base method now uses the tangent ratio. Test in `tests/ads_sens.gd`. | 4.6 | `weapon.gd:69`, `ak.gd`, `pm.gd`, `mg.gd` | Keep the FOV tangent ratio in `view_scale(z)` so aiming never feels faster. | weapons |
| 15 | P2 → **done** | Hits, kills and headshots shared one shape and color. Hits now use diagonals, headshots a star, kills a large white cross and sound. | 6.5, 12.9 | `hud.gd:_on_hit` | Give kills their own marker and sound. Use shape as well as color. | weapons, core |
| 16 | P2 → **done** | Gaps and furniture dimensions were unmeasured. Movable 14 kg desks could trap players and enemies. `tests/furniture_gaps.tscn` swept the player capsule on a 0.1 m grid in every room. Tables split the cafeteria into 7 regions. A table and chairs bisected the staff room. Benches left a dead end in the changing rooms. Tucked chairs in and narrowed a bench and table. | 2, 3.3 | `furnish.gd` | Measure gaps by ray or capsule in each room. Keep results in `tests/`. | school |
| 17 | P2 → **done** | Sills were 0.6 m on floor 1 and 0.8 m on floor 2. In step 8 the owner chose `SILL_H := 0.95` m on both floors. Set `ROWS := [2.52, 6.27]`, tied the window above the rear door to `ROWS[1]` and matched `WIN_Y := 6.27` in `strafe.gd`. Kept `WIN = 1.62×1.94` m. Ceiling gaps are 0.56 / 0.96 m. Crouched `EYE = 1.01` m gives +0.06 m above the sill. Re-exported `tests/golden/yarik_golden.json`. | 2 | `school.gd:WIN`, `ROWS`, `strafe.gd:WIN_Y` | Check sightlines and collisions in both stances on PC. | school |
| 18 | P2 → **done** | Step 3 widened the main stairs from 1.5 to 1.8 m into free space on the left (`x 7.0..10.8`). Moved the `stair_main` opening, landing and rails together. Widened the rear stairs from 1.4 to 1.8 m into the stairwell without moving walls. Routes in `assault/plan.gd` stay on the flights. Updated the `school_nav` snapshot. | 2 | `school.gd:_stairs`, `stair_main` | Test two abreast and group movement on PC. | school |
| 19 | P2 → **done** | Red was the only cue. Step 3 added the Colorblind palette («Палитра для дальтоников»), `Settings.colorblind` and `feedback_palette()`. Hit markers, critical HP and ammo, damage arrows and vignette switch to high-contrast cyan and amber. Shapes and sounds remain distinct. | 12.9 | `scripts/core/settings.gd`, `settings_panel.gd`, `hud.gd`, `damage.gd`, `damage.gdshader` | Combine shape, sound and a selectable colorblind mode. | core |
| 20 | P3 → **done** | No crosshair choice or hide option. `Settings.bob` was already on `main`. Step 4 added `Settings.crosshair` («Крест / Точка / Скрыть»), cached the palette and moved the PKM heat gauge and scope dot to `feedback_palette()`. | 4.2, 12.3 | `scripts/core/settings.gd`, `settings_panel.gd`, `hud.gd` | Offer cross, dot or hidden crosshair and camera bob settings. | core |
| 21 | P3 → **done** | Q slowed time even in release builds. Step 4 gated `KEY_Q` on `OS.is_debug_build()` and hid its `KEY_Q` settings row in release builds. | 5.7 | `scripts/player.gd`, `scripts/core/settings_panel.gd` | Keep slow motion debug-only. | core |

## 3. Checks that require play

Record manual results in the PR and in `docs/streams/<label>.md`. Keep the original check IDs.

| ID | Check | Rule | Method |
|---|---|---|---|
| А | Can the armed player, Yarik and the fighters clear every school door, staircase and partition without getting stuck? | 3 | Traverse every door on floors 1 and 2. Repeat with bodies and furniture in the opening. |
| Б | Can players spot black-clad SWAT and officers in dark corridors, smoke and blackouts? | 7.1 | Use `tools/shots.sh` at the darkest points and play through them. |
| В | Do fighters shoot through one another? Do Yarik or defenders block the line of fire? | 7.10 | Watch the Room 203 defense from the player’s position. |
| Г | Are waves fair? Check where enemies enter, whether they spawn behind the player and whether the rear stairs give enough audible warning. | 7.4 | Watch direction and listen for cues across three defense waves of 4/5/6. |
| Д | Can a player identify the objective within 10 seconds on the road, climb, corridor, hatch and defense segments? | 8.1 | Watch a newcomer play without prompting. |
| Е | Check time to death and the 7–9 hit estimate at 100 HP, 15 damage from police and 12 from SWAT. | 6.8 | Repeat the corridor run and defense several times. |
| Ж | Check voice clarity over combat. Shots must stay tolerable and explosions and helicopters must leave dialogue audible. | 9 | Use headphones and speakers. The [build 32 log](https://github.com/rullina/kvartal01/blob/archive/godot/docs/archive/STATE-32.md) records software measurements only. |
| З | Measure corridor FPS on Windows with a GPU and dozens of characters running together. | 10.1 | See queue 1 in `HANDOFF.md`. |
| И | Assess nausea and comfort with camera bob, 94° FOV, recoil, helicopter shake and smoke. | 4 | Play at least 20 minutes straight. Ask a second player. |
| К | Check AK and PM aiming and reload feel, weight, pace, reload duration and sound. | 6 | Play with both weapons. Compare pacing with CoD. |
| Л | Check cursor behavior, Esc, pause, resume and restart without leaks. | 12.4 | Test manually. |
| М | Are subtitles always visible and readable on light and dark backgrounds without covering the crosshair? | 12.8 | Check every scene with Yarik’s lines. |

## 4. PC acceptance

- In Godot 4.6.2, check doors, stairs, crouched sightlines and sill collisions on both floors. The school PR updated the school navigation snapshot and Yarik’s reference trace.
- On Windows, check the HUD at 1440p and 4K, crosshair settings, the colorblind palette, disabled Q slow motion in release builds and corridor FPS on the owner’s GPU.
- Listen to the new footsteps on headphones. In Unity Editor, check clip assignments for the three new surfaces, `PlayerFootsteps` configuration and the on-screen damage effect.

## 5. Deferred owner decision

Healing (#4) remains deferred. The owner still needs to decide on dialogue, appearance and mechanics for the “Кузя Лакомкин” corn puff idea.

## 6. Step 9 checks

| Package | Verified on Linux |
|---|---|
| School | Godot 4.6.2 import and smoke tests, navigation snapshot comparison, two byte-identical Yarik trace exports and 93 `Kvartal.Story.Tests` tests. [PR #94](https://github.com/rullina/kvartal01/pull/94) |
| Core | Godot 4.6.2 import and smoke tests. After aligning screen effect properties with URP, static checks passed for 15 shaders and 107 HLSL stages compiled with a URP stub. [PR #95](https://github.com/rullina/kvartal01/pull/95) |
| Sound | Byte-for-byte reproduction of 12 WAV files, `footsteps.tscn` in Godot, 25 SoundDsp tests including three rain parameter comparisons with Godot, and 41 AdapterCheck tests with Unity stubs. [PR #96](https://github.com/rullina/kvartal01/pull/96) |

The combined school, core and sound tree passed a clean import and full Godot 4.6.2 regression. All 51 scenarios exited with code 0.

`python3 tools/check_fps_audit_all.py` runs six static comparisons across sources, WAV files and test data. All six passed on the combined step 9 tree. Compilation, gameplay and audio require separate Godot, .NET and Unity runs. The Unity check in this package covers footsteps and their classification. Rain volume and pitch for new surfaces are checked separately.
