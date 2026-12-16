extends Node
## Жизненный цикл главы. В памяти остаётся последняя точка даже при ошибке диска.
## Район, школа, интерфейс и сам игрок переживают все повторы.
const Store := preload("res://scripts/core/checkpoint_store.gd")
const Snapshot := preload("res://scripts/core/snapshot.gd")
const FreeRoam := preload("res://scripts/arrival/free_roam.gd")
var game: Node
var snapshot: Snapshot
var point := {}
var stats := {"seconds": 0.0, "distance": 0.0, "damage": 0.0, "deaths": 0}
var persistent := false
var restoring := false
var finished := false
var _previous := Vector3.INF

func setup(world: Node, saved: Dictionary) -> void:
	game = world
	snapshot = Snapshot.new(game)
	# Запуски по техническим ключам (включая CI) не занимают слот из меню.
	persistent = get_tree().has_meta("chapter_launch")
	if persistent: get_tree().remove_meta("chapter_launch")
	if not saved.is_empty():
		point = saved
		stats = saved.stats.duplicate()
		restoring = true
	game.route.reached.connect(_checkpoint)
	game.player.damaged.connect(_damaged)
	game.player.downed.connect(_downed)

func _checkpoint(id: String, wave: int) -> void:
	if restoring or finished or game.player.is_downed: return
	var data := snapshot.capture(id, wave, stats)
	if not Store.valid(data):
		push_warning("Не удалось сохранить точку " + id)
		return
	point = data
	_previous = data.position
	if _persist():
		game.hud.notify_checkpoint(Store.NAMES[id])
	print("[chapter] ", id, " wave=", wave)

func _persist() -> bool:
	if not persistent or point.is_empty(): return true
	point.stats = stats.duplicate()
	var result := Store.write(point)
	if result == OK: return true
	push_warning("Не удалось записать сохранение: " + error_string(result))
	game.hud.notify_checkpoint("Ошибка записи. Точка доступна до выхода.", true)
	return false

func _process(dt: float) -> void:
	if finished or restoring or point.is_empty() or get_tree().get_meta("loader", false): return
	stats.seconds += dt / maxf(Engine.time_scale, 0.001)
	var p = game.player
	if not p.controls_enabled or p.is_downed:
		_previous = Vector3.INF
		return
	var pos: Vector3 = p.global_position
	if _previous.is_finite():
		var d := Vector2(pos.x - _previous.x, pos.z - _previous.z).length()
		if d < 2.0: stats.distance += d
	_previous = pos

func _damaged(amount: float) -> void:
	if not restoring and not finished: stats.damage += amount

func _downed() -> void:
	if finished or restoring: return
	stats.deaths += 1
	_persist()
	game.hud.downed_label.hide()
	game.menu.show_result(false)

func finish() -> void:
	if finished or game.player.is_downed: return
	finished = true
	_persist()
	game.menu.show_result(true)

func summary() -> PackedStringArray:
	var t := int(stats.seconds)
	var lines := PackedStringArray()
	if not point.is_empty() and not finished:
		lines.append("Контрольная точка   /   " + Store.NAMES[point.id])
	lines.append("Время в игре   ·   %02d:%02d:%02d" % [t / 3600, (t / 60) % 60, t % 60])
	lines.append("Пешком   ·   %d м" % roundi(stats.distance))
	lines.append("Получено урона   ·   %d" % roundi(stats.damage))
	lines.append("Смертей   ·   %d" % stats.deaths)
	return lines

func can_retry() -> bool:
	if restoring or finished or point.is_empty(): return false
	if is_instance_valid(game.route.opening) and not game.route.opening is FreeRoam: return false
	return true

func retry() -> void:
	if not can_retry(): return
	restoring = true
	# Не удалять слушателей ввода изнутри их собственных обработчиков.
	_restore.call_deferred(false)

func continue_game() -> void:
	_restore(true)

func _restore(cold: bool) -> void:
	Engine.time_scale = 1.0
	Ballistics.clear()
	Sfx.reset_scene()
	if game.demo.panel.visible: game.demo.close()
	game.sandbox.cancel_descent()
	game.hud.reset_feedback()
	var early: bool = point.phase == "sandbox"
	if early:
		if cold: game.route.opening.start_on_foot()
		game.route.restore_walk(point, cold)
	elif not cold:
		game.reset_scenario()
	snapshot.restore_school(point)
	snapshot.restore_player(point)
	game.district.sky.set_time(point.sky)
	game.district.sky.freeze = early
	game.yarik.global_transform = point.yarik
	game.yarik.target_yaw = game.yarik.rotation.y
	game.ui.show()
	if not early: _restore_scenario()
	_previous = game.player.global_position
	game.move_child(game.menu, -1)
	if "--nomouse" not in OS.get_cmdline_user_args(): Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	restoring = false
	game.hud.notify_checkpoint(Store.NAMES[point.id])
	print("[chapter] restored ", point.id, " wave=", point.wave, " cold=", cold)

func _restore_scenario() -> void:
	var s = game.story
	s.set_meta("rollcall", true)
	s.rifle_item.visible = point.id == "roof"
	s.crate_state = "none"
	game.sandbox.active = false
	game.yarik.show()
	game.school.set_lights(1.0)
	match point.id:
		"roof": s.start_intro()
		"call": s._police_cutscene()
		"heli": s._begin_finale()
		"hatch":
			if point.crate == "taken": s.crate_state = "taken"
			elif point.crate in ["falling", "landed"]:
				s._drop_crate()
				if point.crate == "landed":
					s.crate_state = "landed"
					s.crate.position = s._points.CrateDrop
			s._arrive_heli2()
		"run", "defense":
			s._set_phase("school")
			s.heli2 = game.link.spawn("gunship")
			if point.id == "run": game.episode.run_scene()
			else: game.episode.start_defense(point.wave)

func on_leave() -> void:
	if not finished and not restoring and not game.player.is_downed: _persist()
