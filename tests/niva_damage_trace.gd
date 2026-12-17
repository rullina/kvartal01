extends Node3D
## U-52: золотая трасса повреждений Нивы для сверки с C# (unity/Kvartal01/Tests~/Niva).
## Берёт настоящие scripts/vehicles/niva/damage.gd и effects.gd на настоящей модели niva_v2.glb (без правок),
## даёт им последовательность ударов, тиков и сбросов и пишет всё, что они выставили на модель.
##   godot --headless --fixed-fps 60 --path . res://tests/niva_damage_trace.tscn -- --out=unity/Kvartal01/Tests~/Niva/golden
## Пишет niva_golden.json и niva_rig.bin (вершины, веса, цвета панелей в исходном состоянии).
## Два прогона: машина в нуле с массой 1210 и машина повёрнутая и сдвинутая с массой 1500.

const NivaScript = preload("res://scripts/arrival/niva.gd")
const DamageScript = preload("res://scripts/vehicles/niva/damage.gd")
const EffectsScript = preload("res://scripts/vehicles/niva/effects.gd")

class MockCar extends Node3D:
	signal bottomed(point: Vector3, speed: float)
	var mass := 1210.0

var bin := PackedByteArray()
var _blobs := {}   # один и тот же набор вершин второго прогона не пишем второй раз


func _arg(name: String, def: String) -> String:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--" + name + "="):
			return a.substr(name.length() + 3)
	return def


func _ready() -> void:
	var out := _arg("out", "unity/Kvartal01/Tests~/Niva/golden")
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://").path_join(out) if not out.is_absolute_path() else out)
	var runs := []
	runs.append(await _run("identity", Transform3D.IDENTITY, 1210.0))
	var xf := Transform3D(Basis(Vector3.UP, 0.7), Vector3(3.0, 0.5, -2.0))
	runs.append(await _run("moved", xf, 1500.0))
	var json := JSON.stringify({"runs": runs}, "", false)
	var base := out if out.is_absolute_path() else ProjectSettings.globalize_path("res://").path_join(out)
	var f := FileAccess.open(base.path_join("niva_golden.json"), FileAccess.WRITE)
	f.store_string(json)
	f.close()
	var b := FileAccess.open(base.path_join("niva_rig.bin"), FileAccess.WRITE)
	b.store_buffer(bin)
	b.close()
	print("[niva_trace] json=%d bytes bin=%d bytes" % [json.length(), bin.size()])
	get_tree().quit(0)


# ----------------------------------------------------------------------------------------------------------------

func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


func _b(b: Basis) -> Array:
	return [b.x.x, b.x.y, b.x.z, b.y.x, b.y.y, b.y.z, b.z.x, b.z.y, b.z.z]


func _xf(t: Transform3D) -> Array:
	# Столбцы базиса и начало, как хранит Godot: x, y, z, origin.
	return _b(t.basis) + _v(t.origin)


func _blob(key: String, data: PackedByteArray) -> Dictionary:
	if _blobs.has(key):
		assert(bin.slice(_blobs[key]["offset"], _blobs[key]["offset"] + _blobs[key]["length"]) == data)
		return _blobs[key]
	var d := {"offset": bin.size(), "length": data.size()}
	bin.append_array(data)
	_blobs[key] = d
	return d


