extends Node3D
## Тестовые векторы баллистики и урона для переноса на Unity (задача U-12).
## Гоняет настоящие scripts/ballistics.gd, actor.gd, player.gd, core/damage.gd на фиксированном мире
## и пишет результат в JSON. C# порт (unity/Kvartal01/.../Kvartal.Core/Ballistics) сверяется с этим файлом.
##   проверка:  godot --headless --fixed-fps 60 --path . tests/ballistics_vectors.tscn
##   пересъём:  godot --headless --fixed-fps 60 --path . tests/ballistics_vectors.tscn -- --write
## Без --write тест сравнивает свежий результат с tests/vectors/ballistics.json (допуск 2e-5).
## В каждом сценарии пули летят по одной: так порядок не влияет на результат.

const OUT := "res://tests/vectors/ballistics.json"
const DT := 1.0 / 60.0
const TOL := 2e-5

var failures := 0

## Цель: ведёт запись вызовов bullet_hit и возвращает заданный ответ.
class Stub extends StaticBody3D:
	var handled := true
	var calls := 0
	func bullet_hit(info: Dictionary) -> bool:
		calls += 1
		return handled

class StubArea extends Area3D:
	var handled := false
	var calls := 0
	func bullet_hit(info: Dictionary) -> bool:
		calls += 1
		return handled

class StubPlayer extends CharacterBody3D:
	var calls := 0
	func bullet_hit(info: Dictionary) -> bool:
		calls += 1
		return true

class Hurt extends Node:
	var hurt := 0.0

func _r(x: float) -> float:
	return snappedf(x, 1e-6)

func _v(v: Vector3) -> Array:
	return [_r(v.x), _r(v.y), _r(v.z)]

func _box(parent: Node, body: CollisionObject3D, nm: String, size: Vector3, pos: Vector3, layer := 1) -> CollisionObject3D:
	body.name = nm
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new(); bs.size = size
	cs.shape = bs
	body.add_child(cs)
	body.collision_layer = layer
	parent.add_child(body)
	body.global_position = pos
	return body

var hit_info: Array = []
var _shot_hit := false

func _on_hit(info: Dictionary) -> void:
	_shot_hit = true
	var c: Object = info.collider
	hit_info.append({"position": _v(info.position), "normal": _v(info.normal), "velocity": _v(info.velocity),
		"damage": info.damage, "source": info.source, "collider": (c as Node).name if c else "", "shape": info.shape})

