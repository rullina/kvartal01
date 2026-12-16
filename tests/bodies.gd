extends Node3D
## Тест «гора тел»: SWAT вбегают в холл школы (3×… коридор + холл) и гибнут один за другим.
## Замер физики, число активных тел, устойчивость кучи, высота, потери за мир.
## godot --headless --fixed-fps 60 res://tests/bodies.tscn -- --n=60 --rate=6 [--shots=/tmp/b] [--kind=swat]
## Стенд ничего не знает про менеджер тел: он подключается сам из actor.gd (если файл есть).

const BodyManager := preload("res://scripts/actors/body_manager.gd")
var n_total := 60
var rate := 6.0
var kind := "swat"
var naive := false
var verbose := false
var use_pool := false
var cull := false
var inpile := false   # все умирают стоя в одной точке: проверка рэгдоллов, начатых внутри кучи
const ActorPool := preload("res://scripts/actors/actor_pool.gd")
var shots_dir := ""
var cam: Camera3D
var spawned: Array = []
var t := 0.0
var spawn_acc := 0.0
var samples: Array = []
var spawn_us: Array = []
var phase := "spawn"
var settle_t := 0.0
var snap_a: Array = []
var failures := 0
var _shot_i := 0
var _last_us := 0
var _acc_ms := 0.0
var _acc_n := 0

func _ready() -> void:
	seed(4242)
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--n="): n_total = int(a.substr(4))
		elif a.begins_with("--rate="): rate = float(a.substr(7))
		elif a.begins_with("--kind="): kind = a.substr(7)
		elif a == "--naive": naive = true
		elif a == "--verbose": verbose = true
		elif a == "--pool": use_pool = true
		elif a == "--cull": cull = true
		elif a == "--inpile": inpile = true
		elif a == "--nomanager": BodyManager.enabled = false
		elif a.begins_with("--shots="): shots_dir = a.substr(8)
	Ballistics.clear()
	_world()
	if cull:
		BodyManager.max_corpses = 24
		cam.global_position = Vector3(0.8, 5.6, 2.2)
		cam.look_at(Vector3(0.0, 1.0, 40.0))      # камера смотрит от кучи: все трупы вне кадра
	if use_pool:
		ActorPool.warm(get_tree(), kind, n_total)
		while ActorPool.of(get_tree()).count(kind) > 0 and ActorPool.of(get_tree()).built < n_total:
			await get_tree().process_frame
	await get_tree().physics_frame

func _box(pos: Vector3, size: Vector3, col := Color(0.55, 0.55, 0.52)) -> void:
	var sb := StaticBody3D.new(); sb.collision_layer = 1; sb.position = pos
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = size; cs.shape = sh; sb.add_child(cs)
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = size; mi.mesh = bm
	var m := StandardMaterial3D.new(); m.albedo_color = col; mi.material_override = m
	sb.add_child(mi); add_child(sb)