func _run(label: String, xf: Transform3D, mass: float) -> Dictionary:
	var holder := Node3D.new()
	add_child(holder)
	var niva = NivaScript.new()
	holder.add_child(niva)
	niva.global_transform = xf
	var car := MockCar.new()
	car.mass = mass
	holder.add_child(car)
	var damage = DamageScript.new()
	niva.add_child(damage)
	damage.call("setup", car, niva)
	var effects = EffectsScript.new()
	niva.add_child(effects)
	effects.call("setup", car, niva)
	var shell: Node3D = niva.get("body")
	var rig: Node3D = niva.get("visual_rig")
	var run := {"label": label, "mass": mass, "car_xf": _xf(niva.global_transform), "shell_xf": _xf(shell.global_transform),
		"enabled": damage.enabled, "fx_enabled": effects.enabled}
	if not damage.enabled:
		return run

	# --- состав модели ---
	var panels := []
	for pname in DamageScript.DEFORMABLE_NAMES:
		if not damage._deform_meshes.has(pname):
			continue
		var e: Dictionary = damage._deform_meshes[pname]
		var node: MeshInstance3D = e["node"]
		var surfaces := []
		for s: Dictionary in e["surfaces"]:
			var mat := node.mesh.surface_get_material(s["index"])
			var mat_name := mat.resource_name if mat != null else ""
			var attrs: PackedByteArray = s["original_attributes"]
			var colors := PackedByteArray()
			var n: int = s["rest"].size()
			colors.resize(n * 4)
			for i in n:
				for c in 4:
					colors[i * 4 + c] = attrs[i * s["stride"] + s["color_offset"] + c]
			surfaces.append({
				"index": s["index"], "count": n, "stride": s["stride"], "color_offset": s["color_offset"],
				"material": mat_name,
				"rest": _blob(pname + str(s["index"]) + "r", (s["rest"] as PackedVector3Array).to_byte_array()),
				"front_weights": _blob(pname + str(s["index"]) + "w", (s["front_weights"] as PackedFloat32Array).to_byte_array()),
				"colors": _blob(pname + str(s["index"]) + "c", colors),
			})
		var a: AABB = e["aabb"]
		panels.append({"name": pname, "xf": _xf(node.global_transform), "aabb": _v(a.position) + _v(a.size),
			"max_disp": e["max_disp"], "surfaces": surfaces})
	run["panels"] = panels

	var glass := []
	for g in damage._glass_states:
		var st: Dictionary = damage._glass_states[g]
		var node: MeshInstance3D = st["node"]
		var c := node.mesh.get_aabb().get_center()
		glass.append({"name": g, "xf": _xf(node.global_transform), "center": _v(c)})
	run["glass"] = glass
	var detach := []
	for p in damage._detach_states:
		var st: Dictionary = damage._detach_states[p]
		var node: Node3D = st["node"]
		detach.append({"name": p, "xf": _xf(node.global_transform), "local": _xf(st["orig_transform"])})
	run["detach"] = detach
	var hinges := []
	for h in damage._rattle_states:
		var st: Dictionary = damage._rattle_states[h]
		var node: Node3D = st["node"]
		hinges.append({"name": h, "xf": _xf(node.global_transform), "basis": _b(st["orig_basis"])})
	run["hinges"] = hinges
	var lenses := []
	for l in damage._lens_states:
		var node: MeshInstance3D = damage._lens_states[l]["node"]
		lenses.append({"name": l, "pos": _v(node.global_position)})
	run["lenses"] = lenses
	var mounts := []
	for m in rig._damage_mounts:
		var parts := []
		for i in m.parts.size():
			parts.append({"name": m.parts[i].name, "pos": _v(m.original_positions[i])})
		var anchor := Vector3.ZERO
		mounts.append({"panel": str(m.panel_name), "surface": m.surface, "indices": Array(m.indices), "weights": Array(m.weights),
			"original": m.original_vertices.size(), "panel_to_parent": _b(m.panel_to_parent), "parts": parts})
	run["mounts"] = mounts
	run["anchors"] = _mount_anchors(rig, shell)
	run["hood_anchor"] = _v((shell.find_child("HoodAnchor", true, false) as Node3D).global_position)

	# --- последовательность ---
	var steps := _scenario(niva, shell)
	var log := []
	var events := []
	damage.glass_state_changed.connect(func(part_id: String, prev: int, next: int, local_point: Vector3) -> void:
		events.append(["glass", part_id, prev, next, _v(local_point)]))
	damage.part_visual_changed.connect(func(part_id: String, detached: bool) -> void:
		events.append(["part", part_id, detached]))
	for step: Dictionary in steps:
		var rec := {"op": step["op"]}
		events.clear()
		match step["op"]:
			"hit":
				var wp: Vector3 = niva.to_global(step["p"])
				var wn: Vector3 = (niva.global_transform.basis * step["n"]).normalized()
				rec["p"] = _v(wp)
				rec["n"] = _v(wn)
				rec["impulse"] = step["impulse"]
				rec["slide"] = step["slide"]
				var r: Dictionary = damage.call("apply_impact", wp, wn, step["impulse"], step["slide"])
				rec["result"] = {"deformed_meshes": r["deformed_meshes"], "max_dent": r["max_dent"],
					"glass_changes": r["glass_changes"], "detached": r["detached"], "total_damage": r["total_damage"]}
				var info: Dictionary = effects.call("on_impact", wp, wn, step["impulse"], step["slide"])
				rec["fx_info"] = {"engine_damage": info["engine_damage"], "sparks": info["sparks"]}
				await get_tree().process_frame
				_drop_debris()
			"tick":
				rec["n"] = step["n"]
				rec["dt"] = step["dt"]
				rec["speed"] = step["speed"]
				for i in int(step["n"]):
					damage.call("update", step["dt"], step["speed"])
					effects.call("update", step["dt"], step["speed"])
			"tailgate_x":
				rec["x"] = step["x"]
				(damage._rattle_states["Tailgate"]["node"] as Node3D).rotation.x = step["x"]
			"reset":
				damage.call("reset_damage")
				effects.call("reset_effects")
			"bottomed":
				var wp: Vector3 = niva.to_global(step["p"])
				rec["p"] = _v(wp)
				rec["speed"] = step["speed"]
				car.bottomed.emit(wp, step["speed"])
		rec["events"] = events.duplicate(true)
		rec["snap"] = _snap(damage, effects, rig, niva, step["op"] != "tick")
		log.append(rec)
	run["steps"] = log
	holder.queue_free()
	return run


