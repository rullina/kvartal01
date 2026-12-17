extends Node
## Эталонные векторы дверей и люка для C#-порта (задача U-25): прогон настоящих скриптов Godot с записью состояния.
##   sh tools/unity-doors/export_vectors.sh [выходной.json]
## Створки шагаем вручную (_physics_process(dt)), поэтому результат не зависит от частоты кадров; случайные числа сидированы.

const S := preload("res://scripts/school/school.gd")
const DT := 1.0 / 60.0

class Walker extends Node3D:
	var alive := true
	var state := "move"
	var frozen := false
	func _ready() -> void: add_to_group("actor")

class FakeSchool extends Node:
	var kit
	var props_mat: Material
	var TOP := 0.0
	var C2 := 0.0
	func _solid(_p, _s) -> void: pass

func _v(v: Vector3) -> Array: return [v.x, v.y, v.z]

func _xf(t: Transform3D) -> Dictionary:
	return {"o": _v(t.origin), "x": _v(t.basis.x), "y": _v(t.basis.y), "z": _v(t.basis.z)}

func _path(a: PackedVector3Array) -> Array:
	var out := []
	for p in a: out.append(_v(p))
	return out

func _frames(n: int) -> void:
	for i in n: await get_tree().process_frame

func _snap(l) -> Array:
	return [l.angle, l.collision_layer, l.is_open(), l.is_moving(), l._t, l._dur, l.target]

func _step(l, n: int, rec: Array) -> void:
	for i in n:
		l._physics_process(DT)
		rec.append(_snap(l))

func _ready() -> void:
	var out_path := "res://tests/vectors/doors.json"
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--dest="): out_path = a.substr(7)
	var doc := {"schema": 1, "godot": Engine.get_version_info().string,
		"note": "Сгенерировано tools/unity-doors/export_vectors.gd; вручную не править.",
		"open_angle": SchoolDoorLeaf.OPEN_ANGLE, "make": _make(), "motion": await _motion(), "swing": await _swing(),
		"walker_ahead": await _walker_ahead(), "bullets": await _bullets(), "use": await _use(), "hatch": await _hatch()}
	var f := FileAccess.open(out_path, FileAccess.WRITE)
	if f == null:
		printerr("[door_vectors] не открыть ", out_path)
		get_tree().quit(1)
		return
	f.store_string(JSON.stringify(doc, "", true, true))
	f.close()
	print("[door_vectors] OK → ", out_path)
	get_tree().quit()

func _leaf(pos: Vector3, b: Basis, w := 1.0, h := 2.15) -> SchoolDoorLeaf:
	var l := SchoolDoorLeaf.make(pos, b, w, h)
	l.set_physics_process(false)
	add_child(l)
	return l

func _make() -> Array:
	var res := []
	for c in [[Vector3.ZERO, Basis.IDENTITY, 1.0, 2.15], [Vector3(3, 4.35, -2), Basis(Vector3.UP, PI / 2), 1.2, 2.3],
			[Vector3(-5.5, 4.35, 8.0), Basis(Vector3.UP, PI), 0.9, 2.0], [Vector3(1, 0, 1), Basis(Vector3.UP, 0.7), 1.1, 2.2]]:
		var l := SchoolDoorLeaf.make(c[0], c[1], c[2], c[3])
		res.append({"pos": _v(c[0]), "basis": [_v(c[1].x), _v(c[1].y), _v(c[1].z)], "w": c[2], "h": c[3],
			"width": l.width, "height": l.height, "hinge": _v(l.hinge), "closed": _xf(l.closed_xf)})
		l.free()
	return res

# Открыть, закрыть при игроке в проёме, ждать, открыть с другой стороны, закрыть. Сценарий: [операция, аргумент, кадров после].
func _motion() -> Array:
	var l := _leaf(Vector3.ZERO, Basis.IDENTITY)
	await _frames(1)
	var a := _v(Vector3(0.0, 1.0, 2.0))
	var b := _v(Vector3(0.0, 1.0, -2.0))
	var script := [
		["toggle", a, 120], ["player", [0.5, 0.0, 0.0], 0], ["toggle", a, 120], ["player", [0.0, 0.0, 5.0], 150],
		["toggle", b, 120], ["toggle", b, 120], ["toggle", a, 40], ["open_for", a, 1], ["wait", null, 120],
		["open_for", b, 0], ["toggle", a, 120], ["open_for", a, 120],
	]
	var rec := []
	var results := []
	var pl: Node3D = null
	for op in script:
		match op[0]:
			"toggle": l.toggle(Vector3(op[1][0], op[1][1], op[1][2]))
			"open_for": results.append(l.open_for(Vector3(op[1][0], op[1][1], op[1][2])))
			"player":
				if pl == null:
					pl = Node3D.new(); pl.add_to_group("player"); add_child(pl)
				pl.global_position = Vector3(op[1][0], op[1][1], op[1][2])
		_step(l, op[2], rec)
	var t_end := _xf(l.global_transform)
	pl.free(); l.free()
	return [{"script": script, "frames": rec, "open_for": results, "final": t_end}]

