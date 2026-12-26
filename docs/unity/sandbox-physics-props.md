# FPS Sandbox — glass and movable props

Repository [rullina/kvartal01](https://github.com/rullina/kvartal01).
Branch `unity/sandbox-physics-props`. Isolated lab without characters, weapons or dependencies on other teams' scenes.

## Chat 1 integration

In `unity/Kvartal01` (Unity 6000.3.30f1, URP) use
`Assets/Kvartal/SandboxPhysics/` for these prefabs.

| Prefab | Purpose |
|---|---|
| `Prefabs/SandboxWindow.prefab` | Frame, glass, existing `UnityGlassPaneBehaviour` / `IBulletTarget`, Fracture JSON |
| `Prefabs/SandboxCrate.prefab` | Crate 0.714 × 0.48 × 0.499 m, 8 kg Rigidbody, BoxCollider |
| `Prefabs/SandboxRoll.prefab` | Roll 0.273 × 0.99 × 0.28 m, 4 kg Rigidbody, BoxCollider |
| `Prefabs/SandboxPhysicsReset.prefab` | Optional shared reset button component |

1. Drag window and props into your scene. Place window base on sill and props on floor/shelf. Keep object and parent scales at 1:1:1. Window `width=1.5` and `height=1.8` measure glass only. `floorOffset` gives floor height relative to base. Awake creates models and colliders. **Before Play, selection shows only bounds gizmos.**
2. Objects use `Kvartal.World` (8), debris `Kvartal.Debris` (12). Existing `UnityBulletCollider.Target` finds the glass `IBulletTarget` via GetComponentInParent. No second hit implementation needed. Dynamic bodies collide with props through standard physics. With a kinematic CharacterController keep contact pushing in the shared controller.
3. On shared scene reset call **`Kvartal.SandboxPhysics.SandboxPhysicsReset.ResetUnder(sandboxRoot.transform)`** once after restoring the player. Alternatively add `SandboxPhysicsReset` to the common parent and call `ResetAll()`. Never add a dedicated key or reload the whole scene from this module.
4. If the shared scene moves props after Awake, call `CaptureInitialState()` once after placement before interaction. Reset restores position, rotation, linear and angular velocities.

Each reset creates a new GlassPane model and re-enables visuals and collider. Default debris cap is 24 bodies per window (configurable 0–32). Fracture `particle_cleanup_s` removes them after 3 s. Reset disables debris immediately and removes it at frame end. One break produces one batch. Repeat notifications add nothing. No permanent floor shards, dust or audio here. The cap applies per window, independently of level totals.

Prop geometry comes from separate groups in the existing catalog.
`Assets/Kvartal/Environment/Steps01_13/assets/roof_destructible_supply_cluster_v2/roof_destructible_supply_cluster_v2.obj`. Crate uses `roof_crate_*`. Roll uses `roof_felt_core_1` and `roof_felt_roll_1`. `Models/*.json` stores extracted vertices, normals and indices with pivot centered at the base. Simplified materials. No extra external assets.

## Standalone scene and acceptance

1. Configure URP and Player settings once with **Kvartal → Подготовить проект (URP, настройки игрока)** or FirstRun-Unity.cmd. Open `Assets/Kvartal/SandboxPhysics/Scenes/SandboxPhysicsTest.unity` in the Editor and press Play. The camera, floor, light, window and three props appear automatically.
2. **Test glass hit** uses Physics.Raycast, existing UnityBulletCollider and IBulletTarget in isolation. Expect glass to disappear, frame to remain and shards to scatter then vanish.
3. **Nudge props** applies a short physics impulse to three props. Watch them move, fall and settle on the floor. **Reset all** uses the shared reset path.
4. **Run 3 reset cycles** takes about 18 seconds. Checks prop response, settling, fracture, collider disable, cap, no extra debris after repeat notification and restored position/rotation/velocities after each of three resets. Verifies no stale Rigidbody under window after frame end. PASS/FAIL appears on screen and in Console. Scope is the scene only. Full FPS controller requires separate verification.

From root run `python3 tools/unity-sandbox/check_physics_props.py`.
Checks GUID/fileID references, box dimensions, model indices, Fracture configuration and cap boundaries.

`SandboxPhysicsSceneTests.FixturePassesThreeResetCycles` opens the same scene in Play Mode and verifies all three cycles. Run from Unity Test Runner EditMode tab or standard Unity CI. Verify appearance and FPS separately on PC.
