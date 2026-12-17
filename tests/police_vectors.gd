extends Node3D
## Тестовые векторы логики полицейских машин и вертолётов для переноса на Unity (задача U-53).
## Гоняет настоящие scripts/vehicles/vehicle.gd и heli.gd: езда по пути, попадания по мотору, взрыв и остов;
## полёт по точкам, висение, орбита, заход, очередь, попадания, падение и остов вертолёта.
## Случайные величины (разброс, паузы после очереди, знак крена при ударе) в векторы не входят: ключи rnd_*.
## Чтобы было воспроизводимо, тест выставляет phase = 0 и длинные таймеры орбиты и захода.
##   проверка:  godot --headless --fixed-fps 60 --path . tests/police_vectors.tscn
##   пересъём:  godot --headless --fixed-fps 60 --path . tests/police_vectors.tscn -- --write
## Без --write результат сравнивается с tests/vectors/police.json (допуск 2e-5).
## Физика зовётся вручную: _physics_process(dt) по такту, автообработка узлов выключена.

const OUT := "res://tests/vectors/police.json"
const DT := 1.0 / 60.0
const TOL := 2e-5
const STRIDE := 5   # в файл пишется каждый 5-й такт (и последний): файл меньше, C# считает все такты и сверяет выборку

var failures := 0
var target: Node3D
var rounds: Array = []
var _tick := 0

func _r(x: float) -> float:
	if is_inf(x): return -1.0   # бесконечное здоровье ударного вертолёта пишется как -1
	return snappedf(x, 1e-6)

func _v(v: Vector3) -> Array:
	return [_r(v.x), _r(v.y), _r(v.z)]

func _on_shot(origin: Vector3, source: String) -> void:
	var b = Ballistics.shots.back()
	rounds.append({"tick": _tick, "source": source, "speed": snappedf(b.vel.length(), 1e-2), "gravity": b.gravity, "drag": b.drag,
		"damage": b.damage, "tracer": b.tracer != null})

func _floor() -> void:
	var f := StaticBody3D.new(); add_child(f)
	var cs := CollisionShape3D.new(); var bs := BoxShape3D.new(); bs.size = Vector3(2000, 1, 2000)
	cs.shape = bs; f.add_child(cs); f.collision_layer = 1
	f.global_position = Vector3(0, -0.5, 0)

# ---------------- машина ----------------

func _car(kind: String) -> Vehicle:
	var c := Vehicle.new()
	c.kind = kind   # до add_child: _ready сам настраивает вид по умолчанию
	c.ground_snap = false
	add_child(c)
	c.configure(kind, 0)
	c.set_physics_process(false)
	return c

func _car_row(c: Vehicle) -> Array:
	return [_r(c.dist), _r(c.speed), _r(c.yaw), _r(c.global_position.x), _r(c.global_position.y), _r(c.global_position.z),
		_r(c.pitch), _r(c.pitch_v), _r(c.wheel_spin), _r(c.door_angle), 1 if c.moving else 0, 1 if c.stopped else 0]

const CAR_FIELDS := ["dist", "speed", "yaw", "x", "y", "z", "pitch", "pitch_v", "wheel_spin", "door_angle", "moving", "stopped"]

func _car_drive(id: String, kind: String, points: Array, cruise := -1.0, extra := 120) -> Dictionary:
	var c := _car(kind)
	var pts := PackedVector3Array(points)
	var arrived := [-1]
	_tick = 0
	c.arrived.connect(func(): arrived[0] = _tick)
	c.drive_path(pts, cruise)
	var samples := []
	for d in [0.0, 0.7, 2.0, 5.0, 9.5, c.path_len * 0.5, c.path_len - 1.0, c.path_len]:
		samples.append([_r(d), _v(c.curve.sample_baked(d, true))])
	var rows := []
	var after := 0
	var limit := 4000
	while limit > 0:
		c._physics_process(DT)
		_tick += 1
		if _tick % STRIDE == 0: rows.append(_car_row(c))
		if c.stopped: after += 1
		if after > extra: break
		limit -= 1
	var res := {"id": id, "kind": kind, "points": points.map(func(p): return _v(p)), "cruise": cruise, "path_len": _r(c.path_len),
		"cruise_after": c.cruise, "wheel_r": _r(c.parts.wheel_r), "door_open": _r(c.parts.door_open), "samples": samples, "fields": CAR_FIELDS, "rows": rows, "ticks": _tick, "stride": STRIDE, "arrived_tick": arrived[0]}
	c.queue_free()
	return res

