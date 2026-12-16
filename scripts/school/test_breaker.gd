extends Node3D
## Тест разрушения снаружи: карта + школа. Аргументы после --:
## --view=x,y,z,tx,ty,tz  --boom=x,y,z,power (взрыв как у УАЗа)  --mg=x,y,z,N (очередь вертолёта в точку с севера)
## --wait=N кадров физики перед снимком.

func _ready() -> void:
	var d: Node3D = (load("res://scenes/district/district.tscn") as PackedScene).instantiate(); add_child(d)
	var s: Node3D = (load("res://scenes/school/school_interior.tscn") as PackedScene).instantiate(); add_child(s)
	d.hide_school_shell()
	var cam := Camera3D.new(); cam.fov = 65; add_child(cam); cam.current = true
	var wait := 60
	for i in 3: await get_tree().physics_frame
	for a in OS.get_cmdline_user_args():
		var v := a.split("=")
		if v.size() < 2: continue
		var f := v[1].split_floats(",")
		match v[0]:
			"--view": cam.look_at_from_position(Vector3(f[0], f[1], f[2]), Vector3(f[3], f[4], f[5]))
			"--boom": Explosion.spawn(self, Vector3(f[0], f[1], f[2]), f[3])
			"--wait": wait = int(f[0])
			"--mg":
				var target := Vector3(f[0], f[1], f[2])
				for k in int(f[3]):
					var from := target + Vector3(randf_range(-2, 2), 25, -45)
					var aim := target + Vector3(randf_range(-0.6, 0.6), randf_range(-0.6, 0.6), 0)
					Ballistics.fire(from, (aim - from).normalized() * 400.0, 0.0, 0.0, 10.0, "gunship", false)
					await get_tree().physics_frame
					await get_tree().physics_frame
	for i in wait: await get_tree().physics_frame
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--out="):
			await RenderingServer.frame_post_draw
			get_viewport().get_texture().get_image().save_png(a.substr(6)); print("[out] ", a.substr(6))
			get_tree().quit()