func _ready() -> void:
	var write := "--write" in OS.get_cmdline_user_args()
	var world := Node3D.new(); world.name = "World"; add_child(world)
	# Мир. Низ пола на y=0, стена камня на z=-49.5 и так далее (см. сценарии).
	_box(world, StaticBody3D.new(), "floor", Vector3(400, 1, 400), Vector3(0, -0.5, 0))
	_box(world, StaticBody3D.new(), "wall_stone", Vector3(60, 20, 1), Vector3(0, 10, -50))
	var wood := _box(world, StaticBody3D.new(), "wall_wood", Vector3(1, 10, 60), Vector3(40, 5, 0))
	wood.set_meta("surface", "wood")
	var car := _box(world, StaticBody3D.new(), "car", Vector3(4, 2, 2), Vector3(-30, 1, 0))
	car.add_to_group("vehicle")
	var veh := Node3D.new(); veh.name = "vehicle_root"; veh.add_to_group("vehicle"); world.add_child(veh)
	_box(veh, StaticBody3D.new(), "car_child", Vector3(4, 2, 2), Vector3(0, 1, 35))
	var thin := _box(world, StaticBody3D.new(), "thin", Vector3(40, 10, 0.1), Vector3(0, 5, 60))
	var tgt: Stub = _box(world, Stub.new(), "target", Vector3(1, 1, 1), Vector3(10, 1.5, -20))
	var tgt2: Stub = _box(world, Stub.new(), "target_open", Vector3(1, 1, 1), Vector3(-10, 1.5, -20))
	tgt2.handled = false
	var ignored := _box(world, Area3D.new(), "area_layer21", Vector3(4, 4, 0.5), Vector3(0, 1.6, -10), 1 << 20)
	var hbox: StubArea = _box(world, StubArea.new(), "heli_hitbox", Vector3(2, 2, 2), Vector3(20, 1.5, -20), 1 << 2)
	var pl := StubPlayer.new(); pl.name = "player_stub"; pl.add_to_group("player")
	_box(world, pl, "player_stub", Vector3(0.58, 1.74, 0.58), Vector3(5, 0.87, 10), 1 << 3)
	# ноги игрока: голова = position + (0, 1.6, 0), поэтому позиция узла по y = 0
	pl.global_position = Vector3(5, 0, 10)
	pl.get_child(0).position.y = 0.87

	Ballistics.hit_landed.connect(_on_hit)
	var discharged: Array = []
	Ballistics.discharged.connect(func(o, s): discharged.append([_v(o), s]))

	for _i in 3: await get_tree().physics_frame

	var O := Vector3(0, 1.6, 0)
	var sc: Array = [
		# id, origin, цель (точка), скорость, g, drag, damage, source, tracer
		["rifle_wall", O, Vector3(0, 2.0, -49.5), 245.0, 3.8, 0.04, 100.0, "rifle", false],
		["ak_wall", O, Vector3(3, 5, -49.5), 240.0, 9.8, 0.1, 45.0, "rifle", true],
		["pm_wall", O, Vector3(-6, 3, -49.5), 330.0, 9.8, 0.12, 30.0, "rifle", false],
		["mg_wood", O, Vector3(39.5, 2, -10), 235.0, 9.8, 0.13, 34.0, "mg", true],
		["police_car", O, Vector3(-28, 1.2, 0), 66.0, 1.0, 0.0, 15.0, "police", true],
		["police_car_child", O, Vector3(0, 1.2, 34), 66.0, 1.0, 0.0, 15.0, "police", true],
		["yarik_target", O, Vector3(10, 1.5, -19.5), 330.0, 6.0, 0.08, 36.0, "yarik", true],
		["rifle_target_open", O, Vector3(-10, 1.5, -19.5), 245.0, 3.8, 0.04, 100.0, "rifle", false],
		["rifle_through_layer21", O, Vector3(0, 1.6, -49.5), 245.0, 0.0, 0.0, 100.0, "rifle", false],
		["police_heli_hitbox", O, Vector3(19, 1.5, -19.5), 66.0, 1.0, 0.0, 15.0, "police", false],
		["police_player_stub", Vector3(5, 1.5, 40), Vector3(5, 1.0, 10), 66.0, 1.0, 0.0, 15.0, "police", false],
		["police_whiz_near", Vector3(7, 1.6, 40), Vector3(7, 1.6, 0), 66.0, 0.0, 0.0, 15.0, "police", false],
		["police_whiz_far", Vector3(9, 1.6, 40), Vector3(9, 1.6, 0), 66.0, 0.0, 0.0, 15.0, "police", false],
		["rifle_through_player", Vector3(5, 1.6, 40), Vector3(5, 1.6, 0), 245.0, 0.0, 0.0, 100.0, "rifle", false],
		["rifle_floor_graze", O, Vector3(0, 1.0, -30), 245.0, 3.8, 0.04, 100.0, "rifle", false],
		["slow_expire_age", O, Vector3(0, 41.6, 0), 10.0, 0.0, 0.0, 5.0, "police", false],
		["fall_into_void", Vector3(1000, 10, 1000), Vector3(1000, -90, 1000), 100.0, 3.8, 0.04, 5.0, "police", false],
		["gunship_thin_wall", O, Vector3(-10, 3, 59.95), 400.0, 0.0, 0.0, 10.0, "gunship", false],
		["heli_arc", O, Vector3(25, 3, -49.5), 150.0, 2.5, 0.0, 12.0, "heli", false],
	]
	var shots: Array = []
	for s in sc:
		var origin: Vector3 = s[1]
		var vel: Vector3 = (s[2] - origin).normalized() * s[3]
		if s[0] == "slow_expire_age" or s[0] == "fall_into_void":
			vel = (s[2] - origin).normalized() * s[3]
		for n in world.get_children():
			if "calls" in n: n.calls = 0
		hit_info.clear(); _shot_hit = false
		var calls_before := discharged.size()
		Ballistics.fire(origin, vel, s[4], s[5], s[6], s[7], s[8])
		var b = Ballistics.shots.back()
		var path: Array = []
		var whiz_step := -1
		var last_age := 0.0
		while b in Ballistics.shots or b.age != last_age:
			await get_tree().physics_frame
			if b.age != last_age:
				last_age = b.age
				path.append(_v(b.pos))
				if b.whizzed and whiz_step < 0: whiz_step = path.size()
			if not (b in Ballistics.shots): break
		var reason := "impact" if _shot_hit else ("age" if b.age > 4.0 else "void")
		var rec := {"id": s[0], "origin": _v(origin), "velocity": _v(vel), "gravity": s[4], "drag": s[5],
			"damage": s[6], "source": s[7], "tracer": s[8], "from_player": b.from_player,
			"steps": path.size(), "end": reason, "whiz_step": whiz_step, "path": path,
			"final_pos": _v(b.pos), "final_vel": _v(b.vel),
			"discharged": discharged.size() - calls_before,
			"hit": hit_info[0] if hit_info.size() > 0 else null,
			"target_calls": _calls(world)}
		shots.append(rec)
		print("[ballistics_vectors] %s: %s за %d кадров" % [s[0], reason, path.size()])

	var out := {"dt": DT, "shots": shots}
	out["actors"] = await _actor_vectors()
	out["player"] = await _player_vectors()
	out["overlay"] = await _overlay_vectors()

	if write:
		DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://tests/vectors"))
		var f := FileAccess.open(OUT, FileAccess.WRITE)
		f.store_string(JSON.stringify(out, "\t", false))
		f.close()
		print("[ballistics_vectors] записан ", OUT)
	else:
		var f := FileAccess.open(OUT, FileAccess.READ)
		if f == null:
			failures += 1
			print("[ballistics_vectors] FAIL: нет ", OUT)
		else:
			var saved: Variant = JSON.parse_string(f.get_as_text())
			var fresh: Variant = JSON.parse_string(JSON.stringify(out))
			var d := _diff(saved, fresh, "")
			if d != "":
				failures += 1
				print("[ballistics_vectors] FAIL: ", d)
	print("[ballistics_vectors] failures=", failures)
	get_tree().quit(failures)