func _shape_for_zone(c: Vehicle, zone: String) -> int:
	var i := 0
	for ch in c.get_children():
		if ch is CollisionShape3D:
			if ch.get_meta("zone", "") == zone: return i
			i += 1
	return -1

func _car_hits() -> Array:
	var out := []
	# (вид, [[источник, зона, вес-проверка]...])
	var plans := [
		["uaz_rifle", "uaz", [["rifle", "engine"], ["rifle", "body"], ["rifle", "engine"], ["police", "engine"], ["rifle", "engine"], ["rifle", "engine"]]],
		["uaz_mg", "uaz", [["mg", "engine"], ["mg", "engine"], ["mg", "engine"], ["mg", "engine"], ["mg", "engine"], ["mg", "engine"], ["mg", "engine"]]],
		["swat_rifle", "swat", [["rifle", "engine"], ["rifle", "body"], ["mg", "engine"]]],
	]
	for p in plans:
		var c := _car(p[1])
		var added := [0, 0]   # engine_damaged, exploded
		c.engine_damaged.connect(func(_v, _h): added[0] += 1)
		c.exploded.connect(func(_v): added[1] += 1)
		var steps := []
		for h in p[2]:
			var info := {"position": c.global_position + Vector3(0, 1, 0), "normal": Vector3.UP, "velocity": Vector3(0, 0, -50),
				"damage": 10.0, "source": h[0], "shape": _shape_for_zone(c, h[1])}
			var was: bool = c.is_exploded
			var ret: bool = c.bullet_hit(info)
			steps.append({"source": h[0], "zone": h[1], "was_exploded": was, "returns": ret, "zone_out": info.get("zone", ""),
				"is_target": info.get("is_target", false), "engine_hits": _r(c.engine_hits), "exploded": c.is_exploded,
				"engine_damaged": added[0], "exploded_signals": added[1]})
		var res := {"id": p[0], "kind": p[1], "armored": c.armored, "steps": steps}
		# остов: подброс и посадка (случайны только наклоны, высота подскока детерминирована)
		if c.is_exploded:
			var hops := []
			for i in 90:
				c._physics_process(DT)
				if (i + 1) % STRIDE == 0: hops.append(_r(c.sway.position.y))
			res["wreck_hops"] = hops
		out.append(res)
		c.queue_free()
	# принудительный взрыв брони и повторный взрыв
	var s := _car("swat")
	s.explode()
	var armored_ignored: bool = not s.is_exploded
	s.explode(true)
	out.append({"id": "swat_force", "ignored_without_force": armored_ignored, "exploded_after_force": s.is_exploded})
	s.queue_free()
	return out

# ---------------- вертолёт ----------------

func _heli(kind: String, at: Vector3) -> Heli:
	var h := Heli.new()
	h.kind = kind
	add_child(h)
	h.configure(kind)
	h.phase = 0.0
	h.global_position = at
	h.set_physics_process(false)
	h.set_process(false)
	h.target = target
	h.weapons_free = false   # серии стреляет только сценарий burst (случайные серии в векторы не входят)
	return h

const HELI_FIELDS := ["x", "y", "z", "vx", "vy", "vz", "yaw", "yaw_rate", "tilt", "bank", "ax", "ay", "az", "wp", "sim_time",
	"on_station", "sax", "say", "saz", "health", "stage", "rpm", "tail_spin", "crash_vy", "spin_rate", "burn_t"]

func _heli_row(h: Heli) -> Array:
	var p := h.global_position
	return [_r(p.x), _r(p.y), _r(p.z), _r(h.vel.x), _r(h.vel.y), _r(h.vel.z), _r(h.yaw), _r(h.yaw_rate), _r(h.tilt), _r(h.bank),
		_r(h.acc.x), _r(h.acc.y), _r(h.acc.z), h.wp, _r(h.sim_time), 1 if h.on_station else 0,
		_r(h.search_aim.x), _r(h.search_aim.y), _r(h.search_aim.z), _r(h.health), h.stage, _r(h.rpm), _r(h.tail_spin),
		_r(h.crash_vy), _r(h.spin_rate), _r(h.burn_t)]

func _heli_phase(h: Heli, name: String, ticks: int, setup := {}) -> Dictionary:
	var modes := []
	var rows := []
	var shots_before := rounds.size()
	var events := {"arrived": [], "destroyed": [], "crashed": []}
	var start := _tick
	var cb_a := func(): events.arrived.append(_tick - start)
	var cb_d := func(_h): events.destroyed.append(_tick - start)
	var cb_c := func(_h): events.crashed.append(_tick - start)
	h.arrived.connect(cb_a); h.destroyed.connect(cb_d); h.crashed.connect(cb_c)
	for i in ticks:
		h._physics_process(DT)
		_tick += 1
		if (i + 1) % STRIDE == 0 or i == ticks - 1:
			modes.append(h.mode)
			rows.append(_heli_row(h))
	h.arrived.disconnect(cb_a); h.destroyed.disconnect(cb_d); h.crashed.disconnect(cb_c)
	return {"name": name, "setup": setup, "start_tick": start, "ticks": ticks, "stride": STRIDE, "modes": modes, "rows": rows,
		"events": events, "rounds": rounds.slice(shots_before)}

