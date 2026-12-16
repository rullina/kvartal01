class_name SchoolDefense
extends Node
## Главный бой главы. Единые часы сцены для подхода, затишья и повторов:
## нет отложенных событий от предыдущей попытки.

signal finished
signal wave_started(n: int)
signal event(key: String, actor: Node)

const ActorPool := preload("res://scripts/actors/actor_pool.gd")
const Plan := preload("res://scripts/school/assault/plan.gd")
const Squad := preload("res://scripts/school/assault/squad.gd")
const Pressure := preload("res://scripts/school/assault/pressure.gd")
const Effects := preload("res://scripts/school/assault/effects.gd")
const Cues := preload("res://scripts/school/assault/cues.gd")
const Insignia := preload("res://scripts/school/assault/insignia.gd")
const Dormers := preload("res://scripts/school/assault/dormers.gd")
const WAVES := Plan.WAVES
const F2 := Plan.F2
const DOOR := Plan.DOOR
const ENTRANCE := Vector3(15.0, Plan.F1, 12.4)
const PLAYER_SPOT := Vector3(1.55, F2 + 0.05, 8.3)
const YARIK_SPOT := Vector3(0.24, F2, 8.1)
const HOLD := [Vector3(1.5, F2, 5.0), Vector3(0.9, F2, 5.4), Vector3(2.1, F2, 5.4),
	Vector3(1.5, F2, 4.2), Vector3(1.5, F2, 6.5), Vector3(2.4, F2, 4.7)]
const WAVE_LIMIT := 66.0
const STEP := 0.1

enum Phase { INTRO, ASSAULT, REST, RETRY, CLEAR }
var game: Node
var police: Node
var desks: Array[BarricadeDesk] = []
var wave := 0
var active := false
var units: Array[Node] = []
var killed := 0
var spawned := 0
var deaths := 0
var skip_intro := false
var squads: Array[Squad] = []
var phase := Phase.INTRO
var cues: Cues
var pressure: Pressure
var effects: Effects
var _dormers: Dormers
var _clock := 0.0
var _accum := 0.0
var _intro_step := 0
var _sent := 0
var _pending := ""
var _next := 0.0
var _pair_at := 0.0
var _attempt_start := 0
var _saved_ammo := {}
var _gun_enabled := false
var _urgent := false

## resume_wave > 0: возврат из контрольной точки главы (core/chapter), без вступления и без взлома двери.
func begin(g: Node, resume_wave := 0) -> void:
	if active: return
	game = g
	police = g.link.police
	active = true
	phase = Phase.INTRO
	_clock = 0.0
	_intro_step = 0
	_prepare()
	g.hud.message("", 0.01)
	cues = Cues.new()
	cues.setup(g)
	pressure = Pressure.new()
	pressure.host = self
	add_child(pressure)
	effects = Effects.new()
	add_child(effects)
	effects.setup(cues)
	_dormers = Dormers.new()
	add_child(_dormers)
	_dormers.build(g.school.props_mat)
	# Со сквозной главой смерть и повтор ведёт контрольная точка главы, а не эта сцена.
	if not g.get("chapter"): g.player.downed.connect(_on_player_downed)
	var y = g.yarik
	y.visible = true
	y.look_target = null
	_gun_enabled = g.yarik_combat.gun.enabled
	g.yarik_combat.actions.gun_down()
	if resume_wave > 0:
		_spawn_desks()
		_start_wave(resume_wave)
	elif skip_intro:
		_breach_door()
		_spawn_desks()
		_start_wave(1)
	else:
		cues.yarik("down", "Бля, снизу ломятся! В двести третий, живо!", 3.2)
		g.yarik_combat.actions.run_to(DOOR + Vector3(0, 0, 0.7))

func _prepare() -> void:
	var count: int = ActorPool.of(get_tree()).count("swat")
	if count < 4: police.prewarm("swat", 4 - count)

func _physics_process(dt: float) -> void:
	if not active: return
	_accum += dt
	if _accum < STEP: return
	var step := _accum
	_accum = 0.0
	_clock += step
	match phase:
		Phase.INTRO: _intro()
		Phase.ASSAULT: _fight(step)
		Phase.REST:
			if _clock >= (0.5 if skip_intro else 6.0): _start_wave(wave + 1)
		Phase.RETRY:
			if _clock >= 2.2: _retry()
		Phase.CLEAR:
			if _clock >= (0.3 if skip_intro else 3.5):
				_release()
				finished.emit()

