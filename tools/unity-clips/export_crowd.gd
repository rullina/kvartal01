extends Node
## Данные массовки и жестов для C#-порта (U-33): настоящие arrival/gestures.gd и arrival/audience.gd в школе.
##   sh tools/unity-clips/export_crowd.sh [выходной.json]
## Два режима вступления: «Нива» (74 взрослых в 201–203, с графиком выхода по кривым) и свободная игра
## (short_cast=true, 172 гостя в 8 помещениях, маршруты эвакуации, волна тревоги). Всё считается один раз при build().

const Audience := preload("res://scripts/arrival/audience.gd")
const Motions := preload("res://scripts/arrival/gestures.gd")

func _v(v: Vector3) -> Array: return [v.x, v.y, v.z]

func _frames(n: int) -> void:
	for i in n: await get_tree().process_frame

func _path(a: PackedVector3Array) -> Array:
	var out := []
	for p in a: out.append(_v(p))
	return out

func _person(i: int, p: Dictionary, short: bool) -> Dictionary:
	var model: Node3D = p.node
	var chair: RigidBody3D = p.chair
	var d := {"n": i, "room": p.number, "female": String(p.prefix).begins_with("crowd/f_"), "stature": p.stature,
		"model": String(model.scene_file_path).get_file().get_basename(), "chair": _v(chair.global_position), "chair_yaw": chair.rotation.y,
		"model_pos": _v(model.position), "model_yaw": model.rotation.y, "model_scale": _v(model.scale),
		"track": Motions.TRACKS.find(p.track), "lean": p.lean, "delay": p.delay, "phase": p.phase}
	if short:
		d["escape"] = _path(p.body.path)
	else:
		d["to_door"] = p.to_door
		d["leave"] = p.leave
		d["rise"] = p.rise
		d["origin"] = _v(p.origin)
		d["first_yaw"] = p.first_yaw
	return d

func _build(school: Node, short: bool) -> Node:
	var a := Audience.new()
	add_child(a)
	a.build(school, "203", short)
	await _frames(1)
	return a

func _sample(track: Array, t: float) -> Array:
	var a := Audience.new()
	a.elapsed = t
	var v: Vector2 = a._sample(track)
	a.free()
	return [v.x, v.y]

func _q(q: Quaternion) -> Array: return [q.x, q.y, q.z, q.w]

const SEAT_BONES := ["Pelvis", "L Thigh", "L Calf", "L Foot", "L UpperArm", "L Forearm", "L Hand", "L Finger2",
	"R Thigh", "R Calf", "R Foot", "R UpperArm", "R Forearm", "R Hand", "R Finger2"]

## Поза покоя костей посадки модели: родитель, начало и поворот в пространстве скелета.
func _rest(sk: Skeleton3D) -> Dictionary:
	var out := {}
	for b in SEAT_BONES:
		var i := sk.find_bone("Bip01 " + b)
		var g := sk.get_bone_global_rest(i)
		var par := sk.get_bone_parent(i)
		out[b] = {"parent": sk.get_bone_name(par).trim_prefix("Bip01 ") if par >= 0 else "", "origin": _v(g.origin), "rot": _q(g.basis.get_rotation_quaternion())}
	return out

## Поза посадки после build(): глобальные повороты костей в пространстве скелета и преобразование скелета в мир.
func _seat_pose(seat: Dictionary, i: int, id: String) -> Dictionary:
	var sk: Skeleton3D = seat.sk
	var rot := {}
	# build() кончается animate(0.0): спина и голова уже качнулись. Поза посадки считается без качания: возвращаем исходные повороты.
	var spine_now := sk.get_bone_pose_rotation(seat.spine)
	var head_now := sk.get_bone_pose_rotation(seat.head)
	sk.set_bone_pose_rotation(seat.spine, seat.chest)
	sk.set_bone_pose_rotation(seat.head, seat.base)
	for b in SEAT_BONES:
		var j := sk.find_bone("Bip01 " + b)
		rot[b] = _q(sk.get_bone_global_pose(j).basis.get_rotation_quaternion())
	sk.set_bone_pose_rotation(seat.spine, spine_now)
	sk.set_bone_pose_rotation(seat.head, head_now)
	var xf := sk.global_transform
	return {"n": i, "model": id, "stature": seat.stature, "number": seat.number, "chair": _v(seat.chair.global_position), "lean": seat.lean,
		"sk_origin": _v(xf.origin), "sk_x": _v(xf.basis.x), "sk_y": _v(xf.basis.y), "sk_z": _v(xf.basis.z), "rot": rot}

func _seat_poses(a: Node, idxs: Array, rests: Dictionary) -> Array:
	var res := []
	for i in idxs:
		var seat: Dictionary = a._all[i]
		var id := String(seat.node.scene_file_path).get_file().get_basename()
		if not rests.has(id): rests[id] = _rest(seat.sk)
		res.append(_seat_pose(seat, i, id))
	return res

## Поза головы и спины сидящего: входы формулы и результат настоящего animate().
func _heads(a: Node, idxs: Array, plan: Array, free: bool) -> Array:
	var res := []
	for i in idxs:
		var seat: Dictionary = a._all[i]
		var sk: Skeleton3D = seat.sk
		var rec := {"n": i, "up": _v(seat.up), "right": _v(seat.right), "axis": _v(seat.axis), "base": _q(seat.base), "chest": _q(seat.chest),
			"lean": seat.lean, "delay": seat.delay, "phase": seat.phase, "track": Motions.TRACKS.find(seat.track), "number": seat.number, "steps": []}
		res.append(rec)
	var t_visit := 0.0
	for step in plan:
		if step.has("cue"): a.react()
		if step.has("visit"):
			a.observe(step.visit)
		a.animate(step.dt)
		for rec in res:
			var seat: Dictionary = a._all[rec.n]
			var sk: Skeleton3D = seat.sk
			var local := sk.to_local(a.visitor)
			rec.steps.append({"elapsed": a.elapsed, "cue": a.cue, "entered_at": a.entered_at, "observed": a.observed_room, "local": _v(local),
				"head": _q(sk.get_bone_pose_rotation(seat.head)), "spine": _q(sk.get_bone_pose_rotation(seat.spine))})
	return res

