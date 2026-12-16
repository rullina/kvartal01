extends Node
## Школьный эпизод кампании (этап 5): люк на крыше → коридор → захват (за кадром) → камера → пролом.
## Запускается из story.gd, когда фаза heli2 и игрок у люка (E). Модель «Нивы» в проекте нет —
## ВАЗ-2107 с карты. Реплики Вихорькова и водителя — черновики, озвучки нет (SCENARIO.md).
## Стадии: none → descent → corridor → run (бег под огнём, strafe.gd) → end. (Прежняя заметка: дальше сцена бега под огнём, сборка 22+). Ветка blackout → cell → breach → rescue → end
## сохранена в коде для --cell, но из сюжета убрана (сборка 20).

signal stage_changed(stage: String)
signal wave_started(wave: int)

const LINE := "Ох, затомился, затомился, ребятишки. Ох, затомился, ребятишки"
const DRAFT_ASK := "Ярик: «А как ты нас вообще нашёл?»"
const DRAFT_ANSWER := "Водитель: «Вы метку в камере поставили. Я по навигатору.»"
const CELL_ORIGIN := Vector3(300.0, 0.0, 300.0)
const CELLMATE_NOTE := "В камере уже сидит Арсен Маркарян"
const RUN_END_TEXT := "Конец сцены бега (макет)\nДальше: оборона школы, SWAT, Вихорьков в самом конце\nB — заново"
const DEFENSE_END_TEXT := "КАБИНЕТ 203   /   ШТУРМ ОТБИТ\nКонец главы     •     B — заново"
const END_TEXT := "Конец эпизода (макет)\nДальше — по решению владельца\nB — заново"

var game: Node
var cell: SchoolCell
var strafe: SchoolStrafe
var defense: SchoolDefense
var hatch_scene: SchoolHatchScene
var skip_hatch_scene := false   # тесты: старый короткий спуск
var stage := "none"
var fade: ColorRect
var card: Label

func setup(parent: Node) -> void:
	game = parent
	if get_tree().get_meta("free_arrival", false):
		preload("res://scripts/school/assault/invite.gd").new().setup(game)
	fade = ColorRect.new()
	fade.color = Color(0, 0, 0, 0)
	fade.mouse_filter = Control.MOUSE_FILTER_IGNORE
	fade.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	game.ui.add_child(fade)
	card = Label.new()
	card.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	card.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	card.add_theme_font_size_override("font_size", 28)
	card.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	fade.add_child(card)

func clear_scenario() -> void:
	if defense: defense.stop()
	if strafe:
		strafe.stop()
		for c in strafe.crowd:
			if is_instance_valid(c): c.free()
		for leaf in strafe.doors:
			if is_instance_valid(leaf) and leaf.get_parent() == game: leaf.free()
	if is_instance_valid(cell): cell.free()
	fade.free()

func _stage(s: String) -> void:
	stage = s
	print("[episode] ", s)
	stage_changed.emit(s)

## Индикатор: игрок в камере (в game._process гасит дождь).
func indoors() -> bool:
	return stage in ["run", "defense", "cell", "breach", "rescue", "end"]

## Подсказка для HUD (story._hint).
func hint() -> String:
	if stage == "none" and game.story.phase == "heli2" and game.sandbox._near_hatch():
		return Settings.key_name(KEY_E) + " — спуститься в люк"
	if stage == "rescue" and cell.near_car(game.player.global_position):
		return Settings.key_name(KEY_E) + " — сесть в машину"
	return ""

func try_use() -> bool:
	if stage == "none" and game.story.phase == "heli2" and game.sandbox._near_hatch():
		begin_descent()
		return true
	if stage == "rescue" and cell.near_car(game.player.global_position):
		board()
		return true
	return false

func _fade_to(a: float, sec: float) -> void:
	var tw := create_tween()
	tw.tween_property(fade, "color:a", a, sec)
	await tw.finished

func begin_descent() -> void:
	if stage != "none": return
	_stage("descent")
	game.player.prone = 0.0; game.player.prone_wanted = false; game.player._apply_capsule()
	var s = game.story
	s._set_phase("school")
	if hatch_scene == null:
		hatch_scene = SchoolHatchScene.new(); hatch_scene.name = "HatchScene"
		add_child(hatch_scene)
	if skip_hatch_scene:
		await game.sandbox._descend()
	else:
		hatch_scene.run(game)
		await hatch_scene.finished
	if stage != "descent": return
	_stage("corridor")
	# вертолёт #2 остаётся снаружи и стреляет по окнам (strafe.gd); остальные вертолёты убираем
	for h in get_tree().get_nodes_in_group("heli"):
		if is_instance_valid(h) and h != s.get("heli2"): h.queue_free()
	# Сборка 20: сцену тюрьмы пока не делаем. Вихорьков появляется только в самом конце эпизода (позже).
	game.player.controls_enabled = not game.player.is_downed
	run_scene()

