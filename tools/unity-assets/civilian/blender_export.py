import bpy
import sys

source, target = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.fps = 30
bpy.ops.import_scene.gltf(filepath=source, bone_heuristic="TEMPERANCE")
for item in tuple(bpy.data.objects):
    if item.type == "EMPTY" and not item.children:
        bpy.data.objects.remove(item, do_unlink=True)
rig, = (item for item in bpy.data.objects if item.type == "ARMATURE")
rig.name = "Rocketbox Rig"
for action in bpy.data.actions:
    action.name = action.name.removesuffix("_Bip01")
# Export the bind pose as the default model pose, then bake each imported action.
rig.animation_data.action = None
for track in tuple(rig.animation_data.nla_tracks):
    rig.animation_data.nla_tracks.remove(track)
for bone in rig.pose.bones:
    bone.matrix_basis.identity()
bpy.context.view_layer.update()

bpy.ops.export_scene.fbx(
    filepath=target,
    object_types={"ARMATURE", "EMPTY", "MESH"},
    add_leaf_bones=False,
    bake_anim=True,
    bake_anim_use_nla_strips=False,
    bake_anim_use_all_actions=True,
    bake_anim_simplify_factor=0.0,
    bake_anim_step=1.0,
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_UNITS",
    axis_forward="-Z",
    axis_up="Y",
)
