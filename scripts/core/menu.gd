extends CanvasLayer
## Меню работает и при остановленном дереве. Мир и таймеры главы остаются на паузе.
const UI := preload("res://scripts/core/ui.gd")
const Preferences := preload("res://scripts/core/settings_panel.gd")
const Store := preload("res://scripts/core/checkpoint_store.gd")
var game: Node
var root: Control
var stack: VBoxContainer
var options: CenterContainer
var screen := ""
var previous_mouse := Input.MOUSE_MODE_VISIBLE
var saved_focus: Control
var busy := false

func _ready() -> void:
	name = "GameMenu"
	layer = 110
	process_mode = Node.PROCESS_MODE_ALWAYS
	root = Control.new()
	add_child(root)
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	if game: hide()
	else: _build("title")

func _input(event: InputEvent) -> void:
	if busy or not event is InputEventKey or not event.pressed or event.echo: return
	var code := Settings.code(event)
	if options:
		if options.capture: return
		if code == KEY_ESCAPE:
			get_viewport().set_input_as_handled()
			options.close()
		return
	if code == KEY_ESCAPE:
		if not visible:
			if not game or get_tree().get_meta("loader", false) or game.demo.panel.visible: return
			_freeze("pause")
		elif screen == "pause": resume()
		elif screen == "confirm": _build("title")
		else: return
	elif code == KEY_B and game and game.chapter and game.chapter.can_retry() and screen != "end":
		_retry()
	else:
		return
	get_viewport().set_input_as_handled()

func _freeze(which: String) -> void:
	Objectives.hide()
	if not get_tree().paused:
		previous_mouse = Input.mouse_mode
		game.player.held = false
		game.player.aim = false
		get_tree().paused = true
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	_build(which)

func resume() -> void:
	Objectives.visible = not Objectives.goal.is_empty()
	hide()
	screen = ""
	get_tree().paused = false
	Input.mouse_mode = previous_mouse

func _retry() -> void:
	if not game.chapter.can_retry(): return
	if visible: resume()
	game.chapter.retry()

func show_result(finished: bool) -> void:
	_freeze("end" if finished else "death")

func _backdrop(dark: bool) -> void:
	var bg := TextureRect.new()
	bg.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	bg.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var gradient := Gradient.new()
	gradient.offsets = PackedFloat32Array([0.0, 0.35, 0.78, 1.0])
	gradient.colors = PackedColorArray([Color("081319fa"), Color("081319cc"), Color("08131928"), Color("08131912")])
	if dark: gradient.colors = PackedColorArray([Color("081319fc"), Color("081319e6"), Color("0813198a"), Color("08131980")])
	var tex := GradientTexture2D.new()
	tex.gradient = gradient
	tex.width = 512
	tex.height = 1
	bg.texture = tex
	root.add_child(bg)

func _build(which: String) -> void:
	screen = which
	for child in root.get_children():
		root.remove_child(child)
		child.queue_free()
	_backdrop(which != "title")
	var margin := MarginContainer.new()
	margin.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	margin.add_theme_constant_override("margin_left", 120)
	margin.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.add_child(margin)
	stack = VBoxContainer.new()
	stack.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	stack.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	stack.add_theme_constant_override("separation", 8)
	margin.add_child(stack)
	show()
	var first: Button
	match which:
		"title":
			var save := Store.read()
			_brand()
			first = _action("Новая игра", _build.bind("confirm") if FileAccess.file_exists(Store.slot_path) else _launch.bind(false))
			var cont := _action("Продолжить", _launch.bind(true))
			cont.disabled = save.is_empty()
			if not cont.disabled: first = cont
			_action("Настройки", _settings)
			_action("Выход", _quit)
			UI.space(stack, 14)
			var empty := "Сохранение повреждено" if FileAccess.file_exists(Store.slot_path) else "Нет сохранения"
			UI.label(stack, empty if cont.disabled else "Последняя точка   /   " + Store.NAMES[save.id], 18, UI.MUTED)
		"confirm":
			_heading("НОВАЯ ИГРА")
			UI.label(stack, "Новая глава заменит текущее сохранение.", 22)
			UI.space(stack, 24)
			_action("Начать заново", _launch.bind(false))
			first = _action("Отмена", _build.bind("title"))
		"pause":
			_heading("ПАУЗА")
			first = _action("Продолжить", resume)
			_action("Настройки", _settings)
			if game.chapter and game.chapter.can_retry(): _action("С контрольной точки", _retry)
			_action("Главное меню", _return_to_title)
			_action("Выход", _quit)
			UI.space(stack, 12)
			UI.label(stack, "Esc   Вернуться в игру     /     Клавиши в настройках", 17, UI.MUTED)
		"death", "end":
			_heading("КОНЕЦ ГЛАВЫ" if which == "end" else "ВЫ ПОГИБЛИ")
			for line in game.chapter.summary():
				UI.label(stack, line, 22)
			UI.space(stack, 14)
			if which == "death" and game.chapter.can_retry():
				first = _action("С контрольной точки", _retry)
			if which == "end": first = _action("Главное меню", _return_to_title)
			else: _action("Главное меню", _return_to_title)
			_action("Выход", _quit)
	if first: first.grab_focus()

func _brand() -> void:
	UI.label(stack, "ГЛАВА  01      /      ПЕРЕКЛИЧКА", 17, UI.ACCENT, 0.5, 3)
	var heading := HBoxContainer.new()
	heading.add_theme_constant_override("separation", 13)
	stack.add_child(heading)
	UI.label(heading, "КВАРТАЛ", 83, UI.PAPER, 0.75, 1)
	UI.label(heading, "01", 83, UI.ACCENT, 0.75, 1)
	UI.space(stack, 33)

func _heading(caption: String) -> void:
	UI.label(stack, "КВАРТАЛ  01      /      ПЕРЕКЛИЧКА", 16, UI.ACCENT, 0.5, 2)
	UI.label(stack, caption, 58, UI.PAPER, 1.0)
	UI.space(stack, 24)

func _action(caption: String, call_action: Callable) -> Button:
	var b := UI.button(stack, caption, call_action, true)
	b.custom_minimum_size.x = 440
	return b

func _settings() -> void:
	saved_focus = get_viewport().gui_get_focus_owner()
	stack.hide()
	options = Preferences.new()
	if game: options.quality = game.quality
	options.closed.connect(_close_settings)
	root.add_child(options)

func _close_settings() -> void:
	options.queue_free()
	options = null
	stack.show()
	if is_instance_valid(saved_focus): saved_focus.grab_focus()

func _launch(continuing: bool) -> void:
	if busy: return
	busy = true
	get_tree().set_meta("chapter_launch", "continue" if continuing else "new")
	get_tree().change_scene_to_file.call_deferred("res://scenes/loading.tscn")

func _quit() -> void:
	if game and game.chapter: game.chapter.on_leave()
	get_tree().quit()

func _return_to_title() -> void:
	if busy: return
	busy = true
	if game.chapter: game.chapter.on_leave()
	Sfx.reset_scene()
	get_tree().paused = false
	get_tree().set_meta("return_to_title", true)
	get_tree().change_scene_to_file.call_deferred("res://scenes/main_menu.tscn")
