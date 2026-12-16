extends "res://tests/integration.gd"
## Кадры обороны: godot --path . res://tests/defense_shots.tscn -- --shots=/tmp/ds  (нужен рендер)
var dir := "/tmp/ds"
func snap(n: String) -> void:
	for i in 4: await get_tree().physics_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png("%s/%s.png" % [dir, n])
	print("[shot] ", n, " player=", player.global_position, " fwd=", -get_viewport().get_camera_3d().global_basis.z)
func _ready():
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--shots="): dir = a.substr(8)
	DirAccess.make_dir_recursive_absolute(dir)
	await _start_world()
	story.rifle_item.visible = false
	story._set_phase("play")
	player.invulnerable = true
	var F2: float = school.F2
	player.reset_to(Transform3D(Basis(), Vector3(3.0, F2 + 0.05, 4.2)), PI, 0.0)
	var D := SchoolDefense.new(); D.name = "Defense"; add_child(D)
	D.game = self; D.police = link.police
	D.begin(self)
	await get_tree().create_timer(2.5).timeout
	player.reset_to(Transform3D(Basis(), SchoolDefense.PLAYER_SPOT), 0.0, 0.0)
	var plan := [[3.5, "a_desks"], [8.0, "b_push"], [13.0, "c_wave1"], [17.0, "d_fight"], [21.0, "e_fight2"]]
	var sim := 0.0; var i := 0
	while i < plan.size():
		await get_tree().physics_frame
		sim += get_physics_process_delta_time()
		if sim >= plan[i][0]:
			await snap(plan[i][1]); i += 1
	get_tree().quit()
