# Unity physics (phase 2) and cloth (phase 3) research and plan

**Draft for owner decision, 17.12.2026.** [rullina/kvartal01](https://github.com/rullina/kvartal01) targets Unity 6000.3 (6.3 LTS, released 4.12.2025 with two years of support per the [announcement](https://unity.com/blog/unity-6-3-lts-is-now-available)). [Unite Seoul 2026](https://unity.com/blog/unite-seoul-keynote-2026-recap) described Unity 7 Preview as a direct continuation of Unity 6 without breaking changes («прямое продолжение Unity 6 без ломающих изменений»). Stay on 6.3 LTS.

**[Source]** means I read the linked page. **[Recall]** means I relied on memory. Verify these claims during the prototype. Recheck Asset Store prices and versions before purchase. They came from pages cached in October 2026.

## 1. Cloth (phase 3)

### Candidates

| Option | Implementation | Advantages | Limitations and risks |
|---|---|---|---|
| Built-in [Cloth](https://docs.unity.com/en-us/engine/current/manual/physics-section/physics-overview/class-cloth) | CPU PhysX cloth, `SkinnedMeshRenderer` only | Free, no installation | Sphere and capsule collisions only. Cloth cannot push bodies. Vertex-based self-collision is expensive [Source]. [Forum reports](https://discussions.unity.com/t/feedback-request-deprecation-of-unity-cloth/1526223) describe glitches on moving characters. |
| [Obi Cloth](https://assetstore.unity.com/packages/tools/physics/obi-cloth-81333/reviews) (Virtual Method, also offers [Obi Physics Suite](https://assetstore.unity.com/packages/tools/physics/obi-physics-suite-313315), v7.2 dated 25.08.2026) | Burst/Jobs PBD solver for regular, tearable and skinned cloth | All standard colliders, two-way rigid body interaction, self-collision, low-resolution proxies for high-poly meshes, camera culling and custom collision filters [Source](https://assets-1.gitbook.io/assets/obi-cloth). Built-in/URP/HDRP. | Cloth $47, Suite $179. Requires Obi filters because Unity layers do not work. Model clothes externally. Complex, supported by one developer. Compatibility lists 6000.0.82. Test on 6.3. |
| [Magica Cloth 2](https://assetstore.unity.com/packages/tools/physics/magica-cloth-2-242307) (Magica Soft, v2.18.4 dated 08.10.2026) | DOTS hybrid (Burst, Jobs). BoneCloth uses transforms. MeshCloth uses vertices and supports skinned meshes. | $35, includes source, independent of pipeline and shader, all platforms except WebGL [Source](https://kindnick-git.duckdns.org/kindnick/Streamingle_URP/media/branch/main/Assets/External/MagicaCloth2/Readme.txt). Designed for character clothing, hair and skirts. | Requires Burst/Collections/Mathematics. Sources give no performance figures. Collisions mainly use its own sphere, capsule and plane primitives [Recall]. |
| Custom PBD/XPBD on Burst or compute shaders | Solver built from scratch | Full control. The Magica author demonstrated [GPU-XPBD with self-collision](https://80.lv/articles/impressive-cloth-simulations-with-collisions-on-gpu-in-unity), reportedly tens of times faster than Burst+Jobs («в десятки раз быстрее Burst+Jobs», no measurements). | Weeks of work, collision handling and debugging. Defer until existing solutions reach their limits. |
| Spring bone chains without cloth | Secondary motion on Burst | Negligible cost for dozens of NPCs | Only coat tails, laces and tails. No cloth simulation. |

Unity considered removing built-in Cloth in May 2024 but [reversed course in May 2025](https://discussions.unity.com/t/physics-development-status-and-next-milestones-may-2025/1637988), promising next steps in the roadmap. Development may be frozen [Recall].

### Proposed uses

- **Room 203 curtain and courtyard tarp.** Use Obi Cloth for interactions with the world, including frame and sill collisions, bullet and player contact and possibly tearing. Built-in Cloth cannot handle arbitrary colliders.
- **Flag.** Choose the cheaper of Magica MeshCloth and Obi based on pilot measurements. Wind uses parameters. No environmental physics needed.
- **NPC clothing.** Use Magica Cloth 2 for the 18+29+27 crowd ([ROADMAP](../ROADMAP.md)). Most school clothing fits closely. Only some models need simulation for jackets, skirts, ties or hair. Start with BoneCloth chains on hems and hoods. Reserve MeshCloth for close-ups.
- **Crowd budget.** Simulate cloth only for the nearest N characters. Start at N = 8–12 and tune by measurement. Disable cloth for the rest or run chains less often. Once a ragdoll settles, bake its pose and stop simulating cloth.
- **HDRP.** The simulation writes to meshes and bones without changing shader templates. Use a double-sided material. HDRP has a Fabric material [Recall]. Include this in the pilot.

### Cloth pilot after phase 1 FPS measurements

Test one room 203 curtain with built-in Cloth, Obi and Magica MeshCloth. Cover open and closed windows, frame contact, a bullet and the player brushing past. Compare CPU ms per curtain in Profiler, jitter, frame penetration and setup time. Use the winner for the flag and tarp. Start NPC clothing only after 74 people meet the frame budget without cloth.

#### Pilot data and protocol <a name="данные-и-протокол-пилота"></a>

[#65](https://github.com/rullina/kvartal01/issues/65) uses one sheer curtain at the westernmost of room 203’s four south windows. The opening is 1.62 × 1.94 m, the panel 2.12 × 2.29 m and the grid 26 × 12 vertices. Dimensions, center, pleat settings, tint and starting phase were checked against the [room export](../../tools/unity203/reference/slice.json) and [curtain generator](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/school/furnish.gd). Retain Godot’s double-sided material and disabled shadow casting. Pin the entire top row of vertices for this pilot. Use [curtain-203.json](../../unity/Kvartal01/Assets/Kvartal/Cloth/Data/curtain-203.json) and flip Godot Z before placement in the imported Unity world.

Read the profile as `CurtainProfile` with fields compatible with `JsonUtility.FromJson<CurtainProfile>`. Pass the same profile to every provider’s `IClothProvider.TryCreate`. On success the caller owns the instance and must call `Dispose`. Cloth, Obi and Magica stubs return `false` and `null`. The current check compiles C# and compares parameters with the export. Editor import, real simulation and PC measurements still require provider integration.

```sh
dotnet run -c Release --project "unity/Kvartal01/Tests~/Cloth"
```

**RTX 3060 measurements.** Use the same SHA, Win64 Release build, 1920×1080 resolution, pipeline, camera, quality, fixed timestep and seed for each provider and the baseline with simulation off. Disable VSync and the frame cap. After loading, warm up for 300 frames and record 600 consecutive frames. Repeat each variant three times with the same scenario.

- **S5 pilot.** Use the profile scale and grid. Run open and closed windows separately with identical sash motion and capsule contact sequences. For built-in Cloth, use supported frame and sill proxies with the same contact area. Record jitter, frame penetration and setup time. Target p95 ≤ 0.5 ms CPU per frame for one curtain. This covers one object from S5.
- **S3.** Use 74 characters and the same camera and route. Disable simulation for baseline. Then enable one provider at a time for the nearest 10 characters. For each of the three runs, target p95 frame time ≤ 16.6 ms and p95 total cloth CPU time ≤ 1.5 ms.

Record full frame duration in ms as `frameMs`, for example via `FrameTimingManager` with Frame Timing Stats enabled. For `clothCpuMs` sum per-frame cloth step CPU time across all threads. Use actual work markers, count nested intervals once and exclude job waits, rendering and general physics. If Release lacks a required provider counter, save a diagnostic Development Build profile from Profiler alongside the results and leave the Release CPU budget check open. Zero means no work in that frame. Every baseline `clothCpuMs` must be zero.

The planned collector writes one UTF-8 CSV per run with header `frameMs,clothCpuMs`, one row per frame and decimal points. Discard warmup frames before writing. Summarize each run with [Measure-Cloth.ps1](../../tools/unity-cloth/Measure-Cloth.ps1).

```powershell
.\tools\unity-cloth\Measure-Cloth.ps1 -CsvPath .\s3-obi-1.csv -Scenario S3 -Provider Obi
.\tools\unity-cloth\Measure-Cloth.ps1 -CsvPath .\s5-cloth-1.csv -Scenario S5Pilot -Provider Cloth
```

Save raw CSVs, median, p95 (rank ⌈0.95 × frame count⌉) and each budget result. Use `-Provider Baseline` to compare frame time and `-Provider Magica` for Magica MeshCloth. Include provider version, build settings, PC details and S5 frame observations in the report.

## 2. PhysX (phase 2)

Unity 6 [integrates NVIDIA PhysX](https://docs.unity.com/en-us/engine/6000.6/manual/physics-section/physics-overview) for built-in 3D physics. The documentation gives no PhysX version. DOTS physics (Unity Physics, Havok) is deterministic but uses a different engine and ECS ([forum](https://discussions.unity.com/t/state-of-determinism-in-unity/867770)). Exclude it for this GameObject project.

### 2.1 Destruction (glass, furniture, walls)

- **RayFire 2** ([Asset Store](https://assetstore.unity.com/packages/tools/game-toolkits/rayfire-2-342492), $190, v2.21 dated 19.10.2026). Compatibility lists Built-in/URP/HDRP and a 2022.3 baseline, without a Unity 6 claim. The [2019 announcement](https://discussions.unity.com/t/released-rayfire-for-unity-runtime-demolition-and-fragmentation-plugin/742490) listed Rigid (fragmentation, interior material, dust), Clusters, Gun, Bomb and Activator. Verify current features. Connectivity (piece support) and fading are from memory [Recall]. The [first version was withdrawn](https://assetstore.unity.com/packages/tools/game-toolkits/rayfire-for-unity-148690) in favor of RayFire 2. Risks include opaque internals, hardware-dependent piece counts with built-in `Rigidbody` physics and incompatibility with our cell and section graph model in [destruction-spec](../destruction-spec.md).
- **Custom prefracture system.** Follow destruction-spec with Voronoi pieces, a support graph and cells for bullets. Cut in the editor or during seeded world generation. Pool pieces with `Rigidbody` and `MeshCollider (convex)`. Keep Godot limits of DEBRIS_MAX 260 and ≤12 large bodies in frame.
- **Glass proposal.** Three stages (intact, cracks via texture or decal, shards). Pool 20–40 shards for 5–10 s. Use the layer matrix to let them collide only with the world, never each other. This keeps cost low and behavior predictable. See `fracture-data.md` for the owner’s one-hit decision.
- **Furniture.** Swap the intact prefab for a debris prefab (4–12 pieces) at the impulse threshold.
- Other search results such as [Fracturing & Destruction](https://assetstore.unity.com/packages/tools/physics/fracturing-destruction-9411) and [Fracture Box](https://assetstore.unity.com/packages/tools/physics/fracture-box-destruction-403828) were unevaluated.
- **Proposal.** Prototype one room 203 wall and one window. Compare the custom generator and RayFire 2 on ms per blast, body count, hole connectivity, reproducibility and effort. Base the purchase decision on that comparison.

### 2.2 Ragdolls and body pool

- Port the `bodies` rules ([bodies.md](../streams/bodies.md)). Keep ≤12 active, freeze bodies in pose and remove the oldest offscreen bodies above 140. Use `make_room()` to prevent bodies flying out of a pile.
- Follow [Unity stability guidance](https://docs.unity.com/en-us/engine/6000.3/manual/physics-section/physics-overview/ragdoll/ragdoll-stability). Use 5–15° as the minimum joint limit angle. Disable `Enable Preprocessing`, enable projection to limit stretching and raise solver iterations to 10–20 only for jitter. Avoid 10:1 mass ratios, use scale 1 and lower `maxDepenetrationVelocity` when spawning inside a pile.
- Preallocate ragdoll rigs for 12 active bodies. Others can use frozen or baked poses, so 140 rigs are unnecessary. Unity 6.3 provides `Animator.ResetControllerState` for resetting pooled animators ([release notes](https://docs.unity.com/en-us/engine/current/manual/whats-new/unity63)).
- As in Godot, let corpses collide only with the world and each other. Exclude living NPCs and the player.
- Once at rest, set `isKinematic = true`, disable joints and colliders and retain the pose. Avoid `ArticulationBody` unless needed [Recall].

### 2.3 Vehicles

| Option | Notes |
|---|---|
| `WheelCollider` | Free. Default friction curves (Extremum 0.4/1, Asymptote 0.8/0.5), spring 35000 and damper 4500 ([documentation](https://docs.unity3d.com/6000.2/Documentation/Manual/class-WheelCollider.html)). Jitter at low speeds and curbs [Recall]. A [Unity 6 Preview bug](https://discussions.unity.com/t/wheel-collider-bug-in-unity-6-preview/1523287) was reported. |
| [Edy's Vehicle Physics](https://assetstore.unity.com/packages/tools/physics/edy-s-vehicle-physics-403/reviews) | $60, version 5.5.x. Simplified tire model for gameplay («для геймплея»). Unity 6 support unconfirmed. Publisher guarantees only LTS. |
| [NWH Vehicle Physics 2](https://assetstore.unity.com/packages/tools/physics/nwh-vehicle-physics-2-166252) | $60, v14.3.1 dated 23.09.2026. Unity 6000.0.80 baseline, URP/HDRP only, no Built-in. Verify features because the page description was empty. |
| Custom Godot model port | Five samples along an arc per wheel and custom tire forces based on `scripts/vehicles/drive/` ([vehicles.md](../streams/vehicles.md)). Acceptance figures already available. |
| `com.unity.vehicles` | Experimental ECS package ([forum](https://discussions.unity.com/t/unity-vehicles-experimental-package-now-available/1636923)). Exclude it. |

**Proposal.** Compare WheelCollider, NWH2 and our port using the Godot test (0–50 km/h in 5.03 s, 50–0 in 11.36 m, 4.51 m radius, 64 parked vehicles at ≈20 µs/step, 110 mm curb). Choose by driving feel and cost per step. With one Niva, poor handling would cost more than a paid model.

### 2.4 Material penetration and ricochet

- Unity’s `PhysicsMaterial` stores only friction and restitution [Recall, verify the class name in the API]. Store surface type (concrete, brick, wood, glass, flesh) in our own `SurfaceType` ScriptableObject and a root component. For multi-material meshes use `triangleIndex` with a readable `MeshCollider`.
- Trace without allocations using `Physics.RaycastNonAlloc`. Sort hits by distance and reduce energy as the ray passes through material. Read thickness from cell and piece data. For other objects cast back from the exit point.
- Use Wall, Glass, Furniture, Body (hitboxes), Debris and Vehicle layers. Exclude Debris and triggers from the hitscan mask. Give NPC hitboxes a separate layer.
- Determine ricochet by the angle to the normal. Use the threshold and energy loss from `scripts/ballistics.gd` and `Vector3.Reflect`.
- Use one `Ballistics.Trace` method and the same test suite as Godot. Require identical outputs for identical inputs. Derive all randomness from the seed.

## 3. Sequence and acceptance

### Proposed order

| # | Step | Risk | Dependencies |
|---|---|---|---|
| 0 | Test harness with layers and collision matrix, `SimulationMode.Script` at fixed timestep, `SurfaceType` table, stress scene and Profiler measurement | Low | Phase 1, steps 4–5 |
| 1 | Ballistics and penetration (2.4) | Low–medium | 0, player and weapons |
| 2 | Ragdolls and pooling (2.2) | Medium | 0, characters (Rocketbox, Humanoid) |
| 3 | Start with RayFire prototype, then glass, furniture and walls in order (2.1) | High (walls and support graph) | 0, 1 |
| 4 | Prototype three vehicle options, then choose (2.3) | Medium | 0, world with ground and curbs |
| 5 | Phase 3 cloth pilot in room 203, curtain, flag and tarp | Medium | 0, URP/HDRP decision |
| 6 | Magica clothing for the nearest N NPCs | High | 2, 5, crowd measurement |

Steps 2 and 4 are independent. After step 0, steps 3 and 5 can also run independently, subject to the dependencies above.

### Acceptance criteria

Use an RTX 3060, 1920×1080 window, Win64 Release build and Profiler/FrameTimingManager. **GPU-less CI (lavapipe) cannot verify FPS** ([AGENTS.md](../../AGENTS.md)). Use it only for before/after comparisons and counters. Report FPS as unverified («FPS не проверен») until a manual run on the owner’s PC confirms it.

| Stress scene | Setup | Threshold |
|---|---|---|
| S1 wall | Blast at room 203 wall, 60 pieces, ≤260 debris bodies | Physics ≤3 ms/frame, frame ≤16.6 ms (60 FPS), no dips (1% low ≥50 FPS), 0 allocations per frame |
| S2 bodies | 12 active ragdolls + 140 in a pile, blast in the middle | Physics ≤2 ms, no body flies farther than 50 m, all freeze within 10 s |
| S3 crowd | 74 people with clothing simulation on the nearest 10 | Frame ≤16.6 ms, cloth ≤1.5 ms total CPU |
| S4 vehicles | Niva + 64 parked vehicles, curb and gate | Vehicle step ≤0.3 ms, Godot metrics within ±10% |
| S5 cloth | Room 203 curtain + flag + tarp | ≤0.5 ms CPU per object, no frame penetration |
| S6 ballistics | 1000 penetrating rays | ≤1 ms total, results match Godot reference |

**Determinism.** Unity says a fixed timestep helps but full PhysX determinism has other challenges ([manual simulation](https://docs.unity.com/en-us/engine/6000.5/manual/physics-section/physics-overview/physics-optimization/cpu/manual-simulation)). Results can vary by machine and CPU ([forum](https://discussions.unity.com/t/floating-point-determinism-in-unity-intel-vs-amd/813566)). Apply these criteria.
- **Exact match** for seeded piece geometry, placement, randomness and `Ballistics.Trace` results.
- **Tolerance** for PhysX dynamics on the same machine and build. Run three trials of 600 fixed `Physics.Simulate` steps. Final positions must agree within 5 cm and frozen body counts must match exactly.
- **Exclude** cloth (visual only, no gameplay effect) and different hardware from determinism checks.

### Open questions and unverified assumptions

- No candidate asset was tested on 6.3 and RTX 3060. Before purchase, check Obi, Magica, RayFire 2 and NWH2 compatibility with 6000.3.30f1 by trial installation in an empty project.
- The documentation omits the PhysX version in 6.3. Whether a version change is needed remains unknown.
- Sources give no figures for cloth on dozens of characters. Rely only on our S3 measurements.
- The owner decides URP or HDRP (affects cloth and glass materials) and the asset budget. The full set was estimated at Obi Cloth $47 + Magica $35 + RayFire 2 $190 + NWH2 $60 = $332.