## Сцена бега по коридору под огнём вертолёта (сборка 22).
func run_scene() -> void:
	if strafe == null:
		strafe = SchoolStrafe.new(); strafe.name = "Strafe"
		add_child(strafe)
		strafe.finished.connect(_on_run_finished)
	_stage("run")
	strafe.start(game)

## Одинаковый возврат из контрольных точек забега и обороны, без перезапуска мира.
func restore_player(pos: Vector3, yaw: float) -> void:
	var p = game.player
	p.hp = p.MAX_HP
	p.is_downed = false
	p.prone = 0.0
	p.prone_wanted = false
	p.crouch = 0.0
	p._apply_capsule()
	p.controls_enabled = true
	p.block_held_jump()
	p.reset_to(Transform3D(Basis(), pos), yaw, -0.05)
	game.hud.hurt = 0.0
	game.hud.downed_label.hide()
	if not OS.get_cmdline_user_args().has("--nomouse"):
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED

func _on_run_finished() -> void:
	if stage == "run": start_defense()

func begin_defense() -> void:
	start_defense()

func start_defense(resume_wave := 0) -> void:
	if stage not in ["none", "run"] and not resume_wave: return
	_stage("defense")
	defense = SchoolDefense.new(); defense.name = "Defense"
	add_child(defense)
	defense.finished.connect(_on_defense_finished)
	defense.wave_started.connect(wave_started.emit)
	defense.begin(game, resume_wave)

func _on_defense_finished() -> void:
	if stage != "defense": return
	game.player.controls_enabled = false
	_stage("end")
	await _fade_to(1.0, 1.5)
	if game.story.get_meta("rollcall",false):
		card.text = "СТАДИОН   /   74 ИЗ 74\n\nДиспетчер    Все здесь. А вы двое где?"
		await get_tree().create_timer(4.6, false).timeout
		card.text = "Ярик    Да застряли мы, блядь. Начинайте без нас."
		if game.chapter:
			await get_tree().create_timer(4.0, false).timeout
			card.text = ""
			game.chapter.finish()
		else:
			card.text += "\n\nКонец главы «Перекличка»     •     B   Заново"
	else:
		card.text = DEFENSE_END_TEXT

## Захват за кадром: тьма и пояснительная карточка.
func blackout() -> void:
	_stage("blackout")
	game.hud.message("", 0.01)
	await _fade_to(1.0, 0.25)
	card.text = "[Сцена захвата не реализована]\nВихорьков берёт героя. Дальше — камера."
	await get_tree().create_timer(2.4, false).timeout
	enter_cell()
	card.text = ""
	await _fade_to(0.0, 1.2)
	await begin_cell()

func ensure_cell() -> void:
	if cell: return
	cell = SchoolCell.new()
	cell.position = CELL_ORIGIN
	game.add_child(cell)
	cell.build(game.district)

func enter_cell() -> void:
	ensure_cell()
	if not cell.cellmate: cell.add_cellmate(game)
	var p = game.player
	p.controls_enabled = false
	p.held = false; p.aim = false
	p.inspecting = true      # без оружия в руках
	p.reset_to(cell.player_spot(), cell.player_yaw(), -0.05)
	if game.yarik:
		game.yarik.visible = true
		game.yarik.look_target = p.cam
		game.yarik.global_position = cell.global_transform * Vector3(-2.55, SchoolCell.FLOOR_Y + 1.6, -0.6)   # верхние нары
	_stage("cell")

func begin_cell(fast := false) -> void:
	if stage != "cell": return
	game.player.controls_enabled = true
	game.hud.message(CELLMATE_NOTE, 3.5)
	await get_tree().create_timer(1.0 if fast else 5.5, false).timeout
	if stage != "cell": return
	_stage("breach")
	game.hud.message("Что-то едет…", 1.6)
	cell.breach_done.connect(func():
		if stage == "breach": _stage("rescue"), CONNECT_ONE_SHOT)
	cell.breach(game.player)
	await cell.breach_done
	game.hud.subtitle("[черновик] " + DRAFT_ASK, 3.0)
	await get_tree().create_timer(3.2, false).timeout
	if stage in ["rescue"]:
		game.hud.subtitle("[черновик] " + DRAFT_ANSWER, 3.5)

func board() -> void:
	if stage != "rescue": return
	game.player.controls_enabled = false
	_stage("end")
	await _fade_to(1.0, 1.0)
	card.text = END_TEXT