# Прерванное движение: время пропорционально оставшемуся пути; open_now и close_now на повёрнутой створке.
func _swing() -> Array:
	var res := []
	var l := _leaf(Vector3(3, 4.35, -2), Basis(Vector3.UP, PI / 2), 1.2, 2.3)
	await _frames(1)
	var rec := []
	var from := Vector3(5, 5, -2)
	l.toggle(from); _step(l, 20, rec)
	l.toggle(from); _step(l, 60, rec)                       # закрываем с середины пути
	res.append({"name": "interrupted", "from": _v(from), "frames": rec, "durs": [l._dur]})
	var rec2 := []
	l.open_now(from)
	rec2.append(_snap(l)); rec2.append([_xf(l.global_transform)])
	l.close_now()
	rec2.append(_snap(l)); rec2.append([_xf(l.global_transform)])
	l.open_now(Vector3(1, 5, -2))
	rec2.append(_snap(l)); rec2.append([_xf(l.global_transform)])
	res.append({"name": "now", "frames": rec2})
	l.free()
	return res

func _walker_ahead() -> Array:
	var res := []
	var l := _leaf(Vector3.ZERO, Basis.IDENTITY)
	await _frames(1)
	for opened in [false, true]:
		if opened:
			l.open_now(Vector3(0, 1, 2))
		for z in [-1.5, -1.0, -0.5, 0.0, 0.5, 1.0, 1.15, 1.5]:
			for x in [-0.9, -0.6, 0.0, 0.6, 0.9]:
				for y in [-1.0, -0.2, 0.0, 1.0, 1.9, 2.4]:
					for v in [Vector3(0, 0, -1.45), Vector3(0, 0, 1.45), Vector3(1.45, 0, 0), Vector3(0, 0, 0), Vector3(0.7, 0, -0.7)]:
						res.append([opened, x, y, z, _v(v), l.walker_ahead(Vector3(x, y, z), v, 1.15)])
	l.free()
	return res

func _bullets() -> Array:
	var res := []
	var l := _leaf(Vector3(1, 0, 1), Basis(Vector3.UP, 0.7))
	await _frames(1)
	seed(77)      # после кадра: между кадрами другие узлы (звук) тоже берут случайные числа
	var steps := []
	for i in 6:
		var vel := Vector3(0.3, 0.1, -1.0).normalized() * 400.0
		l.bullet_hit({"damage": 30.0, "position": Vector3(1, 1, 1), "velocity": vel})
		steps.append([l.hp, l.knocked])
		if l.knocked: break
	var rbs := get_tree().get_nodes_in_group("door_debris")
	var rb: RigidBody3D = rbs[rbs.size() - 1] if rbs.size() > 0 else null
	res.append({"steps": steps, "linear": _v(rb.linear_velocity) if rb else [], "angular": _v(rb.angular_velocity) if rb else []})
	if rb: rb.free()
	# выбить напрямую без направления (по нормали к стене), затем повторно
	var l2 := _leaf(Vector3(0, 0, 0), Basis(Vector3.UP, 1.1))
	await _frames(1)
	seed(5)
	l2.knock_out(Vector3.ZERO)
	var rbs2 := get_tree().get_nodes_in_group("door_debris")
	var rb2: RigidBody3D = rbs2[rbs2.size() - 1]
	res.append({"linear": _v(rb2.linear_velocity), "angular": _v(rb2.angular_velocity), "knocked": l2.knocked})
	rb2.free()
	# уже выбитая не реагирует
	var hp_before: float = l2.hp if is_instance_valid(l2) else 0.0
	res.append({"hp_before": hp_before})
	return res

