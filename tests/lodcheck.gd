extends Node3D
## Проверка LOD тяжёлых моделей: число треугольников в кадре для одного УАЗа и вертолёта на разных расстояниях,
## в обычном и в упрощённом режиме (Низкое/Среднее), включая переключение «на лету» у уже стоящей машины.
func _prims() -> int:
	return int(Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME))
func _ready():
	var env := Environment.new(); env.background_mode = Environment.BG_COLOR
	var we := WorldEnvironment.new(); we.environment = env; add_child(we)
	var l := DirectionalLight3D.new(); l.shadow_enabled = false; l.rotation_degrees = Vector3(-45, 30, 0); add_child(l)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; env.ambient_light_color = Color(0.6, 0.6, 0.65); env.background_color = Color(0.3, 0.35, 0.4)
	var cam := Camera3D.new(); add_child(cam); cam.current = true
	var kind := "uaz"
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--kind="): kind = a.substr(7)
	var v: Node3D
	if kind == "uaz" or kind == "swat":
		v = Vehicle.new(); v.configure(kind); add_child(v); v.park(Vector3.ZERO, 0.0)
	else:
		v = Heli.new(); v.configure(kind); add_child(v)
	var ok := true
	var full := {}
	for low in [false, true]:
		VehModelSwap.set_low_detail(get_tree(), low)
		for d in [6.0, 20.0, 120.0]:
			cam.look_at_from_position(Vector3(d * 0.8, 1.6, d * 0.6), Vector3(0, 1, 0))
			for i in 6: await get_tree().process_frame
			print("[lod] low=%s %s at %3.0f m: prims=%d" % [low, kind, d, _prims()])
			var shot := ""
			for a in OS.get_cmdline_user_args():
				if a.begins_with("--shot="): shot = a.substr(7)
			if shot != "" and d == 6.0:
				cam.look_at_from_position(Vector3(5.5, 2.2, 6.5) if kind in ["uaz", "swat"] else Vector3(14, 4, 20), Vector3(0, 1, 0))
				await get_tree().process_frame; await get_tree().process_frame
				get_viewport().get_texture().get_image().save_png("%s_%s_%s.png" % [shot, kind, "low" if low else "full"])
			if not low: full[d] = _prims()
			elif _prims() >= full[d]:
				ok = false; print("[lod] FAIL: low mode has no fewer prims at %d m" % d)
	# окрашенная модель после переключения не должна потерять красный/синий цвет: есть surface override
	var painted := 0
	for mi in v.find_children("*", "MeshInstance3D", true, false):
		var m := mi as MeshInstance3D
		for i in m.mesh.get_surface_count():
			if m.get_surface_override_material(i) != null: painted += 1
	print("[lod] painted surfaces after swap: ", painted)
	if painted == 0 and kind in ["uaz", "police"]: ok = false
	print("[lod] ", "OK" if ok else "FAIL")
	get_tree().quit()
