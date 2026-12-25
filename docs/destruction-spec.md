# School destruction v2 specification

**Draft for the `school` team.** The owner decides the approach and approved only stage 1 (section 7). This Godot proposal can serve as a complete agent task. See section 8 for the prompt scope.

## 1. Godot baseline verified in code

- `SchoolWall` (`scripts/school/dwall.gd`) uses a flat grid of roughly 0.5 m cells (`CELL`) aligned to opening edges. One `MultiMesh` renders the wall. Merged rows of boxes handle collision.
- `blast(p, r, power)` removes cells within a radius varied by noise (`0.8..1.15`). `bullet()` subtracts a fraction of cell `hp` (`BULLET` values of 0.12 for rifle, 0.2 for machine gun and 0.16 for helicopter, doubled for partitions).
- After removal, `_drop_unsupported()` checks for connections to the bottom, top or either end of the wall. It splits unsupported areas into chunks of at most 24 cells spanning at most 5×5 (`CHUNK_CELLS`, `CHUNK_SPAN`). `spawn_chunk` builds one `RigidBody3D` from boxes per chunk. `spawn_debris` makes individual box fragments. The cap is `DEBRIS_MAX = 260` bodies. Slow bodies freeze after 9 s.
- Fire (`scripts/school/fire/`) consumes cell `hp` and can burn holes through floor slabs, up to 0.8×0.8 m each, 16 per building. Blasts leave slabs intact.
- Exterior and interior walls share a class. Only `exterior`, strength and shading differ. `wall.gdshader` shows brick on the side exposed by removing a cell.
- Outside school, `world_breaker.gd` breaks whole benches, crates and fences.

Every hole looks like a circle of squares. There are no cracks, chipped plaster or exposed rebar. Removing an entire wall leaves the slab above in place. Floors, columns, stairs and ceilings ignore blasts. Debris consists of identical boxes with no fracture texture. The game models neither room 203 as a separate section with its own walls nor the school as a structural frame.

## 2. Goal

Make damage believable and easy to read in combat. Show irregular holes, progressive damage, load-bearing structures, collapsing sections, dust and chips within the frame budget. References include Battlefield, Rainbow Six Siege, Red Faction: Guerrilla and scripted collapses in Call of Duty. The game stays private on the owner’s PC only (AGENTS.md). The proposal allows paid packs and any license type. Record sources in `credits/school.md`.

## 3. Options and precedents

**A. Refine the grid and add damage stages.** Use 0.25 m cells for exterior walls and partitions, with 3–4 stages per cell (intact → cracked → chipped → missing). Use the existing `INSTANCE_CUSTOM` shader channel, noise and partial cells for rough edges. This costs the least and works with navigation, fire and tests. The grid still looks square. Four times as many cells means four times the memory and collision rebuild work.

**B. Prefracture wall sections into Voronoi pieces or slabs.** At construction, divide each wall into 20–60 irregular pieces. Extrude planar Voronoi cells to wall thickness and texture interior faces as broken concrete or brick. Give each piece a `StaticBody` and render them together in a `MultiMesh` or merged mesh. Break pieces by individual hp and track neighbors and support in a graph. Examples include Siege wall panels and ribs, Battlefield debris (Frostbite assets prefractured by material) and Red Faction beams. Varying sizes look natural and one-time cutting keeps runtime costs low. This requires a generator and new collision storage. Keep small cells for bullet holes so a 20 cm hole leaves the rest of a 1 m piece intact.

**C. Fracture at runtime with Boolean operations or CSG.** Cutting the mesh at the impact point during a blast looks best but costs too much, disrupts navigation and physics and is unstable in Godot without GDExtension. I advise against it.

**D. Model structural sections as a graph.** Give columns, load-bearing walls, slabs, partitions, stairs and ceilings strength and support. Loss of support collapses dependent nodes, as in Red Faction and Battlefield 3+, where the structure determines what can break. Layer this over A or B.

### My recommendation

Combine D for gameplay and story collapses, B for large walls and slabs in place of square cell clusters, and A to retain existing bullet and small-hole behavior. Exclude C.

## 4. Stages

Use a separate small PR per stage on `school/destruction-<stage>`.

### Stage 1. Damage stages and chips (A)

- At `hp` 0.66 show cracks, at 0.33 chipped plaster and exposed brick, at 0 remove the cell. Store the stage alongside soot in `INSTANCE_CUSTOM`. Preserve outward direction, `exterior`, `cut` and `soot`. Draw procedural cracks, chips and brick in `wall.gdshader`.
- Vary blast radius with a continuous noise field to keep the irregular hole connected. Avoid per-cell `randf()`. Reduce damage with distance so the center breaks away and a chipped ring remains.
- Replace the 55% box debris approach with pooled `GPUParticles3D` for small brick and plaster chips without physics and physical bodies for large pieces. Scale dust to hole size.
- Increase visible debris at the same body count. Never raise `DEBRIS_MAX` without measurements.
- Extend `tests/destruction.gd` to check stages, connected holes and absence of orphan cells.

### Stage 2. Prefractured pieces (B)

