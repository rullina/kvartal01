# Design · Kvartal 01

Ideas draw on [Godot source 306f887](https://github.com/rullina/kvartal01/tree/306f8876292e67c30eadc08cc65a255c08264e1c). The constraint and reference audit uses [75329ad](https://github.com/rullina/kvartal01/tree/75329ad3aea627d50a84d4cbb30804b4a6bc52b9). Game content as of 2026-12-19.

This catalog records game ideas, references and decisions. Entries describe intent, independent of implementation status.

[Master prompt](unity/MASTER-PROMPT.md) · [Announcement #118](https://github.com/rullina/kvartal01/issues/118)

The owner can keep, defer or remove entries. **Priority and owner decisions are independent.** Keep owner decisions until the owner changes them.

## Ideas (29)

### I-01 · District layout and architecture
**World and setting · P0 · Defer/reconsider**

- **Intent** — Keep the district, courtyard and building layout recognizable without carrying over Godot's procedural generator.
- **Approach** — Reuse content · Source evidence
- **Unity** — Build Unity scenes and prefabs from coordinates, existing meshes and exported data.
- **Acceptance** — The frame viewer shows a recognizable neighborhood and the gameplay routes are accessible.
- **Owner note (English)** — I’ll upload the map later. Gemini is working on it. Dec 18 — The Tavda map lives in rullina/map. We’ll port it later. Leave it alone for now.
- **Owner note (original)** — Я позже загружу карту. Над ней работает гемини · 18.12: карта Тавды ведётся в rullina/map, перенесём позже, пока не трогаем
- **Sources** — [scripts/district/blocks_data.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/district/blocks_data.gd), [scripts/district/district.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/district/district.gd), [tools/unity-export/district/export_geometry.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/tools/unity-export/district/export_geometry.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-02 · Models, materials and textures
**World and setting · P0 · Keep**

- **Intent** — Realistic facades, interiors, terrain, furniture and surfaces make the world believable.
- **Approach** — Reuse content · Source evidence
- **Unity** — Reuse FBX/OBJ/GLB files and PBR maps. Configure materials for URP. Compare the best available packages.
- **Acceptance** — Close and medium shots show no pink materials, scale errors or stretched textures.
- **Sources** — [assets/env/props](https://github.com/rullina/kvartal01/tree/306f8876292e67c30eadc08cc65a255c08264e1c/assets/env/props), [assets/env/tex](https://github.com/rullina/kvartal01/tree/306f8876292e67c30eadc08cc65a255c08264e1c/assets/env/tex), [docs/streams/map.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/map.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-03 · High-quality Niva model
**World and setting · P0 · Keep**

- **Intent** — A recognizable car with an interior, windows and legible instruments.
- **Approach** — Reuse content · Source evidence
- **Unity** — Evaluate the existing GLB and alternatives. Import separate parts and materials. Get approval before replacing the model if needed.
- **Acceptance** — Exterior and cabin views show the car clearly. Instruments and windows are easy to see.
- **Sources** — [assets/vehicles/niva/niva_v2.glb](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/assets/vehicles/niva/niva_v2.glb), [scripts/vehicles/drive/cabin.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/drive/cabin.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-04 · Lighting and visual quality
**World and setting · P0 · Keep**

- **Intent** — Use lighting, materials, sky and shadows to create a strong image without porting third-party shaders.
- **Approach** — Build natively · Source evidence
- **Unity** — Use Unity URP, Volumes, lights and fog. Reuse suitable HDRIs and maps.
- **Acceptance** — A real Win64 run shows a colorful, high-contrast frame with visible scenery and objects. Black or pink screens fail.
- **Sources** — [scripts/district/sky_cycle.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/district/sky_cycle.gd), [scripts/light/beams.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/light/beams.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-05 · First-person controls and camera
**Interaction · P0 · Keep**

- **Intent** — Controls feel responsive. The player moves through doors and up stairs without getting stuck.
- **Approach** — Build natively · Source evidence
- **Unity** — Use Unity CharacterController or a proven FPS controller. Check values before copying them.
- **Acceptance** — Walk, turn, run, crouch and cross the test room with responsive input.
- **Sources** — [scripts/player.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/player.gd), [docs/fps-rules.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/fps-rules.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-06 · Drivable Niva and camera switching
**Interaction · P0 · Keep**

- **Intent** — The player can enter the car, drive, stop and get out.
- **Approach** — Build natively · Source evidence
- **Unity** — Use native vehicle physics with Rigidbody or a suitable controller. Verify existing logic before reuse.
- **Acceptance** — The player can choose to leave the “School”, enter the parked Niva, drive away, stop and get out again.
- **Sources** — [scripts/vehicles/drive/chassis.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/drive/chassis.gd), [scripts/vehicles/drive/seat.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/drive/seat.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-07 · Breakable wall
**Environmental physics · P0 · Keep**

- **Intent** — Impacts change the wall. Large fragments move and settle.
- **Approach** — Build natively · Source evidence
- **Unity** — Use authorized RayFire or a built-in solution. Avoid automatic conversion of the Godot cell grid.
- **Acceptance** — On a visible test site, light contact leaves the wall intact, a hard impact creates physical debris and reset restores the wall.
- **Sources** — [scripts/school/dwall.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/dwall.gd), [scripts/school/world_breaker.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/world_breaker.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-08 · Glass and shards
**Environmental physics · P0 · Keep**

- **Intent** — Glass breaks into visible shards instead of disappearing.
- **Approach** — Build natively · Source evidence
- **Unity** — Use a prefab with intact and broken states, visual particles and a limited number of physical shards.
- **Acceptance** — In a neutral test scene the window breaks, shards fall and reset restores the pane.
- **Sources** — [scripts/school/glass.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/glass.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

<a id="i-12--декали-на-персонажах"></a>
### I-12 · Character decals
**Characters and physics · P0 · Keep**

- **Intent** — Hit marks stay attached to moving models instead of floating in midair.
- **Approach** — Build natively · Owner guidance + source evidence
- **Unity** — Lab #122 writes pigment into torso UV space. During bending, compare a BakeMesh vertex with its position calculated from two bones.
- **Acceptance** — A mark stays on a neutral adult test character during animation and a fall.
- **Sources** — [scripts/actors/gore.gd:71–83](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/gore.gd#L71-L83), [scripts/actors/hitbox.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/hitbox.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118), [https://github.com/rullina/kvartal01/pull/126](https://github.com/rullina/kvartal01/pull/126)

### I-13 · Procedural physical reactions inspired by Euphoria
**Characters and physics · P0 · Keep**

- **Intent** — The owner wants lifelike reactions and smooth transitions between animation and ragdoll without cloning the technology.
- **Approach** — Build natively · Owner guidance + source evidence
- **Unity** — In lab #122 animation and PhysX share a 14-body rig. After two shoves the dummy falls and rises from its actual pose.
- **Acceptance** — A live NPC rises smoothly where it fell, without snapping. An incapacitated NPC stays down. Restart restores the initial state.
- **Sources** — [scripts/actors/pose_fx.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/pose_fx.gd), [scripts/actors/actor.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/actor.gd), [docs/streams/people.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/people.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118), [https://github.com/rullina/kvartal01/pull/126](https://github.com/rullina/kvartal01/pull/126)

### I-14 · Blood and persistent marks
**Characters and physics · P0 · Keep**

- **Intent** — The owner wants visible traces to remain on surfaces and characters after an action. Fictional adults only.
- **Approach** — Build natively · Owner guidance + source evidence
- **Unity** — In lab #122 a ray finds the floor and anchors a mark to it. R clears marks from both floor and torso.
- **Acceptance** — In an isolated test, marks stay fixed to the surface and reset between runs.
- **Sources** — [scripts/actors/gore.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/gore.gd), [scripts/arrival/splatter.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/arrival/splatter.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118), [https://github.com/rullina/kvartal01/pull/126](https://github.com/rullina/kvartal01/pull/126)

### I-17 · Cumulative Niva damage
**Interaction · P0 · Keep**

- **Intent** — The car shows progressive damage while the interior and controls remain legible.
- **Approach** — Build natively · Source evidence
- **Unity** — Evaluate existing vehicle damage packages and simple material or part states. Avoid copying the entire deformer.
- **Acceptance** — In the shared Win64 build, light and heavy impacts produce different results at the contact point. Damage accumulates until scene reset.
- **Sources** — [scripts/vehicles/niva/damage.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/niva/damage.gd), [scripts/vehicles/niva/effects.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/niva/effects.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-09 · Object collisions
**Environmental physics · P1 · Defer/reconsider**

- **Intent** — Furniture and light props have weight and can be pushed or knocked over.
- **Approach** — Build natively · Source evidence
- **Unity** — Reuse models with Unity Rigidbody, colliders, body sleep and reset.
- **Acceptance** — Several objects react physically, settle and return to their starting state on reset.
- **Sources** — [scripts/school/furniture_physics.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/furniture_physics.gd), [scripts/school/world_breaker.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/world_breaker.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-10 · Automated launch and visual checks
**Quality and production · P1 · Defer/reconsider**

- **Intent** — The agent verifies each build so the owner can avoid manual fixes.
- **Approach** — Build natively · Owner guidance + source evidence
- **Unity** — Use a compatible Windows runner to build Win64, launch automatically and capture a report and frames.
- **Acceptance** — Confirm the requested SHA, an actual Unity run without skips, Windows Player startup, a frame and an interaction. Passing .NET alone cannot verify Unity.
- **Sources** — [docs/unity/status.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/unity/status.md), [https://github.com/rullina/kvartal01/pull/116](https://github.com/rullina/kvartal01/pull/116), [https://github.com/rullina/kvartal01/pull/117](https://github.com/rullina/kvartal01/pull/117), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-15 · Bodies settling under physics
**Characters and physics · P1 · Defer/reconsider**

- **Intent** — Bodies interact with the environment, stop shaking and avoid slowing the scene.
- **Approach** — Build natively · Source evidence
- **Unity** — Use Unity body sleep, object pooling and pose retention.
- **Acceptance** — Neutral dummies retain their poses and move again on renewed contact.
- **Sources** — [scripts/actors/body_manager.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/body_manager.gd), [scripts/actors/ragdoll_freezer.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/ragdoll_freezer.gd), [scripts/actors/actor_pool.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/actor_pool.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-18 · Fire, smoke and local destruction
**Environmental physics · P1 · Keep**

- **Intent** — A vivid fire spreads between objects over time. Ceilings, walls and windows respond while routes remain passable.
- **Approach** — Build natively · Owner guidance + source evidence
- **Unity** — Select VFX and native spread controls. Build a separate scene. Port the grid only with justification.
- **Acceptance** — Show fire spreading to neighboring elements over time in one scene. Check smoke, local destruction and passage separately.
- **Sources** — [scripts/school/fire/fire_grid.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/fire/fire_grid.gd), [scripts/school/fire/fire_windows.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/fire/fire_windows.gd), [scripts/school/fire/fire_floor.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/fire/fire_floor.gd), [scripts/school/fire/smoke_flow.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/fire/smoke_flow.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118), Owner interview, 19 Dec 2026

<a id="i-20--звук-машин-шагов-и-пространства"></a>
### I-20 · Vehicle sounds, footsteps and acoustics
**Sound and staging · P1 · Keep**

- **Intent** — The engine responds to movement. Surfaces and rooms sound distinct. Voices stay clear.
- **Approach** — Reuse content · Source evidence
- **Unity** — Compare existing recordings and alternatives. Use AudioMixer, 3D AudioSource and audio triggered by events and surface types.
- **Acceptance** — Headphones distinguish engine, brakes, contacts and footsteps without sudden peaks. Voice volume is adjustable separately.
- **Sources** — [scripts/sound/car/audio.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/sound/car/audio.gd), [scripts/sound/footsteps.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/sound/footsteps.gd), [scripts/sound/buses.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/sound/buses.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-21 · Human models and animations
**Characters and physics · P1 · Keep**

- **Intent** — Adult test NPCs in the fictional “School” provide models and animations for movement and physical reaction tests.
- **Approach** — Reuse content · Source evidence
- **Unity** — Compare existing models with Humanoid-compatible alternatives. Port suitable source models and clips. Exclude .res files.
- **Acceptance** — Several adult NPCs indoors have working rigs, animation and physical reactions. Entry and exit remain clear.
- **Sources** — [assets/characters](https://github.com/rullina/kvartal01/tree/306f8876292e67c30eadc08cc65a255c08264e1c/assets/characters), [docs/streams/anim.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/anim.md), [docs/streams/people.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/people.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-25 · Professional asset selection
**Quality and production · P1 · Defer/reconsider**

- **Intent** — Skip mediocre packages. Choose the best fit for style and budget without excluding paid options.
- **Approach** — Get separate approval · Owner rule
- **Unity** — Compare previews, quality, compatibility and usage rights across several options. Test one locally.
- **Acceptance** — Provide a short comparison and recommendation. Obtain owner confirmation before costly integration.
- **Owner note (English)** — Copyright too. Even whether any assets are online. We can find anything because the project is private and we don’t post it anywhere. Creative freedom and creativity… If I need to, I’ll go outside and record it, lol, in my own studio. I’ve got an unlimited budget and actors.
- **Owner note (original)** — Авторское право тоже. И даже наличие в интернете каких то ассетов. Мы можем найти что угодно, потому что проект не публичный и никуда не выкладывается. Свобода творчества и креативность.. Если надо выйду на улицу и запишу лол в своей студии так как я обладаю неограниченным бюджетом и актерами.
- **Sources** — [AGENTS.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/AGENTS.md), Owner decision, 18 Dec 2026, [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-27 · Kick reactions for every NPC
**Characters and physics · P1 · Keep**

- **Intent** — The player can kick any adult NPC within reach. Each character reacts visibly while retaining its own model.
- **Approach** — Get separate approval · Owner rule
- **Unity** — Use shared physical reactions for every NPC role. Test first with a civilian and a SWAT officer.
- **Acceptance** — Both NPCs visibly react to contact, retain their appearance and repeat the response after a scene reset.
- **Owner note (English)** — The owner requested the ability to kick any NPC.
- **Owner note (original)** — Владелец запросил возможность пнуть любого NPC. Веха реализации пока не назначена.
- **Sources** — Owner interview, 19 Dec 2026

### I-11 · Material-specific hit feedback
**Interaction · P2 · Defer/reconsider**

- **Intent** — Distinct marks, sounds and surface effects show that an object was hit.
- **Approach** — Build natively · Source evidence
- **Unity** — Agree on a shared response interface. Use Unity Decal Projector, particles and pooling. Test on inert targets.
- **Acceptance** — Marks and reactions differ across several materials without a drop in FPS.
- **Sources** — [scripts/ballistics.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/ballistics.gd), [docs/fps-rules.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/fps-rules.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-16 · Separate physical body parts
**Characters and physics · P2 · Keep**

- **Intent** — Detachable parts for fictional adult characters form a separate visual mechanic. The owner cited GTA VI as the visual reference.
- **Approach** — Get separate approval · Owner guidance + source evidence
- **Unity** — Obtain separate approval for artistic limits first. Only then build an isolated test with a modular dummy.
- **Acceptance** — Reset restores all parts correctly without affecting other model instances.
- **Sources** — [scripts/arrival/limb.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/arrival/limb.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118), Owner interview, 19 Dec 2026

### I-19 · Doors and passable openings
**Environmental physics · P2 · Defer/reconsider**

- **Intent** — Doors open and respond naturally to physical contact without blocking the player by mistake.
- **Approach** — Build natively · Source evidence
- **Unity** — Reuse models. Integrate a prefab with hinges, states and colliders into the scene.
- **Acceptance** — Open a door and walk through. A destroyed door leaves no invisible obstacle. Reset works.
- **Sources** — [scripts/school/door_leaf.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/door_leaf.gd), [scripts/school/door_use.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/door_use.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-22 · Free exploration and opening sequence
**Sound and staging · P2 · Defer/reconsider**

- **Intent** — Drive, switch to free control and enter the scene without unnecessary delays. The owner decides the exact story.
- **Approach** — Get separate approval · Source evidence
- **Unity** — Reuse the plan and locations. Use Unity Timeline/Cinemachine only for approved scenes.
- **Acceptance** — Skip the sequence and regain control without losing objects or input.
- **Owner note (English)** — Dec 19 — The sandbox includes free exploration. It excludes the scripted scene after classroom entry, evacuation, Yarik's announcement and scripted police arrival.
- **Owner note (original)** — 19.12: свободное исследование входит в песочницу. Постановка после входа в кабинет, эвакуация, объявление Ярика и сценарный приезд полиции исключены.
- **Sources** — [scripts/arrival/free_roam.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/arrival/free_roam.gd), [scripts/story/cutscenes/timeline.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/story/cutscenes/timeline.gd), [HANDOFF.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/HANDOFF.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-23 · Yarik as voice, leader and companion
**Sound and staging · P2 · Defer/reconsider**

- **Intent** — Yarik guides the player without obstructing passage. Use the owner's voice recordings and subtitles.
- **Approach** — Get separate approval · Source evidence
- **Unity** — Agree on the scene and dialogue. Keep the original recordings. Use native animation and navigation.
- **Acceptance** — The companion follows the agreed route without interfering with controls. Voice and subtitles play.
- **Owner note (English)** — Dec 19 — The sandbox excludes Yarik's loudspeaker line. Keep the recordings and character portrayal for separately approved use.
- **Owner note (original)** — 19.12: реплика Ярика через громкоговоритель исключена из песочницы. Записи и образ персонажа сохраняются для отдельно согласованного использования.
- **Sources** — [scripts/yarik/yarik_leader.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/yarik/yarik_leader.gd), [docs/streams/story.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/story.md), [AGENTS.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/AGENTS.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

<a id="i-24--меню-настройки-и-контрольные-точки"></a>
### I-24 · Menus, settings and checkpoints
**Quality and production · P2 · Keep**

- **Intent** — Make it easy to pause, adjust settings and resume after restarting.
- **Approach** — Build natively · Source evidence
- **Unity** — Use Unity UI and persistent settings. Leave the Godot UI tree behind.
- **Acceptance** — Verify pause/resume, sensitivity, volume and test checkpoint restoration.
- **Sources** — [scripts/core/checkpoint_store.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/core/checkpoint_store.gd), [scripts/core/settings.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/core/settings.gd), [scripts/core/menu.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/core/menu.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-28 · Off-road chase in rural Russia
**Interaction · P2 · Keep**

- **Intent** — Cars can bog down in mud on rural Russian dirt roads. A chase through this terrain is one proposed route.
- **Approach** — Get separate approval · Owner rule
- **Unity** — Test how soil affects motion and how clearly wheelspin reads on a short test road. Then assess how lost traction affects route pacing.
- **Acceptance** — Firm ground and deep mud feel different on the same route. Traction changes affect handling and the chase.
- **Owner note (English)** — The owner confirmed MudRunner as a reference for mud and getting stuck.
- **Owner note (original)** — Владелец подтвердил MudRunner как ориентир по грязи и застреванию. Веха реализации пока не назначена.
- **Sources** — Owner interview, 19 Dec 2026

### I-29 · Towing and lifting a vehicle with a cable
**Interaction · P2 · Keep**

- **Intent** — Pull a car free or lift it slightly with a cable as in RV There Yet?
- **Approach** — Get separate approval · Owner rule
- **Unity** — Compare game cable and winch solutions with the drivable Niva.
- **Acceptance** — In a test scene, cable tension visibly changes the vehicle's position. Recover a stuck car and repeat after reset.
- **Owner note (original)** — Веха реализации пока не назначена.
- **Sources** — Owner interview, 19 Dec 2026

### I-26 · NPC navigation and reactions
**Characters and physics · P3 · Keep**

- **Intent** — Characters navigate and respond to events without blocking the player.
- **Approach** — Get separate approval · Source evidence
- **Unity** — Agree on roles and scenario first. Use native navigation, animations and safe, neutral tests.
- **Acceptance** — In a separate test scene, characters navigate around obstacles without getting stuck.
- **Sources** — [scripts/actors/police_ai.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/police_ai.gd), [scripts/actors/crowd.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/crowd.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

## Wishes (10)

### W-01 · A polished, playable demo
**World and setting · P0 · Keep**

- **Intent** — The owner wants strong visuals and a working scene. A black screen or a lone gray cube fails.
- **Related ideas** — I-01, I-02, I-04, I-06, I-07, I-10
- **Sources** — Discussion, 18 Dec 2026, [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-07 · Asset selection across all price points
**Quality and production · P0 · Keep**

- **Intent** — Run a thorough separate search across all options, including paid and owner-authorized materials. Use the best fit.
- **Related ideas** — I-25
- **Sources** — Discussion, 18 Dec 2026, [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-10 · Free-roaming physics sandbox
**Quality and production · P0 · Keep**

- **Intent** — One Unity scene contains the courtyard, fictional “School” with adult NPCs and a Niva with cumulative damage. Enter, leave, test mechanics or get into the car and drive away at any time.
- **Related ideas** — I-05, I-06, I-13, I-17, I-19, I-21
- **Sources** — Owner decision, 19 Dec 2026, [source revision 75329ad](https://github.com/rullina/kvartal01/tree/75329ad3aea627d50a84d4cbb30804b4a6bc52b9)

### W-11 · High, stable FPS
**Quality and production · P0 · Keep**

- **Intent** — The owner wants high FPS alongside expressive physics. Assess effects by frame time on the normal gameplay route and during peak loads from bodies, vehicles, fire and debris.
- **Related ideas** — I-10, I-13, I-17, I-18, I-27, I-28, I-29
- **Sources** — Owner interview, 19 Dec 2026, [https://github.com/rullina/kvartal01/blob/main/docs/fps-rules.md](https://github.com/rullina/kvartal01/blob/main/docs/fps-rules.md)

### W-02 · Niva exterior, cabin and gauges
**Interaction · P1 · Keep**

- **Intent** — A recognizable high-quality model with visible windows and instrument panel.
- **Related ideas** — I-03, I-06, I-17
- **Sources** — Earlier owner requests, [docs/streams/vehicles.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/streams/vehicles.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-03 · Progressive vehicle damage
**Interaction · P1 · Keep**

- **Intent** — Damage visibly accumulates. Side windows shatter, the windshield behaves differently and the car remains drivable in the scene.
- **Related ideas** — I-17
- **Sources** — Earlier owner requests, [scripts/vehicles/niva/damage.gd](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/scripts/vehicles/niva/damage.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-04 · Realistic physical reactions and marks
**Characters and physics · P1 · Keep**

- **Intent** — The owner cited Max Payne 3, Euphoria, body decals, visible consequences and detachable parts on fictional characters. Set scope and artistic limits separately.
- **Related ideas** — I-12, I-13, I-14, I-15, I-16
- **Sources** — Discussion, 18 Dec 2026, [scripts/actors/gore.gd](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/scripts/actors/gore.gd), [scripts/actors/pose_fx.gd](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/scripts/actors/pose_fx.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-05 · Intense fire with burning walls and windows
**Environmental physics · P1 · Keep**

- **Intent** — Show more fire. The ceiling burns faster and more intensely than the floor. Walls burn and flames emerge through windows while routes stay open.
- **Related ideas** — I-18
- **Sources** — Owner request, 15 Dec 2026, [docs/streams/school.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/streams/school.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-06 · More expressive vehicle sounds
**Sound and staging · P1 · Defer/reconsider**

- **Intent** — Make collisions clearer and louder without making gear changes too loud. Compare existing variants.
- **Related ideas** — I-20
- **Sources** — Earlier owner feedback on sound, [docs/streams/sound.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/streams/sound.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-08 · Agents verify their own work
**Quality and production · P1 · Keep**

- **Intent** — Build, run and verify the demo independently through GitHub Actions or an available Windows runner so the owner can avoid manual fixes to every build.
- **Related ideas** — I-10
- **Sources** — RayFire handoff and discussion, 18 Dec 2026, [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

## Constraints (14)

### L-01 · The owner controls the story
**Story and staging · Owner rule · Keep**

- **Intent** — Models cannot approve story changes, dialogue or scenes. SCENARIO.md contains drafts.
- **Proposal** — Retain this rule to protect the owner's creative direction.
- **Sources** — [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [HANDOFF.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/HANDOFF.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-02 · Character ages and story boundaries
**Characters · Owner rule · Keep**

- **Intent** — Project documents specify adults only. New controversial story scenes require a separate decision.
- **Proposal** — Keep technical prototypes separate from new story episodes.
- **Sources** — [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [docs/fps-rules.md:157](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-rules.md#L157), [docs/streams/school.md:12](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/streams/school.md#L12), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-03 · Keep the original district by default
**World · Owner rule · Defer/reconsider**

- **Intent** — There is one existing map. Replacing it requires an owner decision.
- **Proposal** — Preserve recognizable places while improving graphics and ease of movement.
- **Owner note (English)** — Leave the map alone for now. I’ll send it later. Dec 18 — The Tavda map lives in rullina/map. We’ll port it later. Leave it alone for now.
- **Owner note (original)** — С картой пока ничего не делаем я потом скину · 18.12: карта Тавды ведётся в rullina/map, перенесём позже, пока не трогаем
- **Sources** — [docs/streams/map.md:3–7](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/streams/map.md#L3-L7), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-04 · Healing and first aid kits deferred
**Gameplay · Deferred by owner · Keep**

- **Intent** — The owner deferred healing on December 16 and confirmed on December 17 that first aid kits are unnecessary for now. Corn puffs were a joke or idea, never approved.
- **Proposal** — This is a deferral. Revisit healing when the owner asks.
- **Sources** — [docs/fps-audit.md:33](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-audit.md#L33), [docs/fps-audit.md:77–79](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-audit.md#L77-L79), [docs/fps-rules.md:167](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-rules.md#L167), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-05 · Daytime prologue
**World · Owner rule · Keep**

- **Intent** — On December 15 the owner chose a daytime start progressing toward evening.
- **Proposal** — Keep the lighting and time progression until the owner changes direction.
- **Sources** — [docs/streams/story.md:11](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/streams/story.md#L11), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-06 · Only the owner voices Yarik
**Sound and staging · Owner rule · Keep**

- **Intent** — Use the owner's recordings without synthetic substitutes. Keep subtitles.
- **Proposal** — Use text placeholders until recordings arrive. Preserve the character's voice.
- **Sources** — [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [HANDOFF.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/HANDOFF.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-122 · Three dummy contact points
**Characters and physics · Developer decision or advice · Undecided**

- **Intent** — To test how marks stay attached in #122, Codex chose one rig with PhysX drives, three fixed torso points and contrasting pigment. This measures drift under identical impacts. It leaves arbitrary clothing hits, fluid behavior and balance on uneven ground untested.
- **Proposal** — When adding clothed actors, test contact UV lookup, animation retargeting and balance. Reconsider drives and marks after comparing them on a character.
- **Sources** — [https://github.com/rullina/kvartal01/issues/122](https://github.com/rullina/kvartal01/issues/122), [https://github.com/rullina/kvartal01/pull/126](https://github.com/rullina/kvartal01/pull/126), [https://github.com/rullina/kvartal01/blob/c71099b798033ab7e339e7c91ba4c38367cf5894/docs/unity/character-reaction.md](https://github.com/rullina/kvartal01/blob/c71099b798033ab7e339e7c91ba4c38367cf5894/docs/unity/character-reaction.md)

### L-14 · The choice between URP and HDRP remains open
**Quality · Developer decision or advice · Keep**

- **Intent** — The render pipeline document explicitly recommends URP and leaves the decision to the owner after testing.
- **Proposal** — Keep alternatives open despite the prior recommendation. Decide after reviewing quality and FPS.
- **Sources** — [docs/unity/render-pipeline.md:3–9](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/unity/render-pipeline.md#L3-L9), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-19 · Legacy CI supports Unity build publication
**Production · Catalog recommendation · Defer/reconsider**

- **Intent** — docs/unity/ci.md describes Unity prereleases and artifacts.
- **Proposal** — Check the current workflow and agree on how to publish builds.
- **Sources** — [docs/unity/ci.md:17–18](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/unity/ci.md#L17-L18), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-20 · Line-by-line parity is optional
**Production · Owner rule · Keep**

- **Intent** — On December 18 the owner changed direction. Use Godot as a design reference, reuse models and data, and build mechanics natively.
- **Proposal** — A legacy “unported” status leaves the idea open. Preserve previous work and retain useful parts.
- **Sources** — [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118), [docs/unity/MASTER-PROMPT.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/unity/MASTER-PROMPT.md)

### L-21 · Verify the game before claiming completion
**Production · Owner rule · Defer/reconsider**

- **Intent** — File checks and .NET runs with stubs cannot verify Unity execution, visuals, FPS or audio.
- **Proposal** — Distinguish real logs, frames, accepted builds and simulations. Record version and SHA.
- **Sources** — [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [docs/unity/ci.md:35–36](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/unity/ci.md#L35-L36), [docs/unity/niva-damage-adapter.md:23–26](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/unity/niva-damage-adapter.md#L23-L26), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-22 · Review new content and paid assets first
**Production · Owner rule · Keep**

- **Intent** — The owner requires a separate search and selection stage for assets at any price with the necessary permissions.
- **Proposal** — Compare alternatives and test in the engine. Never decide on price or the first promotional image alone.
- **Sources** — [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [docs/unity/MASTER-PROMPT.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/unity/MASTER-PROMPT.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-25 · Free access to the “School” without scripted events
**Story and staging · Owner rule · Keep**

- **Intent** — The building and adult NPCs support physics tests. Evacuation, Yarik's loudspeaker announcement, roll call and scripted police arrival are excluded.
- **Proposal** — Allow entry and exit in any order. Entering the car and driving away require no story actions.
- **Sources** — Owner decision, 19 Dec 2026, [source revision 75329ad](https://github.com/rullina/kvartal01/tree/75329ad3aea627d50a84d4cbb30804b4a6bc52b9)

### L-26 · Desktop only
**Quality and production · Owner rule · Keep**

- **Intent** — The game and tools target desktop computers. Exclude phones and tablets.
- **Proposal** — Test in a desktop environment. Exclude phone checks, mobile emulation and mobile builds from manual acceptance and CI.
- **Sources** — Owner decision, 19 Dec 2026, [https://github.com/rullina/kvartal01/blob/main/AGENTS.md](https://github.com/rullina/kvartal01/blob/main/AGENTS.md)

## References (13)

### R-01 · Max Payne 3
**Characters and physics · Reference · Keep**

- **Intent** — The owner likes NPC behavior, physical reactions and visible damage on models.
- **Use** — Tie expressive reactions to the character's current movement. Keep damage and marks on the model across pose changes.
- **Exclude** — Avoid reproducing the game's exact scenes, characters and effects. Assess owner-authorized materials separately under the general asset search rules.
- **Drawbacks or unknowns** — The owner has yet to identify drawbacks.
- **Sources** — Discussion, 18 Dec 2026, https://github.com/rullina/assets/blob/main/credits/asset-wishlist.md#owner-references, Owner interview, 19 Dec 2026

### R-02 · Euphoria (technology reference)
**Characters and physics · Reference · Keep**

- **Intent** — The owner highlighted the feel of Euphoria ragdolls in GTA IV.
- **Use** — Blend animation and physical reactions smoothly. Compare existing active ragdoll solutions with native joints.
- **Exclude** — Exact reproduction of the technology or its source code is unnecessary.
- **Drawbacks or unknowns** — Assess separately where reactions look unnatural.
- **Sources** — Discussion, 18 Dec 2026, [scripts/actors/pose_fx.gd](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/scripts/actors/pose_fx.gd), Owner interview, 19 Dec 2026

### R-03 · GTA IV
**Characters and physics · Reference · Keep**

- **Intent** — The owner likes Euphoria ragdoll behavior and vehicle damage.
- **Use** — Convey body weight and the transition from animation to physics. For the Niva, show body mass, visible deformation and cumulative damage across collisions.
- **Exclude** — Keep controls responsive and convenient. Capture the feel without copying the entire game.
- **Drawbacks or unknowns** — The owner has yet to identify a drawback. Control responsiveness is a project recommendation.
- **Sources** — [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [docs/fps-rules.md:3](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-rules.md#L3), [docs/fps-rules.md:81](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-rules.md#L81), https://github.com/rullina/assets/blob/main/credits/asset-wishlist.md#owner-references, Owner interview, 19 Dec 2026

### R-04 · Call of Duty
**Sound and staging · Reference · Keep**

- **Intent** — The owner likes the direction and staging of spectacular scenes.
- **Use** — Pace original scenes through sound, camera work, clear focal points and the return of player control.
- **Exclude** — Avoid copying plot, staging, dialogue or characters.
- **Drawbacks or unknowns** — Ask the owner what they dislike about the series.
- **Sources** — [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [docs/fps-rules.md:3](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-rules.md#L3), Owner interview, 19 Dec 2026

### R-05 · Battlefield
**Environmental physics · Reference · Keep**

- **Intent** — The owner highlighted Battlefield's destructible environments.
- **Use** — Damage changes the environment's appearance and geometry. Players notice the consequences of their actions.
- **Exclude** — Avoid automatically adopting the game's scale and structure. Test destruction as an original mechanic.
- **Drawbacks or unknowns** — The owner has yet to name any drawbacks in the series.
- **Sources** — [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [docs/fps-rules.md:3](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-rules.md#L3), Owner interview, 19 Dec 2026

### R-06 · Hatred
**World and setting · Reference · Keep**

- **Intent** — The owner likes the bold, uncensored premise.
- **Use** — Use a direct authorial voice and make bold creative choices within the owner's vision.
- **Exclude** — Avoid copying the game's plot, scenes or characters. A grim tone is optional.
- **Drawbacks or unknowns** — The owner gave no assessment of other aspects.
- **Sources** — [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [docs/fps-rules.md:3](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-rules.md#L3), Owner interview, 19 Dec 2026

### R-07 · GTA VI
**Quality and production · Reference · Keep**

- **Intent** — The owner's main reference for overall cohesion in Kvartal 01, recorded in rullina/assets at commit 0f683c2.
- **Use** — Build a cohesive world where animation, physics, lighting and materials work together. For I-16, use detachable parts on fictional adult characters as a visual reference.
- **Exclude** — Exclude scenes, characters and the map.
- **Drawbacks or unknowns** — The owner has yet to name any drawbacks.
- **Sources** — https://github.com/rullina/assets/blob/main/credits/asset-wishlist.md#owner-references, https://github.com/rullina/assets/commit/0f683c2, Owner interview, 19 Dec 2026

### R-08 · Ready or Not and Bodycam
**Interaction · Reference · Keep**

- **Intent** — The owner cited both games for the feel of first-person shooting and physics.
- **Use** — Use sound, camera movement and animation for first-person feedback. Physical reactions make interactions tangible.
- **Exclude** — Specific levels, interfaces and gameplay scenarios.
- **Drawbacks or unknowns** — The owner specified no scene or camera parameters.
- **Sources** — Owner interview, 19 Dec 2026, https://store.steampowered.com/app/1144200/, https://store.steampowered.com/app/2406770/

### R-09 · Far Cry 2
**Environmental physics · Reference · Keep**

- **Intent** — The owner likes how fire spreads through the environment.
- **Use** — Show the game environment changing visibly over time after ignition.
- **Exclude** — Far Cry 2's geography and world design.
- **Drawbacks or unknowns** — The project has yet to choose a scene or spread rate.
- **Sources** — Owner interview, 19 Dec 2026, https://store.steampowered.com/app/19900/

### R-10 · MudRunner
**Interaction · Reference · Keep**

- **Intent** — The owner confirmed MudRunner as a reference for mud and vehicles getting stuck.
- **Use** — Traction loss, getting stuck and road conditions affecting vehicle movement during a chase in rural Russia.
- **Exclude** — Existing routes and missions.
- **Drawbacks or unknowns** — Soil parameters and route length for Kvartal 01 remain open.
- **Sources** — Owner confirmation, 19 Dec 2026, https://store.steampowered.com/app/675010/

### R-11 · RV There Yet?
**Interaction · Reference · Keep**

- **Intent** — The owner highlighted lifting vehicles with cables.
- **Use** — Cable mechanics for pulling vehicles free and lifting them.
- **Exclude** — Existing maps, tasks and vehicles from the game.
- **Drawbacks or unknowns** — Cable usage conditions for Kvartal 01 remain open.
- **Sources** — Owner interview, 19 Dec 2026, https://store.steampowered.com/app/3949040/

### R-12 · BeamNG.drive
**Interaction · Reference · Keep**

- **Intent** — The owner likes vehicle damage.
- **Use** — Visible cumulative deformation at the contact point and a clear difference between light contact and hard impacts.
- **Exclude** — Third-party vehicle models and exact reproduction of the physics engine.
- **Drawbacks or unknowns** — The project's vehicle simulation depth awaits approval.
- **Sources** — Owner interview, 19 Dec 2026, https://store.steampowered.com/app/284160/

### R-13 · Teardown
**Environmental physics · Reference · Keep**

- **Intent** — The owner confirmed Teardown as a reference for a destructible voxel world.
- **Use** — Local destruction that changes geometry and available routes.
- **Exclude** — The game's voxel style, levels and story.
- **Drawbacks or unknowns** — The extent of destruction in our scene remains open.
- **Sources** — Owner confirmation, 19 Dec 2026, https://store.steampowered.com/app/1167630/

## Foundation

- Keep one playable game. Use the same walls, terrain and cars for every solver that interacts with Unity PhysX. Use the Contracts damage rules and events for bullets, knives, vehicles and explosions.
- Use metres (one Unity unit per metre). Standing height 1.74 m, eye height 1.59 m. Door openings at least 1.20 × 2.30 m. The school entrance measured 1.80 × 2.30 m. The measured officer (1.838 m), civilians (1.818 m) and Yarik (1.340 m including cap) still needed owner confirmation. Check against approved targets within 3 cm. Confirm whether to count the cap (#414).
- Target 60 FPS on the owner's PC. Retain a frame-time log for each playable milestone. F7 toggles courtyard CSV logging. The saved physics step is 20 ms.
- Verify features in the game build with automated checks. Only the owner can accept them after playing. The owner decides purchases, story and voices. `SCENARIO.md` remains a draft.
- For the Niva tune the existing model (#421). No vehicle package purchase is needed. The owner chose the PhysX and ARSA comparison on 25 December 2026 and added Open Delirium++ for personal use on 26 December. Compare stairs, a wall and vehicle impact. The engine choice was open.
- In Unity and DemoCompare, verify `democompare-model-kit-v1` by SHA-256. If missing or invalid, verify the original release before using it.

## Map inputs

- ZIP files through the chat or the assets repository.
- A Unity package, or FBX or GLB with textures.
- Metres, Y up, and where the origin is.
- Terrain as a 16-bit heightmap with width, length and height range.
- One object per building, named BLD_, ROAD_, PROP_ or COL_ (simple collision).
- Which buildings can be entered, and spawn and parking points.
- Source for anything made by others.

## Recorded gameplay checks

Source snapshot of 27 December 2026 against `690ae3a`. For current behavior check the relevant code and build.

[Windows build 6f4ed57](https://github.com/rullina/kvartal01/actions/runs/51990485469) included #413–420, #422 and #423. Two hosted runs and both scripted drives passed. Yarik led the way to Room 203, returned to the car and fired three covering shots. Local playback was muted and sustained FPS was not measured. The owner’s two-run Win64 acceptance for M4 remained open. Check one lap, braking, camera switch, exit, firing and reloading, then restart.

| System | At this revision | Limits and open checks |
|---|---|---|
| Player movement | Walk, run, crouch, jump, go prone and climb stairs. Standing height is 1.74 m and eye height is 1.59 m. The school entrance now measures 1.80 × 2.30 m. | Check movement on Windows and set character height targets. Yarik’s measured 1.340 m includes his cap. |
| Cameras | Walk in first person. In the Niva, switch between cabin and chase views. The chase camera smooths turns, moves closer near walls and recentres after free look. | Both camera views appeared in two Windows drives. Try a tight corner and judge the return from free look. |
| Vehicle handling | The Niva uses our suspension, gears, tyre grip and anti-roll bars. #423 tuned steering and braking. R in the car stops, rights and repairs it. Short driving inputs persist until a physics step. F7 pairs frame times with a driving input trace. | Try braking and steering by hand. The paved courtyard cannot demonstrate wet ground, grass or gravel grip. Police car and helicopter code remains separate. |
| Vehicle damage | Dents and lamps follow the body. The windshield cracks and stays in place. Strong nearby impacts can break the side and rear glass. On main, detached bumpers and mirrors use local bounds so their collision boxes follow the mesh at the same scale (#430). | A bent wheel does not change the steering. Tyres and the engine cannot fail yet. Check detached parts after a side impact with the car turned 90° on Windows. |
| Weapons | M1911, AKX200 and knife use the same hit rules in the courtyard. Each starts at 25 damage before hit-zone scaling. Both firearms use 32 m/s projectiles and the knife has 1.5 m reach. | Try aiming, switching, firing, reloading and knife timing. The game build requires both licensed packs. |
| Health and hits | The player has 100 health. The officer and all three adults use 300 with the same hit-zone multipliers. Separate arena dummies have 100 and go down at 10. On main, the player hitbox follows stance and switches off in the car (#431). The courtyard adds solid outer walls, directional hit feedback and a restart after death. | Windows build 6f4ed57 keeps a standing hitbox while crouched or prone. Unity ray tests at 0.30, 0.90 and 1.40 m passed on #431. Repeat on Windows after the fix, including seat changes. The overlay model drops queued hits when hidden or downed (#441). At 1b298e6 the game has no caller for this model. Verify directional feedback, wall blocking and death restart in the game. |
| Enemy AI | After the first successful Niva exit, a gunshot can alert the officer. He navigates around cars and walls to fixed cover, crouches, peeks and returns fire. Sight alone does not alert him. | Routing assumes flat ground. With no path, the officer waits and retries every 0.5 seconds. Draft #400 tests decisions on simulated bodies. The live officer still needs patrol, search after losing sight, flanking and retreat. Arena dummies do not see, decide, walk or shoot. |
| Body physics and balance | The officer uses a PhysX ragdoll that can get up. In the combat room ARSA and Open Delirium++ bodies can brace and briefly touch the car. Light hits disturb aim. After a fall the officer checks ground support and clearance before rising. | Each arena dummy has a flat floor and a car, without stairs, walls or other bodies. Dummies cannot walk. Check that the officer gets up on the ground and clear of walls. The three-engine comparison in #393 is separate. An extended Open Delirium++ replay showed a raised foot. Compare all three before choosing. |
| Civilians | Three adults are in the school. One walks back and forth after you enter the room. The three school adults seek cover from gunfire. | They share the officer’s damage rules. Check exits, blocked routes and crowding under fire. |
| World and map | Open Tavda with -kvTavda. The district uses a north-facing view with east on the right. Walk between School No. 1 and Kirova, read addresses, drive the Niva and restart. The courtyard remains the default. | The school and Kirova route covers part of the district. Loading all 24 cells does not verify traversal across them. The first game transfer was mirrored. Recheck the corrected view and individual sites. Detail coverage, district performance, interiors, NPCs and weather remain open. |
| Destruction and fire | One courtyard window bay has a shatter target and a crate can move. Fire runs in a separate test room. Two more window bays, marked crates and staged wall openings change what shots and people can pass through. | Check collision, debris limits and reset. Navigation still uses the original routes. |
| Story, cutscenes, Yarik | On foot, G starts or stops Yarik’s trip to Room 203 and back. T switches between follow and wait. H toggles covering fire even from the car. The Windows replay recorded three shots. | The game has no mission objectives or cutscenes yet. The story, arrival and dialogue code still need integration and your approval. |
| Sound | The courtyard has footsteps, vehicle sounds, impacts and weapon clips. | Some effects are generated. The Windows checks ran muted. Listen for missed sounds and abrupt volume changes. |
| Menus and saves | Esc opens resume, restart and settings. Sensitivity, master volume and horizontal field of view (70–110°) persist. | Check settings after relaunch. Chapters, checkpoints and save slots still need game integration. |
| Builds and speed | The Windows player starts in the courtyard. Labs use a separate build. F7 shows FPS and mean, p95 and peak frame times. It logs active play in %USERPROFILE%/AppData/LocalLow/Kvartal/Kvartal01/FrameTimes. On main, #444 adds tests from #424–429 for reloads, hit indicators, doors, frame statistics, crowd alerts and footsteps. | The 60 FPS target needs a measured play session on the target PC. Automated drives establish route completion only. The comparison drafts #433 and #445 are separate from the game. |