func _world() -> void:
	var we := WorldEnvironment.new(); var env := Environment.new()
	env.background_mode = Environment.BG_COLOR; env.background_color = Color(0.1, 0.12, 0.16)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; env.ambient_light_color = Color(0.6, 0.62, 0.7); env.ambient_light_energy = 0.8
	we.environment = env; add_child(we)
	var sun := DirectionalLight3D.new(); sun.rotation_degrees = Vector3(-55, 30, 0); sun.light_energy = 1.2; add_child(sun)
	# холл 8×10 (x -4..4, z -6..4), коридор x -1.5..1.5 уходит на север до z=-24; вход с юга z=4..8
	_box(Vector3(0, -0.25, -8), Vector3(40, 0.5, 40), Color(0.45, 0.43, 0.4))
	_box(Vector3(-4.25, 1.5, -1), Vector3(0.5, 3, 10), Color(0.7, 0.7, 0.66))
	_box(Vector3(4.25, 1.5, -1), Vector3(0.5, 3, 10), Color(0.7, 0.7, 0.66))
	_box(Vector3(-2.75, 1.5, -6.25), Vector3(2.9, 3, 0.5), Color(0.7, 0.7, 0.66))
	_box(Vector3(2.75, 1.5, -6.25), Vector3(2.9, 3, 0.5), Color(0.7, 0.7, 0.66))
	_box(Vector3(-1.75, 1.5, -15), Vector3(0.5, 3, 18), Color(0.7, 0.7, 0.66))
	_box(Vector3(1.75, 1.5, -15), Vector3(0.5, 3, 18), Color(0.7, 0.7, 0.66))
	# вход с юга шириной 2.4
	_box(Vector3(-3.0, 1.5, 4.25), Vector3(2.0, 3, 0.5), Color(0.7, 0.7, 0.66))
	_box(Vector3(3.0, 1.5, 4.25), Vector3(2.0, 3, 0.5), Color(0.7, 0.7, 0.66))
	# колонна, парты у стены, ступеньки
	_box(Vector3(-2.2, 1.5, -1.5), Vector3(0.5, 3, 0.5), Color(0.6, 0.6, 0.6))
	_box(Vector3(3.2, 0.4, -3.5), Vector3(1.3, 0.8, 0.6), Color(0.5, 0.35, 0.2))
	_box(Vector3(0.0, 0.1, -9.0), Vector3(2.9, 0.2, 0.6), Color(0.5, 0.5, 0.5))
	_box(Vector3(0.0, 0.2, -9.6), Vector3(2.9, 0.4, 0.6), Color(0.5, 0.5, 0.5))
	cam = Camera3D.new(); cam.fov = 70; add_child(cam)
	cam.global_position = Vector3(0.8, 5.6, 2.2)
	cam.look_at(Vector3(-0.2, 0.2, -2.6))

func _spawn_one() -> void:
	var t0 := Time.get_ticks_usec()
	var a
	if use_pool:
		a = ActorPool.take(get_tree(), kind, self, Vector3(randf_range(-0.9, 0.9), 0.0, 5.5))
	else:
		a = load("res://scenes/actors/actor.tscn").instantiate()
		a.position = Vector3(randf_range(-0.9, 0.9), 0.0, 5.5)
		a.configure(kind)
		add_child(a)
	spawn_us.append(Time.get_ticks_usec() - t0)
	spawned.append(a)
	if inpile:
		a.global_position = Vector3(randf_range(-0.3, 0.3), 0.0, -1.5 + randf_range(-0.3, 0.3))
		await get_tree().create_timer(0.1, false).timeout
	else:
		a.run_to(Vector3(randf_range(-3.0, 3.0), 0, randf_range(-5.0, -1.0)))
		await get_tree().create_timer(randf_range(0.45, 1.3), false).timeout
	# смерть: попадание очереди в случайную кость, импульс по ходу движения
	var hb: PhysicalBone3D = a.hitboxes[randi() % a.hitboxes.size()]
	var dir := Vector3(randf_range(-0.4, 0.4), 0.15, randf_range(-1.0, -0.5)).normalized()
	a._die(dir, randf_range(30.0, 70.0), hb, hb.global_position)
	if naive: _naive_collide(a)

## Наивное решение: тела друг с другом сталкиваются (маска +16), внутри одного человека — исключения.
func _naive_collide(a) -> void:
	for i in a.hitboxes.size():
		var hb: PhysicalBone3D = a.hitboxes[i]
		hb.collision_mask |= 16
		for j in range(i + 1, a.hitboxes.size()):
			hb.add_collision_exception_with(a.hitboxes[j])

func _positions() -> Array:
	var out := []
	for a in spawned:
		if not is_instance_valid(a): continue
		var p := []
		for hb in a.hitboxes: p.append((hb as Node3D).global_position)
		out.append(p)
	return out

