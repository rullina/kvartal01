extends Node
## Один маршрут для свободного входа и «Переклички». Здесь только навигация
## и выбор мест сохранения. Продвижением сюжета по-прежнему управляют сцены.
signal reached(id: String, wave: int)
const Prologue := preload("res://scripts/arrival/prologue.gd")
const FreeRoam := preload("res://scripts/arrival/free_roam.gd")
const ENTRANCE := Vector3(15.0, 1.9, 13.5)
const ROOM_103 := Vector3(1.5, 1.9, 5.1)
const STAIRS := Vector3(10.0, 1.85, 6.5)
const LANDING := Vector3(9.2, 3.7, 11.25)
const UPSTAIRS := Vector3(8.35, 5.55, 5.55)
const ROOM_203 := Vector3(1.5, 5.6, 6.3)
const BEATS := [
	"Доберитесь до блока А", "Откройте багажник", "Заберите кофры", "Отнесите кофры в кабинет 203",
	"Прислушайтесь к объявлению", "Дослушайте запись", "Дождитесь эвакуации",
	"Поднимитесь за Яриком", "Следуйте за Яриком", "Выйдите в эфир", "Дождитесь ответа", "Свяжитесь со стадионом",
]
var game: Node
var opening: Node
var passed_103 := false
var _near_stairs := false
var _changing := false
var _seats := {}

func setup(world: Node, intro: Node) -> void:
	game = world
	opening = intro
	watch_scenario()
	if opening is FreeRoam:
		opening.on_foot.connect(_on_foot)
		# Ставим стулья массовки на исходные места перед постановочным эпизодом.
		for prop in game.school.props:
			if is_instance_valid(prop) and is_equal_approx(prop.mass, 4.0):
				_seats[prop] = prop.global_transform

func watch_scenario() -> void:
	game.story.phase_changed.connect(_phase)
	game.episode.stage_changed.connect(_stage)
	game.episode.wave_started.connect(_wave)

func _exit_tree() -> void:
	Objectives.set("goal", {})

func _on_foot() -> void:
	game.player.invulnerable = false
	reached.emit("yard", 0)

func _input(event: InputEvent) -> void:
	if not event is InputEventKey or not event.pressed or event.echo: return
	if Settings.code(event) not in [KEY_ENTER, KEY_KP_ENTER]: return
	if not can_start_rollcall(): return
	get_viewport().set_input_as_handled()
	_changing = true
	_start_rollcall.call_deferred()

func can_start_rollcall() -> bool:
	if _changing or not is_instance_valid(opening) or not opening is FreeRoam: return false
	var p = game.player
	return opening.walking and not opening.drive_seat.driving and p.controls_enabled and not p.is_downed \
		and not p.in_hatch and game.school.room_at(p.global_position).begins_with("203")

func _start_rollcall() -> void:
	# Физическая массовка и постановочная эвакуация никогда не сосуществуют.
	opening.running = false
	opening.free()
	Ballistics.clear()
	_restore_chairs()
	_seats.clear()
	var p = game.player
	p.held = false
	p.aim = false
	p.slow = false
	p.inspecting = false
	p.invulnerable = true
	p.set_prone(false)
	p.prone = 0.0
	p.crouch = 0.0
	p._apply_capsule()
	Engine.time_scale = 1.0
	game.sandbox.active = false
	game.story.leave_sandbox()
	for n in [game.story, game.player, game.episode, game.sandbox, game.demo, game.yarik]:
		n.process_mode = PROCESS_MODE_INHERIT
	game.hud.show_hint("")
	game.hud.message("", 0.0)
	game.district.sky.freeze = false
	opening = Prologue.new()
	opening.prepare(game)
	game.move_child(game.menu, -1)
	opening.start_in_room()
	_changing = false

func roof_ready() -> void:
	opening = null
	game.player.invulnerable = false
	reached.emit("roof", 0)

func _phase(phase: String) -> void:
	if game.chapter and game.chapter.restoring: return
	match phase:
		"wave1": reached.emit("call", 0)
		"heli1": reached.emit("heli", 0)
		"heli2": reached.emit("hatch", 0)

func _stage(stage: String) -> void:
	if game.chapter and game.chapter.restoring: return
	if stage == "run":
		# Сначала strafe.start расставляет двери и возвращает управление.
		_save_run.call_deferred()

func _save_run() -> void:
	if game.episode.stage == "run": reached.emit("run", 0)

