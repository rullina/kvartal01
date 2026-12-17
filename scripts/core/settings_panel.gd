extends CenterContainer
## Одна панель для главного меню и паузы. Все изменения видны сразу.
signal closed
const UI := preload("res://scripts/core/ui.gd")
const PAGES := ["Экран и мышь", "Звук", "Управление"]
var quality: Node
var tabs: Array[Button] = []
var rows: VBoxContainer
var status: Label
var scroll: ScrollContainer
var capture := 0
var key_buttons := {}
var save_failed := false

func _ready() -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel", UI.box(Color("0e171cf7"), 44, 32))
	add_child(panel)
	var box := VBoxContainer.new()
	box.custom_minimum_size = Vector2(850, 690)
	box.add_theme_constant_override("separation", 14)
	panel.add_child(box)
	UI.label(box, "НАСТРОЙКИ", 38, UI.PAPER, 0.9, 1)
	var strip := HBoxContainer.new()
	box.add_child(strip)
	for i in PAGES.size():
		var b := UI.button(strip, PAGES[i], _show_page.bind(i))
		b.size_flags_horizontal = SIZE_EXPAND_FILL
		b.toggle_mode = true
		tabs.append(b)
	UI.rule(box)
	scroll = ScrollContainer.new()
	scroll.size_flags_vertical = SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	box.add_child(scroll)
	rows = VBoxContainer.new()
	rows.size_flags_horizontal = SIZE_EXPAND_FILL
	rows.add_theme_constant_override("separation", 10)
	scroll.add_child(rows)
	UI.rule(box)
	var footer := HBoxContainer.new()
	box.add_child(footer)
	status = UI.label(footer, "", 17, UI.ACCENT)
	status.size_flags_horizontal = SIZE_EXPAND_FILL
	UI.button(footer, "Назад   Esc", close)
	_show_page(0)
	tabs[0].grab_focus()

func _show_page(index: int) -> void:
	_cancel_bind()
	for i in tabs.size(): tabs[i].button_pressed = i == index
	for child in rows.get_children():
		rows.remove_child(child)
		child.queue_free()
	key_buttons.clear()
	scroll.scroll_vertical = 0
	match index:
		0:
			_slider("Поле зрения по горизонтали", 70, 110, 1, Settings.fov, "°",
				func(v): Settings.fov = roundi(v))
			_slider("Чувствительность мыши", 10, 400, 5, Settings.sensitivity * 100.0, "%",
				func(v): Settings.sensitivity = v / 100.0)
			_toggle("Инверсия мыши по Y", "invert_y")
			_toggle("Покачивание при ходьбе", "bob")
			_toggle("Встряска камеры", "shake")
			_toggle("Субтитры", "subtitles")
			_toggle("Метка цели в мире", "marker")
			_toggle("Палитра для дальтоников", "colorblind")
			var crow := _row("Прицел")
			var cpicker := UI.button(crow, "", _change_crosshair)
			cpicker.name = "Crosshair"
			cpicker.custom_minimum_size.x = 295
			_crosshair_label(cpicker)
			var row := _row("Качество графики")
			var picker := UI.button(row, "", _change_quality)
			picker.name = "Quality"
			picker.custom_minimum_size.x = 295
			_quality_label(picker)
			_slider("Порог авто-качества", 30, 60, 5, Settings.fps_floor, " FPS",
				func(v):
					Settings.fps_floor = roundi(v)
					if is_instance_valid(quality): quality.apply_preferences())
		1:
			for bus in Settings.CHANNELS:
				_slider(Settings.CHANNELS[bus], 0, 100, 1, Settings.volumes[bus], "%",
					func(v): Settings.set_volume(bus, v))
		2:
			UI.label(rows, "ЛКМ   Огонь       ПКМ   Прицел       Esc   Пауза", 18, UI.MUTED)
			for action in Settings.ACTIONS:
				if action == KEY_Q and not OS.is_debug_build(): continue
				var row := _row(Settings.ACTIONS[action])
				var b := UI.button(row, Settings.key_name(action), _bind.bind(action))
				b.custom_minimum_size.x = 295
				key_buttons[action] = b
			UI.button(rows, "Вернуть стандартные клавиши", _reset_keys)

