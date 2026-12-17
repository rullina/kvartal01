class_name SchoolStrafe
extends Node
## Сцена бега по коридору 2 этажа под огнём вертолёта (сборка 22). Вертолёт Ми-35 висит снаружи, севернее
## здания, и бьёт очередями через окна коридора по южной стене, дверям, потолку и полу перед игроком.
## Прицельные пули редки и слабы: смысл в шуме, разрушении и давлении, а не в убийстве. Бег ограничен.
## Бит 6. Ярик держится впереди и ждёт на повороте. Рядом с 203 начинается постановка баррикады.

signal finished

const ActorPool := preload("res://scripts/actors/actor_pool.gd")
const Gore := preload("res://scripts/actors/gore.gd")
const F2 := 4.35
const HOVER := Vector3(-4.0, 10.0, -17.0)
const WINDOWS_X := [-15.1, -12.4, -9.7, -7.0, -4.3, -1.6, 1.0, 3.7]
const WIN_Y := 6.27
const WIN_Z := 2.2
const WALL_Z := 5.9
const STAIR_X := 2.4
const RUN_CAP := 0.35

var game: Node
var heli: Heli
var active := false
var t := 0.0
var gap := 2.4
var burst_left := 0
var burst_kind := "rake"
var burst_acc := 0.0
var burst_u := 0.0
var burst_total := 1
var burst_x0 := 0.0
var burst_x1 := 0.0
var rate := 30.0
var rounds_fired := 0
var ground_rounds := 0
var lamps_fallen := 0
var _said := {}
var crowd: Array = []
var crowd_spawned := false
var rocket_done := false
var chem_done := false
var outside_blasts := 0
var _outside_t := 7.0
var lamps_swung := 0
var ground_left := 0
var ground_gap := 2.0
var ground_acc := 0.0
var ground_x := 0.0
var _plaster: CPUParticles3D
var _dust: CPUParticles3D
var _papers: CPUParticles3D
var _next_line := {}
var _revive := 0.0
var _run_cap := 1.0
var _leader_calls := true
const GOAL := "За Яриком по коридору к кабинету 203"

func start(g: Node) -> void:
	game = g
	var h = game.story.get("heli2")
	if h == null or not is_instance_valid(h):
		h = Heli.new(); h.configure("gunship"); game.add_child(h)
		h.global_position = HOVER + Vector3(-40, 8, -30)
	heli = h
	heli.manual_fire = true
	heli.weapons_free = false
	heli.hover_at(HOVER)
	heli.search_override = Vector3(-4.0, F2 + 1.0, 4.0)
	_leader_calls = game.yarik_combat.leader.calls_enabled
	_run_cap = game.player.run_cap
	game.player.run_cap = RUN_CAP
	game.story.timeline.overlay.objective = GOAL
	game.player.downed.connect(_downed)
	active = true
	t = 0.0
	_yarik_start()
	_atmosphere()
	_place_doors()
	print("[strafe] start")

func stop() -> void:
	if not active: return
	active = false
	game.yarik_combat.leader.halt()
	game.yarik_combat.actions.cancel()
	game.yarik_combat.leader.calls_enabled = _leader_calls
	game.player.downed.disconnect(_downed)
	game.story.timeline.overlay.objective = ""
	if is_instance_valid(heli):
		heli.manual_fire = false
		heli.search_override = Vector3.INF
	game.player.run_cap = _run_cap
	for n in [_plaster, _dust, _papers]:
		if is_instance_valid(n): n.emitting = false

func _yarik_start() -> void:
	game.yarik.show()
	var route: Array[Vector3] = [
		game.school.hatch.descend_path()[3],
		Vector3(-19.7, F2, 2.7), Vector3(-18.6, F2, 3.6),
		Vector3(-9.1, F2, 3.6), Vector3(1.5, F2, 4.2),
	]
	# Реплики задаёт маршрут, случайный оклик не должен оборвать их на полуслове.
	game.yarik_combat.leader.calls_enabled = false
	game.yarik_combat.actions.lead(route)

func _downed() -> void:
	_revive = 2.2
	game.yarik_combat.leader.halt()
	game.story.timeline.overlay.objective = ""
	game.hud.downed_label.text = "Возврат к люку…"

