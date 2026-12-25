# Rocketbox joints in Unity

For [U-31, phase 2](https://github.com/rullina/kvartal01/issues/64) in `rullina/kvartal01`, the [JSON table](../../unity/Kvartal01/Assets/Kvartal/Actors/Bodies/rocketbox-joint-map.json) maps 14 physical bones and 8 profiles from [`actor.gd`](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/actors/actor.gd). Names match the Rocketbox FBX exactly, including spaces. `bones` and `profiles` are lists for `JsonUtility`.

## Adapter bindings

- On `bone`, set `Rigidbody.mass = massKg` in kilograms. Use the `Rigidbody` of the nearest physical ancestor (`connectedBone`) as `ConfigurableJoint.connectedBody`. The pelvis is the root body and has no joint. Connect the head to `Spine2` and the thighs to `Spine`.
- Anchor the joint at the bone origin in the rest pose. If `endBone` is nonempty, take the direction from that origin to the specified endpoint. For the head, the original X axis points up. See Godot's `_build_ragdoll()` for the full basis and body offset formulas.
- `godotPrimaryAxis` and `godotSecondaryAxis` identify the source basis columns for `axis` and `secondaryAxis` in Unity body-local coordinates. Preserve the positive rotation direction about the first axis after conversion. If the adapter reverses it, change `[low, high]` to `[-high, -low]`.
- Lock all three linear axes. For `hinge`, apply the lower and upper hinge limits to angular X and lock angular Y and Z. For `cone`, set X to `±twist_span` from `twist_span` and use `swing_span` as the half-angle on both Y and Z. Apply `*LimitDeg` to `SoftJointLimit.limit` in degrees.

## Verification

After project import, `godot --headless --path . tests/joints.tscn` compares the table with `Actor.RAG`, the hierarchy of 21 imported skeletons and all 294 generated `PhysicalBone3D` instances. It checks bone and profile coverage, mass, nearest physical parent, end bone, joint type and numerical limits. `tools/ci-smoke.sh` runs the scene.

The `ConfigurableJoint` adapter, checks of bend direction on both sides and PhysX ragdoll behavior await the next PC stage.