func _wave(school: Node, origin: Vector3) -> Dictionary:
	var a := Audience.new()
	add_child(a)
	a.build(school, "203", true)
	a.hear_shot(origin, "test")
	var order: Array = a.rooms_alerted.keys()
	var times := {}
	var guard := 0
	while not a.wave.is_empty() and guard < 2000:
		a.elapsed += 1.0 / 60.0
		a._physics_process(1.0 / 60.0)
		guard += 1
	var res := {"origin": _v(origin), "room": school.room_at(origin), "floor": a.origin_floor, "order": a.rooms_alerted.keys(), "at": a.rooms_alerted.duplicate(), "steps": guard}
	a.set_physics_process(false)
	a.free()
	return res

func _ready() -> void:
	var out_path := "res://tests/vectors/crowd.json"
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--dest="): out_path = a.substr(7)
	var school := (load("res://scenes/school/school_interior.tscn") as PackedScene).instantiate()
	add_child(school)
	await _frames(1)
	var doc := {"schema": 1, "godot": Engine.get_version_info().string,
		"note": "Сгенерировано tools/unity-clips/export_crowd.gd; вручную не править."}
	doc["tracks"] = Motions.TRACKS
	var samples := []
	for ti in [0, 1, 7, 28, 40, 100, 171]:
		var tr: Array = Motions.TRACKS[ti]
		var end: float = tr.back()[0]
		for t in [0.0, 0.3, 1.0, tr[1][0], tr[1][0] + 0.01, 3.0, 5.5, 7.77, end - 0.01, end, end + 0.4, end * 2.0 + 1.3, 33.3]:
			samples.append([ti, t, _sample(tr, t)])
	doc["samples"] = samples
	var scales := []
	for i in 200: scales.append([i, Audience.shorter_index(i), Audience.guest_scale(i)])
	doc["scales"] = scales
	doc["consts"] = {"ROOMS": Audience.ROOMS, "DOORS": Audience.DOORS, "PACE": Audience.PACE, "SEAT_TOP": Audience.SEAT_TOP,
		"ROOM_GAP": Audience.ROOM_GAP, "FLOOR_GAP": Audience.FLOOR_GAP, "VARIANTS": Audience.VARIANTS, "YOUNG_ADULTS": Audience.YOUNG_ADULTS,
		"F1": school.F1, "F2": school.F2}
	var rooms := {}
	for code in Audience.DOORS:
		var r: Dictionary = school.room(code)
		rooms[code] = {"x": r.rect.position.x, "z": r.rect.position.y, "w": r.rect.size.x, "d": r.rect.size.y, "y0": r.y0}
	doc["rooms"] = rooms
	var a1 := await _build(school, false)
	var people := []
	for i in a1._all.size(): people.append(_person(i, a1._all[i], false))
	doc["prologue"] = {"counts": a1.room_counts(), "total": a1.total_count(), "seats203": a1.seats.size(), "people": people}
	var plan1 := [{"dt": 0.5}, {"dt": 1.2}, {"dt": 2.3}, {"dt": 0.25, "cue": true}, {"dt": 0.3}, {"dt": 0.6}, {"dt": 1.4}]
	var rests := {}
	doc["seat_prologue"] = _seat_poses(a1, [0, 2, 3, 10, 40, 73], rests)
	doc["heads_prologue"] = _heads(a1, [0, 2, 10, 40, 73], plan1, false)
	a1.free()
	var a2 := await _build(school, true)
	people = []
	for i in a2._all.size(): people.append(_person(i, a2._all[i], true))
	doc["free"] = {"counts": a2.room_counts(), "total": a2.total_count(), "people": people}
	var plan2 := [{"dt": 0.7}, {"dt": 0.4, "visit": Vector3(-3.0, 4.35, 9.5)}, {"dt": 0.2}, {"dt": 0.5}, {"dt": 1.0}, {"dt": 0.3, "visit": Vector3(-25.0, 0.6, 9.0)}, {"dt": 0.9}]
	doc["seat_free"] = _seat_poses(a2, [0, 1, 5, 20, 30, 100, 150, 171], rests)
	doc["rests"] = rests
	doc["heads_free"] = _heads(a2, [1, 5, 20, 30], plan2, true)
	a2.free()
	var waves := []
	for o in [Vector3(1.5, 5.0, 8.0), Vector3(-19.0, 1.0, 9.0), Vector3(12.0, 5.0, 10.0), Vector3(-9.0, 5.0, 9.0)]:
		waves.append(_wave(school, o))
	doc["waves"] = waves
	var f := FileAccess.open(out_path, FileAccess.WRITE)
	if f == null:
		printerr("[crowd_export] не открыть ", out_path)
		get_tree().quit(1)
		return
	f.store_string(JSON.stringify(doc, "", true, true))
	f.close()
	print("[crowd_export] OK → ", out_path, " prologue=", doc.prologue.total, " free=", doc.free.total)
	get_tree().quit()
