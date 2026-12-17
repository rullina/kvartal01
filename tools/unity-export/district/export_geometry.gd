extends SceneTree
## Эталон геометрии района для порта на C# (задача U-20). Строит район настоящим district.gd с включённой трассировкой
## (trace_on: Batcher.add, solid, cover_body, метки по этапам) и записывает unity/.../World/District/Data/district_geometry.json.
##
## Что внутри: по каждому этапу число экземпляров, хэш последовательности «меш|материал|тень», суммы 20 чисел экземпляров
## и выборка экземпляров целиком (для портированных этапов); плоскости земли, коллизии solid и cover_body, таблички,
## фонари со всеми детьми, план домов (plans), вершины листовой карты кроны.
##
## Запуск (проект должен быть импортирован):
##   godot --headless --path . -s tools/unity-export/district/export_geometry.gd -- --write
##   godot --headless --path . -s tools/unity-export/district/export_geometry.gd -- --check     (по умолчанию)

const DISTRICT_SCENE := "res://scenes/district/district.tscn"
const FILE := "res://unity/Kvartal01/Assets/Kvartal/World/District/Data/district_geometry.json"
const FORMAT := 1
const SAMPLE_TARGET := 220          # выборка экземпляров на этап
## Этапы, чьи экземпляры порт на C# воспроизводит целиком (их выборка сохраняется).
const PORTED := ["ground", "stadium", "yard", "trees", "cover_props", "lamps"]

var failures := 0

func _initialize() -> void:
	_run()

func check(ok: bool, what: String) -> void:
	if not ok: failures += 1
	print("[check] ", "OK " if ok else "FAIL ", what)

func _run() -> void:
	var write := "--write" in OS.get_cmdline_user_args()
	var d: Node = (load(DISTRICT_SCENE) as PackedScene).instantiate()
	d.trace_on = true
	root.add_child(d)
	await process_frame
	var doc := _dump(d)
	d.queue_free()
	var text := JSON.stringify(doc, "\t", false) + "\n"
	var path := ProjectSettings.globalize_path(FILE)
	if write:
		DirAccess.make_dir_recursive_absolute(path.get_base_dir())
		var f := FileAccess.open(path, FileAccess.WRITE)
		f.store_string(text); f.close()
		print("[district_geometry] записано: ", FILE)
		quit(0)
		return
	check(FileAccess.file_exists(path), "есть файл district_geometry.json")
	if FileAccess.file_exists(path):
		var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path))
		var fresh: Dictionary = JSON.parse_string(text)
		for k in fresh:
			check(JSON.stringify(saved.get(k)) == JSON.stringify(fresh[k]), "геометрия района: «%s» не изменилась" % k)
		check(FileAccess.get_file_as_string(path) == text, "JSON байт в байт как свежая выгрузка")
	print("[district_geometry] failures=", failures)
	quit(1 if failures else 0)

func _r(v: float) -> float:
	return snappedf(v, 1e-6)

func _xf(t: Transform3D, basis_step := 1e-6) -> Array:
	var b := t.basis
	return [
		snappedf(b.x.x, basis_step), snappedf(b.x.y, basis_step), snappedf(b.x.z, basis_step),
		snappedf(b.y.x, basis_step), snappedf(b.y.y, basis_step), snappedf(b.y.z, basis_step),
		snappedf(b.z.x, basis_step), snappedf(b.z.y, basis_step), snappedf(b.z.z, basis_step),
		_r(t.origin.x), _r(t.origin.y), _r(t.origin.z)]

func _col(c: Color) -> Array:
	return [_r(c.r), _r(c.g), _r(c.b), _r(c.a)]

func _v3(v: Vector3) -> Array:
	return [_r(v.x), _r(v.y), _r(v.z)]

func _names(d: Node) -> Dictionary:
	var m := {}
	for p in d.get_property_list():
		var n: String = p.name
		if n.begins_with("mat_") or (n.ends_with("_mesh") and n != "gable_roof_mesh_"):
			var o = d.get(n)
			if o is Object and o != null:
				m[o.get_instance_id()] = n.trim_prefix("mat_").trim_suffix("_mesh")
	return m

