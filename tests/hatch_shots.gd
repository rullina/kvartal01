extends "res://tests/integration.gd"
## Скриншоты кат-сцены люка: godot --path . res://tests/hatch_shots.tscn -- --shots=/tmp/hs  (нужен рендер)
var dir := "/tmp/hs"
func snap(n: String) -> void:
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png("%s/%s.png" % [dir, n])
	print("[shot] ", n)
func _ready():
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--shots="): dir = a.substr(8)
	DirAccess.make_dir_recursive_absolute(dir)
	await _start_world()
	story.rifle_item.visible = false
	story._set_phase("heli2")
	player.invulnerable = true
	player.reset_to(Transform3D(Basis(), school.hatch.top_point() + Vector3.UP * 0.1), PI, 0.0)
	await wait_frames(20)
	episode.try_use()
	var plan := [[1.0, "a_croc"], [3.4, "b_open"], [5.2, "c_cover"], [6.8, "d_burst"], [8.6, "e_burst2"], [9.3, "f_jump"], [10.2, "g_fall"], [11.75, "h_land"]]
	var sim := 0.0
	var i := 0
	while episode.stage != "run" and sim < 30.0:
		await get_tree().physics_frame
		sim += get_physics_process_delta_time()
		if i < plan.size() and sim >= plan[i][0]:
			await snap(plan[i][1]); i += 1
	print("[hs] done sim=", sim)
	get_tree().quit()