func _intro() -> void:
	var actions = game.yarik_combat.actions
	if _intro_step == 0 and _clock >= 1.4:
		_breach_door()
		_spawn_desks()
		_intro_step = 1
	if _intro_step == 1 and _clock >= 2.6:
		if is_instance_valid(desks[1]): actions.push_desk(desks[1], Vector3.RIGHT, 1.15)
		_intro_step = 2
	if _intro_step == 2 and _clock >= 3.4:
		cues.yarik("desk", "Тяжёлая, сука! Я прикрою, держи дверь.", 2.6)
		_intro_step = 3
	if _clock >= 6.1 and (actions.busy == "" or _clock >= 8.0): _start_wave(1)

func _start_wave(n: int, retry := false) -> void:
	wave = n
	phase = Phase.ASSAULT
	_clock = 0.0
	_pair_at = 0.0
	_next = 0.0
	_sent = 0
	_pending = ""
	_urgent = false
	_attempt_start = units.size()
	pressure.reset()
	if not retry:
		_saved_ammo.clear()
		for id in ["ak", "pm"]:
			if game.player.weapons.has(id):
				var ammo = game.player.weapons[id].ammo
				_saved_ammo[id] = Vector2i(ammo.mag, ammo.reserve)
	var combat = game.yarik_combat
	combat.actions.cancel()
	combat.actions.run_to(YARIK_SPOT)
	combat.gun.enabled = true
	combat.gun.body_turn = true
	_prepare()
	wave_started.emit(wave)

func _fight(dt: float) -> void:
	pressure.tick(dt)
	var gun = game.yarik_combat.gun
	gun.enabled = effects.smoke_left <= 0.0
	if not gun.enabled: gun.lower()
	if not _urgent and game.player.hp <= 30.0 and cues.speech_left <= 0.0:
		cues.yarik("cover_me", "Живо за парту! Я держу дверь.", 2.5)
		_urgent = true
	for squad in squads.duplicate():
		if squad.tick(dt): squads.erase(squad)
	if _clock >= WAVE_LIMIT:
		for squad in squads: squad.withdraw()
		if squads.is_empty(): _cleared()
		return
	if _sent == WAVES[wave - 1].squads:
		if squads.is_empty(): _cleared()
		return
	if squads.size() == 2 or (_clock < _next and not squads.is_empty()): return
	if _pending == "":
		_warn(Plan.prefer(wave, _sent, game.player.global_position))
	elif _clock >= _next:
		_send()

func _warn(side: String) -> void:
	_pending = side
	_next = _clock + 2.35
	var back := side == "back"
	var point := Vector3(-7 if back else 6, F2 + 0.25, 4.1)
	cues.goal(wave, "Держи 203  ·  " + ("чёрная лестница" if back else "главная лестница"))
	Sfx.play_at("boot0" if back else "boot1", point, 0.0)
	if _sent == 0 or back:
		if back: cues.yarik("back_stairs", "С чёрной лестницы идут!", 2.2)
		else: cues.yarik("front_stairs", "Топот на главной лестнице!", 2.2)
	else:
		cues.shout("side", point, 2)
	event.emit("back" if back else "front", null)

func _send() -> void:
	var start := Plan.spawn_point(game, _pending)
	if not start.is_finite():
		var alternative := Plan.other(_pending)
		if Plan.spawn_point(game, alternative).is_finite(): _warn(alternative)
		else: _next = _clock + 0.5
		return
	var slot := _window()
	if slot == -1:
		_next = _clock + 0.5
		return
	var squad := Squad.new(self, _pending, slot, _sent)
	squads.append(squad)
	squad.deploy(Plan.Role.SHIELD, start)
	squad.deploy(Plan.Role.SNIPER, Dormers.POSTS[slot] + Dormers.HIDE + Vector3.UP * 0.04)
	cues.shout("go" if _sent == 0 else "move", start)
	_sent += 1
	_pending = ""
	_next = _clock + WAVES[wave - 1].gap
	if _sent < WAVES[wave - 1].squads: _prepare()

func _window() -> int:
	for i in Dormers.POSTS.size():
		if squads.any(func(s: Squad) -> bool: return s.window == i): continue
		if Plan.concealed(game.player.cam, Dormers.POSTS[i] + Dormers.HIDE): return i
	return -1

func pair_available(_squad: Squad) -> bool:
	if _clock < _pair_at or not game.school.room_at(game.player.global_position).begins_with("203"): return false
	_pair_at = _clock + 8.0
	return true

