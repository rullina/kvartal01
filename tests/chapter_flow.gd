extends SceneTree
## Настоящий вход через меню. Тест использует собственный слот.
const Store := preload("res://scripts/core/checkpoint_store.gd")
var failures := 0
var game: Node
var points: Array[String] = []

func _initialize() -> void:
	Store.slot_path = "user://test-chapter-%d.save" % OS.get_process_id()
	run.call_deferred()

func check(ok: bool, label: String) -> void:
	if not ok:
		failures += 1
		print("[check] FAIL ", label)

func press(key: Key) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = key
	e.pressed = true
	Input.parse_input_event(e)
	await process_frame
	e = e.duplicate()
	e.pressed = false
	Input.parse_input_event(e)
	await process_frame

func step_to(pos: Vector3) -> void:
	game.player.reset_to(Transform3D(Basis(), pos), 0.0, -0.1)
	for i in 8: await process_frame

func launch(continuing: bool) -> bool:
	if continuing:
		game.menu._return_to_title()
	else:
		change_scene_to_file("res://scenes/main_menu.tscn")
	await scene_changed
	await process_frame
	check(not paused and current_scene.menu.screen == "title", "заглавное меню")
	var button: Button = root.gui_get_focus_owner()
	check(button and button.text == ("Продолжить" if continuing else "Новая игра"), "доступность Продолжить")
	button.pressed.emit()
	for i in 900:
		await process_frame
		if current_scene and current_scene.get("route"):
			game = current_scene
			game.route.reached.connect(func(id: String, _wave: int): points.append(id))
			await process_frame
			return true
	check(false, "игра не загрузилась")
	return false

func retry(id: String, death := false) -> void:
	var world := game.get_instance_id()
	var school: int = game.school.get_instance_id()
	var player: int = game.player.get_instance_id()
	var snapshot := Store.read()
	check(snapshot.get("id") == id, "слот " + id)
	if snapshot.is_empty(): return
	if death:
		game.player.damage(125.0)
		await process_frame
		check(paused and game.menu.screen == "death" and game.player.is_downed, "экран смерти " + id)
	else:
		await press(KEY_ESCAPE)
		check(paused and game.menu.screen == "pause", "пауза " + id)
	await press(KEY_B)
	for i in 3: await process_frame
	check(not paused and not game.player.is_downed and game.player.controls_enabled, "возврат управления " + id)
	check(game.get_instance_id() == world and game.school.get_instance_id() == school and game.player.get_instance_id() == player, "без перезагрузки мира")
	check(game.story.phase == snapshot.phase and game.episode.stage == snapshot.stage, "сюжет " + id)
	check(game.player.hp == snapshot.hp and game.player.global_position.distance_to(snapshot.position) < 0.55, "игрок " + id)
	check(get_nodes_in_group("police_manager").size() == 1, "один сценарий " + id)