func _restart_run() -> void:
	# Мир сохраняется: не создаём вторую толпу, новые двери или второй вертолёт.
	game.episode.restore_player(game.school.hatch.descend_path()[4] + Vector3.UP * 0.02, PI)
	game.story.timeline.overlay.objective = GOAL
	_next_line.clear()
	_said.erase("a")
	t = 0.0
	gap = 2.4
	burst_left = 0
	ground_left = 0
	_yarik_start()

func _process(dt: float) -> void:
	if not active or game == null: return
	if _revive > 0.0:
		_revive -= dt
		if _revive <= 0.0: _restart_run()
		return
	t += dt
	var p: Vector3 = game.player.global_position
	# Цель доступна и при повороте прямо в 203 до пересечения линии у лестницы.
	var at_door := absf(p.x - SchoolDefense.DOOR.x) < 0.85 and p.z >= SchoolDefense.DOOR.z - 0.7
	if p.y > 4.0 and p.y < 5.5 and (p.x > STAIR_X or at_door):
		stop()
		finished.emit()
		return
	_follow_atmosphere(p)
	_script_events(p)
	if not _next_line.is_empty() and game.yarik.talking <= 0.0:
		game.yarik.say(_next_line.voice, _next_line.text, _next_line.duration)
		_next_line.clear()
	_ground_fire(dt, p)
	if not is_instance_valid(heli):
		return
	# огонь начинается, когда игрок вышел в основной коридор, и не раньше чем через 2 с после старта
	var in_corridor := p.z > 1.6 and p.y > 4.0
	if burst_left <= 0:
		if t < 2.0 or not in_corridor: return
		gap -= dt
		if gap <= 0.0: _start_burst(p)
		return
	burst_acc += dt * rate
	while burst_acc >= 1.0 and burst_left > 0:
		burst_acc -= 1.0; burst_left -= 1
		_round(p)
	if burst_left <= 0:
		gap = randf_range(0.7, 1.5)

func _start_burst(p: Vector3) -> void:
	var r := randf()
	burst_kind = "rake" if r < 0.45 else ("wall" if r < 0.8 else "floor")
	burst_total = randi_range(26, 46); burst_left = burst_total; burst_acc = 0.0
	# бьём по участку впереди игрока (игрок бежит на восток) и чуть позади
	burst_x0 = clampf(p.x + randf_range(-1.0, 3.0), -16.0, 5.5)
	burst_x1 = clampf(p.x + randf_range(5.0, 11.0), -16.0, 7.0)
	if randf() < 0.3:
		var tmp := burst_x0; burst_x0 = burst_x1; burst_x1 = tmp
	VehFx.shake(get_tree(), 0.1)
	_burst_fx(burst_x0, burst_x1)
	_lamps_react(burst_x0, burst_x1)

func _round(p: Vector3) -> void:
	var u := 1.0 - float(burst_left) / float(burst_total)
	var x := lerpf(burst_x0, burst_x1, u) + randf_range(-0.6, 0.6)
	var o: Vector3 = (heli.parts.muzzle as Node3D).global_position
	var aim := Vector3.ZERO
	match burst_kind:
		"rake":   # через окно в южную стену: продолжаем линию вертолёт → центр окна
			var wx := _nearest_window(x)
			var wc := Vector3(wx + randf_range(-0.35, 0.35), WIN_Y + randf_range(-0.5, 0.5), WIN_Z)
			var d := (wc - o)
			aim = o + d * ((WALL_Z - o.z) / d.z)
		"wall":
			aim = Vector3(x, F2 + randf_range(0.6, 3.2), WALL_Z)
		_:
			aim = Vector3(x, F2 + 0.05, randf_range(2.6, 5.4))
	var dmg := -1.0
	# редкая «прицельная» пуля с небольшим промахом и слабым уроном: давление, а не смерть
	if randf() < 0.035 and game.player.hp > 35.0:
		aim = p + Vector3(randf_range(-0.5, 0.5), randf_range(0.5, 1.4), randf_range(-0.4, 0.4))
		dmg = 4.0
	heli.fire_manual(aim, dmg, "gunship")
	rounds_fired += 1

func _nearest_window(x: float) -> float:
	var best: float = WINDOWS_X[0]
	for w in WINDOWS_X:
		if absf(w - x) < absf(best - x): best = w
	return best

