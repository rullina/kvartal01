extends Node3D
## Сравнение «вида» дня/вечера (k: 0 день, 0.68 золотой час, 1 вечер): godot --path . res://tests/look.tscn -- --out=/tmp/look --ks=1.0,0.7 --views=2,3 [--old] [--set=ключ:знач,...]
## --old возвращает настройки до сборки 21 (для кадров «до»). --set переопределяет ключи sky.look.

const VIEWS := {
	1: [Vector3(-19.5, 11.2, -1.0), Vector3(-30, 2, -32)],
	2: [Vector3(30, 3.2, 31), Vector3(-5, 4, 14)],
	3: [Vector3(-2, 7.5, -8), Vector3(-30, 0, -36)],
	5: [Vector3(-80, 70, 60), Vector3(-25, 0, -15)],
	7: [Vector3(-1.0, 2.4, 47.0), Vector3(-15.0, 0.6, 40.0)],
	8: [Vector3(-5.0, 3.0, -2.0), Vector3(-33.0, 6.0, -45.0)],      # стадион к дальним прожекторам
	9: [Vector3(-9.0, 2.3, 7.0), Vector3(-17.8, 1.5, 10.0)],        # класс (нужен --school)
	10: [Vector3(-14, 5.95, 3.4), Vector3(4, 5.6, 3.6)],            # коридор 2 этажа (нужен --school)
	12: [Vector3(-21.0, 1.7, -2.0), Vector3(-27.0, 1.8, -2.5)],
	13: [Vector3(-23.0, 1.7, 3.5), Vector3(-25.0, 1.5, -5.0)],
	11: [Vector3(-40.0, 2.0, 6.0), Vector3(-28.0, 3.5, -2.0)],      # фасад школы со двора
}
const OLD := {"fog_mul": 1.0, "vfog": 0.006, "vfog_albedo_lift": 0.5, "fog_sky": 0.35, "contrast": 1.1,
	"saturation": 0.88, "ambient_mul": 0.6, "sun_mul": 1.25, "exposure_day": 0.85, "tonemap": 4, "white": 1.0}

func _ready() -> void:
	var district: Node3D = load("res://scenes/district/district.tscn").instantiate()
	add_child(district)
	var cam := Camera3D.new(); cam.fov = 70; cam.far = 900; add_child(cam)
	var out := "/tmp/look"; var ks := [1.0]; var views := [2, 3]; var tag := "new"
	var sets := {}
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--out="): out = a.substr(6)
		elif a.begins_with("--ks="): ks = Array(a.substr(5).split(",")).map(func(s: String) -> float: return float(s))
		elif a.begins_with("--views="): views = Array(a.substr(8).split(",")).map(func(s: String) -> int: return int(s))
		elif a == "--old": sets.merge(OLD, true); tag = "old"
		elif a.begins_with("--tag="): tag = a.substr(6)
		elif a.begins_with("--set="):
			for kv in a.substr(6).split(","):
				var p := kv.split(":"); sets[p[0]] = float(p[1])
	var sky = district.sky
	if OS.get_cmdline_user_args().has("--school"):
		var school: Node3D = (load("res://scenes/school/school_interior.tscn") as PackedScene).instantiate(); add_child(school)
		district.hide_school_shell()
		district.install_beams(school)
		_list_shafts(school)
		school.set_lights(0.0 if OS.get_cmdline_user_args().has("--dark") else 1.0)
	if OS.get_cmdline_user_args().has("--nobeams") and sky.beams:
		for m in [sky.beams.mat_flood, sky.beams.mat_street, sky.beams.mat_moon, sky.beams.mat_sun]: m.set_shader_parameter("power", 0.0)
		sky.beams = null
	for key in sets: sky.look[key] = (int(sets[key]) if key == "tonemap" else sets[key])
	sky.freeze = true
	DirAccess.make_dir_recursive_absolute(out)
	for k: float in ks:
		if views.is_empty(): break
		sky.set_time(k)
		for v: int in views:
			cam.look_at_from_position(VIEWS[v][0], VIEWS[v][1])
			for f in 10: await get_tree().process_frame
			await RenderingServer.frame_post_draw
			get_viewport().get_texture().get_image().save_png("%s/%s_k%d_v%d.png" % [out, tag, int(k * 100), v])
			print("[look] ", tag, " k=", k, " view=", v)
	get_tree().quit()

func _list_shafts(school: Node3D) -> void:
	var root := school.get_node_or_null("WindowShafts")
	if root == null: return
	for c in root.get_children():
		var a: AABB = (c as MeshInstance3D).get_aabb()
		print("[shaft] ", c.name, " ", a.position + a.size * 0.5)