func _heli_fly() -> Dictionary:
	var h := _heli("police", Vector3(0, 22, 40))
	var phases := []
	var path := [Vector3(0, 22, 40), Vector3(30, 26, 0), Vector3(40, 24, -60), Vector3(-10, 20, -90)]
	h.yaw = 0.0
	h.fly_path(PackedVector3Array(path), 26.0)
	phases.append(_heli_phase(h, "route", 700, {"points": path.map(func(p): return _v(p)), "speed": 26.0}))
	# после маршрута вертолёт висит; орбита вокруг центра (таймеры длинные: смена на заход случайна)
	var center := Vector3(-23, 0, -21)
	h.engage(center)
	h.orbit_time = 1000.0
	phases.append(_heli_phase(h, "orbit", 900, {"center": _v(center)}))
	# заход: точка и скольжение выставляются как в _begin_attack, но без случайности
	var eye: Vector3 = target.global_position + Vector3(0, 1.45, 0)
	h.attack_point = eye + Vector3(0, 0, -31.0)
	h.attack_point.y = eye.y + 10.0
	h.attack_slide = Vector3(1, 0, 0) * 2.8
	h.on_station = false
	h.attack_time = 1000.0
	h._set_mode("attack")
	phases.append(_heli_phase(h, "attack", 700, {"attack_point": _v(h.attack_point), "attack_slide": _v(h.attack_slide)}))
	# очередь: готовая серия на 15 выстрелов, дальше огонь запрещаем (следующая серия случайна)
	h.burst = {left = 15, total = 15, start = Vector3(5, 0, -55), end = Vector3(-3, 0, -62), acc = 0.0, aimed = 0.0}
	h.gun_cool = 0.0
	var ph := _heli_phase(h, "burst", 90, {"burst": 15})
	ph["rnd_gun_cool"] = _r(h.gun_cool)
	phases.append(ph)
	# висение: hover_at и прожектор в точке
	h.hover_at(Vector3(10, 18, -30))
	phases.append(_heli_phase(h, "hover", 500, {"pos": [10, 18, -30]}))
	h.queue_free()
	return {"id": "police_flight", "rotor_r": _r(h.parts.rotor_r), "fields": HELI_FIELDS, "phases": phases}

func _heli_gunship_fly() -> Dictionary:
	var h := _heli("gunship", Vector3(60, 30, 80))
	var phases := []
	h.fly_path(PackedVector3Array([Vector3(60, 30, 80), Vector3(20, 24, 10)]), 30.0)
	phases.append(_heli_phase(h, "route", 500, {}))
	h.engage(Vector3(-23, 0, -21))
	h.orbit_time = 1000.0
	phases.append(_heli_phase(h, "orbit", 600, {}))
	h.queue_free()
	return {"id": "gunship_flight", "fields": HELI_FIELDS, "phases": phases}

## Попадания: список [источник, зона] или ["tick", n]
func _heli_hits(id: String, kind: String, plan: Array, crash_ticks := 0) -> Dictionary:
	var h := _heli(kind, Vector3(0, 30, -20))
	var steps := []
	var counts := {"damaged": 0, "destroyed": 0}
	h.damaged.connect(func(_h, _i): counts.damaged += 1)
	h.destroyed.connect(func(_h): counts.destroyed += 1)
	_tick = 0
	for p in plan:
		if p[0] == "tick":
			for i in int(p[1]):
				h._physics_process(DT); _tick += 1
			continue
		var info := {"position": h.global_position, "normal": Vector3.UP, "velocity": Vector3(0, 0, -240), "damage": 10.0, "source": p[0], "zone": p[1]}
		var ret: bool = h.on_bullet(info)
		h.bank = 0.0; h.yaw_rate = 0.0; h.spin_rate = 0.0   # каждое попадание добавляет случайный крен и рыскание: в векторах их нет
		steps.append({"source": p[0], "zone": p[1], "returns": ret, "is_target": info.get("is_target", false), "health": _r(h.health),
			"stage": h.stage, "alive": h.alive, "mode": h.mode, "damaged": counts.damaged, "destroyed": counts.destroyed,
			"armor_msg_t": _r(h.armor_msg_t), "sim_time": _r(h.sim_time)})
	var res := {"id": id, "kind": kind, "rotor_r": _r(h.parts.rotor_r), "max_health": _r(h.max_health), "invulnerable": h.invulnerable, "reset_noise": true, "steps": steps}
	if crash_ticks > 0:
		var rows := []
		var modes := []
		var ev := {"crashed": -1}
		h.crashed.connect(func(_h): ev.crashed = _tick)
		var t0 := _tick
		for i in crash_ticks:
			h._physics_process(DT); _tick += 1
			if h.mode == "wreck": break   # на ударе знак крена случаен: строку этого такта не пишем
			if (i + 1) % STRIDE == 0:
				rows.append(_heli_row(h)); modes.append(h.mode)
		ev.crashed = ev.crashed - t0 if ev.crashed >= 0 else -1
		res["crash"] = {"fields": HELI_FIELDS, "stride": STRIDE, "ticks": crash_ticks, "rows": rows, "modes": modes, "crashed_tick": ev.crashed}
		res["final_y"] = _r(h.global_position.y)
	h.queue_free()
	return res