func _drop_debris() -> void:
	for c in get_children():
		if c.name.begins_with("Debris_"):
			c.queue_free()


func _mount_anchors(rig: Node3D, shell: Node3D) -> Array:
	# Якорь привязки: положение первой детали крепления в локальных осях панели.
	var out := []
	for m in rig._damage_mounts:
		var panel := shell.find_child(str(m.panel_name), true, false) as MeshInstance3D
		out.append(_v(panel.to_local(m.parts[0].global_position)))
	return out


func _snap(damage: Node3D, effects: Node3D, rig: Node3D, niva: Node3D, with_panels: bool) -> Dictionary:
	var s := {}
	var st: Dictionary = damage.call("get_state")
	s["state"] = {"enabled": st["enabled"], "total_damage": st["total_damage"], "impacts": st["impacts"],
		"glass_cracked": st["glass_cracked"], "glass_shattered": st["glass_shattered"], "detached": st["detached"]}
	var g := {}
	for k in damage._glass_states:
		var q: Dictionary = damage._glass_states[k]
		var node: MeshInstance3D = q["node"]
		var look := 0
		if node.material_override == damage._cracked_glass_mat:
			look = 1
		elif node.material_override == damage._laminated_glass_mat:
			look = 2
		g[k] = [int(q["state"]), q["hp"], node.visible, look]
	s["glass"] = g
	var d := {}
	for k in damage._detach_states:
		var q: Dictionary = damage._detach_states[k]
		var node: Node3D = q["node"]
		d[k] = [q["hp"], q["detached"], node.visible, _xf(node.transform)]
	s["detach"] = d
	var h := {}
	for k in damage._rattle_states:
		var q: Dictionary = damage._rattle_states[k]
		h[k] = [q["damage"], _b((q["node"] as Node3D).basis)]
	s["hinges"] = h
	var l := {}
	for k in damage._lens_states:
		var q: Dictionary = damage._lens_states[k]
		l[k] = [q["hp"], q["broken"], (q["node"] as MeshInstance3D).visible]
	s["lenses"] = l
	var pan := {}
	for k in (damage._deform_meshes if with_panels else {}):
		var e: Dictionary = damage._deform_meshes[k]
		var surfaces := []
		for sf: Dictionary in e["surfaces"]:
			var verts: PackedVector3Array = sf["vertices"]
			var rest: PackedVector3Array = sf["rest"]
			var changed := 0
			var sum := Vector3.ZERO
			var order := []
			for i in verts.size():
				sum += verts[i]
				var dd := verts[i].distance_to(rest[i])
				if dd > 0.0:
					changed += 1
					order.append([dd, i])
			order.sort_custom(func(a, b): return a[0] > b[0] or (a[0] == b[0] and a[1] < b[1]))
			var top := []
			for i in mini(4, order.size()):
				var idx: int = order[i][1]
				top.append([idx] + _v(verts[idx]))
			var attrs: PackedByteArray = sf["attributes"]
			var colsum := 0
			var colhash := 0
			for i in verts.size():
				for c in 3:
					var bv: int = attrs[i * sf["stride"] + sf["color_offset"] + c]
					colsum += bv
					colhash = (colhash * 31 + bv) % 1000000007
			surfaces.append({"index": sf["index"], "changed": changed, "sum": _v(sum), "top": top,
				"colsum": colsum, "colhash": colhash})
		pan[k] = surfaces
	s["panels"] = pan
	var mt := []
	for m in rig._damage_mounts:
		var ps := []
		for p: Node3D in m.parts:
			ps.append(_v(p.position))
		mt.append(ps)
	s["mounts"] = mt
	var fx: Dictionary = effects.call("get_state")
	var smoke: CPUParticles3D = effects.hood_smoke
	s["fx"] = {"engine_damage": fx["engine_damage"], "smoke_active": fx["smoke_active"], "spark_bursts": fx["spark_bursts"],
		"smoke_amount": smoke.amount, "smoke_dir": _v(smoke.direction),
		"smoke_color": [effects._smoke_mat.albedo_color.r, effects._smoke_mat.albedo_color.g, effects._smoke_mat.albedo_color.b, effects._smoke_mat.albedo_color.a]}
	return s