func _physics_process(dt: float) -> void:
	t += dt
	if phase == "spawn":
		spawn_acc += dt * rate
		while spawn_acc >= 1.0 and spawned.size() < n_total:
			spawn_acc -= 1.0
			_spawn_one()
		if spawned.size() >= n_total:
			phase = "settle"; settle_t = 0.0
			print("[bodies] all spawned at t=%.1f" % t)
	elif phase == "settle":
		settle_t += dt
		if is_equal_approx(snappedf(settle_t, 0.0166), snappedf(11.0, 0.0166)) or (snap_a.is_empty() and settle_t >= 11.0):
			snap_a = _positions()
		if settle_t >= 14.0 and phase == "settle":
			phase = "extras"
			_report_pile()
			_extras()
	var now_us := Time.get_ticks_usec()
	if _last_us > 0: _acc_ms += (now_us - _last_us) / 1000.0; _acc_n += 1
	_last_us = now_us
	if int(round(t * 60)) % 30 == 0 and _acc_n > 0:
		var ps := PhysicsServer3D
		samples.append({"t": t, "phys": _acc_ms / _acc_n, "proc": 0.0,
			"act": ps.get_process_info(PhysicsServer3D.INFO_ACTIVE_OBJECTS),
			"pairs": ps.get_process_info(PhysicsServer3D.INFO_COLLISION_PAIRS),
			"isl": ps.get_process_info(PhysicsServer3D.INFO_ISLAND_COUNT)})
		var s: Dictionary = samples.back()
		if verbose: print("[bodies] t=%5.1f frame=%5.2fms" % [s.t, s.phys])
		_acc_ms = 0.0; _acc_n = 0
	if shots_dir != "" and int(round(t * 60)) in [360, 540]:
		_shoot()

func _shoot() -> void:
	var img := get_viewport().get_texture().get_image()
	if img == null: return
	DirAccess.make_dir_recursive_absolute(shots_dir)
	img.save_png("%s/b_%02d.png" % [shots_dir, _shot_i]); _shot_i += 1

func _check(ok: bool, what: String) -> void:
	if not ok: failures += 1
	print("[check] ", "OK " if ok else "FAIL ", what)

func _wait(sec: float) -> void:
	await get_tree().create_timer(sec, false).timeout

func _all_frozen() -> bool:
	for a in spawned:
		if is_instance_valid(a) and not a.frozen: return false
	return true

