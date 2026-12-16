class_name SchoolHatchScene
extends Node
## Бит 5. Весь монтаж идёт по часам StoryTimeline, без ожидания action_done.
## Даже если игрок пропустит открывание, выход в коридор один и тот же.

signal finished

const HELI_POS := Vector3(-5.0, 15.5, -8.0)
const ROUNDS_PER_BURST := 26
const RATE := 26.0

var game: Node
var heli: Heli
var hatch: SchoolHatch
var film: StoryTimeline
var _fire_left := 0
var _fire_acc := 0.0
var _running := false

func run(g: Node) -> void:
	if _running: return
	game = g
	hatch = game.school.hatch
	film = game.story.timeline
	var p = game.player
	var y = game.yarik
	var actions = game.yarik_combat.actions
	var top := hatch.top_point()
	var lid := hatch.lid_pivot.global_position
	var path := hatch.descend_path()
	_running = true
	p.in_hatch = true
	p._update_crouch(false, 1.0)
	y.show()
	if y.global_position.distance_to(top) > 9.0:
		y.global_position = top + Vector3(-2.5, 0.7, -1.4)
	_prepare_heli()

	# 0–2,5. Низкий общий план, из-за Ярика поднимается борт.
	film.at(0, actions.run_to.bind(top, 3.6))
	film.line(0, "croc", "Ёбаный в рот, это чё, «Крокодил»?! Боевой, сука!", 2.5)
	film.during(0, 2.5, func(t: float):
		var eye := top + Vector3(-3.7 + t * 0.85, 1.65, 1.55 - t * 0.4)
		var target := heli.global_position if is_instance_valid(heli) else HELI_POS
		film.frame(eye, target.lerp(lid, 0.46 - t * 0.22), 55.0))
	# 2,5–4,5. В кадре и крылья, и петля.
	film.at(2.5, actions.open_hatch.bind(hatch, 0.95))
	film.line(2.5, "open", "Открывайся, блядь! Ну! Есть!", 1.95)
	film.shot(2.5, 4.5, lid + Vector3(2.7, 1.25, -1.8), lid + Vector3(2.25, 0.95, -1.45),
		lid + Vector3(0.55, 0.22, -0.52), lid + Vector3(0.32, 0.5, -0.48), 49.0)
	# 4,5–6. Ярик уходит за крышку. На следующей склейке видна её обратная сторона.
	film.at(4.5, actions.cover_behind_hatch.bind(hatch, HELI_POS, 4.8))
	film.line(4.5, "down", "Вниз! В люк прыгай, сейчас разнесёт!", 2.4)
	film.shot(4.5, 6.0, lid + Vector3(-2.55, 1.4, -1.7), lid + Vector3(-2.1, 1.1, -1.1),
		lid + Vector3(0.0, 0.38, -0.35), lid + Vector3(-0.4, 0.42, 0.12), 52.0)
	# 6–9. Короткое нажатие — ранний прыжок, длинное — пропуск всей сцены.
	film.at(6.0, film.prompt.bind("E  /  Пробел   Прыгнуть", film.advance_to.bind(9.0)))
	for time in [6.0, 7.0, 8.0]:
		film.at(time, _burst_at_lid)
	film.line(7.0, "scream", "А-а-а, сука! Держись, прыгай, блядь!", 2.1)
	film.during(6.0, 9.0, func(t: float):
		var kick := Vector3(sin(t * 115.0), cos(t * 80.0), 0) * 0.012
		film.frame(lid + Vector3(1.75 - t * 0.3, 0.76, -1.55) + kick, lid + Vector3(-0.12, 0.48, 0.04), 51.0))
	# 9–11. Камера проходит через настоящий проём, взгляд смягчается перед полом.
	film.at(9.0, film.prompt)
	film.at(9.0, actions.run_to.bind(path[0], 5.6))
	film.at(9.0, _burst_at_lid)
	film.sound(9.25, "rung1", -7.0, path[1])
	film.during(9.0, 9.45, func(t: float):
		p.global_position = path[0].lerp(path[1], smoothstep(0, 1, t))
		film.frame(p.global_position + Vector3.UP * 1.28, path[2] + Vector3.BACK * 0.48, 62.0))
	film.during(9.45, 10.8, func(t: float):
		p.global_position = path[1].lerp(path[3], t * t)
		var eye: Vector3 = p.global_position + Vector3.UP * 1.28
		film.frame(eye, eye + Vector3(0, lerpf(-2.28, -0.12, smoothstep(0.5, 1, t)), 0.48), 62.0))
	film.at(10.45, actions.descend_hatch.bind(hatch, 1.46))
	film.at(10.8, _land)
	film.sound(10.8, "land", -4.0)
	film.sound(11.0, "metal", -2.0, lid)
	film.at(11.0, func(): hatch.lid_body.collision_layer = 0)
	film.during(11.0, 11.65, func(t: float):
		hatch.lid_pivot.rotation = Vector3(0, t * 1.4, deg_to_rad(105.0 + 105.0 * t))
		hatch.lid_pivot.global_position = lid + Vector3(-1.6, 2.2, 0.8) * t * t)
	# 11–12. Ярик ныряет следом. Короткая просадка при приземлении.
	film.during(10.8, 12.0, func(t: float):
		var eye := path[4] + Vector3(-0.26, 1.05 - 0.17 * sin(t * PI), 1.75)
		var focus: Vector3 = y.global_position + Vector3.UP * 0.7
		film.frame(eye, focus, 62.0))
	film.play("hatch", 12.0, _complete, _abort)

