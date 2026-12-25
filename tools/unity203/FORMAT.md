# Format 1 · Static Room 203 slice

Reference revision [rullina/kvartal01, 9ecc86c](https://github.com/rullina/kvartal01/tree/9ecc86c7140791e254ae2bcfbd655150d6579f03). Version 1 fixes the data layout for the verified slice. Confirm Unity 6 compatibility and extend coverage to other rooms separately.

## Files

| File | Contents |
|---|---|
| `slice.json` | UTF-8. Require `version=1` and a full SHA in `source`. Arrays use zero-based indices. |
| `mesh.bin` | For each entry in `meshes`, start at byte `offset`. Read `vertices` records of 48 bytes each, then `indices` unsigned 32-bit indices. All numbers are little-endian. |
| `room_203.json`, `room_203_overview.json` | Active camera measurements taken immediately after saving the PNG in the same frame. `size` is the PNG size and `viewport` the logical size for FOV. `inputFeet` sets the start, `feet` records foot position after settling, `global` holds global_transform and `pose` holds get_camera_transform(). Each entry in `targets` gives a world point, pixel coordinates from the top left and a behind-camera flag. |
| `assets/satire/*.png` | Local cache from the same SHA. Materials keep their `res://assets/satire/…` links. Resolve each URI to a single texture. The scene needs map, portrait and banner. |

## Geometry and materials

Each vertex contains 12 float32 values in order — position XYZ, normal XYZ, UV and RGBA. Each index triple defines a triangle. Meshes use local coordinates. Instances in `draws` reference `mesh`, `mat`, `pose` and `custom`. In `props`, vertex alpha means roughness.

Standard materials store color, roughness, metallic value, emission and any PNG URI and dimensions. Shaders store their path and parameter overrides. Each entry in `lights` gives position, color, energy, radius, attenuation, shadow flag and corridor membership. `labels` carries text, color, size and transform separately.

Use the original Rect2 for the room. The corridor spans X from −7.7 to 2.9 and Z from 3 to 6 m. Clip slabs and planes to this area and the room. Select SchoolWall cells by alive state and slice bounds. Box dimensions already account for 90° wall rotations. Filter shared Details and Lamps by triangle centroid. Decoration may protrude at the outer boundary. Omit the district surroundings and SchoolShell. Leave the corridor ends open without artificial walls.

## Coordinates

One unit equals one meter. A transform contains 12 numbers — origin O followed by the X, Y and Z columns of basis B. Use world transforms except for local mesh vertices. For Unity, use S = diag(1, 1, −1).

- Transform positions, local vertices and normals with S·v. Keep box dimensions positive. The world basis becomes S·B·S. Column lengths give scale. For cameras, forward = −S·Z and up = S·Y. For pure test yaw and pitch, convert radians to degrees and use Quaternion.Euler(−pitch, −yaw, 0). The measured basis takes precedence.
- Both engines use clockwise front faces. Reflecting Z reverses the cross product sign. After reflection, cross(B−A,C−A) dotted with the normal is positive for all 4612 triangles in the unique meshes. Never reverse the indices again. Convert UV to (u, 1−v), preserving U.
- FOV uses degrees. Yaw, pitch and door angle use radians. Read vertical FOV from the frame. Settings.vertical_fov converts horizontal 94° using the rounded logical viewport of 1422 × 800 for 1024 × 576 output. The measured result was 62.205299°.

## Physics

Each entry in `boxes` stores the tag, owner path within the built school, owner `bodyPose`, shape world `pose`, full `size`, original `layer` and `mask` bits, mass and frozen state. Group by owner path within an export. Use the saved localPose directly for compound bodies. Recomputing inverse(bodyPose)·pose with rounding changes chair contacts with nearby furniture. Static primitives can use world placement directly. Exclude render triangles from physics.

| Object | Godot | Unity |
|---|---|---|
| Floor, walls, glass, furniture, closed door | 1 | 0 (Default) |
| Fully open door | 512 | 9, ignores player |
| Posters | 16 | 10, ignores player |
| Player | 8 inside school | 8, CharacterController |

`holes` stores the window center or bottom midpoint of the door, width and height. `door` stores the hinge, angle and open and closed poses. E toggles endpoints without animation. `rooms` uses half-open volumes with a 0.30 m margin below. Desks stay frozen in this test. Chairs can move on contact. A separate run checks the threshold with all furniture frozen.

This static contract excludes dynamic destruction, complete procedural shader recipes, physics for other objects, NPCs and gameplay. Unity approximates materials, lighting and lettering. Verify orientation, size and projection separately from visual similarity.

## Post-export adjustments

At Unity import, `Layout203.cs` reads `Layout203.json`. Desk and chair groups move in memory with their boxes. The teacher’s chair stays in place. The board edge in Details is shortened by 0.68 m and the text fits the remaining space. `Finishes203.cs` assigns materials from `Assets/Finishes` to classroom walls and floor. Keep the on-disk export intact. [Results and layout](RESULTS.md) distinguish the original checks, the revised layout in Jolt and the planned PhysX run.
