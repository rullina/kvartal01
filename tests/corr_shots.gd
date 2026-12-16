extends "res://tests/integration.gd"
## Кадры коридора 2 этажа: godot --path . res://tests/corr_shots.tscn -- --shots=/tmp/cs  (нужен рендер)
var dir := "/tmp/cs"
func snap(n: String) -> void:
	for i in 6: await get_tree().physics_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png("%s/%s.png" % [dir, n])
	print("[shot] ", n)
func at(pos: Vector3, yaw: float, pitch := 0.0) -> void:
	player.reset_to(Transform3D(Basis(), pos), yaw, pitch)
func _ready():
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--shots="): dir = a.substr(8)
	DirAccess.make_dir_recursive_absolute(dir)
	await _start_world()
	story.rifle_item.visible = false
	story._set_phase("play")
	player.invulnerable = true
	await tap(KEY_F10)
	await wait_frames(40)
	var F2: float = school.F2
	at(Vector3(-20.0, F2 + 0.05, 4.0), -PI / 2); await snap("a_corr_east")
	at(Vector3(5.0, F2 + 0.05, 3.5), PI / 2); await snap("b_corr_west")
	at(Vector3(-12.0, F2 + 0.05, 3.0), 0.0, 0.0); await snap("c_south_wall")
	at(Vector3(-12.0, F2 + 0.05, 8.0), PI, 0.0); await snap("d_class")
	# разбить окно: шторы и осколки
	for w in school.windows:
		if absf(w.pos.y - 6.1) < 0.3 and absf(w.pos.x + 9.7) < 0.2 and w.pos.z < 3.0:
			w.glass.shatter(Vector3(0, 0, 1) * 5.0)
	at(Vector3(-9.7, F2 + 0.05, 5.2), 0.0, 0.05)
	await wait_frames(15); await snap("e_window_burst")
	await wait_frames(60); await snap("f_window_after")
	get_tree().quit()