func run() -> void:
	var settings := root.get_node("Settings")
	settings.reset_keys()
	if not await launch(false):
		finish()
		return
	var goals := root.get_node("Objectives")
	check(game.route.opening.walking and goals.goal.get("target") == game.route.ENTRANCE, "вход")
	var seat = game.route.opening.drive_seat
	seat._enter()
	check(seat.driving, "посадка в машину")
	await retry("yard")
	check(not seat.driving and game.player.collision_layer != 0 and game.ui.visible, "возврат из машины")
	await retry("yard", true)
	check(game.chapter.stats.deaths == 1, "статистика смерти")
	game.player.damage(21)
	game.player.weapons.ak.ammo.mag = 17
	game.school.door_leaves[0].close_now()
	await step_to(Vector3(1.5, game.school.F1, 5.6))
	check(game.route.passed_103 and goals.goal.get("target") == game.route.STAIRS, "кабинет 103")
	await step_to(Vector3(10.05, game.school.F1, 5.7))
	check("stairs" in points, "лестница")
	game.player.weapons.ak.ammo.mag = 0
	game.school.door_leaves[0].knock_out()
	await retry("stairs")
	check(game.player.weapons.ak.ammo.mag == 17 and not game.school.door_leaves[0].is_open(), "створка и магазин")
	if not await launch(true):
		finish()
		return
	check(game.route.passed_103 and game.player.hp == 79 and game.player.weapons.ak.ammo.mag == 17, "продолжить с лестницы")
	check(game.chapter.stats.deaths == 1 and not game.school.door_leaves[0].is_open(), "статистика и двери после выхода")
	await step_to(Vector3(1.5, game.school.F2, 6.5))
	check(game.route.can_start_rollcall() and "Перекличку" in goals.goal.text, "вход в 203")
	await press(KEY_ENTER)
	for i in 3: await process_frame
	var arrival = game.route.opening
	check(arrival and arrival.get("state") == 4 and not game.player.controls_enabled, "переход к записи")
	await press(KEY_F2)
	for i in 65: await process_frame
	check(game.route.opening == null and game.story.phase == "intro", "возвращение на крышу")
	check(game.player.controls_enabled and not game.player.invulnerable and game.ui.visible, "управление")
	check("roof" in points and goals.goal.get("target") == game.story.rifle_item, "цель на крыше")
	await press(KEY_ESCAPE)
	check(paused and not goals.visible, "пауза прячет маркер")
	await press(KEY_ESCAPE)
	check(not paused and goals.visible, "цель после паузы")
	game.story.take_rifle()
	await process_frame
	await retry("roof")
	check(not game.player.weapons.has("rifle") and not is_instance_valid(game.story._choice), "отмена панели выбора")
	game.story.take_rifle()
	await process_frame
	await process_frame
	check(game.story.phase == "choice" and "вызов" in goals.goal.text, "ответ")
	game.story._choice.box.button_pressed = true
	for i in 125: await process_frame
	check(game.story.phase == "wave1" and "call" in points, "первая волна")
	await retry("call", true)
	check(game.player.weapons.has("rifle"), "состав инвентаря после ответа")
	if not await launch(true):
		finish()
		return
	check(game.story.phase == "wave1" and not game.route.opening and not game.has_node("Arrival"), "продолжить после ответа")
	check(game.player.current.id == "rifle", "выбор после передачи")
	settings.bind_key(KEY_5, KEY_X)
	await press(KEY_5)
	check(game.player.current.id == "rifle", "прежняя клавиша освобождена")
	await press(KEY_X)
	check(game.player.current.id == "pm", "новая клавиша после загрузки")
	await press(KEY_4)
	check(game.player.current.id == "ak", "предыдущий комплект доступен")
	game.story._begin_finale()
	await process_frame
	await retry("heli")
	check(get_nodes_in_group("heli").size() == 1, "один вертолёт")
	game.story._arrive_heli2()
	await process_frame
	await retry("hatch")
	check(get_nodes_in_group("heli").size() == 1 and not game.school.hatch.is_open, "люк закрыт")
	game.episode.begin_descent()
	for i in 15: await process_frame
	await retry("hatch")   # в сцене игрок неуязвим: повтор из паузы
	check(not game.player.in_hatch and game.episode.stage == "none", "отмена спуска")
	game.episode.skip_hatch_scene = true
	game.episode.begin_descent()
	for i in 154: await process_frame
	await retry("run")
	check(game.episode.strafe.active and game.player.run_cap < 1.0, "коридор")
	await step_to(Vector3(3.0, game.school.F2, 4.0))
	for i in 290:
		await process_frame
		if game.chapter.point.id == "defense": break
	await retry("defense", true)
	check(game.episode.defense.wave == 1, "первая волна в 203")
	game.episode.defense.wave = 3
	game.episode.defense.wave_started.emit(3)
	await retry("defense")
	check(game.episode.defense.wave == 3, "возврат к третьей волне")
	if not await launch(true):
		finish()
		return
	check(game.episode.defense.wave == 3 and game.chapter.stats.deaths == 3, "продолжить оборону с диска")
	game.episode.defense.stop()
	game.episode.defense.finished.emit()
	for i in 330: await process_frame
	check(paused and game.menu.screen == "end" and not game.chapter.can_retry(), "статистика конца главы")
	check(game.chapter.stats.seconds > 10 and game.chapter.stats.damage > 0, "статистика главы")
	finish()

func finish() -> void:
	if FileAccess.file_exists(Store.slot_path):
		DirAccess.remove_absolute(ProjectSettings.globalize_path(Store.slot_path))
	print("[chapter] points=", points)
	if not failures: print("[check] OK chapter")
	print("[chapter] failures=", failures)
	quit(1 if failures else 0)