# ---------------------------------------------------------------- частицы и огонь снизу
func _quad_mat(c: Color, billboard := false, unshaded := false) -> StandardMaterial3D:
	if billboard: return SoftDust.mat(c)
	var m := StandardMaterial3D.new(); m.albedo_color = c; m.cull_mode = BaseMaterial3D.CULL_DISABLED
	if c.a < 1.0: m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	if unshaded: m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	return m

func _make_ps(name: String, amount: int, life: float, size: Vector2, col: Color, billboard := false) -> CPUParticles3D:
	var ps := CPUParticles3D.new(); ps.name = name
	ps.amount = amount; ps.lifetime = life; ps.preprocess = life * 0.5
	ps.emission_shape = CPUParticles3D.EMISSION_SHAPE_BOX
	ps.emission_box_extents = Vector3(10.0, 0.05, 2.0)
	ps.direction = Vector3.DOWN; ps.spread = 25.0
	ps.angular_velocity_min = -180; ps.angular_velocity_max = 180
	var q := QuadMesh.new(); q.size = size
	q.material = _quad_mat(col, billboard, billboard)
	ps.mesh = q
	ps.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(ps)
	return ps

## Постоянная атмосфера коридора: сыплется штукатурка, висит пыль, кружатся бумаги. Следует за игроком.
func _atmosphere() -> void:
	if _plaster == null:
		_plaster = _make_ps("Plaster", 160, 2.6, Vector2(0.05, 0.04), Color(0.82, 0.8, 0.75), false)
		_plaster.initial_velocity_min = 0.0; _plaster.initial_velocity_max = 0.6
		_plaster.gravity = Vector3(0, -2.6, 0)
		_dust = _make_ps("Dust", 46, 7.0, Vector2(1.6, 1.6), Color(0.85, 0.84, 0.8, 0.07), true)
		_dust.emission_box_extents = Vector3(11.0, 1.6, 1.8)
		_dust.initial_velocity_min = 0.05; _dust.initial_velocity_max = 0.35
		_dust.gravity = Vector3(0.06, -0.03, 0.0); _dust.direction = Vector3.RIGHT; _dust.spread = 120.0
		_dust.scale_amount_min = 0.7; _dust.scale_amount_max = 1.6
		_papers = _make_ps("Papers", 28, 5.0, Vector2(0.15, 0.21), Color(0.95, 0.95, 0.92), false)
		_papers.emission_box_extents = Vector3(9.0, 0.6, 1.6)
		_papers.initial_velocity_min = 0.2; _papers.initial_velocity_max = 1.5
		_papers.gravity = Vector3(0.0, -0.7, 0.0); _papers.damping_min = 0.4; _papers.damping_max = 1.0
		_papers.angular_velocity_min = -420; _papers.angular_velocity_max = 420
	for n in [_plaster, _dust, _papers]: n.emitting = true

func _follow_atmosphere(p: Vector3) -> void:
	if _plaster == null: return
	var cx := clampf(p.x + 3.0, -14.0, 6.0)
	_plaster.global_position = Vector3(cx, 8.1, 4.0)
	_dust.global_position = Vector3(cx, F2 + 1.6, 4.0)
	_papers.global_position = Vector3(cx, F2 + 1.6, 4.0)

func _puff(pos: Vector3, amount: int, size: Vector2, col: Color, speed: float, life := 1.6, billboard := false) -> void:
	var ps := _make_ps("Puff", amount, life, size, col, billboard)
	ps.preprocess = 0.0; ps.one_shot = true; ps.explosiveness = 0.95
	ps.emission_box_extents = Vector3(0.5, 0.3, 0.5)
	ps.direction = Vector3.UP; ps.spread = 100.0
	ps.initial_velocity_min = speed * 0.3; ps.initial_velocity_max = speed
	ps.gravity = Vector3(0, -5.0 if not billboard else -0.1, 0)
	ps.global_position = pos
	ps.emitting = true
	get_tree().create_timer(life + 0.5, false).timeout.connect(ps.queue_free)

## Начало очереди: с потолка рушится штукатурка, коридор заволакивает пылью и мусором.
func _burst_fx(x0: float, x1: float) -> void:
	for i in 3:
		var x := lerpf(x0, x1, randf())
		_puff(Vector3(x, 7.9, randf_range(3.0, 5.0)), 55, Vector2(0.08, 0.06), Color(0.8, 0.78, 0.72), 3.0, 1.8)
		_puff(Vector3(x, F2 + 1.8, randf_range(3.0, 5.0)), 4, Vector2(2.2, 2.2), Color(0.8, 0.79, 0.74, 0.16), 1.6, 3.4, true)
	_puff(Vector3(lerpf(x0, x1, 0.5), F2 + 1.4, 3.5), 24, Vector2(0.16, 0.22), Color(0.95, 0.95, 0.92), 5.0, 2.6)