func _calls(world: Node) -> Dictionary:
	var d := {}
	for n in world.get_children():
		if "calls" in n and n.calls > 0: d[n.name] = n.calls
	return d

## Сравнение с допуском. Возвращает путь первого расхождения или "".
func _diff(a: Variant, b: Variant, path: String) -> String:
	if typeof(a) == TYPE_FLOAT or typeof(b) == TYPE_FLOAT:
		if typeof(a) != typeof(b) and not (a is float and b is float): return path + ": тип"
		return "" if absf(float(a) - float(b)) <= TOL else "%s: %s != %s" % [path, a, b]
	if typeof(a) != typeof(b): return path + ": тип"
	if a is Array:
		if a.size() != b.size(): return "%s: длина %d != %d" % [path, a.size(), b.size()]
		for i in a.size():
			var r := _diff(a[i], b[i], "%s[%d]" % [path, i])
			if r != "": return r
		return ""
	if a is Dictionary:
		if a.size() != b.size(): return path + ": ключи"
		for k in a:
			if not b.has(k): return "%s: нет %s" % [path, k]
			var r := _diff(a[k], b[k], path + "/" + str(k))
			if r != "": return r
		return ""
	return "" if a == b else "%s: %s != %s" % [path, a, b]

func _actor_vectors() -> Array:
	var res: Array = []
	# (вид, [[зона, урон, source]...]) — каждое попадание идёт в кость нужной зоны
	var plans := {
		"civilian": [["torso", 10.0], ["arm", 10.0], ["leg", 10.0], ["head", 5.0], ["head", 100.0], ["torso", 50.0]],
		"police": [["torso", 15.0], ["arm", 20.0], ["leg", 30.0], ["head", 10.0], ["torso", 100.0]],
		"swat": [["torso", 12.0], ["torso", 100.0], ["head", 20.0], ["leg", 50.0], ["arm", 50.0], ["head", 40.0], ["torso", 400.0]],
	}
	for kind in ["civilian", "police", "swat"]:
		var a = load("res://scenes/actors/actor.tscn").instantiate()
		a.position = Vector3(0, 0, -400.0 + 10.0 * ["civilian", "police", "swat"].find(kind))
		a.configure(kind); add_child(a)
		for _i in 30: await get_tree().physics_frame
		var steps: Array = []
		for p in plans[kind]:
			var hb: PhysicalBone3D = null
			for h in a.hitboxes:
				if h.zone == p[0]: hb = h; break
			var info := {"position": hb.global_position, "normal": Vector3.UP, "velocity": Vector3(0, 0, -80), "damage": p[1], "source": "rifle"}
			var alive_before: bool = a.alive
			var ret: bool = hb.bullet_hit(info)
			steps.append({"zone": p[0], "damage": p[1], "alive_before": alive_before, "returns": ret,
				"hp": _r(a.hp), "killed": info.get("killed", null), "is_target": info.get("is_target", null),
				"zone_out": info.get("zone", ""), "alive_after": a.alive})
		res.append({"kind": kind, "hp_start": a.HP.get(kind, 100.0), "steps": steps})
		print("[ballistics_vectors] актёр ", kind, ": ", steps.size(), " попаданий")
		a.queue_free()
	return res