func _row(caption: String) -> HBoxContainer:
	var row := HBoxContainer.new()
	row.custom_minimum_size.y = 45
	row.add_theme_constant_override("separation", 18)
	rows.add_child(row)
	var l := UI.label(row, caption, 20)
	l.size_flags_horizontal = SIZE_EXPAND_FILL
	return row

func _slider(caption: String, low: int, high: int, step: int, value: float, suffix: String, update: Callable) -> void:
	var row := _row(caption)
	var slider := HSlider.new()
	slider.min_value = low
	slider.max_value = high
	slider.step = step
	slider.value = value
	slider.custom_minimum_size.x = 300
	slider.size_flags_vertical = SIZE_SHRINK_CENTER
	slider.add_theme_stylebox_override("grabber_area", UI.box(UI.ACCENT, 0, 3))
	slider.add_theme_stylebox_override("grabber_area_highlight", UI.box(UI.ACCENT, 0, 3))
	row.add_child(slider)
	var number := UI.label(row, str(roundi(value)) + suffix, 20, UI.ACCENT)
	number.custom_minimum_size.x = 65
	number.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	slider.value_changed.connect(func(v):
		update.call(v)
		number.text = str(roundi(v)) + suffix
		Settings.changed.emit())

func _toggle(caption: String, key: String) -> void:
	var row := _row(caption)
	var b := UI.button(row, "Вкл" if Settings.get(key) else "Выкл", _flip.bind(key, row))
	b.custom_minimum_size.x = 140

func _flip(key: String, row: HBoxContainer) -> void:
	Settings.set(key, not Settings.get(key))
	row.get_child(1).text = "Вкл" if Settings.get(key) else "Выкл"
	Settings.changed.emit()

func _change_quality() -> void:
	Settings.quality = 3 if Settings.quality == -1 else Settings.quality - 1
	if Settings.quality == -1: Settings.auto_level = 3
	if is_instance_valid(quality): quality.apply_preferences()
	_quality_label(rows.find_child("Quality", true, false))

func _change_crosshair() -> void:
	Settings.crosshair = (Settings.crosshair + 1) % Settings.CROSSHAIR_NAMES.size()
	_crosshair_label(rows.find_child("Crosshair", true, false))
	Settings.changed.emit()

func _crosshair_label(b: Button) -> void:
	b.text = Settings.CROSSHAIR_NAMES[clampi(Settings.crosshair, 0, Settings.CROSSHAIR_NAMES.size() - 1)]

func _quality_label(b: Button) -> void:
	b.text = "Авто" if Settings.quality == -1 else preload("res://scripts/quality.gd").NAMES[Settings.quality]

func _reset_keys() -> void:
	Settings.reset_keys()
	_cancel_bind()
	Settings.changed.emit()

func _cancel_bind() -> void:
	capture = 0
	status.text = "Изменения сохраняются при выходе из настроек"
	for action in key_buttons: key_buttons[action].text = Settings.key_name(action)

func _bind(action: int) -> void:
	_cancel_bind()
	capture = action
	key_buttons[action].text = "Нажмите клавишу…"
	status.text = "Занятые клавиши поменяются местами     ·     Esc   Отмена"

func _input(event: InputEvent) -> void:
	if not capture: return
	if event is InputEventMouseButton and event.pressed:
		_cancel_bind()
		return
	if not event is InputEventKey: return
	get_viewport().set_input_as_handled()
	if not event.pressed or event.echo: return
	var key: int = event.physical_keycode if event.physical_keycode else event.keycode
	if key == KEY_ESCAPE:
		_cancel_bind()
	elif Settings.bind_key(capture, key):
		_cancel_bind()
		Settings.changed.emit()
	else:
		status.text = "Эта клавиша зарезервирована. Выберите другую."

func close() -> void:
	if Settings.save() != OK and not save_failed:
		save_failed = true
		status.text = "Ошибка записи. Ещё раз Esc — выйти без сохранения."
		return
	closed.emit()

func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_CLOSE_REQUEST: Settings.save()