func _ready() -> void:
	var write := "--write" in OS.get_cmdline_user_args()
	Ballistics.discharged.connect(_on_shot)
	_floor()
	target = Node3D.new(); target.add_to_group("player"); add_child(target)
	target.global_position = Vector3(0, 0, -60)
	for _i in 3: await get_tree().physics_frame

	var out := {"dt": DT}
	var cars := []
	cars.append(_car_drive("uaz_path", "uaz", [Vector3(0, 0, 0), Vector3(0, 0, -30), Vector3(15, 0, -55), Vector3(40, 0, -60)]))
	cars.append(_car_drive("swat_short", "swat", [Vector3(5, 0, 5), Vector3(5, 0, -12)], 8.0))
	cars.append(_car_drive("uaz_s_curve", "uaz", [Vector3(0, 0, 0), Vector3(10, 0, -20), Vector3(-5, 0, -45), Vector3(20, 0, -80), Vector3(20, 0, -110)], 10.0))
	out["cars"] = cars
	out["car_hits"] = _car_hits()

	var heli := []
	heli.append(_heli_fly())
	heli.append(_heli_gunship_fly())
	# 10 пуль винтовки: корпус 1, хвост 2 (×2), двигатель 1.5; стадии на 6 и 3 HP; падение при 0
	heli.append(await _heli_hits("police_rifle_crash", "police",
		[["rifle", "body"], ["tick", 10], ["rifle", "tail"], ["rifle", "engine"], ["mg", "body"], ["rifle", "wing"], ["rifle", "boom"],
		 ["police", "body"], ["rifle", "tail"], ["rifle", "tail"], ["rifle", "tail"], ["rifle", "body"]], 420))
	heli.append(await _heli_hits("police_mg", "police",
		[["mg", "body"], ["mg", "body"], ["mg", "tail"], ["mg", "engine"]]))
	heli.append(await _heli_hits("gunship_armor", "gunship",
		[["rifle", "body"], ["tick", 60], ["rifle", "body"], ["tick", 400], ["rifle", "engine"], ["mg", "body"], ["police", "body"]]))
	out["heli"] = heli

	if write:
		DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://tests/vectors"))
		var f := FileAccess.open(OUT, FileAccess.WRITE)
		f.store_string(JSON.stringify(out, "\t", false))
		f.close()
		print("[police_vectors] записан ", OUT)
	else:
		var f := FileAccess.open(OUT, FileAccess.READ)
		if f == null:
			failures += 1
			print("[police_vectors] FAIL: нет ", OUT)
		else:
			var saved: Variant = JSON.parse_string(f.get_as_text())
			var fresh: Variant = JSON.parse_string(JSON.stringify(out))
			var d := _diff(saved, fresh, "")
			if d != "":
				failures += 1
				print("[police_vectors] FAIL: ", d)
	print("[police_vectors] failures=", failures)
	get_tree().quit(failures)

## Сравнение с допуском. Возвращает путь первого расхождения или "".
func _diff(a: Variant, b: Variant, path: String) -> String:
	if typeof(a) == TYPE_FLOAT or typeof(b) == TYPE_FLOAT:
		if not ((a is float or a is int) and (b is float or b is int)): return path + ": тип"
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
			if str(k).begins_with("rnd_"): continue
			if not b.has(k): return "%s: нет %s" % [path, k]
			var r := _diff(a[k], b[k], path + "/" + str(k))
			if r != "": return r
		return ""
	return "" if a == b else "%s: %s != %s" % [path, a, b]
