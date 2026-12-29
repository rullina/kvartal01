# First-person shooter design rules

Use this guide across all workstreams. Judge shooting by the feedback from the camera, sound and animation. The [owner's references](DESIGN.md#references-13) are Ready or Not and Bodycam for that feel, Max Payne 3 and GTA IV for character behavior and physics, Battlefield for destruction, Call of Duty for direction and Hatred for a bold authorial voice.

Review the metrics in section 2 before adding a scene, model, weapon or enemy. Use the final checklist before opening a PR. See [the audit](fps-audit.md) for recorded violations. Implementation notes, scripts and audio buses describe the original Godot baseline. Check the current Unity port separately.

- **[Source]** has a reference at the end.
- **[Practice]** recalls common industry practice without a citation. Treat it as a starting point.
- **[Project]** records a team or owner decision.

**Design for how the world feels to the player.** Real dimensions can make doors and corridors feel cramped and small. Realistic sound levels can make important cues too quiet. Widen openings, make cover obvious, shape the mix and separate enemies from the background. Keep models, materials, light and animation believable.

## 1. Ten core rules

1. **Keep the player moving.** Widen openings, gaps between furniture and stairs (section 3).
2. **Make the next objective clear within 10 seconds** without consulting help (section 8).
3. **Show where shots come from and why the player died.** Use directional damage cues, sound and recognizable enemies (sections 6–7).
4. **Make enemies stand out.** Separate their silhouettes and brightness from walls, light and smoke (section 7).
5. **Keep fights fair.** Let players see and hear opponents before the first shot. Avoid spawning behind them. Signal heavy hits in advance.
6. **Respond immediately.** Avoid perceptible input lag. Offer sensitivity and FOV controls.
7. **Keep frame delivery stable.** Prefer 60 FPS on medium settings to richer visuals at 30.
8. **Let sound guide combat.** Keep important cues above ambience and voice above everything (section 9).
9. **Make violence felt.** Show and play the consequences of shots. The owner's limits always apply (section 11).
10. **Play the game as well as running tests.** A newcomer should complete a section in 10 minutes without hints (section 12).

The owner specifically prioritizes high FPS. For physics and effects acceptance, record resolution, settings, PC configuration and frame time during regular play and under load from bodies, the car, fire and destruction. Compare the same route and report p95 and p99 frame times.

<a id="2-таблица-метрик-единая-для-проекта"></a>
## 2. Project metrics

Dimensions are in meters. The baseline comes from code on 2026-12-16. The first-person scale workstream proposed the targets. Resolve discrepancies in this table.

| Metric | Baseline | Target | Basis |
|---|---|---|---|
| Player capsule diameter | 0.58 | 0.58–0.7 | [Practice] |
| Height / eye height | 1.74 / 1.59 | Keep both | [Practice] |
| Clear opening for combat and story doors | 1.0×2.15 (utility rooms 0.9) | At least 1.2×2.3 | [Source] Arma uses 1.25×2.37. Source doors are 1.4 times player height. [Practice] About two capsule diameters wide |
| Utility-only door | 0.9 | 0.9–1.0 | [Source] Arma lists 0.9×2.0 as rare |
| Main and side entrances | Entrance doors 2.1, sides vary | Main about twice the side width, at least 1 m wider | [Source] Game Developer, Level Design for Combat |
| Clear corridor after furniture | Floor 1 at 3.0, floor 2 at 4.0 | At least 3.0, preferably 3.5–4.0. Allow 1.5–2.0 only for short stretches | [Practice] |
| Gaps between desks and furniture | Unmeasured | At least 0.9, main route 1.2 | [Practice] |
| Ceiling | 3.45 (floor 1), 3.85 (floor 2) | Typically 2.7–3.3. Do not raise further | [Source] Arma 2.7–3.3 |
| Stair step | Rise 0.156, tread 0.375 | Rise 0.15–0.19, tread at least 0.28 | [Source] Arma 0.19 / 0.30 |
| Stair width | 1.5 | 1.5–1.85 (two fighters cannot walk abreast at 1.5) | [Source] Arma 1.85 typical, 1.25 rare |
| Threshold without jumping | No step-up, capsule and `floor_snap` 0.3 | Automatic step-up to 0.3–0.4 | [Source] Halo 0.37 [Practice] |
| Jump height | 0.89 | 0.8–1.1 | [Practice] |
| Low cover (crouching) | Unmeasured | 1.0–1.15 | [Source] Arma 1.15 |
| High cover (standing) | Unmeasured | 1.8–1.85 | [Source] Arma 1.85 |
| Sill used as firing cover | 0.6 (floor 1), 0.8 (floor 2) | 0.9–1.0 | [Practice] |
| Window size | 1.62×1.94 | Keep | |
| Climb-over threshold | None | 1.4 (jump or mantle below that) | [Source] Arma 1.45 |
| Walk / run | 3.48 / 6.0 m/s | 3.5–4.5 / 5.5–7 m/s | [Practice] |
| Aiming speed | 2.15 m/s | — | |
| Normal FOV | 62° vertical ≈ 94° horizontal at 16:9 (88° at 16:10, 109° at 21:9) | 90–100° horizontal, slider 70–110 | [Source] PC Gamer gives 90 as typical on PC, 60 on consoles [Practice] |
| Aiming FOV | 48° ≈ 77° horizontal | — | |
| Walking camera bob | 0.026 m | At most 0.03, with an off switch | [Practice] |

Godot's `Camera3D.fov` defaults to vertical (`keep_aspect = KEEP_HEIGHT`). Players think in horizontal degrees. Give both values in code comments.

## 3. Scale and space

1. The camera, FOV and capsule make real dimensions feel small [Source]. Enlarge doorways, passages and furniture gaps individually. Scaling the world also shifts ceilings, textures and navigation meshes.
2. Allow at least two capsule diameters through door frames. Fully open leaves must clear the path. The school uses a ghost layer in `door_leaf.gd`.
3. Leave space for an enemy, a body, furniture and the player. Measure clear corridor width after cabinets, bodies, debris and open doors.
4. Give each bottleneck a bypass or a purpose. A long narrow corridor without cover works only as a deliberate scare.
5. Each corner should hide an enemy or guide the eye.
6. Check moving objects including doors, stretchers, crates and gurneys. If a player holding a weapon cannot pass, treat it as a scale bug.
7. Light and label high and low viewpoints such as second-floor windows, stairs and the hatch. Players rarely look up [Practice].
8. Fit new assets to the table. Scale oversized pack assets in the scene and leave the shared capsule unchanged.

## 4. Camera and view

1. Let players adjust FOV. Default to 90–100° horizontal [Source].
2. Keep bob gentle and optional. Strong bob, shake, motion blur and wide fisheye distortion can cause nausea [Source].
3. Let camera recoil decay quickly (50–100 ms per shot) [Practice]. Keep aim controllable.
4. Flinch on damage and recover within 0.3 s.
5. Prevent weapon clipping. The camera's `near` value of 0.03 is already small. Lower the weapon near walls [Practice].
6. Scale aiming sensitivity with FOV so hand movement feels consistent [Practice].
7. Blood, dust and flash effects must never obscure more than a third of the frame for over a second.

## 5. Movement

1. Reach speed in 0.1–0.15 s and brake slightly faster to stop in place [Practice]. Slower GTA 4-style weight is acceptable only in story scenes.
2. Preserve shooting while jumping, crouching or prone. Require headroom to stand, as in `player.gd`.
3. Automatically clear thresholds, baseboards, door frames and debris up to 0.3 m [Source].
4. Keep stairs smooth without bouncing on individual steps.
5. Use one key to climb ladders in either direction and allow free look.
6. Apply fall damage only from 3 m or higher. Give an audible warning [Practice].
7. Slow motion (Q) is a debugging feature. Keep it out of combat.

## 6. Weapons and shooting

1. Show muzzle flash, play the shot and recoil the weapon model in the input frame.
2. Give each weapon a distinctive sound, recoil and cadence. Identify it by ear alone [Practice].
3. Standing and aiming should put shots on target. Increase spread with sustained fire and running, never arbitrarily [Practice].
4. Make reloads clear. Keep the magazine, reserve, click and red low-ammo counter. Allow 1.5–2.5 s for pistol and assault rifle reloads [Practice].
5. Use a hit marker, sound and a visible reaction such as staggering or falling. Signal kills separately [Practice].
6. Keep tracers and smoke clear of the target.
7. Allow cancellation and switch weapons within 0.5 s.
8. Out of 100 health, weak enemies deal 5–10 damage and strong ones 15–25. Aim for death after 4–10 hits. Single-hit death requires deliberate design [Practice].
9. Vary reverb between indoor and outdoor shots. Existing buses include `RoomShots`, `YardShots` and `Tails`.
10. Check every corner and doorway for weapon clipping.

## 7. Enemies and combat

1. Separate enemies from walls and light by silhouette, color and brightness. Dark SWAT against a dark wall needs a flashlight, flash or window for contrast [Practice].
2. Telegraph attacks with a shout, pause, laser, light or a wait behind cover. Delay the first shot [Practice].
3. Distinguish sides by silhouette and color even in smoke or red light [Practice].
4. Never spawn enemies in view, behind the player within 15 m or at point-blank range [Practice]. Waves come from a known direction. Signal a new route such as the back stairs with sound in advance.
5. Alternate peaks and lulls. Limit continuous shooting to 60–90 seconds before a break [Practice].
6. Provide cover within 3–5 m of the player and an escape route in every firefight. Use the table's low cover for crouching and high cover for standing.
7. Close range is 0–10 m, medium 10–30 m and long 30 m or more. School sections are mostly close range. Account for that in the PM, AK and AI design [Practice].
8. Enemies stagger, duck or fall when hit. GTA 4 illustrates weight and Hatred makes violent consequences clear [Practice].
9. Match reactions to hits. A leg hit causes a limp and a head hit a fall. Simplified equal damage still requires visible feedback.
10. Companions including Yarik and the fighters clear passages, open doors themselves and block the player's line of fire for at most one second [Practice].
11. Prevent accidental on-screen ally deaths before a cutscene unless scripted [Practice].

## 8. Navigation and objectives

1. Show a short objective line such as `Objective: …` (`Цель: …` in Russian) and optionally an arrow or marker. Players needn't remember Yarik's words [Practice].
2. Draw the eye with a bright patch, movement, sound or color before relying on an arrow [Practice].
3. Make landmarks distinct at a distance. Use stairs, a burning window, a red door or a helicopter to distinguish similar corridors.
4. Number school rooms (101, 203…) and make signs legible from 10 m [Practice].
5. Explain dead ends with or without rewards. Make locked doors look locked and retain the E prompt on usable ones.
6. Avoid invisible barriers on seemingly open paths. Block the sightline or label the obstacle.
7. Avoid accidental spoilers. Never light an irrelevant door like an objective.
8. Allow replay of cutscenes and lines on demand. Leave the objective visible if a hint is missed.

## 9. Sound

1. Prioritize story dialogue, damage taken, incoming shots, the player's shots, enemy footsteps and ambience, in that order [Practice].
2. Shape levels for play. Soften and cap deafening indoor shots. The master bus has a limiter.
3. Let an explosion stand out more in quiet surroundings. Duck ambience during loud events and restore it afterward, as Battlefield does systematically [Practice].
4. Provide several footstep variations per surface, separate walking from running and make steps audible from 8–15 m. Cover corridor tile, parquet, linoleum, glass, gravel and earth [Practice].
5. Limit post-blast concussion, ringing and muffled hearing to 2–5 seconds. Keep Yarik and prompts audible.
6. Give voice the most clarity and its own volume control (`Voice` bus). Subtitles are mandatory and enabled through settings [Project].
7. Distinguish indoor and outdoor sound. Walls, windows and doors attenuate it (`Occluded` and `Hidden*` buses).
8. Listen on headphones and speakers. A number such as –12 LUFS cannot replace listening.

## 10. Graphics, light and performance

1. Target 60 FPS on a midrange GPU with a minimum of 45. The worst combat dip matters more than the average [Practice].
2. Check draw calls, triangles, video memory and shadows in each PR's CI comment (Godot baseline, `tools/shots.sh`).
3. Distinguish day from night. Retain detail in dark corners and use only enough bright areas to guide the eye.
4. Dust, smoke and fire must leave enemies and objectives visible. School fire smoke already has a layer limit. Check the prone view.
5. Distinguish concrete, wood, glass, metal and blood by sight and impact sound [Practice].
6. Keep bullet holes, spent cases, shards and bodies within budget. Remove excess out of view.
7. Provide a readable medium quality setting (F11 in the baseline).
8. Test on weaker hardware. GPU-free CI rendering shows relative change only.

## 11. Intensity and realism within the owner’s limits (Hatred, GTA 4)

Hatred uses clear violent consequences, a dark palette with bright blood accents and finishing moves. GTA 4 gives people and vehicles weight, treats bodies physically and makes the city feel real. Apply the principles without copying scenes [Practice].

1. Show and sound the consequences of breaking walls, shards, blood, falling bodies and a crowd running and screaming.
2. Give falling bodies weight. Objects respond to impacts. Convey helicopter impacts and explosions through camera and sound.
3. Give glass, wood, concrete and curtains distinct responses.
4. **Keep Yarik's edge and profanity** [Project]. His tone should recall Price in Call of Duty.
5. **The owner's limits override every reference here** [Project]. Only adults can be victims at the school. No child victims. Do not create the crowd massacre scene or the machine-gun entrance without an owner decision.
6. Clarity comes first. A brutal scene fails if the player cannot follow it.

## 12. Interface, settings and accessibility

1. Keep the HUD to crosshair, ammunition, health, objective and action prompt. Move key help into pause or show it once. The baseline has a permanent top strip [Practice].
2. Scale text with resolution. Fixed pixel sizes look tiny at 4K [Practice].
3. Offer mouse sensitivity, Y inversion, FOV, master/voice/music/effects levels, subtitles, graphics and key rebinding [Source] (FOV and subtitles) [Practice].
4. Esc should pause and open settings. In the baseline it only releases the mouse [Practice].
5. Show damage direction with 2D edge arrows, indicate hit strength and signal low health through a vignette, desaturation or pulse. A red flash alone is insufficient [Source] Stephenson.
6. **Healing remains deferred by the owner** [Project]. No medkits for now. The design goal is a way to recover health, such as regeneration (Call of Duty), kits or finishing moves (Hatred). A joke for later has a teammate call out where to heal and toss a pile of “Кузя Лакомкин” corn puff packets for the player to eat. Any healing system must announce the location in advance, make the item visible from afar and limit supply.
7. Return to the last checkpoint within 5–10 seconds of death. Avoid restarting the chapter [Practice].
8. Name the speaker in subtitles and keep them readable against any background [Project].
9. Reinforce color with shape and sound for enemies and hit markers. Red alone is insufficient [Practice].
10. Show each hint once when needed and dismiss it after the action [Practice].

## 13. Cutscenes, voice and pacing

1. Allow skipping cutscenes (Space already works on the road). Let the player read Yarik's lines.
2. Let Yarik lead on the move with short commands tied to actions. Avoid lectures [Practice].
3. **The owner records Yarik's voice** [Project]. Use text placeholders. Never substitute synthetic speech.
4. Structure each chapter around an opening, challenge, peak and release. Make each scene's difference from the previous one clear.
5. Place checkpoints before every peak and after every story scene [Practice].

## 14. Catch problems early

Three common studio practices [Practice] help here.

1. Set the metrics in section 2 before building the level. Block it out in gray boxes before art work begins.
2. Play through every PR affecting gameplay alongside automated tests. Focus on the opening 30 seconds, first fight, reload, death and return.
3. Once a week, watch a newcomer play for 10 minutes without coaching. Look for cramped spaces, sound issues and unclear objectives.

**PR checklist for a new playable section**

- [ ] The player can carry a weapon past doors, furniture, stairs and bodies without getting stuck.
- [ ] Dimensions match the table and assets fit.
- [ ] The objective is clear within 10 seconds without hints.
- [ ] Enemies stand out against the background and are distinct from allies.
- [ ] Damage and its direction are visible.
- [ ] Important sounds and voices come through without harsh peaks.
- [ ] Medium settings deliver 60 FPS. CI comments record dips.
- [ ] Subtitles and settings still work.
- [ ] The owner's limits hold, including no child victims and no crowd massacre scene.
- [ ] The PR lists unverified conditions such as Windows, GPU and headphones.

## Sources

- [Arma Reforger: Environment Metrics](https://community.bistudio.com/wiki/Arma_Reforger:Environment_Metrics) gives door, ceiling, stair and cover dimensions in centimeters.
- [Left 4 Dead dimensions, Valve Developer Community](https://developer.valvesoftware.com/wiki/Dimensions/Left_4_Dead) covers Source player and door sizes (door height 1.4 times player height).
- [Halo player stats (Bungie HEK)](https://nikon.bungie.org/misc/hek_tutorial/references/general/halo_player_stats.html) covers steps, jumps and Halo's 70° FOV.
- [Game Developer: Level Design for Combat](https://gamedeveloper.com/design/level-design-for-combat) recommends making the main entrance twice the size of a side entrance (“главная дверь вдвое больше боковой”) and testing metrics in a gym (“в спортзале”).
- [GamesRadar: Why are the doors so big in video games](https://www.gamesradar.com/why-are-the-doors-so-big-in-video-games-some-developers-explain) explains why real scale looks small.
- [Game Accessibility Guidelines: FOV](https://gameaccessibilityguidelines.com/if-the-game-uses-field-of-view-3d-engine-only-allow-a-means-for-it-to-be-adjusted/) covers FOV controls and motion sickness.
- [PC Gamer: FOV isn't everything](https://www.pcgamer.com/au/fov-isnt-everything-how-claustrophobia-makes-a-more-immersive-fps) discusses 90° on PC and 60° on consoles.
- [Stephenson: A UX Analysis of FPS Damage Indicators](https://medium.com/@jasper.stephenson/a-ux-analysis-of-first-person-shooter-damage-indicators-59ac9d41caf8) covers types of damage indicators.

The [Practice] rules come from common practice and memory. If hands-on evidence contradicts one, revise the guide and record why.