func _use() -> Array:
	var res := []
	var leaf1 := _leaf(Vector3(0, 0, 0), Basis.IDENTITY)
	var leaf2 := _leaf(Vector3(6, 0, 0), Basis.IDENTITY)
	var du := DoorUse.new()
	add_child(du)
	du.set_process(false)
	await _frames(1)
	var mover := Walker.new(); add_child(mover); mover.global_position = Vector3(0, 0, 2.6)
	var standing := Walker.new(); add_child(standing); standing.global_position = Vector3(6, 0, 0.6)
	var fast := Walker.new(); add_child(fast); fast.global_position = Vector3(30, 0, 30)
	var dead := Walker.new(); add_child(dead); dead.global_position = Vector3(6, 0, 2.6); dead.state = "down"
	var steps := []
	for i in 24:
		mover.global_position.z -= 0.174
		fast.global_position.z -= 3.0              # 25 м/с: телепорт, а не шаг
		if i > 3 and i < 10: dead.global_position.z -= 0.174
		du._scan(0.12)
		steps.append({"mover_z": mover.global_position.z, "opened": du.opened_by_npc, "leaf1": [leaf1.is_open(), leaf1.target],
			"leaf2": [leaf2.is_open(), leaf2.target], "npc": du.opened_by_npc})
	res.append({"steps": steps})
	du.free(); mover.free(); standing.free(); fast.free(); dead.free(); leaf1.free(); leaf2.free()
	return res

func _hatch() -> Dictionary:
	var res := {}
	var grid := []
	for x in [-30.0, -28.52, -23.0, -20.0, -18.5, -17.48, -10.0]:
		for z in [-12.0, -11.52, -4.5, -1.65, 0.0, 2.52, 3.0]:
			var h := SchoolHatch.new()
			grid.append([x, z, h.roof_height(x, z)])
			h.free()
	res["roof_height"] = grid
	# построить люк по-настоящему на фиктивной школе
	var fs := FakeSchool.new()
	fs.kit = SchoolMeshKit.new()
	fs.props_mat = StandardMaterial3D.new()
	fs.TOP = S.TOP
	fs.C2 = S.C2
	var hatch := SchoolHatch.new()
	add_child(hatch)
	var bottom := Vector3(S.HATCH.x, S.F2, S.HATCH.y)
	hatch.build(fs, bottom)
	res["bottom"] = _v(bottom)
	res["top"] = S.TOP
	res["built"] = {"center": _v(hatch.center), "roof_y": hatch.roof_y, "curb_top": hatch.curb_top,
		"lid_pivot": _v(hatch.lid_pivot.global_position), "top_point": _v(hatch.top_point()),
		"descend": _path(hatch.descend_path())}
	# открыть и закрыть: угол крышки по кадрам process
	var opened_frame := [-1]
	var frame := [0]
	hatch.opened.connect(func(): opened_frame[0] = frame[0])
	var rec := []
	hatch.open(1.2)
	for i in 100:
		await get_tree().process_frame
		frame[0] += 1
		rec.append(hatch.lid_pivot.rotation.z)
	var open_state := [hatch.is_open]
	hatch.close(0.8)
	var rec2 := []
	for i in 70:
		await get_tree().process_frame
		rec2.append(hatch.lid_pivot.rotation.z)
	res["open_frames"] = rec
	res["opened_frame"] = opened_frame[0]
	res["close_frames"] = rec2
	res["is_open_after_open"] = open_state
	res["is_open_after_close"] = hatch.is_open
	# повторное открытие не перезапускает; open при открытом — ничего
	hatch.open(0.5)
	var rec3 := []
	for i in 40:
		await get_tree().process_frame
		rec3.append(hatch.lid_pivot.rotation.z)
	res["open_fast_frames"] = rec3
	hatch.remove_lid()
	res["after_remove"] = [hatch.is_open, hatch.lid_body.collision_layer, hatch.lid_pivot.visible]
	hatch.reset_lid(hatch.lid_pivot.transform, true, true)
	res["after_reset"] = [hatch.is_open, hatch.lid_body.collision_layer, hatch.lid_pivot.visible, hatch.lid_pivot.rotation.z]
	hatch.reset_lid(hatch.lid_pivot.transform, false, false)
	res["after_reset2"] = [hatch.is_open, hatch.lid_body.collision_layer, hatch.lid_pivot.visible]
	# щит: крышка как щит
	var lid_script := preload("res://scripts/yarik/yarik_lid.gd")
	var shield := lid_script.install(hatch)
	var sh := []
	shield.bullet_hit({"position": Vector3.ZERO})
	sh.append([shield.hits, shield._kick, shield._base])
	shield.bullet_hit({"position": Vector3.ZERO})
	sh.append([shield.hits, shield._kick, shield._base])
	shield.bullet_hit({"position": Vector3.ZERO})
	sh.append([shield.hits, shield._kick, shield._base])
	for i in 20:
		shield._process(DT)
		sh.append([shield.hits, shield._kick, shield._base])
	res["shield"] = sh
	hatch.free()
	return res