func _ground_fire(dt: float, p: Vector3) -> void:
	if t < 3.0 or p.y < 4.0: return
	if ground_left <= 0:
		ground_gap -= dt
		if ground_gap <= 0.0:
			ground_left = randi_range(6, 12); ground_acc = 0.0
			ground_x = clampf(p.x + randf_range(-3.0, 9.0), -15.0, 4.0)
			ground_gap = randf_range(1.4, 3.2)
			Sfx.play_at("report", Vector3(ground_x, 1.0, -6.0), -8.0)
		return
	ground_acc += dt * 11.0
	while ground_acc >= 1.0 and ground_left > 0:
		ground_acc -= 1.0; ground_left -= 1
		var o := Vector3(ground_x + randf_range(-1.5, 1.5), randf_range(0.7, 1.6), randf_range(-9.0, -4.0))
		var wx := _nearest_window(o.x + randf_range(-1.0, 3.0))
		var wc := Vector3(wx + randf_range(-0.4, 0.4), WIN_Y + randf_range(-0.6, 0.6), WIN_Z)
		var dir := (wc - o).normalized()
		dir += Vector3(randf_range(-0.012, 0.012), randf_range(-0.01, 0.01), randf_range(-0.012, 0.012))
		Ballistics.fire(o, dir.normalized() * 170.0, 2.0, 0.0, 2.5, "police", true)
		ground_rounds += 1

# ---------------------------------------------------------------- светильники коридора
## Очередь трясёт светильники и гасит/мигает свет; один-два срываются и падают впереди игрока.
func _lamps_react(x0: float, x1: float) -> void:
	var p: Vector3 = game.player.global_position
	var lo := minf(x0, x1) - 3.0; var hi := maxf(x0, x1) + 3.0
	for l in game.school.corridor_lamps:
		if not is_instance_valid(l) or not l.visible: continue
		var x: float = l.global_position.x
		if x < lo or x > hi: continue
		lamps_swung += 1
		var tw := create_tween()
		var a := randf_range(0.18, 0.34) * (1.0 if randf() < 0.5 else -1.0)
		tw.tween_property(l, "rotation:z", a, 0.12)
		tw.tween_property(l, "rotation:z", -a * 0.6, 0.3)
		tw.tween_property(l, "rotation:z", a * 0.3, 0.4)
		tw.tween_property(l, "rotation:z", 0.0, 0.5)
		# падает: впереди игрока, не больше трёх за сцену
		if lamps_fallen < 3 and x > p.x + 2.5 and x < p.x + 11.0 and randf() < 0.22:
			_drop_lamp(l)
	# мигание света
	for li in game.school.lights:
		if is_instance_valid(li) and li.global_position.y > 7.5 and li.global_position.z > 1.5 and li.global_position.z < 6.5:
			var e: float = li.get_meta("energy", 1.2)
			var tw2 := create_tween()
			tw2.tween_property(li, "light_energy", e * 0.15, 0.05)
			tw2.tween_property(li, "light_energy", e, 0.12)
			tw2.tween_property(li, "light_energy", e * 0.4, 0.06)
			tw2.tween_property(li, "light_energy", e, 0.2)

## Одна читаемая точка даже в прохождении без случайного падения.
func _lamp_ahead(p: Vector3) -> void:
	var closest: Node3D
	var best := 9.0
	for lamp in game.school.corridor_lamps:
		if not is_instance_valid(lamp) or not lamp.visible: continue
		var dx: float = lamp.global_position.x - p.x
		if dx > 3.0 and dx < best:
			best = dx
			closest = lamp
	if closest: _drop_lamp(closest)