func _player_vectors() -> Dictionary:
	Settings.shake = true
	var p := preload("res://scripts/player.gd").new()
	add_child(p)
	p.set_physics_process(false)
	p.global_position = Vector3(0, 0, -300)
	var out := {"max_hp": p.MAX_HP, "crouch_drop": p.CROUCH_DROP, "bullets": [], "blasts": []}
	# (поза crouch, prone, source, y попадания, damage)
	var cases := [
		[0.0, 0.0, "rifle", 1.0, 20.0],     # свои пули не ранят
		[0.0, 0.0, "mg", 1.0, 20.0],
		[0.0, 0.0, "yarik", 1.0, 20.0],
		[0.0, 0.0, "police", 1.8, 20.0],    # выше головы стоя
		[0.0, 0.0, "police", 1.7, 15.0],    # в голову стоя
		[1.0, 0.0, "police", 1.2, 20.0],    # выше головы в приседе (голова на 1.17)
		[1.0, 0.0, "police", 1.1, 20.0],
		[0.0, 1.0, "police", 0.6, 20.0],    # лёжа: голова на 0.5
		[0.0, 1.0, "police", 0.4, 20.0],
		[0.5, 0.0, "police", 1.4, 12.0],    # присед наполовину: голова на 1.46
		[0.0, 0.0, "gunship", 1.0, 2.5],
		[0.0, 0.0, "heli", 1.0, 200.0],     # добивает: hp ограничен остатком
		[0.0, 0.0, "police", 1.0, 15.0],    # после падения урон не проходит
	]
	for c in cases:
		p.crouch = c[0]; p.prone = c[1]
		var before: float = p.hp
		var info := {"position": Vector3(0, c[3], -300), "normal": Vector3.BACK, "velocity": Vector3(3, -1, -80), "damage": c[4], "source": c[2]}
		var ret: bool = p.bullet_hit(info)
		out.bullets.append({"crouch": c[0], "prone": c[1], "source": c[2], "y": c[3], "damage": c[4], "hp_before": _r(before),
			"returns": ret, "hp": _r(p.hp), "hit_direction": _v(p.hit_direction), "downed": p.is_downed,
			"hurt_kick": _r(p.hurt_kick)})
	# взрывы на свежем игроке
	for b in [[Vector3(2, 1, 0), 1.0], [Vector3(9, 1, 0), 1.0], [Vector3(0, 1, 0), 1.0], [Vector3(4, 1, 3), 2.0], [Vector3(30, 1, 0), 1.0], [Vector3(3, 1, 0), 0.0]]:
		var q := preload("res://scripts/player.gd").new()
		add_child(q); q.set_physics_process(false)
		q.global_position = Vector3(0, 0, -250)
		var pos: Vector3 = b[0] + Vector3(0, 0, -250)
		q.apply_blast(pos, b[1])
		out.blasts.append({"pos": _v(b[0]), "power": b[1], "hp": _r(q.hp), "hit_direction": _v(q.hit_direction), "hurt_kick": _r(q.hurt_kick)})
		q.queue_free()
	Settings.shake = false
	var s := preload("res://scripts/player.gd").new()
	add_child(s); s.set_physics_process(false)
	s.invulnerable = true
	s.damage(50.0, Vector3(1, 0, 0))
	out["invulnerable_hp"] = s.hp
	s.queue_free(); p.queue_free()
	return out