func _wave(wave: int) -> void:
	if game.chapter and game.chapter.restoring: return
	reached.emit("defense", wave)

func _goal(text: String, point = null, cinematic := false) -> void:
	var current := Objectives.goal
	if current.get("text", "") == text and typeof(current.get("target")) == typeof(point) and current.get("target") == point: return
	var next := {"text": text, "cinematic": cinematic}
	if point != null: next.target = point
	Objectives.set("goal", next)

func _process(_dt: float) -> void:
	if _changing or get_tree().paused or get_tree().get_meta("loader", false): return
	if is_instance_valid(opening):
		if opening is FreeRoam: _free_route()
		elif opening.running: _goal(BEATS[opening.state], null, true)
		return
	if game.episode.stage != "none":
		_school_route()
		return
	var story = game.story
	match story.phase:
		"intro": _goal("Подойдите к Ярику за винтовкой", story.rifle_item)
		"choice": _goal("Примите вызов со стадиона")
		"play": _goal("Дождитесь ответа стадиона")
		"wave1": _goal("Удержите крышу   ·   1 / 2", game._mk("RoofSpawn"))
		"wave2": _goal("Удержите крышу   ·   2 / 2", game._mk("RoofSpawn"))
		"heli1":
			if story.crate_state == "landed":
				_goal("Заберите снаряжение Ярика", story.crate)
			elif story.crate_state == "taken":
				_goal("Остановите вертолёт", story.heli1)
			else: _goal("Дождитесь Ярика на крыше", game._mk("YarikDrop"))
		"gap": _goal("Доберитесь до люка", game.school.hatch.top_point())
		"heli2": _goal("Спуститесь через люк", game.school.hatch.top_point())
		_: Objectives.set("goal", {})

func _free_route() -> void:
	if not opening.walking or opening.drive_seat.driving:
		_goal("Доберитесь до блока А", ENTRANCE if opening.walking else null)
		return
	var p: Vector3 = game.player.global_position
	var room: String = game.school.room_at(p)
	if can_start_rollcall():
		_goal("Enter   Начать «Перекличку» с Яриком")
		return
	if room.is_empty():
		_goal("Войдите в блок А", ENTRANCE)
		return
	if not passed_103 and (p.distance_to(ROOM_103) < 2.6 or room.begins_with("103") or p.y > 1.3):
		passed_103 = true
	if passed_103 and not _near_stairs and game.player.is_on_floor() and not game.player.in_hatch:
		if room.contains("лестница") or p.y >= 4.3 or p.distance_to(STAIRS) < 2.4:
			_near_stairs = true
			reached.emit("stairs", 0)
	if not passed_103:
		_goal("Найдите кабинет 103 на первом этаже", ROOM_103)
	elif p.y >= 4.15:
		_goal("Войдите в кабинет 203", ROOM_203)
	elif p.y >= 2.3:
		_goal("Поднимитесь на второй этаж", UPSTAIRS)
	elif p.y > 0.95:
		_goal("Поднимитесь на площадку", LANDING)
	else:
		_goal("Вернитесь к главной лестнице", STAIRS)

func _school_route() -> void:
	match game.episode.stage:
		"descent", "corridor": _goal("Следуйте за Яриком вниз")
		"run":
			if game.player.global_position.z < 1.65:
				_goal("Выйдите из библиотеки в коридор", Vector3(-19.7, 5.6, 3.6))
			else:
				_goal("Доберитесь до лестницы по коридору", Vector3(3.2, 5.6, 4.0))
		"defense":
			var d = game.episode.defense
			if not d or d.wave == 0:
				_goal("Зайдите в кабинет 203", ROOM_203)
			else:
				_goal("Удержите кабинет 203   ·   %d / %d" % [d.wave, d.WAVES.size()], ROOM_203)
		_: Objectives.set("goal", {})

func restore_walk(data: Dictionary, cold: bool) -> void:
	passed_103 = data.id == "stairs"
	_near_stairs = passed_103
	opening.entered = passed_103
	if not cold:
		_restore_chairs()
		if not opening.audience.rooms_alerted.is_empty() or not opening.audience.wave.is_empty():
			opening.reset_audience()
	opening.drive_seat.restore_parked(data.car)

func _restore_chairs() -> void:
	for chair in _seats:
		if not is_instance_valid(chair): continue
		chair.global_transform = _seats[chair]
		chair.linear_velocity = Vector3.ZERO
		chair.angular_velocity = Vector3.ZERO
