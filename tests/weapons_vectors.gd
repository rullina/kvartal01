extends Node3D
## Тестовые векторы логики оружия для переноса на Unity (задача U-40).
## Гоняет настоящие scripts/weapons/{ak,pm,mg,rifle,rpg}.gd на игроке без мира: темп, счёт патронов, перезарядка,
## разброс, перегрев, зум и чувствительность прицела. Случайные величины (разброс, увод ствола) в векторы не входят:
## пишутся их границы, а сами формулы C# проверяет вручную с подставленными числами.
##   проверка:  godot --headless --fixed-fps 60 --path . tests/weapons_vectors.tscn
##   пересъём:  godot --headless --fixed-fps 60 --path . tests/weapons_vectors.tscn -- --write
## Без --write результат сравнивается с tests/vectors/weapons.json (допуск 2e-5).
## Физика и процесс вызываются вручную в порядке движка: ввод, hold() игрока, _physics_process оружия, _process.

const OUT := "res://tests/vectors/weapons.json"
const DT := 1.0 / 60.0
const TOL := 2e-5

var failures := 0
var player: Node
var shot_log: Array = []
var _tick := 0

func _r(x: float) -> float:
	return snappedf(x, 1e-6)

func _v(v: Vector3) -> Array:
	return [_r(v.x), _r(v.y), _r(v.z)]

## Новый игрок с одним оружием. Автообработка оружия и игрока выключена: такты зовём сами.
func _make(id: String, crouch := 0.0, zoom := 0.0) -> Node:
	if player != null: player.remove_from_group("player")   # старый игрок живёт до конца: таймеры оружия ссылаются на него
	Ballistics.clear()
	player = preload("res://scripts/player.gd").new()
	add_child(player)
	player.set_physics_process(false)
	player.set_process(false)
	player.global_position = Vector3.ZERO
	var w: Node = load("res://scripts/weapons/%s.gd" % id).new()
	player.give_weapon(id, w)
	player.crouch = crouch
	player.zoom = zoom
	player.select(id)
	w.set_process(false); w.set_physics_process(false)
	w.draw_t = 1.0
	return w

func _on_shot(origin: Vector3, source: String) -> void:
	var b = Ballistics.shots.back()
	var aim := Vector3(0, 0, -1)
	var dir: Vector3 = b.vel.normalized()
	shot_log.append({"tick": _tick, "origin": _v(origin), "speed": snappedf(b.vel.length(), 1e-2), "gravity": b.gravity,
		"drag": b.drag, "damage": b.damage, "source": b.source, "tracer": b.tracer != null,
		"rnd_deviation": _r(dir.angle_to(aim)), "from_player": b.from_player})

## Один такт движка: действия ввода, hold() игрока, физика оружия, процесс оружия.
func _tick_once(w: Node, held: bool, actions := {}) -> void:
	player.held = held
	if actions.get("trigger", false): w.trigger()
	if actions.get("reload", false): w.reload()
	if held: w.hold()
	w._physics_process(DT)
	w._process(DT)
	Ballistics.clear()
	_tick += 1

func _state(w: Node, fields: Array) -> Array:
	var row := []
	for f in fields:
		var v: Variant = w.get_indexed(NodePath(":" + f))
		match typeof(v):
			TYPE_FLOAT: row.append(_r(v))
			TYPE_BOOL: row.append(1 if v else 0)
			_: row.append(v)
	return row

## Прогон: plan — список [такты, held, действия]. Возвращает {fields, rows, shots}.
func _run(w: Node, fields: Array, plan: Array) -> Dictionary:
	shot_log = []
	_tick = 0
	var rows: Array = []
	var pitch0: float = player.pitch
	var yaw0: float = player.yaw
	var prev_pitch := pitch0
	var prev_yaw := yaw0
	var shot_start := 0
	for step in plan:
		for i in int(step[0]):
			var actions: Dictionary = step[2] if step.size() > 2 else {}
			if i > 0: actions = {}
			_tick_once(w, step[1], actions)
			rows.append(_state(w, fields))
			# отдача ствола: дельты pitch/yaw на этом такте (случайные: пишем как границы по выстрелам)
			var dp: float = player.pitch - prev_pitch
			var dy: float = player.yaw - prev_yaw
			prev_pitch = player.pitch; prev_yaw = player.yaw
			while shot_start < shot_log.size() and shot_log[shot_start].tick == _tick - 1:
				shot_log[shot_start]["rnd_pitch_delta"] = _r(dp)
				shot_log[shot_start]["rnd_yaw_delta"] = _r(dy)
				shot_log[shot_start]["rnd_roll_kick"] = _r(w.view_roll_kick)
				shot_start += 1
	return {"fields": fields, "rows": rows, "shots": shot_log.duplicate(true)}

