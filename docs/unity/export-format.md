# World export format v2 (U-01)

> Godot commands and source paths refer to the [archive branch](https://github.com/rullina/kvartal01/tree/archive/godot). See [Unity reference checks](../../tests/reference/README.md).

In [rullina/kvartal01](https://github.com/rullina/kvartal01), U-01 in the [parity table](parity-table.md) tracks issue #14 and PR #15. Format 1, the static room 203 slice (`tools/unity203/FORMAT.md` on `unity/room203`, PR #6), remains unchanged. Version 2 covers the whole world with the same 48-byte vertices and 12-number poses, so the room 203 importer can be reused.

**Scope of the original checks.** The Godot exporter was implemented and tested. The [Unity importer](world-importer.md) in PR #39 passed .NET parsing tests. The cloud had no Unity editor to run the Unity code. The owner's approval covers only `docs/ROADMAP.md`. The choice of URP and the format details were the author's proposals.

## Export

Use Godot 4.6.2 with an imported project (`godot --headless --path . --import`). Run from the repository root on the archived Godot branch.

```sh
timeout 1800 godot --headless --path . -s tools/unity-export/world/export_world.gd -- --out=/tmp/world
python3 tools/unity-export/world/verify_export.py /tmp/world
sh tools/unity-export/world/check_repro.sh world
```

The Python check needs neither Godot nor Unity. The shell check exports twice and runs `diff -r`.

Pass these arguments after `--`.

- `--out=<directory>` is required.
- `--scope=world|district|school` defaults to `world`. This combines district and school as in `scripts/game.gd` and hides the district's school shell via `hide_school_shell()`.
- `--k=0.0` sets district lighting from 0 (night) to 1 (morning). Sky time stays frozen.
- `--part-mib=32` sets the target part limit. Keep it strictly below 50 MiB.

The exporter builds the same district and school scenes as the game, waits two physics frames and walks the node tree without recomputing geometry. Generation uses `rng_seed` in `district.gd` and `rng.seed = 1105` in the school. Headless mode supplies the mesh arrays without rendering. The measured export took about 8 seconds after import.

## Files

| File | Contents |
|---|---|
| `world.json` | UTF-8 index with sorted keys and full-precision numbers for materials, meshes, nodes, bodies, lights, markers, labels, effects, environment and assets. |
| `mesh_NNN.bin` | Mesh vertices and indices. Each mesh stays in one part. |
| `inst_NNN.bin` | `MultiMesh` instances, 80 bytes each. |
| `tex/*.png` | Only textures embedded in a glb without a repository file. Names use pixel SHA-256 and dimensions. |

Binary numbers are little-endian. A mesh larger than the configured target gets its own part. **Every part must still be smaller than 50 MiB.** `partsMesh` and `partsInst` contain part sizes and SHA-256 hashes.

### Meshes

`meshes[i] = {id, part, surfaces:[{vertices, indices, offset}], mats:[id…], aabb}`

At byte `offset` in `mesh_<part>.bin`, read `vertices` records of 48 bytes each, then `indices` uint32 values. Each vertex contains 12 float32 values in format 1 order (position XYZ, normal XYZ, UV, RGBA). Index triples form triangles. Missing normals default to zero, colors to white and indices to 0…n−1 in sequence. `mats` gives the default material per surface (−1 for none). Identical contents share an `id` by SHA-256.

### Materials

`materials[id]` deduplicates by content. There are two types.

- `type: "standard"` carries `albedo`, `albedoTex`, `normalTex`, `roughTex`, `metalTex`, `emissionTex`, `rough`, `metal`, `specular`, `emissionOn/emission/emissionEnergy`, `transparency`, `cull`, `shading`, `unshaded`, `vertexColorAlbedo`, `uvScale` and `uvOffset`. Preserve Godot `BaseMaterial3D.CullMode` values (0 back, 1 front, 2 disabled).
- `type: "shader"` carries `shader` (the `.gdshader` path), `params` (all assigned parameters, textures as `{"tex": path}` and colors as `[r,g,b,a]`), `instanceUniforms` (shader `instance uniform` names) and `renderPriority`. These are the exact inputs for the Shader Graph ports in U-20…U-22.

Texture strings use `res://…` for a repository file recorded in `assets` with size and SHA-256, `embedded:tex/….png` for an exported texture or `gradient:N` for a `gradients` entry with size, fill, `Gradient` points and colors.

### Nodes (`nodes`)

- `kind: "mesh"` (`MeshInstance3D`) carries `mesh`, `mats` (per-surface materials after `material_override` and `surface_override`), `pose`, `shadow`, `visible`, `visBegin/visEnd` (visibility range, 0 unlimited), `layers`, `groups`, `meta` (simple values) and `instParams` (values of `instance uniform` such as ground `tint` and `kind`).
- `kind: "multimesh"` (`MultiMeshInstance3D`) adds `count`, `useColor`, `useCustom`, `instPart` and `instOffset`. From byte `instOffset` in `inst_<instPart>.bin` read `count` records of 20 float32 values each. The order is origin O (3), basis columns X, Y, Z (9), color RGBA (4), custom RGBA (4). Instance transforms are local to the node's `pose`. Keep destroyed cells and openings in destructible school walls at zero scale to preserve cell index `j*nu+i`. Custom data stores `(outward.x, exterior, outward.z, cut+soot)`.

Each record has `scope` of `district` or `school`. Use `path` relative to the scene root (`District` or `School`) as the key. Hidden nodes, including the school shell in `world`, retain `visible:false`.

### Physics (`bodies`)

Bodies carry `path`, `type` (`static|rigid|character|animatable|area|bone`), `pose`, original Godot bitmasks `layer` and `mask`, `enabled` (false for `process_mode = disabled`), `visible`, `mass`, `frozen`, `groups`, `meta` and `shapes`.

Each shape has a world `pose`, `local` transform, `disabled` and `type`. A `box` uses full `size`. `sphere`, `capsule` and `cylinder` use `radius` and applicable `height`. A `convex` shape uses `points`, a `trimesh` references a single-surface positions-only `mesh` by ID and a `plane` uses `normal` and `d`.

Use `local` directly for compound bodies. Recomputing `inverse(bodyPose)·pose` in float shifts contacts, as observed with format 1. See the format 1 physics table for the Godot-to-Unity mapping. U-00 covers layers 1, 2, 3, 4, 5 and 21.

### Other records

- `lights` include `omni|spot|directional`, `pose`, `color`, `energy`, `indirect`, `range`, `attenuation`, `angle`, `angleAttenuation`, `shadow`, `volFog`, `cullMask`, `bake`, `visible` and `meta` (`hall` for school lamps). Lighting depends on `--k` and the school light setting, normally `set_lights(0.3)`.
- `markers` include every `Marker3D` with `name`, `path`, `pose` and `groups`. Examples include `PlayerSpawn`, `RoofSpawn`, `RiflePickup`, `PoliceStop*/P*`, `HeliPath*`, `SchoolEntrance`, `HatchTop` and `GymCenter`. Use `path` as the key because `P0…Pn` repeat on different routes.
- `labels` store `Label3D` text, font size, `pixel`, color and `pose`.
- `effects` describe `fog_volume` for school dust and `GPUParticles3D` rain (`amount`, `lifetime`, `visibilityAabb`, `mesh`). Unity must recreate them.
- `environments` hold district sky `Environment` settings (tone mapping, SSAO, glow, fog, volumetric fog and adjustments) and the sky material ID for U-21.
- `assets` list all material references to `res://…` files by size and SHA-256. The importer reads them from the repository. The export omits copies.
- `unsupported` lists objects detected but omitted. It was empty in the measured world.
- The index includes `skyK`, `source` (source commit SHA), `version: 2`, `vertexStride: 48` and `instFloats: 20`.

## Coordinates in Unity

Godot uses meters, +Y up, −Z forward and world transforms. A `pose` contains 12 numbers, origin O followed by columns X, Y, Z of basis B. As in format 1, apply `S = diag(1, 1, −1)`. Map positions, vertices and normals to `S·v`, the basis to `S·B·S` and UV to `(u, 1−v)`. Keep index order. Reflecting Z maps Godot clockwise winding to Unity clockwise winding. Vertical FOV is 62.2053°. Cameras are excluded (see `tests/shots/*.gd` and U-03).

## Recorded sizes and reproducibility

The original PR used Godot 4.6.2 in a Linux container without a GPU.

| Scope | Meshes | Triangles | Nodes | Bodies | Lights | MultiMesh instances | `mesh_*.bin` | `inst_*.bin` |
|---|---|---|---|---|---|---|---|---|
| `world` | 168 | 114,998 | 1,674 | 536 | 49 | 39,974 | 11.25 MiB (1 part) | 3.05 MiB (1 part) |
| `school` | 77 | 92,682 | 627 | 467 | 22 | 12,657 | 9.49 MiB | 0.97 MiB |
| `district` (school shell visible) | 92 | 22,328 | 1,049 | 70 | 27 | 27,317 | 1.76 MiB | 2.08 MiB |

Including `world.json` (about 2 MB), `world` totaled about 17 MB. Every part was well under 50 MiB. Keep generated output out of Git. Generate it in seconds under `/tmp`, retain a CI artifact or regenerate on the PC. With `--part-mib=3` the split produced two mesh and two instance parts and `verify_export.py` returned OK.

For `world`, `district` and `school`, `check_repro.sh` found two consecutive exports byte-identical (`diff -r`). Frame duration previously affected the low bits of sky time `k`. The fix uses `sky.freeze` and `set_time`.

## Limits and follow-up

- The C# importer (`Kvartal.World/Editor/WorldImporter`) had no Unity run in this check. Compare room 203 in Unity against reference #6. Version 2 exports the whole building under `school`, while format 1 crops the corridor and room.
- No numerical comparison of room 203 triangles or boxes was possible at the time because `slice.json` from #6 had not been merged.
- The static export excludes actors, cars and helicopters spawned by game scripts, navigation meshes (`district_nav*.tres` and `school_nav` are rebuilt in Unity), sound and dynamic fire and destruction.
- The exporter provides parameters without converting `.gdshader` files. Shader Graph work belongs to U-20…U-22.