## Поведение менеджера: пробуждение от пули и взрыва, падение с высоты, точность позы.
func _extras() -> void:
	var mgr = get_tree().get_first_node_in_group("body_manager")
	if mgr == null:
		_finish(); return
	var wait_t := 0.0
	while not _all_frozen() and wait_t < 20.0:
		await _wait(0.5); wait_t += 0.5
	_check(_all_frozen(), "pile frozen before extras (%s)" % str(mgr.stats()))
	if cull:
		_check(mgr.order.size() <= BodyManager.max_corpses and mgr.removed_n >= n_total - BodyManager.max_corpses, "corpse cap: %d kept, %d removed" % [mgr.order.size(), mgr.removed_n])
		_finish(); return
	# 1. выстрел в замороженный труп: просыпается, дёргается, засыпает снова
	var tgt = spawned[spawned.size() - 1]
	var hb: PhysicalBone3D = tgt.hitboxes[2]
	var info := {"position": hb.global_position, "normal": Vector3.UP, "velocity": Vector3(0, 0, -80), "damage": 12.0, "source": "rifle"}
	hb.bullet_hit(info)
	_check(not tgt.frozen, "bullet wakes a frozen corpse")
	await _wait(1.0)
	await _wait(7.0)
	_check(tgt.frozen, "corpse sleeps again after the hit")
	# 2. взрыв: все рядом просыпаются, никто не улетает за мир, потом всё засыпает
	var c: Vector3 = (spawned[0].hitboxes[0] as Node3D).global_position
	for a in spawned:
		if is_instance_valid(a): a.apply_blast(c + Vector3(0.0, 0.2, 0.0), 0.9)
	var st: Dictionary = mgr.stats()
	_check(st.frozen < spawned.size(), "blast wakes corpses (frozen %d of %d)" % [st.frozen, spawned.size()])
	var t_end := 0.0
	while not _all_frozen() and t_end < 40.0:
		await _wait(0.5); t_end += 0.5
	_check(_all_frozen(), "all corpses frozen again %.1fs after the blast" % t_end)
	var far := 0.0
	var low := 0
	for a in spawned:
		if not is_instance_valid(a): continue
		var p: Vector3 = (a.hitboxes[0] as Node3D).global_position
		far = maxf(far, p.distance_to(c))
		if p.y < -0.3: low += 1
	_check(low == 0, "nothing fell below the floor after the blast")
	_check(far < 20.0, "blast throws bodies %.1f m at most" % far)
	# 3. падение с высоты: в воздухе не замораживать
	var fall = load("res://scenes/actors/actor.tscn").instantiate()
	fall.position = Vector3(0, 7.0, -12.0)
	fall.configure(kind)
	add_child(fall)
	await get_tree().physics_frame
	await get_tree().physics_frame
	fall._die(Vector3.FORWARD, 5.0, fall.hitboxes[0], fall.hitboxes[0].global_position)
	await _wait(1.0)
	_check(not fall.frozen, "falling corpse is not frozen in the air")
	var guard := 0.0
	while not fall.frozen and guard < 20.0:
		await _wait(0.5); guard += 0.5
	var fy: float = (fall.hitboxes[0] as Node3D).global_position.y
	_check(fall.frozen and fy < 1.0 and fy > -0.2, "falling corpse froze on the floor (y=%.2f after %.1fs)" % [fy, guard])
	spawned.append(fall)
	print("[bodies] manager ", mgr.stats())
	_check(mgr.stats().freeze_dev_mm < 25.0, "freeze keeps bone positions within 25 mm (%.1f)" % mgr.stats().freeze_dev_mm)
	_finish()

func _report_pile() -> void:
	var now := _positions()
	var drift := 0.0
	var hmax := 0.0
	var lost := 0
	var nan := 0
	for i in now.size():
		var lowest := 99.0
		for j in now[i].size():
			var p: Vector3 = now[i][j]
			if is_nan(p.x): nan += 1; continue
			hmax = maxf(hmax, p.y)
			lowest = minf(lowest, p.y)
			if not snap_a.is_empty(): drift = maxf(drift, p.distance_to(snap_a[i][j]))
		if lowest < -0.3: lost += 1
	var ph := []; var pr := []; var late := []
	for s in samples:
		ph.append(s.phys); pr.append(s.proc)
		if s.t > t - 3.0: late.append(s.phys)
	var mean := func(a: Array): 
		var x := 0.0
		for v in a: x += v
		return x / maxf(a.size(), 1)
	var pk_ph := 0.0
	for v in ph: pk_ph = maxf(pk_ph, v)
	var sp := 0.0; var sp_max := 0.0
	for v in spawn_us: sp += v; sp_max = maxf(sp_max, v)
	var last: Dictionary = samples.back()
	var mgr = get_tree().get_first_node_in_group("body_manager")
	if mgr: print("[bodies] manager ", mgr.stats())
	print("[bodies] RESULT n=%d frame_peak=%.2fms frame_mean=%.2fms settled_frame=%.2fms spawn_mean=%.1fms spawn_max=%.1fms pile_top=%.2fm drift_last3s=%.1fmm lost=%d nan=%d" % [
		spawned.size(), pk_ph, mean.call(ph), mean.call(late), sp / spawn_us.size() / 1000.0, sp_max / 1000.0, hmax, drift * 1000.0, lost, nan])
	_check(lost == 0 and nan == 0, "no body lost below the floor or NaN")
	if shots_dir != "": _shoot()

func _finish() -> void:
	print("[bodies] failures=%d" % failures)
	get_tree().quit(failures)