func _ready() -> void:
	var write := "--write" in OS.get_cmdline_user_args()
	Ballistics.discharged.connect(_on_shot)
	var out := {"dt": DT}
	for _i in 3: await get_tree().physics_frame

	# --- таблица обзора: все оружия, зум 0..1 шагом 0.05 ---
	var ads: Array = []
	for id in ["ak", "pm", "mg", "rifle", "rpg"]:
		var w := _make(id)
		var rows: Array = []
		for k in 21:
			var z := k / 20.0
			player.zoom = z
			rows.append([_r(z), _r(w.view_angle(z)), _r(w.view_scale(z)), 1 if w.scoped() else 0,
				_r(tan(deg_to_rad(w.view_angle(z) * 0.5)) / tan(deg_to_rad(31.0)))])
		ads.append({"id": id, "rows": rows})
	var rf: Script = load("res://scripts/weapons/rifle.gd")
	var lens: Array = []
	for k in 41: lens.append([_r(k / 40.0), _r(rf.lens_zoom(k / 40.0))])
	out["ads"] = ads
	out["lens_zoom"] = lens

	var runs: Array = []
	# --- АК: очередь 1.5 с, отпускание 1 с, перезарядка, ещё очередь ---
	var ak := _make("ak")
	var ak_fields := ["cooldown", "spread", "kick", "view_pitch_kick", "ammo:mag", "ammo:reserve", "ammo:t", "shots", "draw_t"]
	var r := _run(ak, ak_fields, [[90, true], [60, false], [1, false, {"reload": true}], [200, false], [20, true], [5, false]])
	r["id"] = "ak_burst"; r["ammo_length"] = _r(ak.ammo.length); runs.append(r)
	# АК: присед и зум режут разброс
	ak = _make("ak", 1.0, 1.0)
	r = _run(ak, ak_fields, [[40, true], [30, false]])
	r["id"] = "ak_crouch_zoom"; r["crouch"] = 1.0; r["zoom"] = 1.0; runs.append(r)
	# АК: пустой магазин сам перезаряжается, запас 20
	ak = _make("ak")
	ak.ammo.mag = 0; ak.ammo.reserve = 20
	r = _run(ak, ak_fields, [[1, false, {"trigger": true}], [300, false]])
	r["id"] = "ak_auto_reload"; r["ammo_length"] = _r(ak.ammo.length); runs.append(r)
	# АК: без патронов — щелчок и кулдаун 0.4, R ничего не делает, одиночные нажатия
	ak = _make("ak")
	ak.ammo.mag = 0; ak.ammo.reserve = 0
	r = _run(ak, ak_fields, [[1, false, {"trigger": true}], [10, false, {}], [1, false, {"trigger": true}], [40, false], [1, false, {"reload": true}], [5, false]])
	r["id"] = "ak_dry"; runs.append(r)
	# АК: сменить оружие во время перезарядки отменяет её (on_holster), draw_t растёт после on_draw
	ak = _make("ak")
	ak.ammo.mag = 10; ak.ammo.reserve = 50
	r = _run(ak, ak_fields, [[1, false, {"reload": true}], [10, false]])
	ak.on_holster()
	r["after_holster"] = _state(ak, ["ammo:mag", "ammo:reserve", "ammo:t"])
	ak.draw_t = 0.0
	ak.ammo.mag = 5
	var ak_draw := _run(ak, ["draw_t", "ammo:t"], [[1, false, {"trigger": true}], [30, false, {}]])
	r["draw_probe"] = ak_draw
	r["id"] = "ak_holster"; runs.append(r)

	# --- ПМ: нажатия через каждые 5 тактов (0.083 с < задержки 0.17), перезарядка ---
	var pm := _make("pm")
	var pm_fields := ["delay", "kick", "view_pitch_kick", "ammo:mag", "ammo:reserve", "ammo:t", "draw_t"]
	var plan: Array = []
	for i in 10: plan.append([1, false, {"trigger": true}]); plan.append([4, false])
	plan.append_array([[1, false, {"reload": true}], [200, false]])
	r = _run(pm, pm_fields, plan)
	r["id"] = "pm_taps"; r["ammo_length"] = _r(pm.ammo.length); runs.append(r)
	pm = _make("pm", 0.0, 1.0)
	pm.ammo.mag = 0; pm.ammo.reserve = 0
	r = _run(pm, pm_fields, [[1, false, {"trigger": true}], [30, false], [1, false, {"trigger": true}], [3, false]])
	r["id"] = "pm_dry"; r["zoom"] = 1.0; runs.append(r)
	pm = _make("pm")
	pm.ammo.mag = 0; pm.ammo.reserve = 10
	r = _run(pm, pm_fields, [[1, false, {"trigger": true}], [200, false]])
	r["id"] = "pm_auto_reload"; r["ammo_length"] = _r(pm.ammo.length); runs.append(r)

	# --- ПКМ: очередь до перегрева (52 выстрела), блокировка 2.2 с, остывание ---
	var mg := _make("mg")
	var mg_fields := ["cooldown", "spread", "heat", "overheat", "since_shot", "kick", "view_pitch_kick", "shots"]
	r = _run(mg, mg_fields, [[360, true], [30, false], [400, false]])
	r["id"] = "mg_overheat"; runs.append(r)
	# ПКМ: короткая очередь и остывание без перегрева
	mg = _make("mg", 0.0, 1.0)
	r = _run(mg, mg_fields, [[60, true], [300, false]])
	r["id"] = "mg_short"; r["zoom"] = 1.0; runs.append(r)

	# --- Винтовка: нажатие каждый такт, пауза 0.225 с ---
	var rifle := _make("rifle")
	var rifle_fields := ["delay", "kick", "view_pitch_kick", "draw_t"]
	plan = []
	for i in 40: plan.append([1, false, {"trigger": true}])
	plan.append([20, false])
	r = _run(rifle, rifle_fields, plan)
	r["id"] = "rifle_taps"; runs.append(r)
	rifle = _make("rifle", 1.0, 1.0)
	r = _run(rifle, rifle_fields, [[1, false, {"trigger": true}], [30, false]])
	r["id"] = "rifle_crouch"; r["crouch"] = 1.0; r["zoom"] = 1.0; runs.append(r)

	# --- Оружие ещё не достали: draw_t < порога, выстрела нет ---
	var ak2 := _make("ak")
	ak2.draw_t = 0.0
	r = _run(ak2, ["draw_t", "cooldown", "ammo:mag"], [[1, false, {"trigger": true}], [30, true]])
	r["id"] = "ak_draw"; runs.append(r)
	out["runs"] = runs

	# --- РПГ: кулдаун и траектория ракеты ---
	out["rpg"] = await _rpg_vectors()

	if write:
		DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://tests/vectors"))
		var f := FileAccess.open(OUT, FileAccess.WRITE)
		f.store_string(JSON.stringify(out, "\t", false))
		f.close()
		print("[weapons_vectors] записан ", OUT)
	else:
		var f := FileAccess.open(OUT, FileAccess.READ)
		if f == null:
			failures += 1
			print("[weapons_vectors] FAIL: нет ", OUT)
		else:
			var saved: Variant = JSON.parse_string(f.get_as_text())
			var fresh: Variant = JSON.parse_string(JSON.stringify(out))
			var d := _diff(saved, fresh, "")
			if d != "":
				failures += 1
				print("[weapons_vectors] FAIL: ", d)
	print("[weapons_vectors] failures=", failures)
	get_tree().quit(failures)

