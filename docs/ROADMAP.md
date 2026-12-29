# Kvartal 01 roadmap

Game status on 2026-12-27, checked against `690ae3a`. [Design decisions](DESIGN.md)

**Goal.** An open-world first-person game in one Russian district. Walk, drive, fight opponents who react to you, damage vehicles and buildings, and play story missions.

**Today.** The linked Windows build includes #413–420, #422 and #423. Drive the Niva, switch weapons, take Yarik to Room 203 and restart in the courtyard. Main also includes later fixes and tests. Character scale and your playtest remain open. Systems describe the source changes in this branch. Check them in the combined Windows build.

## P1 progress · 8 of 9 tasks complete

[Windows build 6f4ed57](https://github.com/rullina/kvartal01/actions/runs/51990485469) · Two hosted runs passed. On Windows the game started normally, both scripted drives passed, and Yarik led the way to Room 203, returned to the car and fired three covering shots. Local runs were muted and did not measure sustained FPS.

1. **P1.5 · Set character heights** — The school entrance now measures 1.80 × 2.30 m. Once you confirm the heights below, we can rerun the scale check.
2. **P2.3 · Give one officer a search routine** — After a shot, hide behind the Niva and move away. The officer should check your last known position and need a new clue to find you.
3. **P2.4 · Finish the encounter** — Make walls stop shots, show where hits came from and restart on death. Then test four opponents and fleeing civilians in P2.6.

## Foundation

- **One game.** Every feature goes into the one game build. A test scene exists only to answer a question; then its result moves into the game.
- **One physics world.** Anything that touches the environment lives in Unity PhysX, or in an engine that receives the same walls, ground and cars.
- **One damage path.** Bullets, knives, cars and explosions use the same damage rules and events (Contracts).
- **True scale.** 1 unit is 1 m. Player 1.74 m, eyes 1.59 m. Door openings at least 1.2 by 2.3 m.
- **Speed budget.** Target 60 FPS on your PC. Each phase ends with a frame-time log.
- **Testing and acceptance.** A task is done when it is in the game build and automated checks pass. It is accepted only after you play it.
- **Purchases.** You choose what to buy.

"You" means the owner.

## Needed from the owner

- Try one lap, one reload and one restart. Drive and brake, switch camera, get out, fire and reload, then restart from Esc. Tell us the first awkward moment, sound issue or stutter.
- Do these heights look right? The officer measures 1.838 m, each civilian 1.818 m and Yarik 1.340 m with his cap. Keep or adjust these targets and say whether to count his cap.

## P0 · Clean base (active)

One plan, no half-finished work, the big choices made.

**Exit:** The roadmap is on main, open pull requests are merged or closed, and the enemy physics test is agreed.

| Task | Done when | After | Model |
|---|---|---|---|
| P0.2 Close the original review queue (done) | The original batch closed, including #382, #373 and the translation changes. |  | Sol Medium |
| P0.3 Fix the combat room camera and eye height (done) | After #382, the driving camera stays behind the Niva and the arena eye height is 1.66 m. |  | Sol Medium |
| P0.4 Keep the model kit safe (done) | Unity and DemoCompare stage the kit from democompare-model-kit-v1. If that copy is unavailable or fails SHA-256 verification, staging verifies and uses the original release. |  | Sol Medium |

## P1 · One game (Current phase)

Walk, run, drive and shoot in one build, from one download.

**Exit:** On your PC from one ZIP: walk, run, crouch, jump, climb steps; enter and leave the Niva; the camera follows; fire and reload the M1911 and AKX200, then use the knife; restart; no crash; a frame-time log is saved.

| Task | Done when | After | Model |
|---|---|---|---|
| P1.1 Game assembly and one build (done) | CI builds Kvartal01.exe from a new Game module with the courtyard content; it starts in the game with no flags. |  | Sol High |
| P1.2 Move test labs out of the game build (done) | The player contains no lab scene or lab module; lab checks run in a separate manual job. | P1.1 | Astra High |
| P1.3 Split the Niva pilot into walking, driving and camera parts (done) | No behaviour change; current tests and route check pass. | P1.1 | Sol High |
| P1.4 Real player controller (done) | The already written controller (Core/Player) drives the player: run, crouch, jump, stairs, 1.74 m body, 1.59 m eyes. A PlayMode test covers each. | P1.3 | Sol High |
| P1.5 One scale standard (active) | The report in #414 checks school openings against a 1.20 × 2.30 m minimum and the Niva against its reference. The entrance now measures 1.80 × 2.30 m. Verify character heights within 3 cm of approved targets once those targets are set. | P1.1 | Sol Medium |
| P1.6 New car camera (done) | Centred chase view, smooth, avoids walls, free look that returns; no jumps on a scripted lap. | P1.3 | Sol High |
| P1.7 Weapons in the game (done) | M1911, AKX200 and knife work in the game with their arms; hits use the shared damage rules; the build fails if the weapon pack is missing. | P1.1, P0.2 | Astra High |
| P1.8 Physics settings and frame-time log (done) | The project saves the 20 ms physics step and game collision layers. F7 toggles frame times and CSV logging in the courtyard. | P1.1 | Astra High |
| P1.9 Pause, restart, settings (done) | Restart from pause on foot or while driving. Restore the starting player and car and keep mouse sensitivity, volume and field of view. | P1.1 | Astra High |

## P2 · Enemies that fight (next)

Enemies see, hear, decide, move, shoot back, keep balance and fall believably. All adults.

**Exit:** A fight against four enemies who move, use cover, shoot back, stagger, fall, get up and react to walls and stairs, at 60 FPS on your PC.

| Task | Done when | After | Model |
|---|---|---|---|
| P2.1 Physics test: PhysX, ARSA or Open Delirium++ (active) | Compare PhysX, ARSA and Open Delirium++ on stairs, at a wall and in a car impact. You chose the comparison on 25 December and added Open Delirium++ on 26 December for personal use. The engine choice remains open. |  | Astra High |
| P2.2 Walking on the map (done) | Enemies path around cars and walls and pick another route when blocked. | P1.1 | Astra High |
| P2.3 Senses and decisions (active) | One officer patrols, investigates sound, tracks by sight, searches the last known position, takes cover, flanks and retreats. Log each change. After losing sight, the officer needs new evidence to find you. Draft #400 tests simulated bodies. | P2.2 | Astra High |
| P2.4 Shooting, player health, restart (next) | The officer can already return fire. Show hit direction, block shots at walls and restart after player death in the full encounter. | P2.3 | Sol High |
| P2.5 Balance and reactions in the game | A light hit does not stop the fight; a heavy hit drops the enemy, who gets up on the floor, outside walls. | P2.1, P2.3 | Astra High |
| P2.6 Squad of four and fleeing civilians | Four enemies hold different cover; civilians move away from shots. | P2.4 | Astra High |

## P3 · Cars that drive and break (later)

Believable weight and suspension, and damage that changes how the car drives.

**Exit:** Drive a test loop with bumps, hard braking and turns; a crash visibly and mechanically changes the car; restart repairs it.

| Task | Done when | After | Model |
|---|---|---|---|
| P3.1 Choose the vehicle physics (done) | You chose to tune the existing Niva model in #421. No vehicle package purchase is needed. | P1.1 | Sol High |
| P3.2 Handling (active) | Handling changes from #423 are in the Windows build. Check progressive braking, steering, suspension, surface grip and rollover in scripted slalom, braking and bump runs, then judge the feel on your PC. | P3.1, P1.6 | Astra High |
| P3.3 Mechanical damage | A front-corner hit makes the car pull; tyres, engine and lights can fail; restart repairs. | P3.2 | Sol High |
| P3.4 Cars against people and bullets | Run-overs, cars as cover, bullet damage. | P2.5, P3.2 | Sol High |
| P3.5 Second car | A UAZ or police car drives with its own settings. | P3.2 | Sol Medium |

## P4 · The district (later)

An open district you can cross without loading screens.

**Exit:** Drive from one end of the district to the other at 60 FPS, by day and in the evening.

| Task | Done when | After | Model |
|---|---|---|---|
| P4.1 Stand-in district | The existing district builder (132 blocks of data) runs in the game until your map arrives. | P1.1 | Sol High |
| P4.2 Streaming and distance detail | The world loads in cells with simpler far models and hidden-object culling. | P4.1 | Astra High |
| P4.3 Walk and drive in Tavda (done) | Your files are imported with collision and you can walk and drive on them. | P4.2 | Sol High |
| P4.4 Day, evening and weather | Lighting changes across the whole district. | P4.1 | Sol High |
| P4.5 People and parked cars across the district | Enemies and civilians appear near the player within a frame-time budget. | P2.6, P4.2 | Sol High |

## P5 · Destruction and fire (later)

Windows, props and some walls break; fire spreads.

**Exit:** Break windows and a wall and watch fire spread in the district without dropping below 60 FPS.

| Task | Done when | After | Model |
|---|---|---|---|
| P5.1 Glass and props everywhere | Any marked window breaks; marked props move. | P4.1 | Sol High |
| P5.2 Breakable walls | Marked walls break in stages with a debris limit. | P5.1 | Sol High |
| P5.3 Fire and smoke | The existing fire logic runs in the game with visible flames and smoke. | P5.1 | Sol High |

## P6 · Story, missions, cutscenes (later)

A first mission with cutscenes and saves.

**Exit:** Play one mission from start to end, save, quit and continue.

| Task | Done when | After | Model |
|---|---|---|---|
| P6.1 Objectives and saves | The written state code saves checkpoints and shows objectives. | P1.1 | Sol High |
| P6.2 Cutscene tool | Camera moves, animation and subtitles play from a timeline and can be skipped. | P1.1 | Sol High |
| P6.3 First mission | Your approved story, with your Yarik recordings and subtitles. SCENARIO.md is only a draft. | P2.6, P4.1, P6.1, P6.2 | Astra High |

## How to send your map

- ZIP files through the chat or the assets repository.
- A Unity package, or FBX or GLB with textures.
- Metres, Y up, and where the origin is.
- Terrain as a 16-bit heightmap with width, length and height range.
- One object per building, named BLD_, ROAD_, PROP_ or COL_ (simple collision).
- Which buildings can be entered, and spawn and parking points.
- Source for anything made by others.

## Systems

| System | State | Today | Problems | Phase |
|---|---|---|---|---|
| Player movement | Playable | Walk, run, crouch, jump, go prone and climb stairs. Standing height is 1.74 m and eye height is 1.59 m. The school entrance now measures 1.80 × 2.30 m. | Check movement on Windows and set character height targets. Yarik’s measured 1.340 m includes his cap. | P1 |
| Cameras | Playable | Walk in first person. In the Niva, switch between cabin and chase views. The chase camera smooths turns, moves closer near walls and recentres after free look. | Both camera views appeared in two Windows drives. Try a tight corner and judge the return from free look. | P1 |
| Vehicle handling | Playable | The Niva uses our suspension, gears, tyre grip and anti-roll bars. #423 tuned steering and braking. R in the car stops, rights and repairs it. Short driving inputs persist until a physics step. F7 pairs frame times with a driving input trace. | Try braking and steering by hand. The paved courtyard cannot demonstrate wet ground, grass or gravel grip. Police car and helicopter code remains separate. | P3 |
| Vehicle damage | Playable | Dents and lamps follow the body. The windshield cracks and stays in place. Strong nearby impacts can break the side and rear glass. On main, detached bumpers and mirrors use local bounds so their collision boxes follow the mesh at the same scale (#430). | A bent wheel does not change the steering. Tyres and the engine cannot fail yet. Check detached parts after a side impact with the car turned 90° on Windows. | P3 |
| Weapons | Playable | M1911, AKX200 and knife use the same hit rules in the courtyard. Each starts at 25 damage before hit-zone scaling. Both firearms use 32 m/s projectiles and the knife has 1.5 m reach. | Try aiming, switching, firing, reloading and knife timing. The game build requires both licensed packs. | P1 |
| Health and hits | Partly playable | The player has 100 health. The officer and all three adults use 300 with the same hit-zone multipliers. Separate arena dummies have 100 and go down at 10. On main, the player hitbox follows stance and switches off in the car (#431). The courtyard adds solid outer walls, directional hit feedback and a restart after death. | Windows build 6f4ed57 keeps a standing hitbox while crouched or prone. Unity ray tests at 0.30, 0.90 and 1.40 m passed on #431. Repeat on Windows after the fix, including seat changes. The overlay model drops queued hits when hidden or downed (#441). At 1b298e6 the game has no caller for this model. Verify directional feedback, wall blocking and death restart in the game. | P2 |
| Enemy AI | Partly playable | After the first successful Niva exit, a gunshot can alert the officer. He navigates around cars and walls to fixed cover, crouches, peeks and returns fire. Sight alone does not alert him. | Routing assumes flat ground. With no path, the officer waits and retries every 0.5 seconds. Draft #400 tests decisions on simulated bodies. The live officer still needs patrol, search after losing sight, flanking and retreat. Arena dummies do not see, decide, walk or shoot. | P2 |
| Body physics and balance | Partly playable | The officer uses a PhysX ragdoll that can get up. In the combat room ARSA and Open Delirium++ bodies can brace and briefly touch the car. Light hits disturb aim. After a fall the officer checks ground support and clearance before rising. | Each arena dummy has a flat floor and a car, without stairs, walls or other bodies. Dummies cannot walk. Check that the officer gets up on the ground and clear of walls. The three-engine comparison in #393 is separate. An extended Open Delirium++ replay showed a raised foot. Compare all three before choosing. | P2 |
| Civilians | Partly playable | Three adults are in the school. One walks back and forth after you enter the room. The three school adults seek cover from gunfire. | They share the officer’s damage rules. Check exits, blocked routes and crowding under fire. | P2 |
| World and map | Partly playable | Open Tavda with -kvTavda. The district uses a north-facing view with east on the right. Walk between School No. 1 and Kirova, read addresses, drive the Niva and restart. The courtyard remains the default. | The school and Kirova route covers part of the district. Loading all 24 cells does not verify traversal across them. The first game transfer was mirrored. Recheck the corrected view and individual sites. Detail coverage, district performance, interiors, NPCs and weather remain open. | P4 |
| Destruction and fire | Partly playable | One courtyard window bay has a shatter target and a crate can move. Fire runs in a separate test room. Two more window bays, marked crates and staged wall openings change what shots and people can pass through. | Check collision, debris limits and reset. Navigation still uses the original routes. | P5 |
| Story, cutscenes, Yarik | Partly playable | On foot, G starts or stops Yarik’s trip to Room 203 and back. T switches between follow and wait. H toggles covering fire even from the car. The Windows replay recorded three shots. | The game has no mission objectives or cutscenes yet. The story, arrival and dialogue code still need integration and your approval. | P6 |
| Sound | Playable | The courtyard has footsteps, vehicle sounds, impacts and weapon clips. | Some effects are generated. The Windows checks ran muted. Listen for missed sounds and abrupt volume changes. | P1 |
| Menus and saves | Playable | Esc opens resume, restart and settings. Sensitivity, master volume and horizontal field of view (70–110°) persist. | Check settings after relaunch. Chapters, checkpoints and save slots still need game integration. | P1 |
| Builds and speed | Playable | The Windows player starts in the courtyard. Labs use a separate build. F7 shows FPS and mean, p95 and peak frame times. It logs active play in %USERPROFILE%/AppData/LocalLow/Kvartal/Kvartal01/FrameTimes. On main, #444 adds tests from #424–429 for reloads, hit indicators, doors, frame statistics, crowd alerts and footsteps. | The 60 FPS target needs a measured play session on the target PC. Automated drives establish route completion only. The comparison drafts #433 and #445 are separate from the game. | P1 |

## Previous plan

Sandbox milestones M0–M4 (19 December 2026) are folded into P1. M4, two Win64 runs accepted on the owner’s PC, was never accepted. [Previous roadmap](https://github.com/rullina/kvartal01/blob/690ae3a/docs/ROADMAP.md).