func _dump(d: Node) -> Dictionary:
	var names := _names(d)
	var order: Array = []
	var marks: Dictionary = d.trace_marks
	var prev := [0, 0, 0, 0]
	var stages: Array = []
	var trace: Array = d.B.trace
	var ground_nodes: Array = d.get_node("Ground").get_children()
	var ground_out: Array = []
	var solids_out: Array = []
	var covers_out: Array = []
	for st in marks:
		var m: Array = marks[st]
		var n: int = m[0] - prev[0]
		var info := {"name": st, "instances": n, "ground": m[1] - prev[1], "solids": m[2] - prev[2], "covers": m[3] - prev[3]}
		var digest := PackedStringArray()
		var sums: Array = []
		sums.resize(20); sums.fill(0.0)
		var samples: Array = []
		var stride := maxi(1, n / SAMPLE_TARGET)
		for i in n:
			var e: Array = trace[prev[0] + i]
			var xf: Array = _xf(e[2])
			var col: Array = _col(e[3])
			var cust: Array = _col(e[5])
			digest.append("%s|%s|%d" % [names.get(e[0].get_instance_id(), "?"), names.get(e[1].get_instance_id(), "?"), int(e[4])])
			var flat: Array = xf + col + cust
			for j in 20: sums[j] += float(flat[j])
			if st in PORTED and (i % stride == 0 or i == n - 1):
				samples.append({"i": i, "mesh": names.get(e[0].get_instance_id(), "?"), "mat": names.get(e[1].get_instance_id(), "?"),
					"shadow": e[4], "xf": xf, "col": col, "cust": cust})
		info["digest"] = ("\n".join(digest)).sha256_text()
		info["sums"] = sums.map(func(v): return snappedf(v, 1e-4))
		info["stride"] = stride
		info["samples"] = samples
		stages.append(info)
		for i in range(prev[1], m[1]):
			var mi: MeshInstance3D = ground_nodes[i]
			var gsize := Vector2.ZERO
			if mi.mesh is PlaneMesh: gsize = mi.mesh.size
			var tint: Color = mi.get_instance_shader_parameter("tint") if mi.name != "Track" else Color(0, 0, 0, 0)
			var kind: float = mi.get_instance_shader_parameter("kind") if mi.name != "Track" else -1.0
			ground_out.append({"stage": st, "name": "Track" if mi.name == "Track" else "plane", "size": [_r(gsize.x), _r(gsize.y)],
				"xf": _xf(mi.transform), "tint": _col(tint), "kind": kind})
		for i in range(prev[2], m[2]):
			var s: Array = d.solid_log[i]
			solids_out.append({"stage": st, "kind": s[0], "x": s[1], "z": s[2], "w": s[3], "d": s[4], "a": s[5], "h": s[6], "y0": s[7]})
		for i in range(prev[3], m[3]):
			var c: Array = d.cover_log[i]
			covers_out.append({"stage": st, "name": c[0], "x": c[1], "z": c[2], "w": c[3], "h": c[4], "d": c[5], "a": c[6]})
		prev = m
	# Модели внутри cover_body (скамейки, контейнеры): их ставит адаптер Unity.
	var cover_nodes: Array = []
	var bodies: Array = []
	for cb in d.get_node("Cover").get_children():
		if cb is StaticBody3D and cb.is_in_group("cover"):   # без «StandSteps»: у него нет группы
			bodies.append(cb)
	# Порядок детей узла «Cover» совпадает с порядком вызовов cover_body (только тела группы cover): имя берём из журнала.
	if bodies.size() == d.cover_log.size():
		for i in bodies.size():
			var cb: StaticBody3D = bodies[i]
			var kids: Array = []
			for k in cb.get_children():
				if k is Node3D and not (k is CollisionShape3D):
					kids.append({"pos": _v3(k.position), "yaw": _r(k.rotation.y), "type": k.get_class()})
			if kids.size():
				cover_nodes.append({"name": d.cover_log[i][0], "xf": _xf(cb.transform), "children": kids})
	var signs: Array = []
	for lb in d.get_node("Signs").get_children():
		if lb is Label3D:
			signs.append({"text": lb.text, "pos": _v3(lb.position), "modulate": _col(lb.modulate), "pixel_size": _r(lb.pixel_size), "font_size": lb.font_size})
	var lamps: Array = []
	for l in d.get_node("Lamps").get_children():
		lamps.append(_dump_node(l))
	var plans: Array = []
	for p in d.plans: plans.append([p[0], p[1], p[2], p[3], p[4]])
	var card := {}
	if d.card_mesh != null:
		var arr: Array = d.card_mesh.surface_get_arrays(0)
		card = {"vertices": Array(arr[Mesh.ARRAY_VERTEX]).map(_v3), "normals": Array(arr[Mesh.ARRAY_NORMAL]).map(_v3),
			"uvs": Array(arr[Mesh.ARRAY_TEX_UV]).map(func(u): return [_r(u.x), _r(u.y)])}
	return {"format": FORMAT, "assets_ok": d.assets_ok, "leaf_card": d.card_mesh != null, "stages": stages, "ground": ground_out,
		"solids": solids_out, "covers": covers_out, "cover_models": cover_nodes, "signs": signs, "lamps": lamps, "plans": plans, "card_mesh": card}

func _dump_node(n: Node, energy := -1.0) -> Dictionary:
	var o := {"type": n.get_class()}
	# Безымянные дети получают в Godot имя «@Класс@номер» (номер зависит от запуска): не пишем.
	if not str(n.name).begins_with("@"): o["name"] = str(n.name)
	if n is Node3D:
		# У Flood0 после look_at соседние float32 попадают по разные стороны границы 1e-6.
		# Округляем только базис прожекторов, до перевода в JSON и без двойного округления.
		o["xf"] = _xf(n.transform, 1e-5 if n is SpotLight3D else 1e-6)
	if n is SpotLight3D:
		o.merge({"energy": _r(energy), "range": _r(n.spot_range), "angle": _r(n.spot_angle), "atten": _r(n.spot_attenuation),
			"color": _col(n.light_color), "fog": _r(n.light_volumetric_fog_energy), "shadow": n.shadow_enabled})
	elif n is OmniLight3D:
		o.merge({"energy": _r(energy), "range": _r(n.omni_range), "atten": _r(n.omni_attenuation),
			"color": _col(n.light_color), "fog": _r(n.light_volumetric_fog_energy)})
	elif n is MeshInstance3D:
		# Остальное (лучи света SkyCycle/beams.gd) добавляют другие системы, в порт фонаря не входит.
		if not (n.material_override is StandardMaterial3D and n.mesh is BoxMesh): return {}
		var mat: StandardMaterial3D = n.material_override
		o.merge({"size": _v3(n.mesh.size), "color": _col(mat.albedo_color), "energy": _r(float(mat.get_meta("e")))})
	elif n is CollisionShape3D:
		o["size"] = _v3(n.shape.size)
	elif not (n is StaticBody3D):
		return {}
	var kids: Array = []
	var li := 0
	for c in n.get_children():
		# Сила света при построении (lamp.energies); текущая меняется суточным циклом.
		var e := -1.0
		if c is Light3D and "energies" in n:
			e = n.energies[li]; li += 1
		var k := _dump_node(c, e)
		if not k.is_empty(): kids.append(k)
	if kids.size(): o["children"] = kids
	return o