func _rpg_vectors() -> Dictionary:
	var w := _make("rpg")
	var res := {"cooldown_vm": 0.0}
	shot_log = []; _tick = 0
	var launched := []
	w.launched.connect(func(o, s): launched.append([_v(o), s]))
	var rows: Array = []
	var plan := [[1, false, {"trigger": true}], [30, false, {"trigger": true}], [160, false, {"trigger": true}], [40, false]]
	# ракеты летят сами: пока считаем только кулдаун и пуски
	for step in plan:
		for i in int(step[0]):
			_tick_once(w, false, step[2] if (step.size() > 2 and i == 0) else {})
			rows.append([_r(w.cooldown), _r(w.kick), _r(w.view_pitch_kick), launched.size()])
	res["rows"] = rows
	res["launched"] = launched
	# Траектория: ракета в пустоте, потом ракета в стену.
	for n in get_children():
		if n.get("exclude") != null: n.queue_free()   # ракеты, пущенные во время прогона кулдауна
	await get_tree().physics_frame
	var world := Node3D.new(); add_child(world)
	var wall := StaticBody3D.new(); world.add_child(wall)
	var cs := CollisionShape3D.new(); var bs := BoxShape3D.new(); bs.size = Vector3(40, 40, 1); cs.shape = bs
	wall.add_child(cs); wall.global_position = Vector3(0, 0, -150)
	wall.name = "rocket_wall"
	var paths := []
	for case in [["miss", Vector3(0, 100, 0), Vector3(0, 0, -1)], ["wall", Vector3(0, 2, 0), Vector3(0.05, 0.05, -1).normalized()]]:
		var Rocket = load("res://scripts/weapons/rpg.gd").get_script_constant_map()["Rocket"]
		var rk = Rocket.new()
		rk.vel = case[2] * 70.0
		add_child(rk)
		rk.global_position = case[1]
		var path := []
		var last_age := 0.0
		var frames := 0
		while is_instance_valid(rk) and not rk.is_queued_for_deletion() and frames < 500:
			await get_tree().physics_frame
			frames += 1
			if is_instance_valid(rk) and not rk.is_queued_for_deletion():
				path.append(_v(rk.global_position))
		var boom := Vector3.INF
		for n in get_children():
			if n is Explosion: boom = n.global_position
		paths.append({"id": case[0], "origin": _v(case[1]), "velocity": _v(case[2] * 70.0), "frames": frames,
			"path": path, "explosion": _v(boom) if boom.is_finite() else null})
		for n in get_children():
			if n is Explosion: n.queue_free()
		await get_tree().physics_frame
	res["rockets"] = paths
	world.queue_free()
	return res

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
			if str(k).begins_with("rnd_"): continue   # случайные величины: только границы, их проверяет C# по формулам
			if not b.has(k): return "%s: нет %s" % [path, k]
			var r := _diff(a[k], b[k], path + "/" + str(k))
			if r != "": return r
		return ""
	return "" if a == b else "%s: %s != %s" % [path, a, b]
