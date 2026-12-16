extends "res://tests/integration.gd"

func _ready():
	await _start_world()
	await tap(KEY_F10)
	await wait_frames(25)
	check(demo.room == 203 and player.is_on_floor() and player.inspecting, "203 entrance")
	var prints := get_tree().get_nodes_in_group("school_print")
	check(prints.size() == 6 and demo.monitors.size() == 11, "frames and PCs")
	var frame: RigidBody3D
	for f in prints:
		if f.global_position.distance_to(Vector3(-4.35,6.22,6.112)) < 0.1: frame = f
	check(is_instance_valid(frame) and frame.freeze, "map on hook")
	await tap(KEY_G)
	check(demo.tested and is_instance_valid(frame) and not frame.freeze, "map released")
	await wait_frames(80)
	check(is_instance_valid(frame) and frame.global_position.y < 5.92, "map fell")
	check(prints.filter(func(f): return f.freeze).size() == 5, "other frames attached")
	await tap(KEY_F10)
	await wait_frames(25)
	check(demo.room == 204 and player.is_on_floor() and demo.nearest() != null, "204 entrance")
	await tap(KEY_E)
	check(demo.panel.visible and not player.controls_enabled, "enter terminal")
	await tap(KEY_ENTER)
	check(demo.display.texture == demo.RETRY and demo.announced, "access denied")
	await wait_frames(90)
	check(not demo.panel.visible and player.controls_enabled and (hud.msg_label.text.contains(demo.LINE) or hud.captions.text.contains(demo.LINE)), "intercom")
	await tap(KEY_E)
	await tap(KEY_ESCAPE)
	check(not demo.panel.visible and player.controls_enabled, "exit terminal")
	print("[classrooms] failures=",failures)
	get_tree().quit(failures)