func _spawn(side: String, role: int, start := Vector3.INF, post := Vector3.INF) -> Node:
	if start == Vector3.INF: start = Plan.spawn_point(game, side)
	if not start.is_finite(): return null
	var a: Node = ActorPool.take(get_tree(), "swat", police, start)
	a.set_meta("assault_role", role)
	a.set_meta("approach", side)
	a.hp = [145.0, 110.0, 105.0, 85.0][role]
	if role == Plan.Role.SNIPER:
		a.use_nav = false
	else:
		a.use_nav_map(game.school.nav.map)
		_waypoint(a, side, 0, HOLD[role] if post == Vector3.INF else post)
	Insignia.fit(a, role)
	a.died.connect(_on_swat_died, CONNECT_ONE_SHOT)
	units.append(a)
	spawned += 1
	return a

## Агенту нужен промежуточный ориентир на поворотах лестницы. При новой
## команде (ранение, отход) прежний маршрут отменяется без фоновых таймеров.
func _waypoint(a: Node, side: String, index: int, post: Vector3) -> void:
	var route: Array = Plan.ROUTES[side]
	if index > 0 and a.goal != route[index - 1]: return
	if index == route.size():
		a.run_to(post)
		return
	a.run_to(route[index])
	a.arrived.connect(_waypoint.bind(side, index + 1, post), CONNECT_ONE_SHOT)

func _on_swat_died(_a: Node) -> void:
	killed += 1

func _cleared() -> void:
	_clock = 0.0
	effects.reset()
	cues.clear()
	if wave == WAVES.size():
		phase = Phase.CLEAR
		cues.goal(wave, "Кабинет удержан")
		cues.yarik("done", "Отбились, блядь. Уходим через стадион!", 3.4)
	else:
		phase = Phase.REST
		cues.goal(wave, "Передышка  ·  проверь запас")
		cues.yarik("break%d" % wave, "Передышка. Перезаряжайся!" if wave == 1 else "Ещё идут, сука! Я с тобой.", 3.0)
		_prepare()

func _on_player_downed() -> void:
	if not active or phase == Phase.RETRY: return
	deaths += 1
	phase = Phase.RETRY
	_clock = 0.0
	squads.clear()
	cues.clear()
	effects.reset()
	game.yarik_combat.actions.cancel()
	game.yarik_combat.actions.gun_down()
	_remove_units(_attempt_start)

func _retry() -> void:
	for desk in desks:
		if is_instance_valid(desk): desk.queue_free()
	desks.clear()
	_spawn_desks()
	var p = game.player
	p.hp = p.MAX_HP
	p.is_downed = false
	p.controls_enabled = true
	p.prone_wanted = false
	p.prone = 0.0
	p.crouch = 0.0
	p._apply_capsule()
	p.reset_to(Transform3D(Basis(), PLAYER_SPOT), 0.0, 0.0)
	for id in _saved_ammo:
		var ammo = p.weapons[id].ammo
		ammo.cancel()
		ammo.mag = _saved_ammo[id].x
		ammo.reserve = _saved_ammo[id].y
	game.hud.downed_label.hide()
	game.hud.hurt = 0.0
	if not OS.get_cmdline_user_args().has("--nomouse"): Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	game.yarik.global_position = YARIK_SPOT
	_start_wave(maxi(wave, 1), true)
	cues.goal(wave, "Контрольная точка  ·  держи 203")

func _remove_units(first: int) -> void:
	while units.size() > first:
		var a: Node = units.pop_back()
		if is_instance_valid(a): a.queue_free()

func _release() -> void:
	active = false
	if game.player.downed.is_connected(_on_player_downed): game.player.downed.disconnect(_on_player_downed)
	game.yarik_combat.actions.cancel()
	game.yarik_combat.gun.lower()
	game.yarik_combat.gun.enabled = _gun_enabled
	cues.dismiss()
	effects.queue_free()
	pressure.queue_free()
	_dormers.queue_free()

func stop() -> void:
	if active: _release()
	squads.clear()
	_remove_units(0)
	for d in desks:
		if is_instance_valid(d): d.queue_free()
	desks.clear()

func _breach_door() -> void:
	Explosion.spawn(game, ENTRANCE + Vector3(0, 1.0, 1.2), 0.7)
	game.school.blast(ENTRANCE + Vector3(0, 1.2, 1.4), 2.4, 14.0)
	VehFx.shake(get_tree(), 0.5)
	Sfx.play_at("boom", ENTRANCE, 0.0)

func _spawn_desks() -> void:
	# Оставляем проход от порога внутрь, Ярик занимает левый край.
	for x in [0.12, -2.42, 2.47]:
		var d := BarricadeDesk.make(Vector3(x, F2 + 0.02, 7.58), 0.0 if x > 2 else PI / 2)
		game.add_child(d)
		desks.append(d)