# ----------------------------------------------------------------------------------------------------------------
# Последовательность ударов. Координаты точек и нормалей — в осях машины.

func _centre(shell: Node3D, node_name: String, niva: Node3D) -> Vector3:
	var n := shell.find_child(node_name, true, false) as MeshInstance3D
	return niva.to_local(n.to_global(n.get_aabb().get_center()))


func _scenario(niva: Node3D, shell: Node3D) -> Array:
	var st := []
	var back := Vector3.BACK
	st.append({"op": "reset"})
	# F1..F4 со стенда.
	st.append({"op": "hit", "p": Vector3(-0.55, 0.72, -1.68), "n": Vector3(0.25, 0.05, 0.96).normalized(), "impulse": 8200.0, "slide": 1.5})
	st.append({"op": "hit", "p": Vector3(0.82, 0.96, -0.15), "n": Vector3(-0.98, 0.05, 0.15).normalized(), "impulse": 9500.0, "slide": 2.2})
	st.append({"op": "hit", "p": Vector3(0.25, 0.76, 1.82), "n": Vector3(-0.1, 0.05, -0.99).normalized(), "impulse": 8800.0, "slide": 1.2})
	st.append({"op": "hit", "p": Vector3(0.0, 0.78, -1.65), "n": Vector3(0.0, 0.1, 0.99).normalized(), "impulse": 17500.0, "slide": 3.0})
	st.append({"op": "tick", "n": 30, "dt": 1.0 / 60.0, "speed": 12.0})
	st.append({"op": "reset"})
	# Нос: повторные удары, швы решётки и шасси.
	st.append({"op": "hit", "p": Vector3(-0.55, 0.72, -1.68), "n": Vector3(0.25, 0.05, 0.96).normalized(), "impulse": 8200.0, "slide": 1.5})
	for i in 4:
		st.append({"op": "hit", "p": Vector3(0.0, 0.78, -1.65), "n": Vector3(0.0, 0.1, 0.99).normalized(), "impulse": 17500.0, "slide": 3.0})
	st.append({"op": "reset"})
	# Порог энергии и скольжение.
	st.append({"op": "hit", "p": Vector3(-0.4, 0.7, -1.7), "n": back, "impulse": 800.0, "slide": 0.0})
	st.append({"op": "hit", "p": Vector3(-0.4, 0.7, -1.7), "n": back, "impulse": 1100.0, "slide": 0.0})
	st.append({"op": "hit", "p": Vector3(-0.77, 0.29, -1.87), "n": back, "impulse": 4900.0, "slide": 0.0})
	st.append({"op": "hit", "p": Vector3(0.7, 0.6, 1.0), "n": Vector3.LEFT, "impulse": 3000.0, "slide": 4.0})
	st.append({"op": "reset"})
	# Приборная панель и салон остаются жёсткими.
	st.append({"op": "hit", "p": Vector3(-0.43, 1.0, -0.41), "n": back, "impulse": 14000.0, "slide": 0.0})
	st.append({"op": "reset"})
	# Фара и крепления.
	st.append({"op": "hit", "p": Vector3(-0.68, 0.45, -1.25), "n": Vector3(0.3, 0.05, 0.95).normalized(), "impulse": 14000.0, "slide": 2.2})
	st.append({"op": "hit", "p": shell.find_child("HeadlampL", true, false).global_position * 0.0 + niva.to_local((shell.find_child("HeadlampL", true, false) as Node3D).global_position), "n": back, "impulse": 11000.0, "slide": 0.0})
	st.append({"op": "reset"})
	# Лобовое: три удара, затем боковое и заднее.
	var ws := _centre(shell, "WindowFront", niva)
	for i in 3:
		st.append({"op": "hit", "p": ws, "n": back, "impulse": 18000.0, "slide": 0.0})
	st.append({"op": "reset"})
	st.append({"op": "hit", "p": _centre(shell, "WindowDoorL", niva), "n": Vector3.RIGHT, "impulse": 18000.0, "slide": 0.0})
	st.append({"op": "hit", "p": _centre(shell, "WindowRear", niva), "n": Vector3.FORWARD, "impulse": 9000.0, "slide": 0.0})
	st.append({"op": "hit", "p": _centre(shell, "WindowQuarterR", niva), "n": Vector3.LEFT, "impulse": 7000.0, "slide": 0.0})
	st.append({"op": "hit", "p": _centre(shell, "WindowQuarterR", niva), "n": Vector3.LEFT, "impulse": 7000.0, "slide": 0.0})
	st.append({"op": "reset"})
	# Бамперы и зеркала.
	var rb := niva.to_local((shell.find_child("RearBumper", true, false) as Node3D).global_position)
	var fb := niva.to_local((shell.find_child("FrontBumper", true, false) as Node3D).global_position)
	st.append({"op": "hit", "p": rb, "n": Vector3.FORWARD, "impulse": 18000.0, "slide": 0.0})
	st.append({"op": "hit", "p": rb, "n": Vector3.FORWARD, "impulse": 18000.0, "slide": 0.0})
	st.append({"op": "hit", "p": fb, "n": back, "impulse": 7000.0, "slide": 0.0})
	st.append({"op": "hit", "p": fb, "n": back, "impulse": 19500.0, "slide": 0.0})
	var ml := niva.to_local((shell.find_child("MirrorL", true, false) as Node3D).global_position)
	st.append({"op": "hit", "p": ml, "n": Vector3.RIGHT, "impulse": 9000.0, "slide": 0.0})
	st.append({"op": "hit", "p": ml, "n": Vector3.RIGHT, "impulse": 9000.0, "slide": 0.0})
	st.append({"op": "reset"})
	# Двери и багажник: расшатывание, потом тик на скорости, потом открытый багажник.
	var dl := niva.to_local((shell.find_child("DoorL", true, false) as Node3D).global_position)
	var tg := niva.to_local((shell.find_child("Tailgate", true, false) as Node3D).global_position)
	for i in 3:
		st.append({"op": "hit", "p": dl + Vector3(0.0, 0.0, 0.4), "n": Vector3.RIGHT, "impulse": 12000.0, "slide": 0.0})
	for i in 2:
		st.append({"op": "hit", "p": tg, "n": Vector3.FORWARD, "impulse": 12000.0, "slide": 0.0})
	for i in 4:
		st.append({"op": "tick", "n": 30, "dt": 1.0 / 60.0, "speed": 18.0})
	st.append({"op": "tailgate_x", "x": 0.4})
	st.append({"op": "tick", "n": 30, "dt": 1.0 / 60.0, "speed": 18.0})
	st.append({"op": "tailgate_x", "x": 0.0})
	st.append({"op": "tick", "n": 10, "dt": 0.1, "speed": 3.0})
	st.append({"op": "reset"})
	# Мотор: фронтальные удары, дым, искры, днище.
	for imp in [5000.0, 9000.0, 14000.0, 15000.0, 17500.0]:
		st.append({"op": "hit", "p": Vector3(0.0, 0.78, -1.65), "n": Vector3(0.0, 0.1, 0.99).normalized(), "impulse": imp, "slide": 0.0})
		st.append({"op": "tick", "n": 3, "dt": 1.0 / 60.0, "speed": 8.0})
	st.append({"op": "bottomed", "p": Vector3(0.0, 0.2, 0.0), "speed": 0.8})
	st.append({"op": "bottomed", "p": Vector3(0.0, 0.2, 0.0), "speed": 2.0})
	st.append({"op": "tick", "n": 4, "dt": 0.25, "speed": 20.0})
	st.append({"op": "reset"})
	return st
