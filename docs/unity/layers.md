# Collision layers from Godot to Unity

Based on the 2026-12-17 search for `collision_layer` and `collision_mask` under `scripts/**`. See `unity/Kvartal01/Assets/Kvartal/Contracts/Layers.cs` and `unity/Kvartal01/Tests~/Contracts/LayerTests.cs`.

**Layer numbers and masks use different offsets.** Add 7 to the one-based Godot Inspector layer number. Leave Unity layers 0–7 untouched. Godot stores layer N as `1 << (N-1)`. Shift the low 24 mask bits left by 8 for Unity.

| Godot layer | Godot bit value | Unity layer | TagManager name | Purpose | Defined in |
|---|---|---|---|---|---|
| 1 | `1` | 8 | `Kvartal.World` | Walls, floors, doors, furniture and benches | `district.gd`, `dwall.gd`, `school.gd`, `furnish.gd`, `door_leaf.gd` |
| 2 | `2` | 9 | `Kvartal.Hitbox` | Resting hitboxes on living actors (PhysicalBone), ray queries only | `actor.gd` (`pb.collision_layer = 2`) |
| 3 | `4` | 10 | `Kvartal.Vehicle` | Vehicles | `vehicle.gd`, `chassis.gd`, `fx_lib.gd` (`LAYER_VEHICLE`) |
| 4 | `8` | 11 | `Kvartal.Player` | Player and SWAT shield | `player.gd` (`1 << 3`), `swat_shield.gd` |
| 5 | `16` | 12 | `Kvartal.Debris` | Ragdolls, bodies, debris and dropped weapons | `body_manager.gd` (`LAYER`), `fx/debris.gd`, `weapon_prop.gd`, `school.gd` (`1 << 4`) |
| 10 | `1 << 9` | 17 | `Kvartal.DoorGhost` | Open door leaf that exerts no push but remains visible to the F interaction ray | `door_leaf.gd` (`GHOST_LAYER`) |
| 21 | `1 << 20` | 28 | `Kvartal.MovementCapsule` | Crowd movement capsules ignored by bullets | `guest.gd` (`CROWD`), `ballistics.gd` |

Godot layers 6–9, 11–20 and 22–24 are free. Never use layers above 24. Layer 24 maps to Unity's last layer, 31.

## Masks in use

| `LayerMasks` name | Godot value | Source |
|---|---|---|
| `WorldOnly`, `Navigation` | 1 | `school_nav.gd`, `make_scene.gd`, `sound.gd` (`WORLD_MASK`) |
| `WorldAndVehicle`, `PlayerMove`, `Ragdoll`, `VehicleDebris` | 1 \| 4 | `player.gd` (`1 \| (1 << 2)`), `body_manager.gd` (`WORLD_MASK`), `fx/debris.gd` |
| `Bullet` | All bits except `1 << 20` | `ballistics.gd`: `q.collision_mask &= ~(1 << 20)` |
| `CrowdWalk` | 1 \| 4 \| `1 << 20` | `guest.gd` (`WALK_MASK`) |
| `PlayerMoveWithCrowd` | 1 \| 4 \| `1 << 20` | `free_roam.gd`: `player.collision_mask \|= 1 << 20` |
| `SchoolDebris` | 1 \| 16 | `school.gd`: `rb.collision_mask = 1 \| (1 << 4)` |

Use `CollisionLayers.ToUnityMask(LayerMasks.X)` for Unity rays and queries. The conversion discards the high Godot bits, so `Bullet` selects every game layer except the movement capsules.

## Collision matrix

Under Edit → Project Settings → Physics, enable only the following game-layer pairs (`LayerMatrix.CollidingPairs`). Disable all other game-layer pairs. In Godot either object's mask can include the other's layer. The symmetric Unity matrix takes the union.

| | World | Hitbox | Vehicle | Player | Debris | MovementCapsule |
|---|:-:|:-:|:-:|:-:|:-:|:-:|
| **World** | yes | | yes | yes | yes | yes |
| **Hitbox** | | | yes | | | |
| **Vehicle** | yes | yes | yes | yes | yes | yes |
| **Player** | yes | | yes | | | yes |
| **Debris** | yes | | yes | | yes | |
| **MovementCapsule** | yes | | yes | yes | | yes |

The pairs come from these interactions.

- `player.gd` pairs the player with the world and vehicles. `free_roam.gd` adds the crowd.
- `chassis.gd` uses `collision_mask = 1 | 2 | 4 | 16` for the world, hitboxes, vehicles and debris.
- `actor.gd` (`_start_ragdoll`) pairs ragdolls with the world and vehicles. In `school.gd`, school debris collides with the world and itself. In `furnish.gd` furniture collides with debris.
- `guest.gd` pairs the crowd with the world, vehicles and itself.

## Open questions and verification limits

- The Godot `Area3D` triggers `Ladder` (mask 8, player) and `BreachTrigger` (mask 4, vehicles) use masks. The proposed Unity mapping uses `Trigger` colliders on Player and Vehicle with no extra matrix pair. Check layer filtering in Unity. Enable `Physics.queriesHitTriggers` for bullet rays to match Godot's `collide_with_areas`.
- The SWAT shield in `swat_shield.gd` uses layer 4 with mask 0. It is a ray target without physical collisions. If it should block the player in Unity, add a separate pair. Leave that decision to U-40.
- The original U-00 review used source inspection and `LayerTests` before a Unity project existed. The current project applies the matrix through `Kvartal.Bootstrap.PhysicsSetup` at startup. The original checks did not exercise that runtime behavior.
