extends Label
## Свободное вступление оставляет Episode выключенным. Эта подсказка
## живёт в HUD и запускает чистую сцену только по выбору игрока.
const SCENE := "res://scenes/school/assault.tscn"
var game: Node
var ready_here := false
var walked := 0.0
var leaving := false

func setup(g: Node) -> void:
	game = g
	name = "AssaultInvite"
	g.ui.add_child(self)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	set_anchors_and_offsets_preset(Control.PRESET_TOP_WIDE)
	offset_left = 8
	offset_right = -8
	offset_top = 80
	offset_bottom = 136
	add_theme_color_override("font_color", Color("ffdf9c"))
	add_theme_constant_override("outline_size", 5)
	add_theme_color_override("font_outline_color", Color("091018"))
	hide()

func _available() -> bool:
	# Enter в 203 уже ведёт в «Перекличку» через сквозную главу (core/route). Прямой вход только без главы.
	if game.get("chapter"): return false
	var arrival = game.get_node_or_null("Arrival")
	return arrival != null and arrival.get("walking") == true and arrival.get("drive_seat") != null and not arrival.drive_seat.driving \
		and game.player.controls_enabled and not game.player.inspecting and not game.player.in_hatch

func _in_room() -> bool:
	return game.school.room_at(game.player.global_position).begins_with("203")

func _process(delta: float) -> void:
	if leaving: return
	if not _available():
		hide()
		ready_here = false
		return
	walked += delta
	ready_here = _in_room()
	visible = ready_here or walked < 10.0
	if not visible: return
	var px := clampi(roundi(get_viewport_rect().size.y / 45.0), 16, 36)
	if px != get_theme_font_size("font_size"): add_theme_font_size_override("font_size", px)
	text = "Enter   /   Начать оборону 203\nСвободный режим завершится" if ready_here else "Оборона школы   /   2 этаж · кабинет 203"

func _unhandled_input(e: InputEvent) -> void:
	if leaving or not ready_here or not (e is InputEventKey and e.pressed and not e.echo): return
	if e.physical_keycode not in [KEY_ENTER, KEY_KP_ENTER] or not _available() or not _in_room(): return
	get_viewport().set_input_as_handled()
	leaving = true
	hide()
	game.player.controls_enabled = false
	game.player.held = false
	game.player.aim = false
	Engine.time_scale = 1.0
	# В свободном вступлении Episode выключен вместе со своими tween.
	var mode: int = game.episode.process_mode
	game.episode.process_mode = Node.PROCESS_MODE_INHERIT
	await game.episode._fade_to(1.0, 0.35)
	if get_tree().change_scene_to_file(SCENE) != OK:
		await game.episode._fade_to(0.0, 0.35)
		game.episode.process_mode = mode
		game.player.controls_enabled = true
		game.hud.message("Не удалось открыть оборону 203", 3.0)
		leaving = false
