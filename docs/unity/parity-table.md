<a id="паритет-godot--unity-инвентаризация-и-план-задач"></a>
# Godot to Unity parity inventory and task plan

> Godot commands and paths refer to the [archive branch](https://github.com/rullina/kvartal01/tree/archive/godot). [Check Unity references](../../tests/reference/README.md).

[rullina/kvartal01](https://github.com/rullina/kvartal01) reference — Godot 4.6.2, `main` at `bbea9fd`, build 32 (`build-32`).

**Inventory proposal.** At this revision, owner approval covered only the decisions in [docs/ROADMAP.md](../ROADMAP.md) — migrate to Unity (6000.3.30f1, tested on RTX 3060), then PhysX and cloth. URP versus HDRP, major work order and this task breakdown still needed owner decisions. Port the story and dialogue in `SCENARIO.md` and `Yarik-32.md` unchanged. They remain drafts.

**Evidence and limits.** This inventory used source and workstream documents, repository `grep`, and file sizes and line counts from that checkout. Neither engine nor any tests ran. S/M/L/XL are estimates. That checkout lacked `tools/unity203/` and `FORMAT.md` because PRs [#6](https://github.com/rullina/kvartal01/pull/6) and [#9](https://github.com/rullina/kvartal01/pull/9) had yet to merge into `main`. Static export details come from `docs/ROADMAP.md`. Assume Windows, physical GPU, FPS and headphone audio unverified in both engines.

<a id="1-главные-выводы"></a>
## 1. Key findings

1. **Code builds the world.** All `.tscn` files in `scenes/` total 377 lines, including 289 in `district.tscn`. GDScript builds the school, district, vehicles and people using `ArrayMesh`, `SurfaceTool`, `MultiMesh` and data-driven boxes. Porting `.tscn` files alone provides no world. The only viable route identified was to export finished geometry, materials, lights, colliders and markers from Godot as the `ROADMAP.md` slice (`slice.json` + `mesh.bin`) and import it into Unity. Compare both engines from identical camera points.
2. **Two thirds of the logic is engine-independent.** Grid fire simulation (`school/fire/`), defense and assault AI, timelines, checkpoints, settings, ballistics and routes use numerical calculations with headless tests. Port line by line and compare values with Godot.
3. **Engine-specific systems** include Jolt `PhysicalBone3D` ragdolls, `SkeletonModifier`/`TwoBoneIK3D`, `AudioServer` effects buses and `AudioStreamGenerator` synthesis. The 17 `.gdshader`/`.gdshaderinc` files total 683 lines. `beam.gdshader` reads `hint_depth_texture`. The school uses a separate `NavigationServer3D` map. Scene chains contain about 190 `await` occurrences. `MultiMesh` passes wall and glass cell state via `INSTANCE_CUSTOM`.
4. **Shared contracts come first.** Four global autoloads need Unity interfaces and static facades to avoid conflicts between workers — `Sfx` (45 files, 163 calls), `Ballistics` (25 files), `Settings` (20) and `Objectives` (3). Replace duck typing via node groups (`actor`, `vehicle`, `cover`, `hud`, `player`, `school`, etc.) and `has_method`/`get` with C# interfaces such as `IBulletTarget`, `IDamageable` and `ISurface`.
5. **Assets.** `assets/` totals 397 MB and `audio/` 9.7 MB. The largest file, `niva_v2.glb`, is 21.6 MB. The 50 MB limit mainly affects generated district `mesh.bin`, baked lighting and `Library/`. See section 5.
6. **Reference coverage.** The 69 test `.gd` files (6229 lines), 58 `.tscn` files, 5 files with 17 points in `tests/shots/` and 1024×576 CI captures form the baseline. Rewrite tests that rely on Godot APIs (`PhysicsServer3D`, `Engine.time_scale`, nodes) for Unity with identical values and thresholds.

<a id="2-сводная-таблица-подсистем"></a>
## 2. Subsystems

Line counts cover `.gd` in `scripts/` (about 28.8k total, 26.7k in subdirectories and 2.1k at the root). Proposed estimates for one worker range from S (days) through M (1–2 weeks), L (3–5 weeks) and XL (longer).

| Subsystem | Purpose | Size | Key files | Project dependencies | Godot → Unity | Effort | Risks | Parity checks |
|---|---|---|---|---|---|---|---|---|
| **core** (`scripts/core/`) | Menus, settings, pause, chapters, checkpoints, state snapshots, objectives, route and UI typography | 1468 lines, 12 files | `route.gd` 211, `menu.gd` 195, `settings_panel.gd` 177, `chapter.gd` 160, `settings.gd` 158, `snapshot.gd` 118 | arrival (route), weapons, Settings/Objectives autoloads | `Control`/`CanvasLayer` → uGUI or UI Toolkit. Map `InputMap` physical keys to Input System physical keys to support Russian layouts. Move `user://` ConfigFile/JSON to `Application.persistentDataPath` and `damage.gdshader` damage overlay to a UI material. | M | RU layouts, pause at `Time.timeScale=0`, value-only state serialization | `tests/preferences`, `feedback`, `layout`, `checkpoint`, `chapter_flow`, `pause`, `quality` and `[chapter]` in regression |
| **player.gd** | First-person movement, crouch, prone, jump, stairs, 0.3 m auto-step, capsule and damage | 359 | `player.gd` | weapons (`give_weapon`), ballistics, hud | `CharacterBody3D` + `move_and_slide`/`floor_snap` → `CharacterController` or kinematic `Rigidbody` controller. Jolt `floor_snap` differs from `CharacterController`. | M | Movement feel and thresholds are especially noticeable (see `docs/fps-rules.md`). Check for sticking in doorways. | `tests/step_up`, `prone`, `bounds`, `reach`, `reach_outdoor`, `breach_walk`, `ads_sens` and `fps-rules.md` §2 metrics |
| **ballistics.gd** | Projectile velocity, gravity, drag, rays, holes, sparks and whiz | 179 (+ `core/damage.gd` 120) | `ballistics.gd` | Autoload called by weapons, actors, school, vehicles and yarik | `PhysicsRayQueryParameters3D` + layers → `Physics.RaycastNonAlloc` + `LayerMask`. `Decal` → URP/HDRP Decal Projector. `signal discharged/hit_landed` → C# `event`. | M | Collision layers 1, 2, 3, 4, 5, 21 (U-00). Police rays exclude the player (known issue in `people.md`). Decide whether to reproduce it. | `tests/hit_feedback`, `integration`, `weapon_fx`, deterministic rays from fixed positions |
| **hud.gd** | Reticle, optics, hit markers, ammo, hints and subtitles | 220 (+ `story/cutscenes/overlay.gd` 71) | `hud.gd` draws via `_draw` | player, weapons | `Control._draw()` → UI Toolkit/uGUI `Graphic` or `GL` lines. `Label` → TMP. | S–M | Scaling and resolution (`window/stretch/mode=canvas_items`). Owner requires subtitles. | `tests/layout`, `feedback`, `hit_feedback`, paired HUD screenshots |
| **game.gd** | Connect district, school, player, HUD, sandbox, scenario and launch arguments | 246 (+ `sandbox.gd` 147, [archived range](https://github.com/rullina/kvartal01/blob/3dba573f66248702ad6878c142d40527a71366a7/scripts/range.gd) 245, `warmup.gd` 292) | `game.gd` | All | `OS.get_cmdline_user_args()` → command line/`--` in Unity batchmode. Account for `get_tree().set_meta`. | M | Nearly all tests depend on this shared file (`--arrival`, `--noload`, `--skip-drive`, etc.). | `tests/integration`, `chapter_flow`, `free_roam` |
| **loading.gd** | Loading screen and resource warmup | 222 (+ `warmup.gd` 292) | `loading.gd`, `warmup.gd` | game, arrival | Shader/particle warmup → `ShaderVariantCollection.WarmUp()`, asynchronous scene loading/Addressables | S–M | Unity compiles shaders differently. Build variants instead of showing the GPU everything. | Measure first frame and hitches manually on RTX 3060 (unverified) |
| **quality.gd** | Quality presets from Maximum to Low, F11, automatic downgrade | 142 | `quality.gd` | district, vehicles (`set_low_detail`) | `Environment`, shadows, MSAA and TAA → `QualitySettings` and Volume profiles. `visibility_range` → LOD Group. | S | Depends on URP/HDRP choice | `tests/quality`, `lodcheck`, `perf`, `census` |
| **district** | District buildings from tables, roads, grass, trees, stadium, lamps, navigation and sky | 2142 lines, 9 files | `district.gd` 1260, `sky_cycle.gd` 239, `make_scene.gd` 141, `house_colors.gd` 137, `blocks_data.gd` 136 | school (`hide_school_shell`), light | 9 `assets/env/*.gdshader` shaders (facades, ground, foliage, glass, sky, stadium) → Shader Graph/HLSL. `MultiMesh` + `INSTANCE_CUSTOM` → GPU instancing / `MaterialPropertyBlock` / `Graphics.RenderMeshInstanced`. `NavigationRegion3D` (`district_nav*.tres`) → NavMesh (AI Navigation). | L | 132 buildings and thousands of instances affect `mesh.bin` size. Preserve `BLOCKS` order and fixed random sequence (`map.md`). Export final results without recalculation. | `tests/shots/map.gd` (4 points), `bounds`, `lodcheck`, `census` |
| **light** | Day to evening, light beams, tone mapping and fog | 377 (+ `district/sky_cycle.gd` 239, `beam.gdshader` 32, `sky.gdshader` 55) | `day_evening_cycle.gd`, `beams.gd` | district | `Environment`, `ProceduralSkyMaterial`, `FogVolume`, `DirectionalLight3D`, `hint_depth_texture` → HDRP Volume / URP Volume, Physically Based Sky or Skybox shader, Volumetric Fog, Shader Graph with `Scene Depth` | L | Most sensitive to URP/HDRP choice. Compare screenshots at k=0 (day), 0.68 (golden hour), 1 (evening) and 0.11 (prologue). | `tests/look.tscn`, `tests/shots/light.gd` (2 `beams_*` points), day/evening screenshots |
| **school** | School interior, breakable walls, glass, furniture, doors, hatch, fire, room 203 defense, assault and corridor run | 6934 lines, 42 files | `furnish.gd` 753, `school.gd` 695, `strafe.gd` 468, `dwall.gd` 350, `defense.gd` 348, `fire/*` 1352, `assault/*` 876 | actors, weapons, sound, district | `MultiMesh` + `INSTANCE_CUSTOM` for wall cells and damage stages, up to 260 `RigidBody3D` fragments, separate `NavigationServer3D` map (0.1 m cells), `GPUParticles3D` fire/smoke. Move 5 shaders (`wall`, `floor`, `curtain`, `flame`, `props`) to Shader Graph and Jolt inter-room fire rays to `Physics.Raycast`. | XL | Destruction is central. Jolt and PhysX differ at rest, when freezing and when stacking. Port 1:1 first. Reserve the `docs/destruction-spec.md` redesign for Stage 2. | `tests/destruction`, `stress`, `furniture`, `furniture_gaps`, `classrooms`, `school_nav`, `school_fire`, `fire_sim`, `fire_verify`, `door_open`, `defense`, `strafe_events`, `assault_*`, `breach_walk`, `reach`, `tests/shots/school.gd` (5 points) and `zz_school_fire.gd` (5 points) |
| **actors** | Rocketbox actors, police and crowd AI, ragdolls, bodies and blood | 2723 lines, 14 files | `actor.gd` 831, `body_manager.gd` 351, `weapon_prop.gd` 257, `police_ai.gd` 203, `crowd.gd` 171, `pose_fx.gd` 148, `gore.gd` 139 | school_nav (separate map), sound, extensions by arrival/guest | `Skeleton3D` + `PhysicalBone3D` (14 bones, layer 2 hitboxes, layer 5 ragdoll) → Unity Ragdoll with `ConfigurableJoint`/`CharacterJoint`. Replace `PhysicalBoneSimulator3D` + `ragdoll_freezer` locally. `TwoBoneIK3D` + `pose_fx` → Animation Rigging. `AnimationLibrary .res` → Animator Controller and clips. `NavigationAgent3D` → `NavMeshAgent`. Keep `ActorPool`. | XL | Retarget 43 clips (Humanoid), 172 adults in one building (FPS), PhysX bone behavior, Rocketbox `Skeleton` (Bip01) | `tests/bodies`, `bodies_school`, `bounce`, `joints`, `body`, `census`, `perf`, `scenes/actors/test_actors.tscn` (`--perf`, 58 actors ≈ 15 ms CPU in Godot) |
| **arrival** | Free-roam opening, Niva, cases, 172 adults in 8 rooms, gestures, room sound, blood on walls and prologue timeline | 2458 lines, 11 files | `audience.gd` 505, `prologue.gd` 470, `niva.gd` 303, `guest.gd` 216, `room_sound.gd` 189, `free_roam.gd` 187, `gestures.gd` 176 (array of 172 loops) | actors, core, sound, story, vehicles, weapons | `await` timeline → `async`/coroutines/Timeline. Keyed `Skeleton3D` bone poses → Animator/Playables. `AudioStreamPlayer3D` → `AudioSource`. Blood `INSTANCE` decals → Decal/pool. | L | Room actors use keyed poses without physics. Furniture changes break authored paths. | `tests/arrival`, `free_roam`, `room_sound`, `evac`, `census`. Check the old prologue manually with `--arrival --rollcall`. |
| **vehicles** | Niva driving, damage and interior, UAZ, SWAT, police helicopter, gunship and hitboxes | 4832 lines, 19 files | `heli.gd` 708, `niva/damage.gd` 678, `niva_visual.gd` 382, `vehicle.gd` 362, `vehicle_models.gd` 313, `drive/chassis.gd` 304, `heli_models.gd` 286, `drive/cabin.gd` 278 | sound (car/…), fx | Chassis uses custom `RigidBody3D` forces without `VehicleBody3D`, 5 arc probes per wheel and Jolt `contact` impulses. Use `Rigidbody` and custom raycast wheels. Avoid WheelCollider initially because its model differs. `AnimatableBody3D` follows a path. Procedural primitives (`mesh_kit.gd`) and 9 `.glb` models. | L–XL | Match `vehicles.md` targets (0–50 km/h in 5.03 s, braking 11.36 m, radius 4.51 m). Check `KHR_materials_transmission`/`specular` in `uaz.glb`. Wet-road keyboard handling on Windows remains unverified. | `tests/drive_physics` (30/60/120 FPS), `drive_map`, `niva_visual`, `lodcheck`, `car_sound`, `tests/shots/vehicles.gd` (1 point) |
| **weapons** | AK-74M, PM, PKM, rifle, RPG, animated arms, magazine and player body | 1321 lines, 11 files | `weapon.gd` 244, `mg.gd` 191, `viewmodel.gd` 160, `body.gd` 144, `ak.gd` 126, `pm.gd` 112, `rifle.gd` 111, `rpg.gd` 100 | ballistics, sound (`Sfx`), fx | Animated `glb` with `Skin` + `AnimationPlayer` (5 hand/weapon models, up to 14 animations) → `Animator`/Animation clips. `GPUParticles3D` smoke/casings → VFX Graph/Shuriken. Vertical `Camera3D` FOV maps to vertical `Camera.fieldOfView`. | M–L | Approximate PKM grip, glb reference bones (`vm_config`), aim sensitivity `view_scale` via tan(FOV/2) | `tests/ads_sens`, `ammo`, `reload`, `weapon_fx`, `body`, `viewmodel`. Replicate Godot screenshot alignment (`viewmodel.tscn --shot=`) in Unity. |
| **yarik** | Yarik the bird, pistol, leader AI, cutscene actions and hatch lid | 1189 lines, 6 files | `yarik_gun.gd` 387, `yarik_leader.gd` 350, `yarik_actions.gd` 332 | story, weapons | `await` actions (45 occurrences) → `async`/coroutines. Code builds the bird in a track jacket. | M–L | Only the owner records the voice. No synthetic replacement. Preserve subtitles and sharp delivery. | `tests/yarik_school` (≈25 s, outside regression), `handover`, `cutscenes` |
| **story** | Cutscene timeline, subtitles, skip, choice, map link and Yarik narration | 1092 lines, 7 files | `story.gd` 355, `yarik.gd` 282, `cutscenes/timeline.gd` 196, `world_link.gd` 90 | actors, weapons | Port the custom `Timeline` with shared clock unchanged. Replace `Tween` with DOTween or a custom implementation. | M | Dialogue and scenes remain drafts until approved. Never invent lines. Keep the old `rollcall` prologue for comparison. | `tests/timeline`, `cutscenes`, `chapter_flow`, `episode`, `handover` |
| **sound** | Sound director, 5+ effects buses, weather, footsteps, telemetry-driven vehicle sounds and synthesis | 1569 lines, 14 files | `sound.gd` 547 (replaces `sfx.gd`, retains API), `buses.gd` 160, `weather.gd` 126, `car/*` 407, `hit_cues.gd` 48 | `Sfx` autoload, data from `vehicles` | `AudioServer.add_bus` + `AudioEffect*` (LowPass 13, EQ 6, Reverb 5, Compressor 4, Distortion 4, HardLimiter, Delay, BandPass, HighPass) → `AudioMixer` (Snapshots, Exposed Params) or FMOD. `AudioStreamGenerator`/`AudioStreamWAV` synthesis → `OnAudioFilterRead`/procedural `AudioClip`. `AudioStreamPlayer3D` (34) → `AudioSource`. | L | Some effects have no direct Unity equivalent. Tune by ear. Use snapshots and `School.room_at` for voice bypass of muffling and indoor/outdoor transitions. Listening unverified. | `tests/car_sound`, `footsteps`, `room_sound`, `hit_feedback`. Compare `AudioClip` spectra. Only the owner checks headphones. |
| **fx** | Explosions, debris, smoke, camera shake and burners | 596 lines, 6 files | `fx_lib.gd` 212, `explosion.gd` 175, `burner.gd` 95 | — (used by vehicles, school and weapons) | `GPUParticles3D`/`CPUParticles3D` (70 sites) + `ParticleProcessMaterial` → VFX Graph or Shuriken. `OmniLight3D` flash. | M | Many sprite particles. Code generates procedural smoke textures. | `tests/weapon_fx`, `perf`, paired explosion captures |

Take physics layers and groups directly from code (1 world, 2 living hitboxes, 3 vehicles, 4 and 5 ragdolls/debris, 21 runners). U-00 must extract the exact mapping for everyone.

<a id="3-что-чем-заменяется-кратко"></a>
## 3. Engine equivalents

| Godot | Unity | Notes |
|---|---|---|
| Jolt Physics (60 Hz, `physics_ticks_per_second=60`) | PhysX (`Time.fixedDeltaTime = 1/60`) | The owner wants PhysX. Compare numbers (speed, braking) and behavior (stacks, rest) without requiring bitwise identity. |
| `PhysicalBone3D`, `PhysicalBoneSimulator3D` | Ragdoll (`CharacterJoint`/`ConfigurableJoint`) and custom freezer | Preserve BodyManager limits (≤12 active, remove at ≥140). |
| `TwoBoneIK3D`, `pose_fx.gd` | Animation Rigging (`TwoBoneIKConstraint`) | Rocketbox aiming. |
| `NavigationServer3D`, `NavigationMesh` | AI Navigation (NavMeshSurface, `NavMesh.CalculatePath`) | Use separate agent types for the district (0.25 m cells) and school (0.1 m cells) maps. |
| `.gdshader` (17 files) | Shader Graph or HLSL for the selected pipeline | `hint_depth_texture` (beams), `INSTANCE_CUSTOM`, `render_mode blend_add`. |
| `MultiMesh` + `INSTANCE_CUSTOM` | `Graphics.RenderMeshInstanced` / SRP Batcher + `MaterialPropertyBlock` / DOTS unnecessary | Wall, glass and furniture cell state. |
| `GPUParticles3D`, `CPUParticles3D` | VFX Graph (HDRP/URP) or Particle System | Pool of ≤12 fire sources, 480 particles. |
| `WorldEnvironment`, `Sky`, `FogVolume`, `DirectionalLight3D` | Volume Profile, Physically Based Sky/HDRI, Local Volumetric Fog | Depends on URP/HDRP. |
| `AudioServer` buses and `AudioEffect*` | `AudioMixer` + Snapshots | Tails, limiter, indoors/outdoors. |
| `await`, `signal` | `async`/coroutines, C# `event`/`UnityEvent` | About 150 signal declarations/emissions and 190 `await` occurrences. |
| `Tween` | DOTween or custom `Tween` | 70 occurrences. |
| `user://` | `Application.persistentDataPath` | Settings and checkpoint. |
| Node groups | Interfaces and registries (`IBulletTarget`, `ISurface`, `ICover`) | Replace duck typing with explicit types. |
| CSG | — | Unused according to `grep`. No work needed. |
| `Camera3D.fov` (vertical, 62°) | `Camera.fieldOfView` (vertical) | Same meaning. Record horizontal 94° at 16:9. |

<a id="4-тесты-и-снимки-как-инструмент-паритета"></a>
## 4. Parity tests and captures

- Fast CI suite (`tools/ci-smoke.sh`, 12 checks) — preferences, feedback, layout, fire_sim, school_fire, verify, joints, furniture, school_nav, gaps, destruction, bounds.
- Full suite (`tools/regression.sh`) — about 45 checks such as `[name] failures=0`. Map every row to a Unity equivalent with identical thresholds (U-03).
- `tests/shots/{light,map,school,vehicles,zz_school_fire}.gd` defines 17 capture points (5 school, 5 zz_school_fire, 2 light, 4 map, 1 vehicles). Checked by `"id"` — beams_night, beams_morning, roof_night, stadium_night, stadium_top_morning, yard_morning, corridor_night, corridor_morning, room_203, entrance_closed, entrance_open, yard_heli, fire_203_*, fire_window_out, fire_203_collapse. Some rely on lambdas (`prep`). Export static pose, yaw, pitch, k and FOV to `points.json` for Unity and reproduce preparation manually.
- CI uses software rendering (lavapipe). Use ms/FPS only for before/after comparison. Capture Unity at the same 1024×576 and time of day `k`.
- The owner must manually check sound, Windows FPS, movement feel and camera smoothness. Godot numbers alone cannot establish these.

<a id="5-ассеты"></a>
## 5. Assets

`du` totals excluding `.import`/`.uid` were 397 MB for `assets/` and 9.7 MB for `audio/`.

| Folder | Size | Formats | Unity conversion | 50 MB limit and notes |
|---|---|---|---|---|
| `assets/vehicles/` | 159 MB | 9 `.glb` (Niva 21.6, police helicopter 18.3 + low 8.6, UAZ 13.5 + low 10.1, SWAT 9.3 + low 7.5, gunship 6.9 + low 5.7), 155 `.png/.jpg` textures | Use glTFast (`com.unity.cloud.gltfast`) or preconvert to FBX with Blender (`tools/niva_v2_blender.py` exists). Check `KHR_materials_specular` and `_transmission` in the selected pipeline. Map `_low` models to LOD Group. | All files < 50 MB. Record sources and authors in `credits/vehicles.md`. |
| `assets/weapons/` | 111 MB | 6 `.glb` (fp_rpg7 19.9, fp_ak74m 14.4, fp_pistol 9.8, fp_sniper 7.2, pm 4.0, pkm 1.9) + `.gltf` + `.bin`, 42 textures | Extract glb animations (skin and 1–14 clips) in Unity. Test legacy `KHR_materials_pbrSpecularGlossiness` (pkm, fp_pistol) in glTFast or re-export as metallic-roughness. | < 50 MB. Sketchfab CC BY credits in `credits/weapons.md`. |
| `assets/characters/` | 76 MB | 21 Rocketbox `.fbx` (17 crowd + 3 police + Security), 100 `.jpg` + 34 `.png`, **binary Godot resources** `anims/rocketbox_anims.res` (2.2 MB) and `rocketbox_combat.res` (1.6 MB), `weapons/*.glb` (pps_aks74u 10.2, swat_rifle 6.1) | Unity imports FBX natively (Humanoid avatar, Bip01 skeleton) but cannot read animation `.res`. Export Godot clips to glTF/FBX (`scripts/actors/tools/bake_anims.gd` writes `.res`) or reimport originals (Kevin Iglesias raw FBX excluded from Git by license, Quaternius CC0). Export a material-to-texture table from `actor.gd`, which assigns Rocketbox materials in code. Expect missing `.tga` errors. | Small `.res` and FBX files. Keep raw paid or restricted packs outside Git. |
| `assets/env/` | 46 MB | 9 `.gdshader` + 2 `.gdshaderinc` (no direct port), `tex/` (40 MB of asphalt, bark, bricks, concrete, dirt, grass etc., RGBA albedo+roughness and `.jpg` normals), 2 HDR 2k skies, `props/` (bench gltf+bin, container `garbage.glb`, `2107.glb`), `district_nav*.tres` (rebuild Godot navigation meshes) | Rewrite shaders in Shader Graph/HLSL (section 3). Script channel packing for `*_albedo_rough.png`. Invert alpha roughness for Unity smoothness (1 − roughness) or use an HDRP Mask Map. Convert HDR to `HDRI Sky`/Skybox. | < 50 MB. CC0, Poly Haven and other credits in `credits/district.md`. |
| `assets/satire/` | 5.8 MB | 10 `.png` (posters, map, screens) | Import directly as `Sprite`/`Texture2D` | Preserve style and text. |
| `audio/` | 9.7 MB | 55 `.wav`, 34 `.mp3`, 18 `.ogg` (cars 4,6; sfx 2,7; sound 1,6; voice 0,56; school 0,3) | Import natively. Set Loop and Load Type `Decompress On Load` for vehicle loops. Reserve `audio/voice/` for owner recordings named `roll_*.ogg/.mp3/.wav` per `lines.gd`. | Never synthesize Yarik’s voice. Use subtitles alone when recordings are missing. |
| `.import`, `.uid` files | 522 + 11 | Metadata | Skip. Commit the `.meta` files Unity generates with GUIDs. | Keep `.godot/` and Unity `Library/` out of Git. |

**Proposed exclusions under the 50 MB rule in `AGENTS.md`**
- Exclude Unity `Library/`, `Temp/`, `Logs/`, `Build/`, `*.csproj` and `*.sln`. Continue excluding `.godot/`.
- Store baked lighting (`LightingData.asset`, lightmaps, probes) and HDRP cache as CI/Release artifacts. They may exceed 50 MB.
- Measure the full district `mesh.bin` in U-01. Size is unknown. Split by floor, wing or courtyard into parts under 50 MB each, or generate in CI and keep out of Git.
- Exclude raw paid packs, original Kevin Iglesias FBX (no-resale license), video and recordings.
- Git stores identical files copied into `unity/…/Assets` once by hash. Converted files, Unity scenes and prefabs drive actual growth. Keep scenes small and store the world as data.
- Retain `export_presets.cfg` and `project.godot` as Godot references until roadmap step 10 closes.

<a id="6-рекомендуемый-порядок-переноса-предложено-мной"></a>
## 6. Proposed migration order

Follow steps 1–10 in `ROADMAP.md` with these dependencies to allow parallel work.

0. **Decisions and foundation** (U-00, U-01, U-02, U-03). Choose URP/HDRP, define Unity structure and contracts, export the world, convert assets and set up parity checks. All later work depends on this.
1. **Core** (U-10…U-14) and **world** (U-20…U-25) can run in parallel in separate files and directories.
2. **People and weapons** (U-30…U-33, U-40, U-41) follow core (player and ballistics) and school (a place to stand).
3. **Vehicles, FX and sound** (U-50…U-53, U-60, U-70…U-72) can partly overlap step 2. Sound can start immediately after U-00.
4. **Story, Yarik, prologue and combat** (U-80…U-83) integrate steps 1–3 and follow them.
5. **Completion** (U-90, U-91). Summarize verified and unverified parity, profile on RTX 3060 and build for Windows. The owner then decides whether to disable the Godot path.

Critical path — U-00 → U-01 → U-22 → U-30 → U-32 → U-83 → U-90. Other tasks feed into it without extending it.

<a id="7-независимые-задачи"></a>
## 7. Independent tasks

Follow [AGENTS.md](../../AGENTS.md) for current rules. Use the applicable file boundaries, dependencies and verification criteria below.

**Proposed layout, subject to owner approval through U-00**
- Unity project in `unity/Kvartal01/`. Place modules in `unity/Kvartal01/Assets/Kvartal/<Module>/` with one `.asmdef` each (`Kvartal.Contracts`, `Kvartal.Core`, `Kvartal.World`, `Kvartal.Actors`, `Kvartal.Weapons`, `Kvartal.Vehicles`, `Kvartal.Fx`, `Kvartal.Sound`, `Kvartal.Story`, `Kvartal.School`).
- Headless Godot scripts in `tools/unity-export/<module>/*.gd` export JSON and binary chunks under 50 MB to `unity/Kvartal01/Assets/Kvartal/Data/<module>/`.
- Put EditMode/PlayMode tests in `unity/Kvartal01/Assets/Kvartal/<Module>/Tests/` and shared parity tooling in `unity/Kvartal01/Assets/Kvartal/Parity/`.
- Only the U-10 lead edits `Game.unity` and `Bootstrap` (equivalent to `scenes/game.tscn`). Connect modules via prefabs and `ScriptableObject` installers. Add each to `Game.unity` in a separate small commit. Enable `UnityYAMLMerge`, text serialization and Visible Meta Files.
- Only the U-00 lead edits shared contracts in `Kvartal.Contracts` (interfaces `IBulletTarget`, `IDamageable`, `ISurface`, `ICover`, `GameEvents` bus and `Sfx` facade). Others submit small PRs.

<a id="волна-0-фундамент-блокирует-остальных"></a>
### Wave 0. Foundation (blocks all others)

| id | Name | Inputs | Output | Acceptance criteria | Depends on |
|---|---|---|---|---|---|
| U-00 | Unity decisions and foundation | `ROADMAP.md`, collision layers and groups from code, PR #6 (room 203, TS-01…05 on PhysX) | Unity 6000.3.30f1 project, folders and `.asmdef` as above, `Kvartal.Contracts` (interfaces and contracts for `Sfx`/`Ballistics`/`Settings`), Godot-to-Unity layers, physical Input Actions, `.gitignore`, `.gitattributes` (YAML merge), 50 MB CI guard and URP/HDRP comparison record for room 203 in both pipelines | Error-free batchmode opening. `Kvartal.Contracts` builds. PR lists owner decisions (URP/HDRP). Update `unity-board.html`. | — (owner chooses URP/HDRP) |
| U-01 | Shared world exporter v2 | `tools/unity203/*` from #6 once in `main`, `ROADMAP.md` step 3, `scripts/district/district.gd`, `scripts/school/school.gd`, `furnish.gd` | `tools/unity-export/world/*.gd` and `Kvartal.World/Editor/WorldImporter` for geometry, shared materials, lighting, collision boxes and markers (`PlayerSpawn`, `RoofSpawn`, `cover`, etc.). Split into chunks < 50 MB. Specify format in `docs/unity/export-format.md`. | Two consecutive headless Godot exports of the full building and yard match byte for byte. Unity import builds the scene. Room 203 matches #6. Record chunk sizes. | U-00, merged #6 |
| U-01b | Unity world importer | `tools/unity-export/world/export_world.gd`, `docs/unity/export-format.md` | `unity/Kvartal01/Assets/Kvartal/World/` reads the v2 export and creates a world prefab with meshes, instances, materials, colliders, lights and markers. [Importer](world-importer.md) | `dotnet test unity/Kvartal01/Tests~/World` passes with a real export sample. Importing the complete export in Unity creates `KvartalWorld.prefab` and `import-report.txt`. | U-01, U-00 (to run in Unity) |
| U-02 | Asset conversion pipeline | Section 5, `assets/**`, `credits/*.md` | Python/Unity Editor scripts in `tools/unity-assets/` for glTFast settings, Rocketbox Humanoid FBX presets, texture channel packing (`albedo_rough` → Unity), normals, HDRI, `.res` clips via Godot export, Rocketbox materials and file size report (> 50 MB) | Import all `.glb/.fbx/.png/.wav/.ogg` in `assets/` and `audio/` without errors. Explain every conversion failure or confirm none. Update `credits/`. | U-00 |
| U-03 | Screenshot and test parity | `tests/shots/*.gd`, `tools/shots.sh`, `tools/shots_report.py`, `tools/regression.sh`, `tools/ci-smoke.sh` | `tools/unity-parity/` and `Kvartal.Parity` export capture points to `points.json` (pose, k, FOV, settle). Unity runner outputs 1024×576 PNGs and `metrics.json` (draw calls, triangles, ms). Post paired comparisons in PR comments. Map regression.sh rows to Unity tests in `docs/unity/test-map.md` (initial 12 smoke and about 45 full-suite rows). | One command generates Godot/Unity pairs for `room_203`, `corridor_night`, `yard_morning`. Draft test map ready. CI runs Unity smoke tests in batchmode. | U-00, U-01 (world captures) |

<a id="волна-1-ядро-границы-kvartalcore-kvartalcontracts-читает"></a>
### Wave 1. Core (edit `Kvartal.Core`, read `Kvartal.Contracts`)

| id | Name | Inputs | Output | Acceptance criteria | Depends on |
|---|---|---|---|---|---|
| U-10 | Bootstrap, settings, chapters, checkpoints, menus and pause | `scripts/core/*` except `route.gd`, `main_menu.tscn`, `game.gd`, `loading.gd`, `quality.gd`, `warmup.gd`, `Settings` and `Objectives` autoloads | `Kvartal.Core` with Bootstrap, `Settings`, `Objectives`, `Chapter`, `CheckpointStore`, `Snapshot`, menus, settings panel, pause, loading screen, `Quality` and `Game.unity` | Pass U-03 equivalents of `preferences`, `checkpoint`, `chapter_flow`, `pause`, `quality`, `layout`. Physical keys work with a Russian layout. Pause stops the world. | U-00 |
| U-11 | Player and camera | `scripts/player.gd`, `docs/fps-rules.md` §2 | `Kvartal.Core/Player` controller (walk, run, crouch, prone, jump, stairs, auto-step up to 0.3 m), 0.58 capsule, 62° vertical FOV, `eye_transform`, `reset_to`, `weapon_changed/damaged/downed` events | Match `fps-rules.md` §2 (3.48/6.0 m/s, 0.89 m jump, 0.026 m camera step). Pass `step_up`, `prone`, `bounds` and `reach` equivalents in Unity room 203 and the corridor. | U-00, U-01 |
| U-12 | Ballistics and damage | `scripts/ballistics.gd`, `core/damage.gd`, `core/damage.gdshader` | `Kvartal.Core/Ballistics` projectiles (velocity, gravity, drag), rays between frames, layers, tracers, holes, sparks, whiz, `IBulletTarget`, red damage border and arrows | Fixed shots match Godot hit locations and damage within tolerance agreed in the PR. Pass the `hit_feedback` equivalent (hit/head/kill zones). | U-00 |
| U-13 | HUD and subtitles | `scripts/hud.gd`, `core/ui.gd`, `story/cutscenes/overlay.gd`, `skip_hold.gd` | `Kvartal.Core/Hud` reticle, optics, hit marker, ammo, hints, subtitles and reticle hints | Match HUD placement in paired frames. Show subtitles without a voice recording. Run `feedback`/`layout` equivalents across resolution changes. | U-00, U-10 (Bootstrap) |

<a id="волна-2-мир-границы-kvartalworld-kvartalschool"></a>
### Wave 2. World (`Kvartal.World`, `Kvartal.School`)

| id | Name | Inputs | Output | Acceptance criteria | Depends on |
|---|---|---|---|---|---|
| U-20 | District geometry, ground, buildings, road, stadium and lamps | `scripts/district/*` except `sky_cycle`, `assets/env/*.gdshader` (ground, city*, foliage, leafcard, glass, stadium), `district_nav*.tres` | Unity district from U-01 with Shader Graph materials, foliage, window glass, lamps (`breakable_lamp`), fence breach and district NavMesh | Compare four `tests/shots/map.gd` points with Godot (difference ≤ U-03 threshold). Pass `bounds`. Match all 132 houses, order and colors to `blocks_data.gd`/`house_colors.gd`. | U-01, U-02 |
| U-21 | Sky, lighting, day cycle and beams | `scripts/district/sky_cycle.gd`, `scripts/light/*`, `assets/env/sky.gdshader`, `beam.gdshader`, HDR | `Kvartal.World/Light` day-to-evening cycle (`day_evening_cycle` profile), Volume profiles, Sky, Directional/Spot lights, fog, beams (Shader Graph with `Scene Depth`), lamps and spotlights by `k`, `sky.set_time(k)` | Match visuals and mean luminance at four points for `k=0`, `0.11` (prologue), `0.68`, `1.0`. Check `beams_*` from `light.gd`. Beams remain visible at low quality. | U-00 (URP/HDRP choice), U-01 |
| U-22 | School interior and furniture | `scripts/school/school.gd`, `furnish.gd`, `mesh_kit.gd`, `furniture_physics.gd`, shaders `floor`, `curtain`, `props` | `Kvartal.School/Interior` floors, corridors, classrooms, compound furniture colliders, boards, curtains, lights, cloakroom and `room_at(pos)` | Match Godot at `room_203`, `corridor_*`, `entrance_*`. Pass `furniture`, `furniture_gaps` (0.29 capsule clearance), `classrooms` and `reach`. School NavMesh (0.1 m cells) connects floors (`school_nav`). | U-01, U-02, U-11 |
| U-23 | Breakable school walls, glass and debris | `scripts/school/dwall.gd`, `cell.gd`, `world_breaker.gd`, `glass.gd`, `barricade_desk.gd`, `breakable_hits.gd`, `wall_hits.gd`, `wall.gdshader`, `docs/destruction-spec.md` (read only, defer v2) | `Kvartal.School/Destruction` grid (~0.5 m), `blast`/`bullet`, `_drop_unsupported`, chunks up to 24 cells, up to 260 fragments freezing after 9 s, glass, desk barricade and exterior destruction (benches, crates, fences) | Pass `destruction`, `stress` (blast all walls, count debris, measure physics time) and `breach_walk` (through the breached partition near 203). Cells retain char and chip state. Record frame timing with 260 bodies. | U-12, U-22, U-02 |
| U-24 | Fire and smoke | `scripts/school/fire/*`, `flame.gdshader`, `tests/fire_sim.gd` | `Kvartal.School/Fire` flammable surface grid (0.2 s steps), spread, damage (`fire_damage`, `fire_floor`), smoke exchange across rooms, effects (3 particle systems per source, pool of 12, ≤ 4 lights) and player/NPC contact | Match Godot `tests/fire_sim.gd` simulation values within tolerance. Check `school_fire` and `fire_verify` equivalents and `fire_203_floor/ceiling/door/collapse`, `fire_window_out` captures. Avoid overexposure when viewing room 203 fire from the corridor. | U-22, U-23, U-60 |
| U-25 | Doors, hatch and interaction | `school/door_leaf.gd`, `door_use.gd`, `hatch.gd`, `hatch_scene.gd` | `Kvartal.School/Doors` hinged leaves (0.8 s / 0.65 s), E interaction, bullet holes and roof hatch | Check `door_open` equivalent, 1.2×2.3 m opening and no collision between leaf and player capsule (ghost layer). | U-22, U-11 |

<a id="волна-3-люди-и-оружие-границы-kvartalactors-kvartalweapons"></a>
### Wave 3. People and weapons (`Kvartal.Actors`, `Kvartal.Weapons`)

| id | Name | Inputs | Output | Acceptance criteria | Depends on |
|---|---|---|---|---|---|
| U-30 | Actor models, clips, retargeting and poses | `assets/characters/**`, `scripts/actors/actor.gd`, `pose_fx.gd`, `weapon_prop.gd`, `scripts/actors/tools/*`; `docs/streams/people.md`, `anim.md` | `Kvartal.Actors/Visual` Humanoid prefab, Animator Controller with 43 combat clips (`ar_aim/shoot/reload`, crouch, `hit_*`, `death_a..d`, sprint, 8-way walk), aim IK, held rifle (`weapon_prop`) and 10 Rocketbox variants | Clips play on all 21 models without broken bones. Pass the `joints` equivalent (21 models, `errors=0`). Compare visually with `test_anims`. | U-02 |
| U-31 | Ragdolls, bodies, pooling and blood | Ragdoll section of `actor.gd`, `hitbox.gd`, `ragdoll_freezer.gd`, `body_manager.gd`, `actor_pool.gd`, `gore.gd`, `docs/streams/bodies.md` | `Kvartal.Actors/Bodies` hitboxes (layer 2), animation to ragdoll (`dying` → clip → ragdoll), `BodyManager` (≤12 active, remove above 140), `ActorPool`, `make_room` and wound decals | Run `bodies` (60 bodies, 6/s), `bodies_school` and `bounce` (one body stays down) equivalents. Record pooled actor creation time against the Godot target ≤ 0.3 ms. Living NPCs and the player pass through bodies. | U-30, U-12 |
| U-32 | Police AI, crowd and navigation | `police_ai.gd`, `crowd.gd`, `school/school_nav.gd`, `actor.use_nav_map`, `cover` group | `Kvartal.Actors/AI` police (deploy → cover → peek/burst loop), crowd, two navigation maps and SWAT shield | Run `school_nav` and `defense` equivalents (routes, waves) in a simplified rig. AI chooses cover using exported markers. | U-20, U-22, U-30 |
| U-33 | Crowd and guests in the opening | `arrival/audience.gd`, `guest.gd`, `gestures.gd`, `limb.gd`, `splatter.gd` | `Kvartal.Actors/Crowd` with 172 adults in 8 rooms (seat markers, height from seat, hands at desk), 172 idle loops, floor alarms (0.78 s interval, +1.45 s per floor), runners, stumbles, blood and decals | Run the `free_roam` equivalent (`[wave]`, `[escape]`, `[stack]`, `[crossing]`). Check 22/29/28 and 18/29/27/11/8. Measure frame time with 172 actors on RTX 3060. Record this as an open risk, unverified in Godot. | U-22, U-30, U-31, U-32 |
| U-40 | Player weapons and hands | `scripts/weapons/*` except `body.gd`, `assets/weapons/**`, `docs/streams/weapons.md` | `Kvartal.Weapons` base `Weapon` (recoil, spread, flash, ≤36 casings, smoke), `ak`, `pm`, `mg` (overheating), `rifle` (~7.3× scope), `rpg` with `Explosion`, glb `viewmodel`, `ammo` (30+8/240 and 8+5/40), `view_scale(z)` | Check equivalents of `ads_sens` (AK 0.74, PM 0.81), `ammo`, `reload`, `weapon_fx`, `viewmodel`. Start with AK and PM, AK selected (owner decision 2026-12-15). | U-02, U-11, U-12 |
| U-41 | Player body | `scripts/weapons/body.gd`, Police_Male_02 | `Kvartal.Weapons/Body` first-person legs, pelvis and shadow. Hide in hatch, on stairs and during inspection. | Run the `body` equivalent. Shadow stays out of view when prone. | U-30, U-11 |

<a id="волна-4-техника-эффекты-звук"></a>
### Wave 4. Vehicles, effects and sound

| id | Name | Inputs | Output | Acceptance criteria | Depends on |
|---|---|---|---|---|---|
| U-50 | Vehicle visuals | `vehicles/niva/niva_visual.gd`, `vehicle_models.gd`, `heli_models.gd`, `model_swap.gd`, `mesh_kit.gd`, `assets/vehicles/**` | `Kvartal.Vehicles/Visual` Niva from `niva_v2.glb`, UAZ, SWAT, helicopters (model and low LOD), procedural fallback models | Check `niva_visual`, `lodcheck` (UAZ and helicopter triangles at different distances) and `yard_heli`. | U-02 |
| U-51 | Driving physics | `vehicles/drive/*`, `docs/streams/vehicles.md`, `tests/drive_physics.gd`, `drive_map.gd`, `drive/spec.gd`, `niva.tres` | `Kvartal.Vehicles/Drive` with custom `Rigidbody` chassis forces, raycast wheels, suspension, gearbox, RPM, pedals, interior/cameras (C) and entry/exit (E) | Match `vehicles.md` at 30/60/120 FPS (0–50 km/h ≈ 5.03 s, 50–0 ≈ 11.36 m, radius ≈ 4.51 m, slalom roll 4.20°, agree tolerance). `drive_map` covers 561.6 m. Measure 64 parked cars against a target of ≤ 20 µs/step. | U-50, U-11, U-20 |
| U-52 | Niva damage | `vehicles/niva/damage.gd`, `effects.gd` | `Kvartal.Vehicles/Damage` cumulative deformation (toe alignment, per-panel glass), steam, smoke and sparks | No `joints` equivalent needed. Compare visuals before and after impacts. Impact events must work with U-71. | U-51, U-60 |
| U-53 | Police and helicopters | `vehicles/vehicle.gd`, `heli.gd`, `heli_hitbox.gd`, `rotor_audio.gd` | `Kvartal.Vehicles/Police` path-driven UAZ/SWAT (`AnimatableBody` equivalent), helicopter (~10 rifle or ~50 PKM hits to down), gunship, layer 3 hitbox and crash | Check `integration` (`--finale --crash`), `lodcheck` and destruction signal. | U-12, U-50, U-60 |
| U-60 | Explosions, debris and smoke | `scripts/fx/*`, procedural smoke textures | `Kvartal.Fx` with pooled `Explosion` (flash, core, shock rings, fire particles), `Burner`, `Debris`, `SoftDust`, `CamShake` | Check `weapon_fx`, compare explosion captures and record the particle budget. | U-00 |
| U-70 | Audio architecture | `scripts/sound/sound.gd`, `buses.gd`, `emitter.gd`, `credits/sound.md`, `docs/streams/sound.md` | `Kvartal.Sound` with `AudioMixer` groups (Guns, Booms, Heli, Voice, Ambience, World, Cars, CarImpacts), snapshots (indoors/outdoors, muffling, voice priority −16 dB) and unchanged `Sfx` API. Owner chooses FMOD or built-in audio. | Replace all 163 Godot `Sfx.*` calls through the same Unity facade without changing callers. School tails at 27 and 53 ms. Voice bypasses muffling. Listening awaits the owner’s manual check. | U-00 |
| U-71 | Vehicle audio and synthesis | `sound/car/*`, `vehicles/drive/sound.gd`, `sound/heli_audio.gd`, `hit_cues.gd`, `core/title_music.gd` | RPM-driven loops, skids, brake pads, surfaces, impacts at thresholds 0.12/1.10/3.65, `OnAudioFilterRead` synthesis of hit cues and menu music | Check `car_sound`, matching impact thresholds and interior filter (~5.6 kHz, −2 dB). | U-70, U-51 |
| U-72 | Weather and footsteps | `sound/weather.gd`, `footsteps.gd`, `tools/sound/*.py` | Surface-specific rain, wind, steps on grass, metal, water and other surfaces, `surface` tag and `ISurface` | Check `footsteps` for surface types and levels (running +3 dB, crouch −5, prone −6). | U-70, U-22 |

<a id="волна-5-сюжет-ярик-пролог-бой"></a>
### Wave 5. Story, Yarik, prologue and combat

| id | Name | Inputs | Output | Acceptance criteria | Depends on |
|---|---|---|---|---|---|
| U-80 | Timeline and cutscenes | `story/cutscenes/*`, `core/route.gd` | `Kvartal.Story/Timeline` shared clock, events, hold to skip and route (DRIVE→…→LATER) | Test `timeline`, `cutscenes` (including `--jump`) and `chapter_flow`. Replay with R resets the scene. | U-10, U-13 |
| U-81 | Prologue and Niva arrival | `arrival/prologue.gd`, `niva.gd`, `cases.gd`, `free_roam.gd`, `lines.gd`, `room_sound.gd`; `HANDOFF.md` | `Kvartal.Story/Arrival` approach, trunk and cases, free exit, `parked/on_foot/entered_building` signals and room sound (17 s) | Check `arrival`, `free_roam`, `evac`. Support `--skip-drive` and legacy `--rollcall`. Read dialogue from `lines.gd` unchanged. | U-80, U-33, U-51, U-70 |
| U-82 | Yarik and story integration | `scripts/yarik/*`, `story/story.gd`, `yarik.gd`, `world_link.gd`, `choice_panel.gd`, `school/hatch_scene.gd` | `Kvartal.Story/Yarik` model, pistol, leader AI (route running, cover), cutscene actions (`hand_over`, `open_hatch`, `cover_behind`, `lead`, etc.) and hatch lid shield | Check `handover` and `yarik_school` (≈25 s). Preserve recording slots, subtitles and dialogue tone. | U-80, U-30, U-40 |
| U-83 | School episode and combat | `school/episode.gd`, `defense.gd`, `strafe.gd`, `demo.gd`, `swat_shield.gd`, `assault/*`; `docs/streams/school-assault-progress.md` | `Kvartal.School/Combat` room 203 defense (waves, checkpoint at wave start), assault (squads, 10 decisions/s, radio) and corridor run under helicopter fire | Pass `defense` (`failures=0`), `strafe_events`, `assault_tactics`, `assault_space`, `assault_entry`, `assault_soak` equivalents. Respect owner limits — no crowd massacre scene and no child victims. | U-23, U-24, U-32, U-33, U-53, U-81 |

<a id="волна-6-закрытие"></a>
### Wave 6. Completion

| id | Name | Inputs | Output | Acceptance criteria | Depends on |
|---|---|---|---|---|---|
| U-90 | Parity summary and profiling | This document and U-03 results | Complete the system → Godot → Unity → verified/unverified table in `docs/unity/parity-table.md`. Profile on RTX 3060 (crowded corridor, fire, incoming fire). List differences for the owner to accept or require fixes. | Each row has status and test/capture link. CI exports a Windows build. Keep FPS and sound unverified until the owner checks them. | All U-1x…U-8x |
| U-91 | Unity CI and Windows build | `.github/workflows/*`, `tools/build.sh` | Workflow for batchmode import, EditMode/PlayMode smoke tests, Win64 build, parity captures, artifact and prerelease modeled on `main-latest` | Unity smoke tests pass in CI. Win64 build downloads. Owner supplies Unity license secrets. | U-00, U-03 |

<a id="8-матрица-конфликтов-кто-какие-файлы-не-трогает"></a>
## 8. File ownership and conflicts

| Area | Responsible task | Other workers |
|---|---|---|
| `unity/Kvartal01/Assets/Kvartal/Contracts/`, `ProjectSettings/`, `Packages/manifest.json`, `.gitignore`, `.gitattributes` | U-00 | Only small PRs marked “shared file” |
| `Game.unity`, `Bootstrap`, `Kvartal.Core/Settings…` | U-10 | Connect modules in a separate commit and list them in the PR description |
| `tools/unity-export/world/**`, `Assets/Kvartal/Data/World/**` | U-01 | U-20…U-25 may read the format but may not change it |
| `Kvartal.World/District`, `Kvartal.World/Light` | U-20 / U-21 | — |
| `Kvartal.School/Interior`, `Destruction`, `Fire`, `Doors`, `Combat` | U-22 / U-23 / U-24 / U-25 / U-83 | U-23 and U-24 share wall cell `HP` and state via a contract in `Kvartal.Contracts` |
| `Kvartal.Actors/Visual`, `Bodies`, `AI`, `Crowd` | U-30 / U-31 / U-32 / U-33 | — |
| `Kvartal.Weapons/**` | U-40 / U-41 | U-82 depends on `Weapon` |
| `Kvartal.Vehicles/**` | U-50…U-53 | Vehicle audio belongs in `Kvartal.Sound/Cars` (U-71) |
| `Kvartal.Sound/**` | U-70…U-72 | Other modules call only the `Sfx` facade |
| `Kvartal.Story/**` | U-80…U-82 | — |
| `docs/unity/**`, `docs/unity-board.html` | Each worker owns their entry/section | Edit another entry only to synchronize verified facts per `AGENTS.md` |
| Godot reference (`scripts/`, `scenes/`, `tests/`, `project.godot`) | Requires owner decision to change. Keep export scripts separate in `tools/unity-export/`. | Preserve build 32 (`build-32`) unchanged |

<a id="9-риски-проекта-в-целом"></a>
## 9. Project risks

1. **URP or HDRP** affects lighting, cloth, materials and FPS (open question 1 in `ROADMAP.md`). Until decided, defer U-21 and limit work to U-00…U-03, U-10…U-13 and U-30…U-32.
2. **District export size** and `mesh.bin` size are unknown. Individual files may exceed 50 MB.
3. **Jolt to PhysX parity** for ragdolls, debris and chassis cannot be bitwise. Target the same numbers and feel. Record discrepancies.
4. **FPS with 172 actors, fire and destruction** was never measured on a physical GPU in Godot. Plan measurements in U-33, U-24 and U-90.
5. **Audio** effects and synthesis can be ported. Only the owner can verify the match by listening on headphones.
6. **Yarik’s voice** has no recordings yet. Subtitles are mandatory. Never insert synthetic voice in any task.
7. **Restricted assets** include Kevin Iglesias (no resale) and Sketchfab CC BY. Preserve authorship and license information from `credits/` when publishing.
8. **Shared contracts** (`Sfx`, `Ballistics`, node groups) depend on U-00 to prevent conflicting interface names across workers.
9. **Large files** (`district.gd` 1260 lines, `actor.gd` 831, `furnish.gd` 753, `school.gd` 695) need function-by-function ports with tests.
10. **Conflicting documents.** `README.md` names `loading.tscn` as the main scene. `project.godot` sets `main_menu.tscn` (menu → loading). U-10 must use `project.godot` and `tests/chapter_flow.gd` as references.

<a id="10-что-ещё-нужно-уточнить-у-владельца-не-решал-за-него"></a>
## 10. Open owner decisions at the time of the inventory

1. URP or HDRP after comparing room 203 in both.
2. Built-in Unity Audio or FMOD.
3. Major work order — school → people → weapons per `ROADMAP.md`, or another sequence.
4. Reproduce known reference bugs or fix them during migration. Police and helicopter bullets miss the player because `Ballistics` excludes the player. The proposal is to port 1:1 and fix separately after parity.
5. Port complete test rigs (`range`, `sandbox`, `test_*` scenes) or only what parity checks require.
