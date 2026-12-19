extends SceneTree

const MODEL := "res://assets/characters/Male_Adult_01/Male_Adult_01.fbx"
const LIBRARY := "res://assets/characters/anims/rocketbox_anims.res"
const CLIPS := [&"m_idle_neutral_01", &"m_walk_neutral"]

func _initialize() -> void:
	call_deferred("export_model")

func export_model() -> void:
	var model: Node3D = load(MODEL).instantiate()
	root.add_child(model)
	var skeleton: Skeleton3D = model.get_node("Skeleton3D")
	skeleton.reset_bone_poses()
	var player: AnimationPlayer = model.get_node("AnimationPlayer")
	for name in player.get_animation_library_list():
		player.remove_animation_library(name)
	var source: AnimationLibrary = load(LIBRARY)
	var library := AnimationLibrary.new()
	for name in CLIPS:
		# U-30 clips already have horizontal root displacement removed.
		library.add_animation(StringName("rb_" + name), source.get_animation(name).duplicate())
	player.add_animation_library(&"", library)
	var state := GLTFState.new()
	state.bake_fps = 30
	var document := GLTFDocument.new()
	var error := document.append_from_scene(model, state)
	if error == OK:
		error = document.write_to_filesystem(state, OS.get_cmdline_user_args()[0])
	quit(error)