func _drop_lamp(l: Node3D) -> void:
	lamps_fallen += 1
	var sz: Vector3 = l.get_meta("size", Vector3(1.25, 0.08, 0.28))
	var rb := RigidBody3D.new(); rb.mass = 6.0; rb.collision_layer = 1; rb.collision_mask = 1
	var cs := CollisionShape3D.new(); var bx := BoxShape3D.new(); bx.size = sz + Vector3(0.04, 0.08, 0.04); cs.shape = bx; rb.add_child(cs)
	game.add_child(rb)
	rb.global_transform = l.global_transform
	for c in l.get_children():
		if c is MeshInstance3D: c.reparent(rb)
	l.visible = false
	rb.angular_velocity = Vector3(randf_range(-2, 2), randf_range(-1, 1), randf_range(-2, 2))
	# искры и звук при ударе об пол
	get_tree().create_timer(0.55, false).timeout.connect(func():
		if is_instance_valid(rb):
			Sfx.play_at("metal", rb.global_position, 0.0)
			VehFx.shake(get_tree(), 0.25)
			_puff(rb.global_position, 30, Vector2(0.03, 0.03), Color(1.0, 0.8, 0.4), 4.0, 0.9))
	get_tree().create_timer(30.0, false).timeout.connect(func(): if is_instance_valid(rb): rb.queue_free())

# ---------------------------------------------------------------- сценарные события забега
func _say(key: String, text: String, dur := 2.8) -> void:
	if _said.has(key) or game.yarik == null: return
	_said[key] = true
	# При быстром беге остаётся одна ближайшая по смыслу команда.
	_next_line = {"voice": "run_" + key, "text": text, "duration": dur}

func _script_events(p: Vector3) -> void:
	if p.y < 4.0: return
	if t > 1.2: _say("a", "Не тормози! Он сбоку идёт, газуй!")
	if p.x > -14.0: _say("b", "Ёб твою мать, к левой стене жмись!")
	if p.x > -12.5 and lamps_fallen == 0: _lamp_ahead(p)
	if p.x > -10.5 and not crowd_spawned: _spawn_crowd()
	if p.x > -8.0: _say("c", "Назад, блядь! В сторону, не лезь под пули!")
	if lamps_fallen > 0: _say("d", "Перепрыгивай, блядь! Давай к залу!")
	if t > 2.4 and p.x > -19.0 and not chem_done: _chem_explosion()
	_outside_t -= get_process_delta_time()
	if _outside_t <= 0.0 and outside_blasts < 4 and p.x > -14.0 and p.x < 0.0:
		_outside_t = randf_range(6.0, 9.0)
		_outside_blast(p)
	if p.x > -2.5 and not rocket_done: _rocket()
	if rocket_done and p.x > 0.0: _say("e", "Сюда! За угол, пока этот пидор разворачивается!", 3.0)

## Из кабинета 202 выбегают взрослые (панику показываем, вертолёт одного убивает).
func _spawn_crowd() -> void:
	crowd_spawned = true
	for l in doors:
		if is_instance_valid(l) and absf(l.global_position.x + 9.1) < 0.6: l.knock_out(Vector3(0, 0, -1))
	var route: Array[Vector3] = [Vector3(-9.1, F2, 5.6), Vector3(-9.0, F2, 3.6), Vector3(-19.0, F2, 3.4), Vector3(-26.5, F2, 3.0)]
	for i in 4:
		var a: Node = ActorPool.take(get_tree(), "civilian", game)
		a.use_nav = false
		a.global_position = Vector3(-9.1 + randf_range(-0.4, 0.4), F2 + 0.05, 7.2 + i * 0.9)
		a.fleeing = true
		crowd.append(a)
		_civ_run(a, route, i)
		await get_tree().create_timer(0.35, false).timeout
	await get_tree().create_timer(1.4, false).timeout
	# вертолёт «достаёт» одного из бегущих
	if crowd.size() > 2 and is_instance_valid(crowd[2]) and crowd[2].alive:
		var c: Node = crowd[2]
		var pel: PhysicalBone3D = c.hitboxes[0]
		Gore.spray(game, c.global_position + Vector3(0, 1.2, 0), Vector3(0, 0, 1), 18)
		c._die(Vector3(0.3, 0.2, 1.0).normalized(), 60.0, pel, pel.global_position, false)
		VehFx.shake(get_tree(), 0.2)