## Красный край, стрелки и пульс. Сценарий: список событий по кадрам, состояние пишется каждый кадр.
func _overlay_vectors() -> Dictionary:
	Settings.shake = false
	var holder := Hurt.new(); add_child(holder)
	var p := preload("res://scripts/player.gd").new()
	holder.add_child(p); p.set_physics_process(false)
	p.global_position = Vector3(0, 0, -200)
	var ov: Control = preload("res://scripts/core/damage.gd").new()
	ov.player = p
	holder.add_child(ov)
	ov.set_process(false)
	await get_tree().process_frame
	# события: кадр -> действие
	var script := {
		2: ["damage", 10.0, Vector3(0, 0, -4)],
		6: ["damage", 12.0, Vector3(4, 0, 0)],
		8: ["damage", 14.0, Vector3(0.05, 0, -4)],     # почти то же направление: заменяет первое
		10: ["yaw", PI / 2],
		12: ["damage", 5.0, Vector3(0, 0, 4)],
		14: ["damage", 4.0, Vector3(-3, 0, 3)],
		16: ["damage", 4.0, Vector3(-3, 0, -3)],        # пятое: вытесняет старейшее (максимум 4)
		18: ["damage", 4.0, Vector3.INF],                # без направления
		20: ["hp", 25.0],
		60: ["hp", 5.0],
		120: ["hp", 80.0],
		200: ["hp", 0.0],
	}
	var frames: Array = []
	var dt := 1.0 / 60.0
	for f in 260:
		if script.has(f):
			var e: Array = script[f]
			match e[0]:
				"damage":
					p.damage(e[1], e[2] if e[2].is_finite() else Vector3.INF)
					holder.hurt = minf(1.0, holder.hurt + 0.25 + e[1] / 48.0)
				"yaw": p.yaw = e[1]
				"hp":
					p.hp = e[1]
					if e[1] <= 0.0: p.is_downed = true
		holder.hurt = maxf(0.0, holder.hurt - dt * 1.4)
		ov._process(dt)
		var imp: Array = []
		for i in ov.impacts:
			imp.append({"direction": _v(i.direction), "time": _r(i.time), "strength": _r(i.strength),
				"screen": [_r(ov.screen_direction(i.direction).x), _r(ov.screen_direction(i.direction).y)]})
		frames.append({"frame": f, "hurt": _r(holder.hurt), "hp": _r(p.hp), "yaw": _r(p.yaw),
			"impacts": imp, "critical": _r(ov.critical), "pulse": _r(ov.pulse), "beat_time": _r(ov._beat_time),
			"edge": ov.edge.visible, "arrows": ov.arrows.visible, "beating": ov.heartbeat.playing})
	holder.queue_free()
	return {"dt": dt, "frames": frames}
