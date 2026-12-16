extends "res://tests/integration.gd"
## Кадры забега: godot --path . res://tests/run_shots.tscn -- --shots=/tmp/rs  (нужен рендер)
var dir := "/tmp/rs"
func snap(n: String) -> void:
	for i in 3: await get_tree().physics_frame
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
	var F2: float = school.F2
	episode.skip_hatch_scene = true
	episode.stage = "descent"
	episode.run_scene()
	var stops := [[-16.0, 70, "a_start"], [-11.0, 90, "b_crowd"], [-6.0, 60, "c_crowd2"], [-1.5, 90, "d_lamps"], [0.5, 60, "e_rocket"]]
	var x := -19.4
	for s in stops:
		while x < s[0]:
			x += 0.5
			player.reset_to(Transform3D(Basis(), Vector3(x, F2 + 0.05, 3.9)), -PI / 2, 0.02)
			await wait_frames(2)
		player.reset_to(Transform3D(Basis(), Vector3(x, F2 + 0.05, 3.9)), -PI / 2, 0.02)
		await wait_frames(s[1])
		await snap(s[2])
	get_tree().quit()