func _civ_run(a: Node, route: Array[Vector3], i: int) -> void:
	await get_tree().create_timer(0.1 * i, false).timeout
	for w in route:
		if not is_instance_valid(a) or not a.alive: return
		a.run_to(w + Vector3(0, 0, randf_range(-0.5, 0.5)))
		a._scream(1.4) if randf() < 0.5 else null
		var tt := 0.0
		while is_instance_valid(a) and a.alive and a.has_goal and tt < 8.0:
			await get_tree().physics_frame
			while get_tree().paused: await get_tree().physics_frame
			tt += get_physics_process_delta_time()
	if is_instance_valid(a) and a.alive:
		a.crouch_wanted = true

## Ракета Ми-35 в торец коридора позади: ударная волна, пыль, обвал потолка.
func _rocket() -> void:
	rocket_done = true
	var pos := Vector3(-11.0, F2 + 1.2, 4.0)
	await get_tree().create_timer(0.4, false).timeout
	Explosion.spawn(game, pos, 0.55)
	game.school.blast(pos + Vector3(0, 1.0, 0), 2.6, 22.0)
	_blast_doors(pos, 9.0)
	VehFx.shake(get_tree(), 0.9)
	Sfx.concussion(0.5)
	_puff(pos + Vector3(2, 1.5, 0), 90, Vector2(0.10, 0.08), Color(0.8, 0.78, 0.72), 7.0, 2.4)
	_puff(pos + Vector3(2, 0.5, 0), 6, Vector2(3.0, 3.0), Color(0.8, 0.79, 0.74, 0.25), 2.2, 4.0, true)

## Кабинет химии у люка рвёт за спиной: стена в коридор вылетает, пыль и обломки.
func _chem_explosion() -> void:
	chem_done = true
	var pos := Vector3(-22.0, F2 + 1.3, 6.4)
	Explosion.spawn(game, pos + Vector3(0, 0, 1.5), 0.5)
	game.school.blast(Vector3(-21.5, F2 + 1.3, 6.0), 2.2, 18.0)
	_blast_doors(Vector3(-21.0, F2 + 1.0, 5.0), 5.0)
	VehFx.shake(get_tree(), 0.7)
	Sfx.concussion(0.35)
	_puff(Vector3(-21.5, F2 + 1.4, 4.5), 80, Vector2(0.10, 0.08), Color(0.8, 0.78, 0.72), 6.0, 2.2)
	_puff(Vector3(-21.5, F2 + 1.0, 4.5), 5, Vector2(3.5, 3.5), Color(0.8, 0.79, 0.74, 0.3), 2.4, 4.5, true)
	_say("chem", "Ёбаный в рот! Химию рвёт, не оглядывайся!", 2.6)

## Снаружи во дворе рвутся ракеты: вспышки в окнах, ударная волна, выбитые стёкла.
func _outside_blast(p: Vector3) -> void:
	outside_blasts += 1
	var x := p.x + randf_range(-2.0, 7.0)
	Explosion.spawn(game, Vector3(x, 0.8, randf_range(-9.0, -5.0)), 0.9)
	await get_tree().create_timer(0.35, false).timeout
	game.school.blast(Vector3(clampf(x, -15.0, 4.0), 6.0, 2.3), 1.8, 7.0)
	VehFx.shake(get_tree(), 0.4)

# ---------------------------------------------------------------- двери кабинетов
var doors: Array = []

## Закрытые створки на южной стене коридора 2 этажа. Дверь 202 вышибает толпа, остальные дырявятся/вылетают.
func _place_doors() -> void:
	if not doors.is_empty(): return
	for d in game.school.doors:
		var p: Vector3 = d.pos
		if absf(p.z - game.school.CZ) > 0.2 or absf(p.y - F2) > 0.3: continue
		var leaf: SchoolDoorLeaf = null
		for l in game.school.door_leaves:        # створка уже стоит (открытая) — закрываем
			if is_instance_valid(l) and not l.knocked and l.closed_xf.origin.distance_to(p + Vector3(0, float(d.height) * 0.5, 0)) < 0.3:
				leaf = l; break
		if leaf != null:
			leaf.close_now()
		else:
			leaf = SchoolDoorLeaf.make(Vector3(p.x, F2, game.school.CZ), d.basis, float(d.width), float(d.height))
			game.add_child(leaf)
		doors.append(leaf)

func _blast_doors(pos: Vector3, radius: float) -> void:
	for l in doors:
		if is_instance_valid(l) and not l.knocked and l.global_position.distance_to(pos) < radius:
			l.knock_out((l.global_position - pos).normalized())