func _abort() -> void:
	_running = false
	_stop_fire()
	game.player.in_hatch = false
	game.player.reset_to(Transform3D(Basis(), hatch.top_point() + Vector3.UP * 0.08), PI, -0.05)
	if hatch.is_open: hatch.close(0.2)
	game.episode._stage("none")
	finished.emit()

func _land() -> void:
	game.player.global_position = hatch.descend_path()[4]
	Sfx.concussion(0.42)
	VehFx.shake(get_tree(), 0.35)

func _complete() -> void:
	_running = false
	_stop_fire()
	hatch.remove_lid()
	var path := hatch.descend_path()
	var p = game.player
	p.reset_to(Transform3D(Basis(), path[4] + Vector3.UP * 0.02), PI, -0.06)
	p.in_hatch = false
	game.yarik.global_position = path[3]
	game.yarik.say("alive", "Живой?! Ебать, чуть крышу не сбрил!", 2.5)
	finished.emit()

func _prepare_heli() -> void:
	var h = game.story.get("heli2")
	if h == null or not is_instance_valid(h):
		h = Heli.new(); h.configure("gunship"); game.add_child(h)
		game.story.heli2 = h
	heli = h
	heli.manual_fire = true
	heli.weapons_free = false
	heli.hover_at(HELI_POS)
	heli.search_override = hatch.lid_pivot.global_position + Vector3(2.6, -0.4, -1.8)
	if heli.global_position.distance_to(HELI_POS) > 18.0:
		heli.global_position = HELI_POS + Vector3(4, -4, -3)

func _burst_at_lid(rounds := ROUNDS_PER_BURST) -> void:
	_fire_left = rounds
	_fire_acc = 0.0
	VehFx.shake(get_tree(), 0.35)

func _stop_fire() -> void:
	_fire_left = 0

func _physics_process(dt: float) -> void:
	if not _running or _fire_left <= 0 or not is_instance_valid(heli): return
	_fire_acc += dt * RATE
	var c: Vector3 = hatch.lid_pivot.global_position + Vector3(0.0, 0.55, 0.0)
	while _fire_acc >= 1.0 and _fire_left > 0:
		_fire_acc -= 1.0; _fire_left -= 1
		var aim := c + Vector3(randf_range(-0.2, 0.25), randf_range(-0.45, 0.5), randf_range(-0.55, 0.55))
		heli.fire_manual(aim, 1.0, "gunship")
	if _fire_left == 0:
		VehFx.shake(get_tree(), 0.15)