- Build `scripts/school/fracture.gd` to subdivide a rectangular wall around openings. Use jittered Voronoi sites and seed from wall position for repeatability (see the AGENTS.md guidance on screenshots and measurements). Make brick pieces smaller and longer, concrete pieces larger. Never cross openings.
- Use pieces for blasts and falls. Keep cells inside pieces for bullets and fire. Decide in the stage specification whether pieces overlay cells (each cell stores its piece ID) or replace cells on large walls. I prefer the overlay to minimize fire and navigation changes.
- Use the actual piece mesh with a convex hull for collision instead of a box. Give fracture faces a separate material.
- Limit each wall to 60 pieces. Allow at most 12 large airborne bodies in frame at once in addition to `DEBRIS_MAX`.

### Stage 3. Section graph and collapse (D)

- Build the graph when creating the school. Connect facade columns, load-bearing walls, floor slabs, flights of stairs and partitions with directed support edges (A supports B). Reuse the plans behind `school.gd` and `fire_floor` as the sole geometry source.
- When combined support strength falls below threshold, collapse the node and all dependents. Stagger nodes by 0.1–0.4 s so players can follow the cascade.
- Let blasts breach slabs locally by radius as for walls. Before the floor can collapse under the player, show cracks and dust for 1–2 s. Check this warning against `docs/fps-rules.md`. Apply the nonlethal rule in section 7.
- Connect fire (`fire_floor`, `fire_damage`) to this graph in place of separate burn-through logic. Keep the threshold and protect the perimeter and route to the opening.
- Story events such as a corridor collapse require an owner decision (section 7).

### Stage 4. Presentation

- Provide hooks for concrete, brick, slab fragments and corridor echoes. The `sound` team handles audio. Record sources in `credits/sound.md`/`credits/school.md`.
- Add slight camera shake and a burst of dust when a section collapses. Check allowed intensity in `fps-rules`.
- Keep calling `request_rebake()` after collapse. AI must avoid collapsed areas. Debris up to 0.3 m remains traversable (core #77).
- Show mesh rods of exposed rebar in broken concrete slabs.

## 5. Constraints and compatibility

- Preserve the navmesh (`school_nav.gd`), fire (`fire/`), doors (`door_leaf.gd`), defense of room 203 (`defense.gd`), assault (`assault/`) and cutscenes. Retain public signals `cells_changed` and `blasted` and methods `blast()`, `bullet()`, `scorch()`, `drop_scorched()` and `supports_point()` or provide compatible wrappers.
- Initially keep body and memory costs at least as good as the `DEBRIS_MAX = 260` baseline. Avoid noticeable increases in draw calls, triangles and video memory measured by `tools/shots.sh`. See the CI comment.
- Keep openings at 1.2×2.3 m, passages at 0.8 m and debris ≤0.3 m traversable. No child victims at school. A scripted collapse onto a crowd requires the owner’s decision.
- Derive `seed` from position. Time-based seeds break before/after CI screenshots.
- Minimize changes to shared `school.gd` and `game.gd`. Put most logic in new files under `scripts/school/destruction/`.
- At drafting, `school` PRs #79 (assault on 203) and #80 (cutscenes) changed `defense.gd`, `strafe.gd`, `hatch_scene.gd` and `docs/streams/school.md`, leaving `dwall.gd` untouched. Stage 1 excludes their files (section 8). Prefer fresh `main`.

## 6. Checks and acceptance

- At every stage import without `SCRIPT ERROR` or `Parse Error`. Run `tests/destruction.tscn`, `stress`, `school_nav`, `defense`, `school_fire`, `furniture_gaps` and `sh tools/ci-smoke.sh`. For major changes also run `sh tools/regression.sh`.
- Add tests for connected holes, no floating cells or pieces, collapse on support loss, intact protected areas (perimeter and route to the opening) and seed reproducibility.
- Capture a wall before and after a blast, crack stages, a collapsed section and dust. Place school shots (`tests/shots/school.gd`) last alphabetically to keep destruction out of other shots. Use 8–12 distinct viewpoints across the team.
- State in the PR which Windows, GPU, FPS and sound checks were skipped. Use lavapipe frame times only for before/after comparisons.

## 7. Owner decisions (Boo, 2026-12-16)

1. **Only stage 1 now** (damage stages and chips). Stages 2–4 require a separate decision later.
2. **A slab cannot kill the player.** A stage 3 collapse allows only a warning, dust and knockback. No lethal damage.
3. **No scripted story collapses for now.** Add them later if needed.
4. **Exterior walls break like interior walls.** Use identical stages and holes. Strength differences (`exterior`, `BULLET`, `scorch`) are numerical only. Keep visuals and mechanics the same.

## 8. ChatGPT prompt scope (stage 1 only)

The full prompt is in the PR description and thread. Use `school/destruction-stages`. Limit edits to `scripts/school/dwall.gd`, `wall.gdshader`, `school.gd` (only `spawn_debris` and dust), new files in `scripts/school/destruction/`, `tests/destruction.gd` and `tests/shots/zz_school_destruction.gd`. Leave the files of then-open PRs #79, #80 and #85 untouched (`defense.gd`, `strafe.gd`, `hatch_scene.gd`, `assault/`, `docs/streams/school.md`, `hud.gd` and `core/`).
